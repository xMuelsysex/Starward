using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Helpers;

internal static class DownloadResponse
{
    // 已有部分文件可能比远端新版本更长，遇到 416 仅重试一次完整请求。
    internal static async Task<HttpResponseMessage> GetAsync(HttpClient client, string url, long offset,
        CancellationToken token, string? validator = null)
    {
        while (true)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url) { VersionPolicy = client.DefaultVersionPolicy };
            if (offset > 0)
            {
                request.Headers.Range = new RangeHeaderValue(offset, null);
                if (!string.IsNullOrWhiteSpace(validator)) request.Headers.TryAddWithoutValidation("If-Range", validator);
            }
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (offset == 0 || response.StatusCode != HttpStatusCode.RequestedRangeNotSatisfiable) return response;
            response.Dispose();
            offset = 0;
        }
    }

    internal static long? ExpectedLength(HttpResponseMessage response, long offset)
    {
        response.EnsureSuccessStatusCode();
        var headers = response.Content.Headers;
        return ExpectedLength(response.StatusCode, headers.ContentRange, headers.ContentLength, offset);
    }

    // Range 请求省略结束位置时，206 必须覆盖到文件末尾。Content-Length 仅表示当前片段。
    internal static long? ExpectedLength(HttpStatusCode status, ContentRangeHeaderValue? range, long? length, long offset)
    {
        if (status == HttpStatusCode.OK && range is null && length is not 0) return length;
        if (status != HttpStatusCode.PartialContent || range is null || !range.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase)
            || range.From != offset || range.Length is not long total || total <= offset || range.To != total - 1
            || (length.HasValue && length != total - offset))
        {
            throw new InvalidDataException($"Incomplete download response ({(int)status}, {range}, offset {offset}).");
        }
        return total;
    }

    internal static string? GetValidator(HttpResponseMessage response) => response.Headers.ETag is { IsWeak: false } tag
        ? tag.ToString() : response.Content.Headers.LastModified?.ToString("R");

    private static readonly ConcurrentDictionary<string, TaskCompletionSource> _writers = new(StringComparer.OrdinalIgnoreCase);

    internal static async Task SaveCacheFileAsync(HttpClient client, string url, string path, CancellationToken token,
        Func<string, CancellationToken, Task>? validate = null)
    {
        // 背景预览和保存可能同时请求同一目标，后一请求取消时不能中止已有传输。
        var writer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        while (true)
        {
            var owner = _writers.GetOrAdd(path, writer);
            if (owner == writer) break;
            await owner.Task.WaitAsync(token).ConfigureAwait(false);
        }
        try
        {
            token.ThrowIfCancellationRequested();
            if (new FileInfo(path) is { Exists: true, Length: > 0 })
            {
                if (validate is not null) await validate(path, token).ConfigureAwait(false);
                return;
            }
            string temporary = path + ".tmp";
            await WriteCacheFileAsync(client, url, temporary, token).ConfigureAwait(false);
            if (validate is not null) await validate(temporary, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            _writers.TryRemove(path, out _);
            writer.TrySetResult();
        }
    }

    private static async Task WriteCacheFileAsync(HttpClient client, string url, string temporary, CancellationToken token)
    {
        string metadata = temporary + ".validator.tmp";
        await using (var output = new FileStream(temporary, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
        {
            string? previous = output.Length > 0 && File.Exists(metadata) ? await File.ReadAllTextAsync(metadata, token).ConfigureAwait(false) : null;
            long offset = string.IsNullOrWhiteSpace(previous) ? 0 : output.Length;
            using var response = await GetAsync(client, url, offset, token, previous).ConfigureAwait(false);
            long? total = ExpectedLength(response, offset);
            string? validator = GetValidator(response);
            if (response.StatusCode == HttpStatusCode.OK || offset == 0)
            {
                output.SetLength(0);
                File.Delete(metadata);
                if (validator is not null) await File.WriteAllTextAsync(metadata, validator, token).ConfigureAwait(false);
            }
            else if (validator is not null && validator != previous)
            {
                File.Delete(metadata);
                throw new HttpRequestException("Remote cache file changed during resumption.");
            }
            output.Position = output.Length;
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            await stream.CopyToAsync(output, token).ConfigureAwait(false);
            await output.FlushAsync(token).ConfigureAwait(false);
            if (output.Length == 0 || (total.HasValue && output.Length != total))
                throw new EndOfStreamException("Downloaded cache file has an unexpected length.");
        }
        token.ThrowIfCancellationRequested();
        File.Delete(metadata);
    }
}
