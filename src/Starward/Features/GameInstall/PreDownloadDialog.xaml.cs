// 文件说明：PreDownloadDialog 对话框的代码后置，负责弹窗数据绑定、确认/取消和校验逻辑。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.Features.GameLauncher;
using Starward.Features.HoYoPlay;
using Starward.Helpers;
using Starward.RPC.GameInstall;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using ZstdSharp;


namespace Starward.Features.GameInstall;

[INotifyPropertyChanged]
public sealed partial class PreDownloadDialog : ContentDialog
{

    private const double GB = 1 << 30;


    private readonly ILogger<PreDownloadDialog> _logger = AppConfig.GetLogger<PreDownloadDialog>();

    private readonly HoYoPlayService _hoYoPlayService = AppConfig.GetService<HoYoPlayService>();

    private readonly GamePackageService _gamePackageService = AppConfig.GetService<GamePackageService>();

    private readonly GameInstallService _gameInstallService = AppConfig.GetService<GameInstallService>();

    private readonly HttpClient _httpClient = AppConfig.GetService<HttpClient>();

    public PreDownloadDialog()
    {
        this.InitializeComponent();
        this.Loaded += PreDownloadDialog_Loaded;
    }


    public GameId? CurrentGameId { get; set; }

    public GameBiz CurrentGameBiz { get; set; }

    public bool IsUpdate { get; set; }

    public string DialogTitle => IsUpdate ? Lang.LauncherPage_UpdateGame : Lang.LauncherPage_PreInstall;

    public string StartButtonText => IsUpdate ? Lang.LauncherPage_UpdateGame : Lang.PreDownloadDialog_StartPreInstall;



    private bool CanStartCurrentOperation()
    {
        return IsUpdate
            ? GameLauncherService.CanInstallGamePackage(CurrentGameBiz)
            : CurrentGameId is not null
                && GameId.IsSupportedHoYoPlayGameId(CurrentGameId)
                && GameLauncherService.CanPreDownloadGame(CurrentGameBiz);
    }



    private void PreDownloadDialog_Loaded(object sender, RoutedEventArgs e)
    {
        if (CurrentGameId is not null)
        {
            CurrentGameBiz = CurrentGameId.GameBiz;
        }
        Bindings.Update();
        if (!CanStartCurrentOperation())
        {
            _logger.LogWarning("The requested package operation is not supported for {GameBiz}.", CurrentGameBiz);
            this.Hide();
            return;
        }
        _ = PrepareAsync();
    }




    private string _installationPath = null!;

    private async Task PrepareAsync()
    {
        try
        {
            string? installPath = GameLauncherService.GetGameInstallPath(CurrentGameBiz);
            if (string.IsNullOrWhiteSpace(installPath) || !Path.IsPathFullyQualified(installPath))
            {
                ErrorMessage = Lang.GameLauncherPage_LocateMissingGame;
                return;
            }
            _installationPath = installPath;
            ReadAvailableSpace();
            Button_StartPredownload.IsEnabled = IsUpdate;
            await LoadDownloadEstimateAsync();
            if (!IsUpdate)
            {
                Button_StartPredownload.IsEnabled = PackageSizeBytes > 0;
                if (!Button_StartPredownload.IsEnabled)
                {
                    ErrorMessage ??= Lang.PreDownloadDialog_PreInstallIsNotAvailable;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Prepare game package dialog for {GameBiz}.", CurrentGameBiz);
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoadingEstimate = false;
        }
    }


    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PackageSizeText))]
    [NotifyPropertyChangedFor(nameof(AvailableSpaceText))]
    private bool _isLoadingEstimate = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PackageSizeText))]
    public partial long? PackageSizeBytes { get; set; }

    public string PackageSizeText => FormatSpace(PackageSizeBytes);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AvailableSpaceText))]
    public partial long? AvailableSpaceBytes { get; set; }

    public string AvailableSpaceText => FormatSpace(AvailableSpaceBytes);

    private string FormatSpace(long? bytes) => bytes is long size ? $"{size / GB:F2} GB"
        : IsLoadingEstimate ? "..." : Lang.InstallGameDialog_EstimateUnavailable;

    public string? SpaceWarning { get; set => SetProperty(ref field, value); }

    public string? ErrorMessage { get; set => SetProperty(ref field, value); }


    private void ReadAvailableSpace()
    {
        try
        {
            AvailableSpaceBytes = DriveHelper.GetDriveAvailableSpace(_installationPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Read available space for {GameBiz}.", CurrentGameBiz);
            ErrorMessage = ex.Message;
        }
    }


    private async Task LoadDownloadEstimateAsync()
    {
        try
        {
            Version? version = await AppConfig.GetService<GameLauncherService>().GetLocalGameVersionAsync(CurrentGameBiz, _installationPath);
            if (version is null)
            {
                _logger.LogWarning("LocalGameVersion of ({GameBiz}) is null.", CurrentGameBiz);
                return;
            }
            string localVersion = version.ToString();
            if (IsUpdate && HypergryphGameId.FromGameBiz(CurrentGameBiz) is HypergryphGameId hypergryphGameId)
            {
                var latest = await AppConfig.GetService<HypergryphClient>().GetLatestGameAsync(hypergryphGameId, localVersion);
                var package = HypergryphGamePackageConverter.ToGamePackage(latest, HypergryphGamePackageConverter.CreateGameId(hypergryphGameId), localVersion);
                PackageSizeBytes = GetArchiveSize(package.Main.Patches.FirstOrDefault(x => x.Version == localVersion) ?? package.Main.Major, AudioLanguage.None);
            }
            else if (CurrentGameId is GameId gameId)
            {
                AudioLanguage audioLanguage = await _gamePackageService.GetAudioLanguageAsync(gameId, _installationPath);
                PackageSizeBytes = await GetHoYoPlayDownloadSizeAsync(gameId, localVersion, audioLanguage);
            }
            UpdateSpaceWarning();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Estimate the game download for {GameBiz}.", CurrentGameBiz);
            ErrorMessage ??= ex.Message;
        }
    }


    private async Task<long?> GetHoYoPlayDownloadSizeAsync(GameId gameId, string localVersion, AudioLanguage audioLanguage)
    {
        GameConfig? config = await _hoYoPlayService.GetGameConfigAsync(gameId);
        if (config is null)
        {
            return null;
        }
        if (config.DefaultDownloadMode is DownloadMode.DOWNLOAD_MODE_CHUNK or DownloadMode.DOWNLOAD_MODE_LDIFF)
        {
            GameBranch? branch = await _hoYoPlayService.GetGameBranchAsync(gameId);
            GameBranchPackage? target = IsUpdate ? branch?.Main : branch?.PreDownload;
            if (target is null)
            {
                return null;
            }
            var ignoreFields = GetIgnoreMatchingFields(_installationPath, config);
            if (target.DiffTags.Contains(localVersion))
            {
                var patchBuild = await _hoYoPlayService.GetGameSophonPatchBuildAsync(branch!, target);
                if (patchBuild is not null)
                {
                    return await GetPatchSizeAsync(patchBuild, localVersion, audioLanguage, ignoreFields);
                }
            }
            else if (!IsUpdate && target.DiffTags.Count > 0)
            {
                TextBlock_NoPatches.Visibility = Visibility.Visible;
            }
            var chunkBuild = await _hoYoPlayService.GetGameSophonChunkBuildAsync(branch!, target);
            return chunkBuild is null ? null : GetAvailableGameSophonChunkManifests(chunkBuild, audioLanguage, ignoreFields).Sum(x => x.Stats.CompressedSize);
        }
        GamePackage? package = await _hoYoPlayService.GetGamePackageAsync(gameId);
        var targetPackage = IsUpdate ? package?.Main : package?.PreDownload;
        return targetPackage is null ? null
            : GetArchiveSize(targetPackage.Patches.FirstOrDefault(x => x.Version == localVersion) ?? targetPackage.Major, audioLanguage);
    }


    private static long? GetArchiveSize(GamePackageResource? resource, AudioLanguage audioLanguage)
    {
        if (resource is null)
        {
            return null;
        }
        long size = resource.GamePackages.Sum(x => x.Size);
        foreach (AudioLanguage lang in Enum.GetValues<AudioLanguage>())
        {
            if (audioLanguage.HasFlag(lang) && resource.AudioPackages.FirstOrDefault(x => x.Language == lang.ToDescription()) is GamePackageFile file)
            {
                size += file.Size;
            }
        }
        return size;
    }


    private async Task<long> GetPatchSizeAsync(GameSophonPatchBuild build, string localVersion, AudioLanguage audioLanguage, List<string> ignoreFields)
    {
        long size = 0;
        foreach (GameSophonPatchManifest manifest in GetAvaliableGameSophonPatchManifests(build, audioLanguage, ignoreFields))
        {
            bool isGameOrAudio = manifest.MatchingField is "game" or "zh-cn" or "en-us" or "ja-jp" or "ko-kr";
            if (isGameOrAudio)
            {
                if (manifest.Stats.TryGetValue(localVersion, out var stats))
                {
                    size += stats.CompressedSize;
                }
                continue;
            }
            SophonPatchManifest patchManifest = await GetSophonPatchManifestAsync(manifest);
            List<SophonPatch> patches = new();
            foreach (SophonPatchFile item in patchManifest.Patches)
            {
                var patch = item.Patches.FirstOrDefault(x => x.Tag == localVersion)?.Patch;
                if (patch is null)
                {
                    continue;
                }
                if (string.IsNullOrWhiteSpace(patch.OriginalFileName))
                {
                    string path = Path.Join(_installationPath, item.File);
                    if (File.Exists(path) && new FileInfo(path).Length == item.Size)
                    {
                        continue;
                    }
                }
                patches.Add(patch);
            }
            size += patches.DistinctBy(x => x.Id).Sum(x => x.PatchFileSize);
        }
        return size;
    }


    private void UpdateSpaceWarning()
    {
        long? shortage = PackageSizeBytes - AvailableSpaceBytes;
        SpaceWarning = shortage is > 0
            ? string.Format(Lang.PreDownloadDialog_EstimatedSpaceShortfall, shortage.Value / GB)
            : null;
        TextBlock_AvailableSpace.Foreground = App.Current.Resources[shortage is > 0
            ? "SystemFillColorCautionBrush" : "TextFillColorSecondaryBrush"] as Brush;
    }


    [RelayCommand]
    private async Task StartPredownloadAsync()
    {
        try
        {
            ErrorMessage = null;
            GameInstallContext? task;
            if (CurrentGameId is GameId gameId)
            {
                AudioLanguage audioLanguage = await _gamePackageService.GetAudioLanguageAsync(gameId, _installationPath);
                task = IsUpdate
                    ? await _gameInstallService.StartUpdateAsync(gameId, _installationPath, audioLanguage)
                    : await _gameInstallService.StartPredownloadAsync(gameId, _installationPath, audioLanguage);
            }
            else
            {
                task = await _gameInstallService.StartUpdateAsync(CurrentGameBiz, _installationPath, AudioLanguage.None);
            }
            if (task is null)
            {
                ErrorMessage = Lang.InstallGameDialog_AuthorizationCanceled;
                return;
            }
            if (task.State is GameInstallState.Stop or GameInstallState.Error)
            {
                ErrorMessage = string.IsNullOrWhiteSpace(task.ErrorMessage) ? Lang.InstallGameDialog_InstallationNotStarted : task.ErrorMessage;
                return;
            }
            WeakReferenceMessenger.Default.Send(new GameInstallTaskStartedMessage(task));
            Close();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Start game package task for {GameBiz}.", CurrentGameBiz);
            ErrorMessage = ex.Message;
        }
    }





    [RelayCommand]
    private void Close()
    {
        this.Hide();
    }





    public static List<string> GetIgnoreMatchingFields(string installPath, GameConfig gameConfig)
    {
        List<string> ignoreMatchingFields = new List<string>();
        if (gameConfig is not null)
        {
            string file = Path.Join(installPath, gameConfig.ResCategoryDir);
            if (File.Exists(file))
            {
                string[] lines = File.ReadAllLines(file);
                // eg. {"category":"10302","is_delete":true}
                foreach (string line in lines)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        var obj = JsonSerializer.Deserialize<IgnoreMatchingField>(line);
                        if (obj?.IsDelete is true && !string.IsNullOrWhiteSpace(obj.Category))
                        {
                            ignoreMatchingFields.Add(obj.Category);
                        }
                    }
                }
            }
        }
        return ignoreMatchingFields;
    }



    private class IgnoreMatchingField
    {
        [JsonPropertyName("category")]
        public string Category { get; set; }

        [JsonPropertyName("is_delete")]
        public bool IsDelete { get; set; }
    }



    public static List<GameSophonChunkManifest> GetAvailableGameSophonChunkManifests(GameSophonChunkBuild build, AudioLanguage audioLanguage, IEnumerable<string> ignoreMatchingFields)
    {
        List<GameSophonChunkManifest> manifests = new();
        foreach (GameSophonChunkManifest manifest in build.Manifests)
        {
            if (ignoreMatchingFields.Contains(manifest.MatchingField))
            {
                continue;
            }
            if (manifest.MatchingField.Length is 5 or 10 && manifest.MatchingField.Contains('-'))
            {
                // 跳过语音包 zh-cn or mini-zh-cn
                continue;
            }
            manifests.Add(manifest);
        }
        foreach (AudioLanguage lang in Enum.GetValues<AudioLanguage>())
        {
            if (audioLanguage.HasFlag(lang))
            {
                if (build.Manifests.FirstOrDefault(x => x.MatchingField == lang.ToDescription()) is GameSophonChunkManifest audioManifest)
                {
                    manifests.Add(audioManifest);
                }
            }
        }
        return manifests;
    }



    public static List<GameSophonPatchManifest> GetAvaliableGameSophonPatchManifests(GameSophonPatchBuild build, AudioLanguage audioLanguage, IEnumerable<string> ignoreMatchingFields)
    {
        List<GameSophonPatchManifest> manifests = new();
        foreach (GameSophonPatchManifest manifest in build.Manifests)
        {
            if (ignoreMatchingFields.Contains(manifest.MatchingField))
            {
                continue;
            }
            if (manifest.MatchingField.Length is 5 or 10 && manifest.MatchingField.Contains('-'))
            {
                // 跳过语音包 zh-cn or mini-zh-cn
                continue;
            }
            manifests.Add(manifest);
        }
        foreach (AudioLanguage lang in Enum.GetValues<AudioLanguage>())
        {
            if (audioLanguage.HasFlag(lang))
            {
                if (build.Manifests.FirstOrDefault(x => x.MatchingField == lang.ToDescription()) is GameSophonPatchManifest audioManifest)
                {
                    manifests.Add(audioManifest);
                }
            }
        }
        return manifests;
    }


    private async Task<SophonPatchManifest> GetSophonPatchManifestAsync(GameSophonPatchManifest manifest, CancellationToken cancellationToken = default)
    {
        byte[] bytes = await EnsureSophonManifestFileAsync(manifest.ManifestDownload, manifest.Manifest, cancellationToken);
        return SophonPatchManifest.Parser.ParseFrom(bytes);
    }



    private async Task<byte[]> EnsureSophonManifestFileAsync(GameSophonManifestUrl manifestUrl, GameSophonManifestFile manifestFile, CancellationToken cancellationToken = default)
    {
        string cache = Path.Combine(AppConfig.CacheFolder, "game");
        Directory.CreateDirectory(cache);
        string file = Path.Combine(cache, manifestFile.Id);
        bool needDownload = true;
        if (File.Exists(file) && new FileInfo(file).Length == manifestFile.CompressedSize)
        {
            using FileStream fs = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using DecompressionStream ds = new DecompressionStream(fs);
            using MemoryStream ms = new MemoryStream();
            await ds.CopyToAsync(ms, cancellationToken);
            ms.Position = 0;
            byte[] md5 = await MD5.HashDataAsync(ms, cancellationToken);
            if (string.Equals(Convert.ToHexString(md5), manifestFile.Checksum, StringComparison.OrdinalIgnoreCase))
            {
                return ms.ToArray();
            }
            _logger.LogWarning("Manifest file ({Id}) checksum mismatch, re-downloading.", manifestFile.Id);
            fs.Dispose();
            File.Delete(file);
        }
        if (needDownload)
        {
            using FileStream fs = File.Open(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
            string url = $"{manifestUrl.UrlPrefix.TrimEnd('/')}/{manifestFile.Id}";
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url) { VersionPolicy = HttpVersionPolicy.RequestVersionOrHigher };
            using HttpResponseMessage response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            using Stream hs = await response.Content.ReadAsStreamAsync(cancellationToken);
            await hs.CopyToAsync(fs, cancellationToken);
        }
        {
            using FileStream fs = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using DecompressionStream ds = new DecompressionStream(fs);
            using MemoryStream ms = new MemoryStream();
            await ds.CopyToAsync(ms, cancellationToken);
            ms.Position = 0;
            byte[] md5 = await MD5.HashDataAsync(ms, cancellationToken);
            if (string.Equals(Convert.ToHexString(md5), manifestFile.Checksum, StringComparison.OrdinalIgnoreCase))
            {
                return ms.ToArray();
            }
        }
        throw new Exception($"Download manifest file ({manifestFile.Id}) failed.");
    }



}
