using Starward.Helpers;
using Starward.Setup.Core.Github;
using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Shade;

internal sealed partial class ShadeNetworkService(ShadeService storage)
{
    private string OptionsPath => Path.Join(storage.Root, "network.json");
    // 编辑时保留迁移后暂时不可用的 curl 路径，实际传输和保存时仍完整校验。
    public ShadeNetworkOptions ReadOptionsForEditing() => File.Exists(OptionsPath)
        ? JsonSerializer.Deserialize(File.ReadAllText(OptionsPath), ShadeJsonContext.Default.ShadeNetworkOptions)
            ?? throw new InvalidDataException("网络配置为空。") : new();

    public ShadeNetworkOptions GetOptions()
    {
        var options = ReadOptionsForEditing();
        ValidateOptions(options);
        return options;
    }

    public void SaveOptions(ShadeNetworkOptions options)
    {
        ValidateOptions(options);
        Directory.CreateDirectory(storage.Root);
        ShadeService.Write(OptionsPath, options, ShadeJsonContext.Default.ShadeNetworkOptions);
    }

    public static void ValidateOptions(ShadeNetworkOptions options)
    {
        foreach (string? url in new[] { options.ProxyUrl, options.DohUrl, options.DownloadSource })
            if (!string.IsNullOrWhiteSpace(url) && (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")))
                throw new InvalidDataException("网络地址需使用完整 HTTP/HTTPS URL。");
        if (!string.IsNullOrWhiteSpace(options.DohBootstrapDns)
            && (string.IsNullOrWhiteSpace(options.DohUrl) || !IPAddress.TryParse(options.DohBootstrapDns, out _)))
            throw new InvalidDataException("DoH 自举 DNS 需填写一个 IPv4/IPv6 地址，并同时设置 DoH URL。");
        if (options.EnableEch && (string.IsNullOrWhiteSpace(options.DohUrl) || !File.Exists(options.CurlPath)))
            throw new InvalidOperationException("ECH 需要选择支持 ECH 的 curl.exe 和 DoH 地址。");
        if (!string.IsNullOrWhiteSpace(options.ProxyUrl) && !string.IsNullOrWhiteSpace(options.DohUrl) && !options.EnableEch)
            throw new InvalidOperationException("标准 HTTP 传输的显式代理与本地 DoH 互斥，请选择一种或使用支持两者的 ECH curl。");
    }

    public async Task<string> GetTextAsync(string url, CancellationToken token, bool useDownloadSource = false)
    {
        var options = GetOptions();
        if (useDownloadSource) url = ApplySource(url, options.DownloadSource);
        return await GetTextAsync(url, options, token);
    }

    private static async Task<string> GetTextAsync(string url, ShadeNetworkOptions options, CancellationToken token)
    {
        if (options.EnableEch)
        {
            // Text probes can run before a user-data directory has been chosen.
            string file = Path.Join(Path.GetTempPath(), "Starward-Shade-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                await CurlAsync(url, file, options, token);
                return await File.ReadAllTextAsync(file, token);
            }
            finally { if (File.Exists(file)) File.Delete(file); }
        }
        using var client = CreateClient(options);
        using var response = await client.GetAsync(url, token);
        GithubApiResponse.EnsureSuccessStatusCode(response);
        return await response.Content.ReadAsStringAsync(token);
    }

    public async Task<ShadeBandwidthResult> MeasureBandwidthAsync(CancellationToken token)
    {
        var settings = ShadeSettings.Current;
        var options = GetOptions();
        string url = settings.BandwidthUrlTemplate.Replace("{bytes}", settings.BandwidthBytes.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var clock = Stopwatch.StartNew();
        long received;
        if (options.EnableEch)
        {
            string file = Path.Join(Path.GetTempPath(), "Starward-Shade-Bandwidth-" + Guid.NewGuid().ToString("N"));
            try
            {
                await CurlAsync(url, file, options, token);
                received = new FileInfo(file).Length;
            }
            finally { if (File.Exists(file)) File.Delete(file); }
        }
        else
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.NetworkTimeoutSeconds));
            using var client = CreateClient(options);
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new HttpRequestException("带宽服务限流（HTTP 429），请稍后手动重试。", null, response.StatusCode);
            response.EnsureSuccessStatusCode();
            using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            byte[] buffer = new byte[settings.DownloadBufferBytes];
            received = 0;
            int count;
            while ((count = await stream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                received += count;
                if (received > settings.BandwidthBytes) throw new InvalidDataException("带宽响应大于所选字节数。");
            }
        }
        token.ThrowIfCancellationRequested();
        clock.Stop();
        if (received != settings.BandwidthBytes) throw new InvalidDataException($"带宽响应长度不符：{received} / {settings.BandwidthBytes} 字节。");
        return new(received, clock.Elapsed, url);
    }

    private async Task<string> DownloadCoreAsync(string url, string name, IProgress<ShadeProgress> progress, CancellationToken token)
    {
        var options = GetOptions();
        string folder = DownloadsFolder;
        Directory.CreateDirectory(folder);
        // URL, validator and partial length are the authority for resumption. Names are never URL paths.
        string metadata = Path.Join(folder, name + ".json");
        string partial = Path.Join(folder, name + ".part");
        string final = Path.Join(folder, name);
        if (File.Exists(metadata))
        {
            var transfer = ReadTransfer(name);
            if (transfer.Url != url)
            {
                // Mutable catalogs may keep the component name while changing its download URL.
                string retained = Path.Join(folder, Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(retained);
                lock (_transferLock)
                    foreach (string path in TransferFiles(name))
                        if (File.Exists(path)) File.Move(path, Path.Join(retained, Path.GetFileName(path)));
                progress.Report(new("下载地址已更新，原任务已保留，新地址从头下载。"));
            }
        }
        var record = File.Exists(metadata) ? ReadTransfer(name) : new ShadeTransfer { Url = url };
        if (IsTransferComplete(name, record))
        {
            long completed = record.CompletedLength!.Value;
            progress.Report(new("复用已完成下载", completed, completed));
            return final;
        }
        record.CompletedLength = null;
        SaveTransfer(name, record);
        progress.Report(new("正在下载：" + name));
        string source = ApplySource(url, options.DownloadSource);
        if (options.EnableEch)
        {
            string headers = partial + ".headers";
            await CurlAsync(source, partial + ".head", options, token, headers: headers, head: true);
            var remote = ReadHeaders(headers);
            string? validator = GetValidator(remote);
            long offset = File.Exists(partial) && validator is not null && record.Validator == validator ? new FileInfo(partial).Length : 0;
            long? total = remote.ContentLength;
            if (total is long size && offset >= size) offset = 0;
            token.ThrowIfCancellationRequested();
            if (offset == 0 && File.Exists(partial)) File.Open(partial, FileMode.Truncate, FileAccess.Write, FileShare.Read).Dispose();
            record.Validator = validator;
            SaveTransfer(name, record);
            File.Delete(headers);
            try
            {
                await CurlAsync(source, partial, options, token, progress, headers, offset, expectedTotal: total, validator: validator);
            }
            catch (IOException) when (offset > 0 && !token.IsCancellationRequested && File.Exists(headers)
                && ReadHeaders(headers).Status is HttpStatusCode.RequestedRangeNotSatisfiable or HttpStatusCode.OK)
            {
                // curl 对不支持续传的 200 和已到文件尾的 416 都会先返回非零退出码。
                offset = 0;
                File.Open(partial, FileMode.Truncate, FileAccess.Write, FileShare.Read).Dispose();
                await CurlAsync(source, partial, options, token, progress, headers, expectedTotal: total);
            }
            try
            {
                var received = ReadHeaders(headers);
                long? declared = DownloadResponse.ExpectedLength(received.Status, received.Range, received.ContentLength, offset);
                if (offset > 0 && received.Status != HttpStatusCode.PartialContent)
                    throw new InvalidDataException("ECH 下载未按要求续传。");
                if (GetValidator(received) is { } current && validator is not null && current != validator)
                    throw new InvalidDataException("ECH 下载期间远端文件已改变。");
                long count = new FileInfo(partial).Length;
                if (count == 0 || (total.HasValue && count != total) || (declared.HasValue && count != declared))
                    throw new InvalidDataException("ECH 下载长度与服务器声明不一致。");
            }
            catch (Exception ex) when (ex is InvalidDataException or FormatException or OverflowException)
            {
                // curl 已写入本地文件。响应与请求不一致时，下一次不能沿用这份断点。
                record.Validator = null;
                SaveTransfer(name, record);
                throw;
            }
        }
        else
        {
            using var client = CreateClient(options);
            long offset = File.Exists(partial) && !string.IsNullOrWhiteSpace(record.Validator) ? new FileInfo(partial).Length : 0;
            using var response = await DownloadResponse.GetAsync(client, source, offset, token, record.Validator);
            long? total = DownloadResponse.ExpectedLength(response, offset);
            if (response.StatusCode == HttpStatusCode.OK) offset = 0;
            string? validator = DownloadResponse.GetValidator(response);
            if (offset > 0 && validator is not null && validator != record.Validator)
            {
                record.Validator = null;
                SaveTransfer(name, record);
                throw new InvalidDataException("下载期间远端文件已改变，请重新下载。");
            }
            await using var input = await response.Content.ReadAsStreamAsync(token);
            await using var output = new FileStream(partial, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
            // 先清空旧内容，随后才能把新验证器写入任务记录。
            record.Validator = offset > 0 ? record.Validator : validator;
            SaveTransfer(name, record);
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
            if (count == 0 || (total is long expected && count != expected)) throw new IOException("下载长度与服务器声明不一致，部分文件已保留。");
        }
        lock (_transferLock)
        {
            token.ThrowIfCancellationRequested();
            File.Move(partial, final, overwrite: true);
            record.CompletedLength = new FileInfo(final).Length;
            SaveTransfer(name, record);
        }
        progress.Report(new("下载完成", record.CompletedLength.Value, record.CompletedLength));
        return final;
    }

    public Task<string> ProbeAsync(CancellationToken token) => ProbeAsync(GetOptions(), token);

    public async Task<string> ProbeAsync(ShadeNetworkOptions options, CancellationToken token)
    {
        ValidateOptions(options);
        var clock = Stopwatch.StartNew();
        string text = await GetTextAsync(ShadeSettings.Current.NetworkProbeUrl, options, token);
        string proxy = ShadeToolService.DescribeProxy(options);
        return ShadeToolService.Sanitize($"请求成功 · {clock.ElapsedMilliseconds} ms\n代理：{proxy}\nDoH：{options.DohUrl ?? "系统DNS"}\n自举 DNS：{options.DohBootstrapDns ?? "系统解析 DoH 主机"}\nECH：{options.EnableEch}\n{text}");
    }

    public Task<string> ProbeSourcesAsync(CancellationToken token) => ProbeSourcesAsync(GetOptions(), token);

    public async Task<string> ProbeSourcesAsync(ShadeNetworkOptions options, CancellationToken token)
    {
        ValidateOptions(options);
        var result = new StringBuilder();
        foreach (var source in ShadeSettings.Current.DownloadSources)
        {
            string url = ApplySource(ShadeSettings.Current.ReleasesUrl, source.Url);
            var clock = Stopwatch.StartNew();
            try
            {
                if (options.EnableEch)
                {
                    await GetTextAsync(url, options, token);
                }
                else
                {
                    using var client = CreateClient(options);
                    using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
                    response.EnsureSuccessStatusCode();
                }
                result.AppendLine($"{source.Name}：{clock.ElapsedMilliseconds} ms");
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                result.AppendLine($"{source.Name}：超时 · {ShadeSettings.Current.NetworkTimeoutSeconds} 秒");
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
        var handler = new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds) };
        if (!string.IsNullOrWhiteSpace(options.ProxyUrl)) handler.Proxy = new WebProxy(options.ProxyUrl);
        if (!string.IsNullOrWhiteSpace(options.DohUrl))
        {
            handler.UseProxy = false;
            handler.ConnectCallback = async (context, token) =>
            {
                IPAddress[] addresses = await ResolveAsync(context.DnsEndPoint.Host, options, token);
                return await ConnectAsync(addresses, context.DnsEndPoint.Port, token);
            };
        }
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Starward-HoYoShade");
        return client;
    }

    private static async Task<NetworkStream> ConnectAsync(IPAddress[] addresses, int port, CancellationToken token)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try { await socket.ConnectAsync(addresses, port, token); return new NetworkStream(socket, ownsSocket: true); }
        catch { socket.Dispose(); throw; }
    }

    // Resolve the HTTPS hostname through the chosen DNS server while preserving its TLS identity.
    private static HttpClient CreateDohClient(ShadeNetworkOptions options)
    {
        var handler = new SocketsHttpHandler { UseProxy = false, ConnectTimeout = TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds) };
        if (!string.IsNullOrWhiteSpace(options.DohBootstrapDns))
        {
            handler.ConnectCallback = async (context, token) =>
            {
                IPAddress[] addresses = IPAddress.TryParse(context.DnsEndPoint.Host, out var literal) ? [literal]
                    : await ResolveBootstrapAsync(context.DnsEndPoint.Host, options.DohBootstrapDns, token);
                return await ConnectAsync(addresses, context.DnsEndPoint.Port, token);
            };
        }
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds) };
    }

    // RFC 8484 wire format is shared with bootstrap DNS; A and AAAA NODATA are valid independently.
    private static async Task<IPAddress[]> ResolveAsync(string host, ShadeNetworkOptions options, CancellationToken token)
    {
        if (IPAddress.TryParse(host, out var literal)) return [literal];
        using var client = CreateDohClient(options);
        async Task<IPAddress[]> QueryAsync(ushort type)
        {
            byte[] query = CreateDnsQuery(host, type);
            using var content = new ByteArrayContent(query);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/dns-message");
            using var response = await client.PostAsync(options.DohUrl, content, token);
            response.EnsureSuccessStatusCode();
            return ReadDnsResponse(await response.Content.ReadAsByteArrayAsync(token), query, type);
        }
        var results = await Task.WhenAll(QueryAsync(1), QueryAsync(28));
        return RequireAddresses(host, results.SelectMany(addresses => addresses).Distinct().ToArray());
    }

    private static async Task<IPAddress[]> ResolveBootstrapAsync(string host, string server, CancellationToken token)
    {
        var address = IPAddress.Parse(server);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds));
        async Task<IPAddress[]> QueryAsync(ushort type)
        {
            using var udp = new UdpClient(address.AddressFamily);
            udp.Connect(new IPEndPoint(address, 53));
            byte[] query = CreateDnsQuery(host, type);
            await udp.SendAsync(query, timeout.Token);
            var response = await udp.ReceiveAsync(timeout.Token);
            return ReadDnsResponse(response.Buffer, query, type);
        }
        try
        {
            var results = await Task.WhenAll(QueryAsync(1), QueryAsync(28));
            return RequireAddresses(host, results.SelectMany(addresses => addresses).Distinct().ToArray());
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"自举 DNS {server} 查询 {host} 超时。", ex);
        }
    }

    private static IPAddress[] RequireAddresses(string host, IPAddress[] addresses) => addresses.Length > 0 ? addresses
        : throw new IOException($"DNS 未返回 {host} 的 A/AAAA 地址记录。");

    private static byte[] CreateDnsQuery(string host, ushort type)
    {
        using var query = new MemoryStream();
        byte[] header = [0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0];
        BinaryPrimitives.WriteUInt16BigEndian(header, (ushort)Random.Shared.Next(ushort.MaxValue + 1));
        query.Write(header);
        foreach (string label in new IdnMapping().GetAscii(host.TrimEnd('.')).Split('.'))
        {
            byte[] bytes = Encoding.ASCII.GetBytes(label);
            if (bytes.Length is 0 or > 63) throw new InvalidDataException("DNS 主机标签长度无效。");
            query.WriteByte((byte)bytes.Length); query.Write(bytes);
        }
        query.WriteByte(0);
        query.WriteByte((byte)(type >> 8)); query.WriteByte((byte)type);
        query.Write(new byte[] { 0, 1 });
        return query.ToArray();
    }

    private static IPAddress[] ReadDnsResponse(byte[] data, byte[] query, ushort requestedType)
    {
        if (data.Length < 12 || data[0] != query[0] || data[1] != query[1] || (data[2] & 128) == 0)
            throw new IOException("DNS 响应头或事务编号无效。");
        if ((data[2] & 2) != 0) throw new IOException("DNS 响应被截断，请选择可完整返回地址的自举服务器。");
        if ((data[3] & 15) != 0) throw new IOException($"DNS 返回错误码 {data[3] & 15}。");
        static void SkipName(byte[] bytes, ref int position)
        {
            while (position < bytes.Length)
            {
                byte label = bytes[position++];
                if (label == 0) return;
                if ((label & 192) == 192)
                {
                    if (position >= bytes.Length) throw new IOException("DNS 名称指针截断。");
                    position++; return;
                }
                if ((label & 192) != 0 || position + label > bytes.Length) throw new IOException("DNS 名称标签无效。");
                position += label;
            }
            throw new IOException("DNS 名称截断。");
        }
        int pos = 12;
        int questions = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
        int answers = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(6));
        for (int i = 0; i < questions; i++)
        {
            SkipName(data, ref pos);
            if (pos + 4 > data.Length) throw new IOException("DNS 问题截断。");
            pos += 4;
        }
        var addresses = new System.Collections.Generic.List<IPAddress>();
        for (int i = 0; i < answers; i++)
        {
            SkipName(data, ref pos);
            if (pos + 10 > data.Length) throw new IOException("DNS 记录截断。");
            int type = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos));
            int recordClass = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos + 2));
            int length = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(pos + 8));
            pos += 10;
            if (pos + length > data.Length) throw new IOException("DNS 地址截断。");
            if (recordClass == 1 && type == requestedType && (type == 1 && length == 4 || type == 28 && length == 16))
                addresses.Add(new IPAddress(data.AsSpan(pos, length)));
            pos += length;
        }
        return addresses.ToArray();
    }

    private static string ApplySource(string url, string prefix) => string.IsNullOrWhiteSpace(prefix) ? url : prefix.TrimEnd('/') + "/" + url;

    private readonly record struct TransferHeaders(HttpStatusCode Status, string? ETag, string? Modified, long? ContentLength, ContentRangeHeaderValue? Range);

    private static TransferHeaders ReadHeaders(string file)
    {
        TransferHeaders result = default;
        foreach (string line in File.ReadLines(file))
        {
            if (line.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase))
            {
                // 重定向时只使用最后一个响应头。
                if (line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is not [_, var status, ..] || !int.TryParse(status, out int code))
                    throw new InvalidDataException("ECH 下载响应状态无效。");
                result = new((HttpStatusCode)code, null, null, null, null);
                continue;
            }
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            string value = line[(colon + 1)..].Trim();
            result = line[..colon].ToLowerInvariant() switch
            {
                "etag" => result with { ETag = value },
                "last-modified" => result with { Modified = value },
                "content-length" => result with { ContentLength = long.Parse(value, CultureInfo.InvariantCulture) },
                "content-range" => result with { Range = ContentRangeHeaderValue.Parse(value) },
                _ => result,
            };
        }
        return result;
    }

    private static string? GetValidator(TransferHeaders headers) =>
        headers.ETag is string tag && !tag.StartsWith("W/", StringComparison.Ordinal) ? tag : headers.Modified;

    private static async Task CurlAsync(string url, string file, ShadeNetworkOptions options, CancellationToken token,
        IProgress<ShadeProgress>? progress = null, string? headers = null, long offset = 0, bool head = false, long? expectedTotal = null, string? validator = null)
    {
        if (!File.Exists(options.CurlPath)) throw new FileNotFoundException("请选择支持ECH的curl.exe。", options.CurlPath);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var info = new ProcessStartInfo(options.CurlPath) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (string arg in new[] { "--fail", "--location", "--ech", "hard", "--doh-url", options.DohUrl!,
            progress is null ? "--max-time" : "--connect-timeout", ShadeSettings.Current.NetworkTimeoutSeconds.ToString(CultureInfo.InvariantCulture),
            "--output", head ? "NUL" : file, url }) info.ArgumentList.Add(arg);
        if (!string.IsNullOrWhiteSpace(options.ProxyUrl)) { info.ArgumentList.Add("--proxy"); info.ArgumentList.Add(options.ProxyUrl); }
        if (!string.IsNullOrWhiteSpace(options.DohBootstrapDns))
        {
            var endpoint = new Uri(options.DohUrl!);
            if (endpoint.HostNameType != UriHostNameType.IPv4 && endpoint.HostNameType != UriHostNameType.IPv6)
            {
                var addresses = await ResolveBootstrapAsync(endpoint.IdnHost, options.DohBootstrapDns, token);
                string resolved = string.Join(',', addresses.Select(address => address.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{address}]" : address.ToString()));
                info.ArgumentList.Add("--resolve"); info.ArgumentList.Add($"{endpoint.IdnHost}:{endpoint.Port}:{resolved}");
            }
        }
        if (headers is not null) { info.ArgumentList.Add("--dump-header"); info.ArgumentList.Add(headers); }
        if (head) info.ArgumentList.Add("--head");
        if (offset > 0)
        {
            info.ArgumentList.Add("--continue-at"); info.ArgumentList.Add(offset.ToString(CultureInfo.InvariantCulture));
            info.ArgumentList.Add("--header"); info.ArgumentList.Add("If-Range: " + validator);
        }
        using var process = Process.Start(info) ?? throw new IOException("无法启动curl。");
        Task<string> error = process.StandardError.ReadToEndAsync();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        using var monitorStop = CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task MonitorAsync()
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            var clock = Stopwatch.StartNew();
            while (await timer.WaitForNextTickAsync(monitorStop.Token))
            {
                long received = File.Exists(file) ? new FileInfo(file).Length : offset;
                progress!.Report(new("ECH 下载中", received, expectedTotal, Math.Max(0, received - offset) / clock.Elapsed.TotalSeconds));
            }
        }
        Task monitor = progress is null ? Task.CompletedTask : MonitorAsync();
        using var cancel = token.Register(() =>
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch { }
        });
        Exception? failure = null;
        try
        {
            await process.WaitForExitAsync(token);
            if (process.ExitCode != 0)
                throw new IOException($"ECH请求失败 ({process.ExitCode})：{await error} {await output}" + (process.ExitCode == 22 ? " · HTTP 服务拒绝请求；遇到 429 限流请稍后手动重试。" : ""));
        }
        catch (Exception ex) { failure = ex; throw; }
        finally
        {
            monitorStop.Cancel();
            // Complete cancellation only after curl releases the partial file and both pipes.
            await process.WaitForExitAsync(CancellationToken.None);
            await Task.WhenAll(error, output);
            try { await monitor; }
            catch (OperationCanceledException) when (monitorStop.IsCancellationRequested) { }
            catch (Exception ex) when (failure is not null) { throw new AggregateException("ECH 请求与进度监控均失败。", failure, ex); }
        }
    }
}
