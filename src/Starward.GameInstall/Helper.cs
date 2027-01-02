using Polly;
using Starward.Core;
using Starward.Core.HoYoPlay;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using Vanara.PInvoke;

namespace Starward.GameInstall;

internal static class Helper
{

    internal static readonly EnumerationOptions InstallFiles = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
    };


    internal static void EnsureUnlinkedTree(string root, CancellationToken cancellation)
    {
        var folder = new DirectoryInfo(root);
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new IOException($"Cannot modify a linked directory: {root}");
        }
        foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos())
        {
            cancellation.ThrowIfCancellationRequested();
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new IOException($"Cannot modify a linked path: {entry.FullName}");
            }
            if (entry is DirectoryInfo directory)
            {
                EnsureUnlinkedTree(directory.FullName, cancellation);
            }
        }
    }


    private static readonly Regex UrlRegex = new(@"https?://[^\s""'<>]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfNull([NotNull] this object? obj, GameId gameId, string typeName)
    {
        if (obj is null)
        {
            throw new InvalidDataException($"{typeName} of game {gameId.GameBiz} ({gameId.Id}) is null.");
        }
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfNull<T>([NotNull] this T? obj, GameId gameId) where T : class
    {
        if (obj is null)
        {
            throw new InvalidDataException($"{typeof(T).Name} of game {gameId.GameBiz} ({gameId.Id}) is null.");
        }
    }


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T EnsureNotNull<T>(this T? obj, GameId gameId) where T : class
    {
        if (obj is null)
        {
            throw new InvalidDataException($"{typeof(T).Name} of game {gameId.GameBiz} ({gameId.Id}) is null.");
        }
        return obj;
    }


    public static async Task ForEachAsync<T>(this ResiliencePipeline pipeline, IEnumerable<T> source, CancellationToken cancellation, Func<T, CancellationToken, ValueTask> body)
    {
        await Parallel.ForEachAsync(source, cancellation, async (item, token) =>
        {
            await pipeline.ExecuteAsync(async ct => await body(item, ct).ConfigureAwait(false), token).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }


    public static async Task ForEachAsync<T>(this ResiliencePipeline pipeline, IEnumerable<T> source, ParallelOptions parallelOptions, Func<T, CancellationToken, ValueTask> body)
    {
        await Parallel.ForEachAsync(source, parallelOptions, async (item, token) =>
        {
            await pipeline.ExecuteAsync(async ct => await body(item, ct).ConfigureAwait(false), token).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }


    public static Task ForEachAsync<T>(this ResiliencePipeline pipeline, IEnumerable<T> source, int maxDegreeOfParallelism, CancellationToken cancellation, Func<T, CancellationToken, ValueTask> body)
    {
        return pipeline.ForEachAsync(source, new ParallelOptions
        {
            CancellationToken = cancellation,
            MaxDegreeOfParallelism = Math.Max(1, maxDegreeOfParallelism),
        }, body);
    }


    public static string GetUrlFileName(string url)
    {
        string name = UrlFileName.GetFromUrlPath(url);
        if (string.IsNullOrWhiteSpace(name) || name.EndsWith('.') || name.EndsWith(' ') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidDataException("Package URL has no valid file name.");
        }
        return name;
    }


    public static string GetSafeUrlDisplay(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return "";
        }
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            string path = uri.AbsolutePath;
            if (!string.IsNullOrWhiteSpace(path) && path != "/")
            {
                return path;
            }
            string fileName = UrlFileName.GetFromUrlPath(url);
            return string.IsNullOrWhiteSpace(fileName) ? uri.Host : fileName;
        }
        int queryOrFragment = url.IndexOfAny(['?', '#']);
        string safe = queryOrFragment >= 0 ? url[..queryOrFragment] : url;
        string name = Path.GetFileName(safe);
        return string.IsNullOrWhiteSpace(name) ? safe : name;
    }


    public static string SanitizeText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }
        return UrlRegex.Replace(text, match => GetSafeUrlDisplay(match.Value));
    }


    public static HttpRequestException CreateSafeHttpRequestException(string url, HttpRequestException ex)
    {
        string safeTarget = GetSafeUrlDisplay(url);
        string safeDetail = SanitizeText(ex.Message);
        string statusSummary = ex.StatusCode is System.Net.HttpStatusCode code ? $"HTTP {(int)code} ({code}) " : "";
        return new HttpRequestException($"{statusSummary}request failed for '{safeTarget}': {safeDetail}", null, ex.StatusCode);
    }


    public static string FormatSafeExceptionSummary(Exception? ex)
    {
        if (ex is null)
        {
            return "Unknown error";
        }
        StringBuilder sb = new();
        Exception? current = ex;
        int depth = 0;
        while (current is not null && depth < 4)
        {
            if (depth > 0)
            {
                sb.Append(" -> ");
            }
            sb.Append(current.GetType().Name);
            if (current is HttpRequestException { StatusCode: System.Net.HttpStatusCode statusCode })
            {
                sb.Append($" [HTTP {(int)statusCode} {statusCode}]");
            }
            string message = SanitizeText(current.Message);
            if (!string.IsNullOrWhiteSpace(message))
            {
                sb.Append(": ");
                sb.Append(message);
            }
            current = current.InnerException;
            depth++;
        }
        return sb.ToString();
    }


    public static unsafe bool? IsDeviceSeekPenalty(string path)
    {
        try
        {
            DriveInfo drive = new(path);
            string fileName = $@"\\.\{drive.Name.Trim('\\')}";
            using Kernel32.SafeHFILE hDevice = Kernel32.CreateFile(fileName, 0, FileShare.ReadWrite | FileShare.Delete, null, FileMode.Open, 0, HFILE.NULL);
            if (hDevice.IsInvalid)
            {
                return null;
            }
            STORAGE_PROPERTY_QUERY query = new()
            {
                PropertyId = Kernel32.STORAGE_PROPERTY_ID.StorageDeviceSeekPenaltyProperty,
                QueryType = Kernel32.STORAGE_QUERY_TYPE.PropertyStandardQuery,
            };
            Span<byte> buffer = stackalloc byte[512];
            fixed (byte* pBuffer = buffer)
            {
                bool result = Kernel32.DeviceIoControl(hDevice,
                                                       Kernel32.IOControlCode.IOCTL_STORAGE_QUERY_PROPERTY,
                                                       (nint)(&query),
                                                       (uint)sizeof(STORAGE_PROPERTY_QUERY),
                                                       (nint)pBuffer,
                                                       (uint)buffer.Length,
                                                       out uint bytesReturned,
                                                       IntPtr.Zero);
                if (!result || bytesReturned < sizeof(Kernel32.DEVICE_SEEK_PENALTY_DESCRIPTOR))
                {
                    return null;
                }
                Kernel32.DEVICE_SEEK_PENALTY_DESCRIPTOR* desc = (Kernel32.DEVICE_SEEK_PENALTY_DESCRIPTOR*)pBuffer;
                return desc->IncursSeekPenalty;
            }
        }
        catch { }
        return null;
    }


    [StructLayout(LayoutKind.Sequential)]
    internal struct STORAGE_PROPERTY_QUERY
    {
        public Kernel32.STORAGE_PROPERTY_ID PropertyId;
        public Kernel32.STORAGE_QUERY_TYPE QueryType;
        public byte AdditionalParameters;
    }


}