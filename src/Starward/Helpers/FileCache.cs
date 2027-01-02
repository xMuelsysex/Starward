// 文件说明：FileCache 源文件，属于 Starward 项目的一部分。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using System;
using System.Buffers;
using System.Diagnostics;
using System.IO;
using System.IO.Hashing;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using ZiggyCreatures.Caching.Fusion;

namespace Starward.Helpers;


internal static class FileCache
{

    private const int RETRY_COUNT = 2;

    private static readonly FusionCache _fusionCache;

    private static readonly HttpClient _httpClient;


    static FileCache()
    {
        _fusionCache = new FusionCache(new FusionCacheOptions
        {
            DefaultEntryOptions = new FusionCacheEntryOptions
            {
                Duration = TimeSpan.MaxValue,
                FactoryHardTimeout = TimeSpan.FromMinutes(1),
                AllowTimedOutFactoryBackgroundCompletion = false,
            },
        });
        _httpClient = new HttpClient(AppConfig.IsDesktopTest ? new AppConfig.DesktopTestHandler() : new SocketsHttpHandler
        {
            EnableMultipleHttp2Connections = true,
            EnableMultipleHttp3Connections = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        })
        {
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher,
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }



    public static string? CacheFolder { get; private set; }



    public static bool Initialize(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            CacheFolder = folder;
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error initializing FileCache2: {ex.Message}");
        }
        return false;
    }



    public static async Task<string?> GetFromCacheAsync(string url, bool throwOnError = false, CancellationToken cancellationToken = default)
    {
        try
        {
            string cached = await _fusionCache.GetOrSetAsync(url, token => GetFromCacheOrDownloadAsync(url, token), token: cancellationToken).ConfigureAwait(false);
            if (new FileInfo(cached) is { Exists: true, Length: > 0 }) return cached;
            await _fusionCache.RemoveAsync(url).ConfigureAwait(false);
            return await _fusionCache.GetOrSetAsync(url, token => GetFromCacheOrDownloadAsync(url, token), token: cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error retrieving file from cache: {ex.Message}");
            if (throwOnError)
            {
                throw;
            }
        }
        return null;
    }



    private static async Task<string> GetFromCacheOrDownloadAsync(string url, CancellationToken cancellationToken)
    {
        if (CacheFolder is null)
        {
            throw new DirectoryNotFoundException("Cache folder not initialized.");
        }
        string filePath = Path.Combine(CacheFolder, GetCacheFileName(url));
        if (new FileInfo(filePath) is { Exists: true, Length: > 0 })
        {
            return filePath;
        }
        for (int i = 0; i < RETRY_COUNT + 1; i++)
        {
            try
            {
                await DownloadResponse.SaveCacheFileAsync(_httpClient, url, filePath, cancellationToken).ConfigureAwait(false);
                return filePath;
            }
            catch (HttpRequestException)
            {
                if (i < RETRY_COUNT)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200 * (i + 1)), cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    throw;
                }
            }
        }
        return null!;
    }



    internal static string GetCacheFileName(string url)
    {
        byte[] hashBytes = ArrayPool<byte>.Shared.Rent(24);
        try
        {
            ReadOnlySpan<byte> pathSpan = MemoryMarshal.AsBytes(url.AsSpan());
            XxHash64.Hash(pathSpan, hashBytes.AsSpan(0, 8));
            MD5.HashData(pathSpan, hashBytes.AsSpan(8, 16));
            return Convert.ToHexString(hashBytes.AsSpan(0, 24));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(hashBytes);
        }
    }


    public static async void DeleteCacheFile(string url)
    {
        try
        {
            await _fusionCache.RemoveAsync(url).ConfigureAwait(false);
            await Task.Run(() =>
            {
                if (CacheFolder is null)
                {
                    return;
                }
                string filePath = Path.Combine(CacheFolder, GetCacheFileName(url));
                DeleteFileIfExists(filePath);
                DeleteFileIfExists(filePath + ".tmp");
                DeleteFileIfExists(filePath + ".tmp.validator.tmp");
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error deleting cache file: {ex.Message}");
        }
    }



    private static void DeleteFileIfExists(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error deleting cache file: {ex.Message}");
        }
    }



}
