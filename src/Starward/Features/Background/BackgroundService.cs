using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.GameInstall;
using Starward.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Core;
using Windows.Storage;

namespace Starward.Features.Background;

public class BackgroundService
{

    private const string DefaultFallbackBackgroundImage = "UI_CutScene_1130320101A.png";

    private const string ArknightsFallbackBackgroundImage = "bg_arknights.png";

    private const string EndfieldFallbackBackgroundImage = "bg_endfield.jpg";

    private readonly ILogger<BackgroundService> _logger;

    private readonly HoYoPlayService _hoYoPlayService;

    private readonly HypergryphClient _hypergryphClient;

    private readonly HttpClient _httpClient;



    public BackgroundService(ILogger<BackgroundService> logger, HoYoPlayService hoYoPlayService, HypergryphClient hypergryphClient, HttpClient httpClient)
    {
        _logger = logger;
        _hoYoPlayService = hoYoPlayService;
        _hypergryphClient = hypergryphClient;
        _httpClient = httpClient;
    }



    /// <summary>
    /// 获取自定义背景图文件路径
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="path"></param>
    /// <returns></returns>
    public static bool TryGetCustomBgFilePath(GameId gameId, [NotNullWhen(true)] out string? path)
    {
        if (gameId is null)
        {
            path = null;
            return false;
        }
        path = Path.Join(AppConfig.UserDataFolder, "bg", AppConfig.GetCustomBg(gameId));
        return File.Exists(path);
    }


    /// <summary>
    /// 文件是否是支持的视频格式，支持 mp4、mkv、flv、webm
    /// </summary>
    /// <param name="name"></param>
    /// <returns></returns>
    public static bool FileIsSupportedVideo(string? name)
    {
        return Path.GetExtension(name) switch
        {
            ".mp4" or ".mkv" or ".webm" => true,
            _ => false,
        };
    }


    /// <summary>
    /// 获取已缓存的背景图文件路径
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public static string? GetLastAppBackgroundFile(GameId gameId)
    {
        string? name = AppConfig.GetBg(gameId);
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }
        string? path = Path.Join(AppConfig.CacheFolder, "bg", name);
        if (File.Exists(path))
        {
            return path;
        }
        path = Path.Join(AppConfig.UserDataFolder, "bg", name);
        if (File.Exists(path))
        {
            return path;
        }
        return null;
    }



    /// <summary>
    /// 游戏背景图
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<(List<GameBackgroundModel> List, GameBackgroundModel? Selected)> GetGameBackgroundsAsync(GameId gameId, CancellationToken cancellationToken = default)
    {
        List<GameBackground> backgrounds;
        if (gameId.GameBiz.IsHypergryph())
        {
            backgrounds = await GetHypergryphGameBackgroundsAsync(gameId.GameBiz, cancellationToken);
        }
        else
        {
            GameBackgroundInfo? backgroundInfo = await _hoYoPlayService.GetGameBackgroundInfoAsync(gameId, cancellationToken);
            backgrounds = backgroundInfo?.Backgrounds?.ToList() ?? [];
            if (await _hoYoPlayService.GetGameInfoAsync(gameId, cancellationToken) is GameInfo gameInfo)
            {
                backgrounds.Add(new GameBackground
                {
                    Id = gameInfo.Id,
                    Background = new GameImage { Url = gameInfo.Display.Background?.Url! },
                    Icon = new(),
                    Video = new(),
                    Theme = new(),
                    Type = GameBackground.BACKGROUND_TYPE_UNSPECIFIED,
                });
            }
        }
        List<GameBackgroundModel> models = backgrounds.Select(x => new GameBackgroundModel(x)).ToList();
        if (models.Count is 0)
        {
            return (models, null);
        }

        // 这个设置的格式为：$"{index};{id1},{type1};{id2},{type2}"
        string? last = AppConfig.GetGameBackground(gameId);
        if (string.IsNullOrWhiteSpace(last))
        {
            return (models, models?.FirstOrDefault());
        }

        int index = 0;
        int i = last.IndexOf(';');
        if (i >= 0)
        {
            _ = int.TryParse(last.AsSpan().Slice(0, i), out index);
        }

        List<(string Id, int Type)> lastIds = new();
        foreach (Match match in Regex.Matches(last, @"([^;,]+),(\d)"))
        {
            string id = match.Groups[1].Value;
            int.TryParse(match.Groups[2].Value, out int type);
            lastIds.Add((id, type));
        }

        foreach (var model in models)
        {
            if (lastIds.FirstOrDefault(x => x.Id == model.Id) is (string id, int type))
            {
                model.Last = true;
                model.Type = Math.Clamp(type, 0, 1);
            }
        }

        if (models.FirstOrDefault(x => !x.Last) is GameBackgroundModel model1)
        {
            return (models, model1);
        }
        else if (models.Count > index)
        {
            return (models, models[index]);
        }
        else
        {
            return (models, models.FirstOrDefault());
        }
    }




    private async Task<List<GameBackground>> GetHypergryphGameBackgroundsAsync(GameBiz gameBiz, CancellationToken cancellationToken)
    {
        List<GameBackground> backgrounds = [];
        if (HypergryphGameRegistry.HasCapability(gameBiz, HypergryphGameCapabilityKind.LauncherVisualAssets))
        {
            try
            {
                HypergryphLauncherVisualAssets visualAssets = await _hypergryphClient.GetLauncherVisualAssetsAsync(gameBiz, CultureInfo.CurrentUICulture.Name, cancellationToken);
                if (CreateHypergryphMainBackground(visualAssets.MainBackgroundImage) is GameBackground mainBackground)
                {
                    backgrounds.Add(mainBackground);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Load Hypergryph launcher visual assets failed for {GameBiz}.", gameBiz);
            }
        }
        if (HypergryphGameRegistry.HasCapability(gameBiz, HypergryphGameCapabilityKind.OfficialVisualAssets))
        {
            try
            {
                if (gameBiz == GameBiz.arknights_global)
                {
                    YostarOfficialVersion version = await _hypergryphClient.GetArknightsGlobalOfficialVersionAsync(cancellationToken);
                    backgrounds.AddRange(CreateYostarOfficialVersionBackgrounds(version));
                }
                else if (gameBiz.Value is GameBiz.endfield_cn or GameBiz.endfield_global)
                {
                    GryphlineOfficialVideos videos = await _hypergryphClient.GetEndfieldOfficialVideosAsync(gameBiz, CultureInfo.CurrentUICulture.Name, cancellationToken);
                    backgrounds.AddRange(CreateGryphlineOfficialVideoBackgrounds(videos));
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Load Hypergryph official visual assets failed for {GameBiz}.", gameBiz);
            }
        }
        return backgrounds;
    }


    public async Task<string> GetBackgroundFileAsync(string url, CancellationToken cancellationToken = default)
    {
        string file = Path.Combine(AppConfig.CacheFolder, "bg", Path.GetFileName(url));
        if (!File.Exists(file))
        {
            Directory.CreateDirectory(Path.Combine(AppConfig.CacheFolder, "bg"));
            string tmp = file + ".tmp";
            using var fs = File.Open(tmp, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Range = new RangeHeaderValue(fs.Length, null);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            fs.Position = response.Content.Headers.ContentRange?.From ?? 0;
            using var hs = await response.Content.ReadAsStreamAsync(cancellationToken);
            await hs.CopyToAsync(fs, cancellationToken);
            fs.Dispose();
            File.Move(tmp, file, true);
        }
        return file;
    }


    public async Task<string> GetBackgroundFileAsync(GameBackground gameBackground, CancellationToken cancellationToken = default)
    {
        string url = gameBackground.Background.Url;
        string file = await GetBackgroundFileAsync(url, cancellationToken);
        if (IsHypergryphMainBackground(gameBackground))
        {
            string md5 = gameBackground.Id["hypergryph-main-bg:".Length..];
            await EnsureFileMd5Async(file, md5, cancellationToken);
        }
        return file;
    }


    public static bool IsHypergryphMainBackground(GameBackground? gameBackground)
    {
        return gameBackground?.Id?.StartsWith("hypergryph-main-bg:", StringComparison.OrdinalIgnoreCase) is true;
    }


    private static GameBackground? CreateHypergryphMainBackground(HypergryphLauncherMainBackgroundImage? image)
    {
        if (image is null || string.IsNullOrWhiteSpace(image.Url) || string.IsNullOrWhiteSpace(image.Md5))
        {
            return null;
        }
        if (!IsPublicHttpUrl(image.Url))
        {
            return null;
        }
        if (!IsMd5(image.Md5))
        {
            return null;
        }
        return new()
        {
            Id = $"hypergryph-main-bg:{image.Md5.ToLowerInvariant()}",
            Background = new() { Url = image.Url },
            Icon = new(),
            Video = new(),
            Theme = new(),
            Type = GameBackground.BACKGROUND_TYPE_UNSPECIFIED,
        };
    }


    private static List<GameBackground> CreateYostarOfficialVersionBackgrounds(YostarOfficialVersion version)
    {
        List<GameBackground> backgrounds = [];
        string versionName = GetYostarOfficialVersionIdSegment(version.VersionName);
        if (IsPublicHttpUrl(version.Video) && IsPublicHttpUrl(version.VideoImage))
        {
            string videoName = UrlFileName.GetFromUrlPath(version.Video);
            backgrounds.Add(new()
            {
                Id = $"yostar-official-version-video:{versionName}:{videoName}",
                Background = new() { Url = version.VideoImage! },
                Icon = new(),
                Video = new() { Url = version.Video! },
                Theme = new(),
                Type = GameBackground.BACKGROUND_TYPE_VIDEO,
            });
        }
        if (IsPublicHttpUrl(version.Image))
        {
            string imageName = UrlFileName.GetFromUrlPath(version.Image);
            backgrounds.Add(new()
            {
                Id = $"yostar-official-version-poster:{versionName}:{imageName}",
                Background = new() { Url = version.Image! },
                Icon = new(),
                Video = new(),
                Theme = new(),
                Type = GameBackground.BACKGROUND_TYPE_UNSPECIFIED,
            });
        }
        return backgrounds;
    }


    private static List<GameBackground> CreateGryphlineOfficialVideoBackgrounds(GryphlineOfficialVideos videos)
    {
        List<GameBackground> backgrounds = [];
        foreach (GryphlineOfficialVideoItem item in videos.Items)
        {
            if (item.Status is not null and not 1)
            {
                continue;
            }
            string? cid = GetOfficialAssetIdSegment(item.Cid);
            string? coverUrl = item.Content?.Cover?.Url;
            string? previewUrl = item.Content?.Preview?.Url;
            if (cid is null || !IsPublicHttpUrl(coverUrl) || !IsPublicHttpUrl(previewUrl))
            {
                continue;
            }
            string videoName = UrlFileName.GetFromUrlPath(previewUrl);
            backgrounds.Add(new()
            {
                Id = $"gryphline-official-video:{videos.Language}:{cid}:{videoName}",
                Background = new() { Url = coverUrl! },
                Icon = new(),
                Video = new() { Url = previewUrl! },
                Theme = new(),
                Type = GameBackground.BACKGROUND_TYPE_VIDEO,
            });
        }
        return backgrounds;
    }


    private static string GetYostarOfficialVersionIdSegment(string? versionName)
    {
        return GetOfficialAssetIdSegment(versionName) ?? "current";
    }


    private static string? GetOfficialAssetIdSegment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        string segment = string.Join("_", value.Trim().Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Replace(',', '_');
        return string.IsNullOrWhiteSpace(segment) ? null : segment;
    }


    private static bool IsPublicHttpUrl([NotNullWhen(true)] string? url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme is ("http" or "https");
    }


    private static bool IsMd5(string value)
    {
        return value.Length == 32 && value.All(Uri.IsHexDigit);
    }


    private static void EnsureHoYoPlayGame(GameId gameId)
    {
        ArgumentNullException.ThrowIfNull(gameId);

        if (GameId.FromGameBiz(gameId.GameBiz) is null)
        {
            throw new NotSupportedException($"{gameId.GameBiz} is not a HoYoPlay game.");
        }
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            throw new InvalidOperationException($"HoYoPlay game id for {gameId.GameBiz} does not match the verified game id.");
        }
    }


    private static async Task EnsureFileMd5Async(string file, string expectedMd5, CancellationToken cancellationToken)
    {
        await using FileStream stream = File.OpenRead(file);
        byte[] hash = await MD5.HashDataAsync(stream, cancellationToken);
        string actualMd5 = Convert.ToHexString(hash).ToLowerInvariant();
        if (!string.Equals(actualMd5, expectedMd5, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(file);
            throw new InvalidDataException("Hypergryph launcher visual asset checksum mismatch.");
        }
    }




    /// <summary>
    /// 获取默认的背景图文件路径
    /// </summary>
    /// <returns></returns>
    public static string? GetFallbackBackgroundImage()
    {
        string baseFolder = AppContext.BaseDirectory;
        string path = Path.Combine(baseFolder, @"Assets\Image\UI_CutScene_1130320101A.png");
        return File.Exists(path) ? path : null;
    }


    public static string? GetFallbackBackgroundImage(GameBiz gameBiz)
    {
        return GetBundledFallbackBackgroundImage(gameBiz) ?? GetFallbackBackgroundImage();
    }


    public static Uri GetFallbackBackgroundImageUri(GameBiz gameBiz)
    {
        return new Uri($"ms-appx:///Assets/Image/{GetFallbackBackgroundImageFileName(gameBiz)}");
    }


    private static string? GetBundledFallbackBackgroundImage(GameBiz gameBiz)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Image", GetFallbackBackgroundImageFileName(gameBiz));
        return File.Exists(path) ? path : null;
    }


    private static string GetFallbackBackgroundImageFileName(GameBiz gameBiz)
    {
        return gameBiz.Game switch
        {
            GameBiz.arknights => ArknightsFallbackBackgroundImage,
            GameBiz.endfield => EndfieldFallbackBackgroundImage,
            _ => DefaultFallbackBackgroundImage,
        };
    }



    #region Pick Custom Background


    /// <summary>
    /// 更改自定义背景图文件，保存在 UserData\bg，返回文件名
    /// </summary>
    /// <param name="xamlRoot"></param>
    /// <returns></returns>
    public async Task<string?> ChangeCustomBackgroundFileAsync(XamlRoot xamlRoot)
    {
        string? file = await PickBackgroundFileAsync(xamlRoot);
        if (file is null)
        {
            return null;
        }
        await CheckBackgroundFileAvailableAsync(file);
        string bg = Path.Join(AppConfig.UserDataFolder, "bg");
        Directory.CreateDirectory(bg);
        string name = Path.GetFileName(file);
        string path = Path.Combine(bg, name);
        if (path != file)
        {
            File.Copy(file, path, true);
        }
        return name;
    }



    /// <summary>
    /// 更改自定义背景图文件，保存在 UserData\bg，返回文件名
    /// </summary>
    /// <param name="file"></param>
    /// <returns></returns>
    public static async Task<string?> ChangeCustomBackgroundFileAsync(StorageFile file)
    {
        string bg = Path.Join(AppConfig.UserDataFolder, "bg");
        if (Path.GetDirectoryName(file.Path) != bg)
        {
            if (FileIsSupportedVideo(file.Name))
            {
                using var source = MediaSource.CreateFromStorageFile(file);
                await source.OpenAsync();
            }
            else
            {
                using var fs = await file.OpenReadAsync();
                var decoder = await BitmapDecoder.CreateAsync(fs);
            }
            {
                Directory.CreateDirectory(bg);
                string path = Path.Combine(bg, file.Name);
                using var dest = File.OpenWrite(path);
                using var stream = await file.OpenReadAsync();
                await stream.AsStream().CopyToAsync(dest);
            }
        }
        return file.Name;
    }


    /// <summary>
    /// 选择背景图文件
    /// </summary>
    /// <param name="xamlRoot"></param>
    /// <returns></returns>
    private async Task<string?> PickBackgroundFileAsync(XamlRoot xamlRoot)
    {
        var filter = new (string, string)[]
            {
                ("Image", ".bmp"),
                ("Image", ".jpg"),
                ("Image", ".png"),
                ("Image", ".webp"),
                ("Image", ".avif"),
                ("Image", ".jxl"),
                ("Video", ".mp4"),
                ("Video", ".mkv"),
                ("Video", ".webm"),
            };
        return await FileDialogHelper.PickSingleFileAsync(xamlRoot, filter);
    }



    /// <summary>
    /// 检查背景图文件是否可用
    /// </summary>
    /// <param name="file"></param>
    /// <returns></returns>
    private static async Task CheckBackgroundFileAvailableAsync(string file)
    {
        if (FileIsSupportedVideo(file))
        {
            // 0xC00D36C4
            using var source = MediaSource.CreateFromUri(new Uri(file));
            await source.OpenAsync();
        }
        else
        {
            // 0x88982F8B
            using var fs = File.OpenRead(file);
            var decoder = await BitmapDecoder.CreateAsync(fs.AsRandomAccessStream());
        }
    }


    #endregion


}
