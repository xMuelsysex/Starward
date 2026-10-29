using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Shade;

internal sealed class ShadeNetworkService(ShadeService storage)
{
    private string OptionsPath => Path.Join(storage.Root, "network.json");
    public ShadeNetworkOptions GetOptions() => File.Exists(OptionsPath)
        ? JsonSerializer.Deserialize(File.ReadAllText(OptionsPath), ShadeJsonContext.Default.ShadeNetworkOptions)
          ?? throw new InvalidDataException("网络配置为空。") : new();

    public void SaveOptions(ShadeNetworkOptions options)
    {
        foreach (string? url in new[] { options.ProxyUrl, options.DohUrl, options.DownloadSource })
            if (!string.IsNullOrWhiteSpace(url) && (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")))
                throw new InvalidDataException("网络地址需使用完整 HTTP/HTTPS URL。");
        if (options.EnableEch && (string.IsNullOrWhiteSpace(options.DohUrl) || !File.Exists(options.CurlPath)))
            throw new InvalidOperationException("ECH 需要选择支持 ECH 的 curl.exe 和 DoH 地址。");
        if (!string.IsNullOrWhiteSpace(options.ProxyUrl) && !string.IsNullOrWhiteSpace(options.DohUrl) && !options.EnableEch)
            throw new InvalidOperationException("标准 HTTP 传输的显式代理与本地 DoH 互斥，请选择一种或使用支持两者的 ECH curl。");
        Directory.CreateDirectory(storage.Root);
        File.WriteAllText(OptionsPath, JsonSerializer.Serialize(options, ShadeJsonContext.Default.ShadeNetworkOptions));
    }

    public async Task<string> GetTextAsync(string url, CancellationToken token, bool useDownloadSource = false)
    {
        var options = GetOptions();
        if (useDownloadSource) url = ApplySource(url, options.DownloadSource);
        if (options.EnableEch)
        {
            string file = Path.Join(storage.Root, "downloads", Guid.NewGuid().ToString("N") + ".txt");
            await CurlAsync(url, file, options, token);
            return await File.ReadAllTextAsync(file, token);
        }
        using var client = CreateClient(options);
        return await client.GetStringAsync(url, token);
    }

    public async Task<string> DownloadAsync(string url, string name, IProgress<ShadeProgress> progress, CancellationToken token)
    {
        var options = GetOptions();
        string folder = Path.Join(storage.Root, "downloads");
        Directory.CreateDirectory(folder);
        // URL, validator and partial length are the authority for resumption. Names are never URL paths.
        string metadata = Path.Join(folder, name + ".json");
        string partial = Path.Join(folder, name + ".part");
        string final = Path.Join(folder, name);
        if (File.Exists(metadata))
        {
            var transfer = JsonSerializer.Deserialize(File.ReadAllText(metadata), ShadeJsonContext.Default.ShadeTransfer)
                           ?? throw new InvalidDataException("下载记录为空。");
            if (transfer.Url != url)
            {
                // Mutable catalogs may keep the component name while changing its download URL.
                string retained = Path.Join(folder, Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(retained);
                foreach (string path in new[] { metadata, partial, final })
                    if (File.Exists(path)) File.Move(path, Path.Join(retained, Path.GetFileName(path)));
                progress.Report(new("下载地址已更新，原任务已保留，新地址从头下载。"));
            }
        }
        var record = new ShadeTransfer { Url = url, File = partial };
        if (File.Exists(metadata)) record = JsonSerializer.Deserialize(File.ReadAllText(metadata), ShadeJsonContext.Default.ShadeTransfer)!;
        File.WriteAllText(metadata, JsonSerializer.Serialize(record, ShadeJsonContext.Default.ShadeTransfer));
        string source = ApplySource(url, options.DownloadSource);
        if (options.EnableEch)
        {
            string headers = partial + ".headers";
            await CurlAsync(source, partial + ".head", options, token, headers: headers, head: true);
            var remote = ReadHeaders(headers);
            string? validator = GetValidator(remote);
            long offset = File.Exists(partial) && validator is not null && record.Validator == validator ? new FileInfo(partial).Length : 0;
            long? total = remote.ContentLength;
            record.Validator = validator;
            File.WriteAllText(metadata, JsonSerializer.Serialize(record, ShadeJsonContext.Default.ShadeTransfer));
            if (total != offset || offset == 0)
                await CurlAsync(source, partial, options, token, progress, headers, offset);
            if (offset > 0 && total != offset && ReadHeaders(headers).RangeStart != offset)
                throw new IOException("ECH下载返回了不匹配的续传位置。");
            if (total is long expected && new FileInfo(partial).Length != expected)
                throw new IOException("ECH下载长度与服务器声明不一致，部分文件已保留。");
        }
        else
        {
            using var client = CreateClient(options);
            using var request = new HttpRequestMessage(HttpMethod.Get, source);
            long offset = File.Exists(partial) && !string.IsNullOrWhiteSpace(record.Validator) ? new FileInfo(partial).Length : 0;
            if (offset > 0)
            {
                request.Headers.Range = new RangeHeaderValue(offset, null);
                request.Headers.TryAddWithoutValidation("If-Range", record.Validator);
            }
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            bool append = response.StatusCode == HttpStatusCode.PartialContent && offset > 0;
            if (response.StatusCode == HttpStatusCode.PartialContent && response.Content.Headers.ContentRange?.From != offset)
                throw new IOException("下载服务器返回了不匹配的续传位置。");
            if (!append) offset = 0;
            record.Validator = response.Headers.ETag?.ToString() ?? response.Content.Headers.LastModified?.ToString("R");
            File.WriteAllText(metadata, JsonSerializer.Serialize(record, ShadeJsonContext.Default.ShadeTransfer));
            long? total = response.Content.Headers.ContentLength is long length ? length + offset : null;
            await using var input = await response.Content.ReadAsStreamAsync(token);
            await using var output = new FileStream(partial, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
            byte[] buffer = new byte[ShadeSettings.Current.DownloadBufferBytes];
            var clock = Stopwatch.StartNew();
            long count = offset;
            int read;
            while ((read = await input.ReadAsync(buffer, token)) != 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), token);
                count += read;
                progress.Report(new(Path.GetFileName(name), count, total, (count - offset) / Math.Max(clock.Elapsed.TotalSeconds, .001)));
            }
            if (total is long expected && count != expected) throw new IOException("下载长度与服务器声明不一致，部分文件已保留。");
        }
        File.Move(partial, final, overwrite: true);
        progress.Report(new("下载完成", new FileInfo(final).Length, new FileInfo(final).Length));
        return final;
    }

    public async Task<string> ProbeAsync(CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        string text = await GetTextAsync(ShadeSettings.Current.NetworkProbeUrl, token);
        var options = GetOptions();
        return $"请求成功 · {clock.ElapsedMilliseconds} ms\n代理：{options.ProxyUrl ?? "系统默认"}\nDoH：{options.DohUrl ?? "系统DNS"}\nECH：{options.EnableEch}\n{text}";
    }

    public async Task<string> ProbeSourcesAsync(CancellationToken token)
    {
        var result = new StringBuilder();
        var options = GetOptions();
        foreach (var source in ShadeSettings.Current.DownloadSources)
        {
            string url = ApplySource(ShadeSettings.Current.ReleasesUrl, source.Url);
            var clock = Stopwatch.StartNew();
            try
            {
                if (options.EnableEch)
                {
                    string file = Path.Join(storage.Root, "downloads", Guid.NewGuid().ToString("N") + ".txt");
                    await CurlAsync(url, file, options, token);
                }
                else
                {
                    using var client = CreateClient(options);
                    using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
                    response.EnsureSuccessStatusCode();
                }
                result.AppendLine($"{source.Name}：{clock.ElapsedMilliseconds} ms");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                result.AppendLine($"{source.Name}：失败 · {ex.Message}");
            }
        }
        return result.ToString();
    }

    private static HttpClient CreateClient(ShadeNetworkOptions options)
    {
        var handler = new SocketsHttpHandler();
        if (!string.IsNullOrWhiteSpace(options.ProxyUrl)) handler.Proxy = new WebProxy(options.ProxyUrl);
        if (!string.IsNullOrWhiteSpace(options.DohUrl))
        {
            handler.UseProxy = false;
            handler.ConnectCallback = async (context, token) =>
            {
                IPAddress[] addresses = await ResolveAsync(context.DnsEndPoint.Host, options.DohUrl, token);
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                try { await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, token); return new NetworkStream(socket, ownsSocket: true); }
                catch { socket.Dispose(); throw; }
            };
        }
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Starward-HoYoShade");
        return client;
    }

    // RFC 8484 wire-format DNS keeps provider choice independent of JSON resolver conventions.
    private static async Task<IPAddress[]> ResolveAsync(string host, string endpoint, CancellationToken token)
    {
        if (IPAddress.TryParse(host, out var literal)) return [literal];
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds) };
        using var query = new MemoryStream();
        query.Write(new byte[] { 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 });
        foreach (string label in host.Split('.')) { byte[] bytes = Encoding.ASCII.GetBytes(label); query.WriteByte(checked((byte)bytes.Length)); query.Write(bytes); }
        query.Write(new byte[] { 0, 0, 1, 0, 1 });
        using var content = new ByteArrayContent(query.ToArray());
        content.Headers.ContentType = new MediaTypeHeaderValue("application/dns-message");
        using var response = await client.PostAsync(endpoint, content, token);
        response.EnsureSuccessStatusCode();
        byte[] data = await response.Content.ReadAsByteArrayAsync(token);
        if (data.Length < 12 || (data[3] & 15) != 0) throw new IOException("DoH返回DNS错误。");
        int pos = 12;
        static void SkipName(byte[] bytes, ref int position)
        {
            while (position < bytes.Length && bytes[position] != 0)
            {
                if ((bytes[position] & 192) == 192) { position += 2; return; }
                position += bytes[position] + 1;
            }
            position++;
        }
        int questions = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        int answers = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(6));
        for (int i = 0; i < questions; i++) { SkipName(data, ref pos); pos += 4; }
        var addresses = new System.Collections.Generic.List<IPAddress>();
        for (int i = 0; i < answers; i++)
        {
            SkipName(data, ref pos);
            if (pos + 10 > data.Length) throw new IOException("DoH响应截断。");
            int type = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos));
            int length = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos + 8));
            pos += 10;
            if (pos + length > data.Length) throw new IOException("DoH地址截断。");
            if (type == 1 && length == 4 || type == 28 && length == 16) addresses.Add(new IPAddress(data.AsSpan(pos, length)));
            pos += length;
        }
        return addresses.Count > 0 ? addresses.ToArray() : throw new IOException("DoH未返回地址记录。");
    }

    private static string ApplySource(string url, string prefix) => string.IsNullOrWhiteSpace(prefix) ? url : prefix.TrimEnd('/') + "/" + url;

    private static (string? ETag, string? Modified, long? ContentLength, long? RangeStart) ReadHeaders(string file)
    {
        string? etag = null, modified = null;
        long? length = null, start = null;
        foreach (string line in File.ReadLines(file))
        {
            if (line.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase)) { etag = modified = null; length = start = null; }
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            string value = line[(colon + 1)..].Trim();
            switch (line[..colon].ToLowerInvariant())
            {
                case "etag": etag = value; break;
                case "last-modified": modified = value; break;
                case "content-length": length = long.Parse(value, CultureInfo.InvariantCulture); break;
                case "content-range":
                    var match = Regex.Match(value, @"^bytes (\d+)-");
                    if (match.Success) start = long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                    break;
            }
        }
        return (etag, modified, length, start);
    }

    private static string? GetValidator((string? ETag, string? Modified, long? ContentLength, long? RangeStart) headers) =>
        headers.ETag is string tag && !tag.StartsWith("W/", StringComparison.Ordinal) ? tag : headers.Modified;

    private static async Task CurlAsync(string url, string file, ShadeNetworkOptions options, CancellationToken token,
        IProgress<ShadeProgress>? progress = null, string? headers = null, long offset = 0, bool head = false)
    {
        if (!File.Exists(options.CurlPath)) throw new FileNotFoundException("请选择支持ECH的curl.exe。", options.CurlPath);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var info = new ProcessStartInfo(options.CurlPath) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (string arg in new[] { "--fail-with-body", "--location", "--ech", "hard", "--doh-url", options.DohUrl!,
            progress is null ? "--max-time" : "--connect-timeout", ShadeSettings.Current.NetworkTimeoutSeconds.ToString(CultureInfo.InvariantCulture),
            "--output", head ? "NUL" : file, url }) info.ArgumentList.Add(arg);
        if (!string.IsNullOrWhiteSpace(options.ProxyUrl)) { info.ArgumentList.Add("--proxy"); info.ArgumentList.Add(options.ProxyUrl); }
        if (headers is not null) { info.ArgumentList.Add("--dump-header"); info.ArgumentList.Add(headers); }
        if (head) info.ArgumentList.Add("--head");
        if (offset > 0)
        {
            info.ArgumentList.Add("--continue-at"); info.ArgumentList.Add(offset.ToString(CultureInfo.InvariantCulture));
            var remote = ReadHeaders(headers!);
            info.ArgumentList.Add("--header"); info.ArgumentList.Add("If-Range: " + GetValidator(remote));
        }
        using var process = Process.Start(info) ?? throw new IOException("无法启动curl。");
        Task<string> error = process.StandardError.ReadToEndAsync(token);
        Task<string> output = process.StandardOutput.ReadToEndAsync(token);
        using var monitorStop = CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task MonitorAsync()
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            var clock = Stopwatch.StartNew();
            while (await timer.WaitForNextTickAsync(monitorStop.Token))
            {
                long received = File.Exists(file) ? new FileInfo(file).Length : offset;
                long? total = headers is not null && File.Exists(headers) ? ReadHeaders(headers).ContentLength : null;
                if (total is not null && offset > 0) total += offset;
                progress!.Report(new("ECH 下载中", received, total, Math.Max(0, received - offset) / clock.Elapsed.TotalSeconds));
            }
        }
        Task monitor = progress is null ? Task.CompletedTask : MonitorAsync();
        using var cancel = token.Register(() => { if (!process.HasExited) process.Kill(entireProcessTree: true); });
        try
        {
            await process.WaitForExitAsync(token);
            if (process.ExitCode != 0) throw new IOException($"ECH请求失败 ({process.ExitCode})：{await error} {await output}");
        }
        finally
        {
            monitorStop.Cancel();
            try { await monitor; } catch (OperationCanceledException) when (monitorStop.IsCancellationRequested) { }
        }
    }
}
