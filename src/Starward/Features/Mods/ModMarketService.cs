using Starward.Core;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Mods;

internal sealed class ModMarketService(HttpClient http, ModManagementService mods)
{
    private ModMarketSettings Settings => mods.Settings.Market;
    private string DownloadRoot => Path.Join(mods.Root, "market-downloads");

    public ModMarketSource[] GetSources(GameBiz biz) => Enum.GetValues<ModMarketSource>().Where(source => source switch
    {
        ModMarketSource.GameBanana => Settings.GameBananaGames.ContainsKey(biz.Game),
        ModMarketSource.GitHub => Settings.GitHubRepositories.Any(repo => repo.Game == biz.Game),
        _ => throw new ArgumentOutOfRangeException(nameof(source)),
    }).ToArray();

    public Task<ModMarketListing> BrowseAsync(GameBiz biz, ModMarketSource source, string query, int page, CancellationToken token) => source switch
    {
        ModMarketSource.GameBanana => BrowseGameBananaAsync(Settings.GameBananaGames[biz.Game], query, page, token),
        ModMarketSource.GitHub => Task.FromResult(new ModMarketListing(Settings.GitHubRepositories
            .Where(repo => repo.Game == biz.Game && (repo.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || repo.Repository.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .Select(repo => new ModMarketItem(repo.Repository, repo.Name, new Uri($"https://github.com/{repo.Repository}"), repo))
            .ToArray(), false)),
        _ => throw new ArgumentOutOfRangeException(nameof(source)),
    };

    private async Task<ModMarketListing> BrowseGameBananaAsync(int game, string query, int page, CancellationToken token)
    {
        string path = FormattableString.Invariant($"Mod/Index?_aFilters%5BGeneric_Game%5D={game}&_nPage={page}&_nPerpage={Settings.GameBananaPageSize}&_sSort=Generic_Newest");
        if (query.Length > 0) path += "&_aFilters%5BGeneric_Name%5D=" + Uri.EscapeDataString("contains," + query);
        using var document = await GetJsonAsync(new Uri(Settings.GameBananaApi, path), token).ConfigureAwait(false);
        var root = document.RootElement;
        var items = root.GetProperty("_aRecords").EnumerateArray().Select(item =>
        {
            string id = item.GetProperty("_idRow").GetRawText();
            return new ModMarketItem(id, item.GetProperty("_sName").GetString()!, new Uri(item.GetProperty("_sProfileUrl").GetString()!));
        }).ToArray();
        return new(items, !root.GetProperty("_aMetadata").GetProperty("_bIsComplete").GetBoolean());
    }

    public Task<ModMarketDetail> GetDetailAsync(ModMarketItem item, CancellationToken token) => item.Repository is { } repo
        ? GetGitHubDetailAsync(repo, token)
        : GetGameBananaDetailAsync(item, token);

    private async Task<ModMarketDetail> GetGameBananaDetailAsync(ModMarketItem item, CancellationToken token)
    {
        using var document = await GetJsonAsync(new Uri(Settings.GameBananaApi, $"Mod/{item.Id}/ProfilePage"), token).ConfigureAwait(false);
        var root = document.RootElement;
        string description = GetText(root, "_sText");
        string plainText = WebUtility.HtmlDecode(Regex.Replace(description, "<[^>]*>", " ")).Trim();
        return new(plainText, "GameBanana 附件请到原站获取；Starward 尚未确认站内直下权限。", null);
    }

    private async Task<ModMarketDetail> GetGitHubDetailAsync(ModMarketRepository repo, CancellationToken token)
    {
        using var document = await GetJsonAsync(new Uri(Settings.GitHubApi, $"repos/{repo.Repository}/releases/latest"), token, allowNotFound: true).ConfigureAwait(false);
        string license = $"许可：{repo.License}";
        var release = document.RootElement;
        if (release.ValueKind == JsonValueKind.Null) return new(license, "仓库暂无正式 Release，请前往原站查看。", null);
        string description = $"{repo.Repository} · {GetText(release, "tag_name")}\n{license}\n\n{GetText(release, "body")}";
        if (mods.Settings.ArchiveExtensions.Contains(Path.GetExtension(repo.Asset), StringComparer.OrdinalIgnoreCase))
        {
            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                if (GetText(asset, "name") != repo.Asset || GetText(asset, "state") != "uploaded") continue;
                var file = new ModMarketAsset(repo, asset.GetProperty("id").GetInt64(),
                    new Uri(asset.GetProperty("browser_download_url").GetString()!), asset.GetProperty("size").GetInt64());
                return new(description, $"{repo.Asset} · {file.Size:N0} 字节", file);
            }
        }
        return new(description, "当前 Release 无已收录的可导入附件，请前往原站查看。", null);
    }

    public ModMarketDownload[] GetDownloads(GameBiz biz)
    {
        string folder = Path.Join(DownloadRoot, biz.Game);
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
        })
            .Where(path => mods.Settings.ArchiveExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Select(path => new ModMarketDownload(path, Path.GetRelativePath(folder, path)))
            .ToArray();
    }

    public async Task<ModMarketDownload> DownloadAsync(ModMarketAsset asset, CancellationToken token)
    {
        var repo = asset.Repository;
        string gameFolder = Path.Join(DownloadRoot, repo.Game);
        string folder = Path.Join(gameFolder, repo.Repository, FormattableString.Invariant($"{asset.Id}"));
        string destination = Path.Join(folder, repo.Asset);
        await DownloadFileAsync(asset.Url, asset.Size, destination, token).ConfigureAwait(false);
        return new(destination, Path.GetRelativePath(gameFolder, destination));
    }

    internal string PackageCache => Path.Join(mods.Root, "component-cache");

    internal async Task DownloadPortableAsync(Stream destination, CancellationToken token)
    {
        var version = mods.Settings.PortableVersion;
        if (!Version.TryParse(version, out var parsed) || parsed.Build < 0 || parsed.ToString(3) != version)
            throw new InvalidDataException("XXMI 便携版版本号无效。");
        var url = new Uri($"{mods.Settings.OfficialDownloadUrl}/download/v{version}/XXMI-Launcher-Portable-v{version}.zip");
        await DownloadReleaseAsync(url, destination, token).ConfigureAwait(false);
    }

    internal async Task DownloadReleaseAsync(Uri url, Stream destination, CancellationToken token)
    {
        if (url.Scheme != Uri.UriSchemeHttps || url.Host != "github.com")
            throw new InvalidDataException("需要 GitHub 官方发布地址。");
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(destination, token).ConfigureAwait(false);
    }

    internal async Task<string> CachePackageAsync(ModPackageSource source, CancellationToken token)
    {
        var uri = new Uri(Settings.GitHubApi, $"repos/{source.Repository}/releases/latest");
        using var json = await GetJsonAsync(uri, token).ConfigureAwait(false);
        var release = json.RootElement;
        string tag = GetText(release, "tag_name");
        if (!Regex.IsMatch(tag, @"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))
            throw new InvalidDataException($"{source.Repository} 的发布版本格式不受支持：{tag}");
        string name = source.AssetPrefix + tag + ".zip";
        foreach (var asset in release.GetProperty("assets").EnumerateArray())
        {
            if (GetText(asset, "name") != name || GetText(asset, "state") != "uploaded") continue;
            var url = new Uri($"https://github.com/{source.Repository}/releases/download/{tag}/{name}");
            long size = asset.GetProperty("size").GetInt64();
            if (url.AbsoluteUri != GetText(asset, "browser_download_url") || size <= 0)
                throw new InvalidDataException("附件地址或大小异常：" + name);
            string path = Path.Join(PackageCache, FormattableString.Invariant($"{asset.GetProperty("id").GetInt64()}-{name}"));
            await DownloadFileAsync(url, size, path, token).ConfigureAwait(false);
            return path;
        }
        throw new InvalidDataException($"{source.Repository} 未发布预期附件：{name}");
    }

    private async Task DownloadFileAsync(Uri url, long size, string destination, CancellationToken token)
    {
        string folder = Path.GetDirectoryName(destination)!;
        if (!File.Exists(destination))
        {
            Directory.CreateDirectory(folder);
            string temporary = Path.Join(folder, Guid.NewGuid().ToString("N") + ".partial");
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await response.Content.CopyToAsync(output, token).ConfigureAwait(false);
                if (output.Length != size)
                    throw new IOException($"附件大小与 Release 记录不符，未完成文件：{temporary}");
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, destination);
        }
        else if (new FileInfo(destination).Length != size)
            throw new IOException("已有文件大小与发布记录不符，未覆盖：" + destination);
    }

    private async Task<JsonDocument> GetJsonAsync(Uri uri, CancellationToken token, bool allowNotFound = false)
    {
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (allowNotFound && response.StatusCode == HttpStatusCode.NotFound) return JsonDocument.Parse("null");
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
    }

    private static string GetText(JsonElement element, string property) => element.TryGetProperty(property, out var value)
        ? value.GetString() ?? "" : "";
}
