using Polly;
using Starward.Core;
using Starward.Core.HoYoPlay;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Starward.GameInstall;

internal static class Helper
{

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


    public static string GetUrlFileName(string url)
    {
        string name = Path.GetFileName(url);
        int i = name.IndexOf('?');
        if (i > 0)
        {
            name = name[..i];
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


}