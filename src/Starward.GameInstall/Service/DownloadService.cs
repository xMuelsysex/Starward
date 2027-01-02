using Microsoft.Extensions.Logging;
using System.Buffers;
using System.IO.Compression;
using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;

namespace Starward.GameInstall.Service;


internal class DownloadService
{

    public const int BUFFER_SIZE = 8192;


    private readonly ILogger<DownloadService> _logger;

    private readonly HttpService _httpService;



    public DownloadService(ILogger<DownloadService> logger, HttpService httpService)
    {
        _logger = logger;
        _httpService = httpService;
    }




    private async Task<HttpResponseMessage> OpenFileResponseAsync(string url, long offset, long size, CancellationToken cancellation)
    {
        while (true)
        {
            HttpResponseMessage response;
            try
            {
                response = await _httpService.GetAsync(url, offset > 0 ? new RangeHeaderValue(offset, null) : null, cancellation).ConfigureAwait(false);
            }
            catch (HttpRequestException ex) when (offset > 0 && ex.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                _logger.LogWarning("Resume returned HTTP 416. Requesting the complete file.");
                offset = 0;
                continue;
            }

            var range = response.Content.Headers.ContentRange;
            long? length = response.Content.Headers.ContentLength;
            if (response.StatusCode == HttpStatusCode.OK && (length is null || length == size))
                return response;
            if (response.StatusCode == HttpStatusCode.PartialContent && range?.From == offset && range.To == size - 1
                && range.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase)
                && (range.Length is null || range.Length == size) && (length is null || length == size - offset))
                return response;
            response.Dispose();
            if (offset == 0) throw new InvalidDataException($"Unexpected response range or length for a {size}-byte download.");
            _logger.LogWarning("Resume returned an invalid range. Requesting the complete file.");
            offset = 0;
        }
    }


    public async Task DownloadVerifiedAsync(string temporary, string destination, string url, long size, string md5,
        GameInstallContext context, CancellationToken cancellation)
    {
        await DownloadToFileAsync(temporary, url, size, context, cancellation).ConfigureAwait(false);
        try
        {
            if (!await HashService.CheckFileMD5Async(temporary, size, md5, cancellation).ConfigureAwait(false))
            {
                File.Delete(temporary);
                throw new FileMD5FailedException(Path.GetFileName(destination), md5);
            }
            cancellation.ThrowIfCancellationRequested();
            if (!string.Equals(temporary, destination, StringComparison.OrdinalIgnoreCase))
                File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            context.AddNetworkBytes(-size);
            context.AddStorageBytes(-size);
            throw;
        }
    }


    /// <summary>
    /// 下载文件到指定路径，支持断点续传，不含 MD5 校验
    /// </summary>
    public async Task DownloadToFileAsync(string path, string url, long size, GameInstallContext? context = null, CancellationToken cancellation = default)
    {
        if (size < 0) throw new InvalidDataException("Missing download size.");
        long progressBytes = 0;
        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Directory.CreateDirectory(folder);
        }
        try
        {
            using FileStream fs = File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            if (fs.Length > size) fs.SetLength(0);
            if (fs.Length == size)
            {
                progressBytes = size;
                context?.AddNetworkBytes(size);
                context?.AddStorageBytes(size);
                return;
            }
            using HttpResponseMessage response = await OpenFileResponseAsync(url, fs.Length, size, cancellation).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.PartialContent && response.Content.Headers.ContentRange?.From > 0)
            {
                fs.Position = fs.Length;
                progressBytes = fs.Position;
                context?.AddNetworkBytes(progressBytes);
                context?.AddStorageBytes(progressBytes);
            }
            else
            {
                fs.SetLength(0);
                fs.Position = 0;
            }
            byte[] buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
            try
            {
                int read;
                using Stream hs = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
                while ((read = await hs.ReadAsync(buffer.AsMemory(0, BUFFER_SIZE), cancellation).ConfigureAwait(false)) > 0)
                {
                    if (read > size - fs.Position) throw new InvalidDataException("Downloaded file exceeds expected size.");
                    await RateLimiter.AcquireAsync(read, cancellation).ConfigureAwait(false);
                    await fs.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
                    context?.AddDownloadBytes(read);
                    context?.AddNetworkBytes(read);
                    context?.AddStorageBytes(read);
                    progressBytes += read;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
            if (fs.Length != size)
            {
                throw new EndOfStreamException($"Downloaded file length ({fs.Length}) does not match expected size ({size}).");
            }
        }
        catch (HttpRequestException ex)
        {
            context?.AddNetworkBytes(-progressBytes);
            context?.AddStorageBytes(-progressBytes);
            if (context?.ExternalProvider is not null)
            {
                throw Helper.CreateSafeHttpRequestException(url, ex);
            }
            throw;
        }
        catch
        {
            context?.AddNetworkBytes(-progressBytes);
            context?.AddStorageBytes(-progressBytes);
            throw;
        }
    }



    /// <summary>
    /// 下载文件到指定路径，支持断点续传，不含 MD5 校验
    /// </summary>
    public async Task DownloadRangeToFileAsync(string path, string url, long offset, long size, GameInstallContext? context = null, CancellationToken cancellation = default)
    {
        if (size < 0) throw new InvalidDataException("Missing download size.");
        long progressBytes = 0;
        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Directory.CreateDirectory(folder);
        }
        try
        {
            using FileStream fs = File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            if (fs.Length > size)
            {
                fs.SetLength(0);
            }
            if (fs.Length == size)
            {
                progressBytes = size;
                context?.AddNetworkBytes(size);
                context?.AddStorageBytes(size);
                return;
            }
            long start = checked(offset + fs.Length);
            long end = checked(offset + (size - 1));
            RangeHeaderValue range = new(start, end);
            using HttpResponseMessage response = await _httpService.GetAsync(url, range, cancellation).ConfigureAwait(false);
            ContentRangeHeaderValue? received = response.Content.Headers.ContentRange;
            if (response.StatusCode != HttpStatusCode.PartialContent || received?.From != start || received.To != end
                || !received.Unit.Equals("bytes", StringComparison.OrdinalIgnoreCase)
                || response.Content.Headers.ContentLength is long length && length != end - start + 1)
            {
                throw new InvalidDataException($"Expected byte range {start}-{end}.");
            }
            fs.Position = fs.Length;
            context?.AddNetworkBytes(fs.Position);
            context?.AddStorageBytes(fs.Position);
            progressBytes += fs.Position;
            byte[] buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
            try
            {
                int read;
                using Stream hs = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
                while ((read = await hs.ReadAsync(buffer.AsMemory(0, BUFFER_SIZE), cancellation).ConfigureAwait(false)) > 0)
                {
                    if (read > size - fs.Position)
                    {
                        throw new InvalidDataException("Downloaded patch exceeds the requested range.");
                    }
                    await RateLimiter.AcquireAsync(read, cancellation).ConfigureAwait(false);
                    await fs.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
                    context?.AddDownloadBytes(read);
                    context?.AddNetworkBytes(read);
                    context?.AddStorageBytes(read);
                    progressBytes += read;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
            if (fs.Length != size)
            {
                throw new EndOfStreamException($"Downloaded patch length ({fs.Length}) does not match expected size ({size}).");
            }
        }
        catch (HttpRequestException ex)
        {
            context?.AddNetworkBytes(-progressBytes);
            context?.AddStorageBytes(-progressBytes);
            if (context?.ExternalProvider is not null)
            {
                throw Helper.CreateSafeHttpRequestException(url, ex);
            }
            throw;
        }
        catch
        {
            context?.AddNetworkBytes(-progressBytes);
            context?.AddStorageBytes(-progressBytes);
            throw;
        }
    }



    /// <summary>
    /// 下载到流
    /// </summary>
    public async Task DownloadToStreamAsync(string url, Stream targetStream, GameInstallContext? context = null, CancellationToken cancellation = default)
    {
        long progressBytes = 0;
        using HttpResponseMessage response = await _httpService.GetAsync(url, cancellation).ConfigureAwait(false);
        using Stream hs = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
        try
        {
            int read;
            while ((read = await hs.ReadAsync(buffer.AsMemory(0, BUFFER_SIZE), cancellation).ConfigureAwait(false)) > 0)
            {
                await RateLimiter.AcquireAsync(read, cancellation).ConfigureAwait(false);
                await targetStream.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
                context?.AddDownloadBytes(read);
                context?.AddNetworkBytes(read);
                context?.AddStorageBytes(read);
                progressBytes += read;
            }
            await targetStream.FlushAsync(cancellation).ConfigureAwait(false);
        }
        catch
        {
            context?.AddNetworkBytes(-progressBytes);
            context?.AddStorageBytes(-progressBytes);
            throw;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }



    /// <summary>
    /// 下载并 zstd 解压到流
    /// </summary>
    public async Task DownloadAndDecompressZstdToStreamAsync(string url, Stream targetStream, GameInstallContext? context = null, CancellationToken cancellation = default)
    {
        long networkBytes = 0, storageBytes = 0;
        using HttpResponseMessage response = await _httpService.GetAsync(url, cancellation).ConfigureAwait(false);
        using Stream hs = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        Pipe pipe = new();
        using ZstandardStream ds = new(pipe.Reader.AsStream(), CompressionMode.Decompress);

        async Task ProduceAsync()
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
            try
            {
                int read;
                while ((read = await hs.ReadAsync(buffer.AsMemory(0, BUFFER_SIZE), cancellation).ConfigureAwait(false)) > 0)
                {
                    await RateLimiter.AcquireAsync(read, cancellation).ConfigureAwait(false);
                    await pipe.Writer.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
                    context?.AddDownloadBytes(read);
                    context?.AddNetworkBytes(read);
                    networkBytes += read;
                }
                await pipe.Writer.FlushAsync(cancellation).ConfigureAwait(false);
                await pipe.Writer.CompleteAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await pipe.Writer.CompleteAsync(ex).ConfigureAwait(false);
                throw;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        async Task ConsumeAsync()
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
            try
            {
                int read;
                while ((read = await ds.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellation).ConfigureAwait(false)) > 0)
                {
                    await targetStream.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false);
                    context?.AddStorageBytes(read);
                    storageBytes += read;
                }
                await targetStream.FlushAsync(cancellation).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await pipe.Reader.CompleteAsync(ex).ConfigureAwait(false);
                throw;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        try
        {
            await Task.WhenAll(ProduceAsync(), ConsumeAsync()).ConfigureAwait(false);
        }
        catch
        {
            context?.AddNetworkBytes(-networkBytes);
            context?.AddStorageBytes(-storageBytes);
            throw;
        }
    }


}


