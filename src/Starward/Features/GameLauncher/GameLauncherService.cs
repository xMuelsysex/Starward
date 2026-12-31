using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.Features.GameSelector;
using Starward.Features.GameSetting;
using Starward.Features.Passport;
using Starward.Features.PlayTime;
using Starward.Features.Shade;
using Starward.GameInstall;
using Starward.GameInstall.HotUpdate;
using Starward.GameInstall.Model;
using Starward.Helpers;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Vanara.PInvoke;

namespace Starward.Features.GameLauncher;

internal partial class GameLauncherService
{
    private readonly ILogger<GameLauncherService> _logger;

    private readonly HoYoPlayService _hoYoPlayService;

    private readonly HypergryphClient _hypergryphClient;

    private readonly GameConfigService _gameConfigService;

    private readonly PassportService _passportService;

    private readonly PlayTimeRecordService _playTimeRecorderService;

    private readonly GenshinHotUpdateService _genshinHotUpdateService;


    public GameLauncherService(ILogger<GameLauncherService> logger,
                               HoYoPlayService hoYoPlayService,
                               HypergryphClient hypergryphClient,
                               PassportService passportService,
                               GameConfigService gameConfigService,
                               PlayTimeRecordService playTimeRecorderService,
                               GenshinHotUpdateService genshinHotUpdateService)
    {
        _logger = logger;
        _hoYoPlayService = hoYoPlayService;
        _hypergryphClient = hypergryphClient;
        _gameConfigService = gameConfigService;
        _passportService = passportService;
        _playTimeRecorderService = playTimeRecorderService;
        _genshinHotUpdateService = genshinHotUpdateService;
    }


    #region Install Path


    internal static readonly EnumerationOptions GameFiles = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
    };


    internal static string GetGameSize(string folder, CancellationToken cancellation)
    {
        long size = 0;
        foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles("*", GameFiles))
        {
            cancellation.ThrowIfCancellationRequested();
            size += file.Length;
        }
        return $"{(double)size / (1 << 30):F2} GB";
    }


    public static bool IsHoYoPlayGame(GameBiz gameBiz)
    {
        return !gameBiz.IsLocalOnly() && GameId.FromGameBiz(gameBiz) is not null;
    }


    public static bool IsHypergryphGame(GameBiz gameBiz)
    {
        return HypergryphGameRegistry.IsKnown(gameBiz);
    }


    public static bool CanInstallGamePackage(GameBiz gameBiz)
    {
        return IsHoYoPlayGame(gameBiz)
            || HypergryphGameRegistry.HasCapability(gameBiz, HypergryphGameCapabilityKind.PackageInstall);
    }


    public static bool CanDirectLaunchGame(GameBiz gameBiz)
    {
        return IsHoYoPlayGame(gameBiz)
            || ((IsHypergryphGame(gameBiz) || gameBiz.IsLocalOnly()) && !string.IsNullOrWhiteSpace(GetGameExeName(gameBiz)));
    }


    public static string? GetGameInstallPath(GameBiz gameBiz)
    {
        return GameId.FromAnyGameBiz(gameBiz) is GameId gameId ? GetGameInstallPath(gameId) : null;
    }


    /// <summary>
    /// 游戏安装目录，为空时未找到
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public static string? GetGameInstallPath(GameId gameId)
    {
        GameEntry? entry = GameEntryService.GetFromId(gameId);
        if (string.IsNullOrWhiteSpace(entry?.InstallPath))
        {
            return null;
        }
        string path = GetFullPathIfRelativePath(entry.InstallPath);
        if (Directory.Exists(path))
        {
            return Path.GetFullPath(path);
        }
        else if (entry.Removable)
        {
            return path;
        }
        else
        {
            return null;
        }
    }


    /// <summary>
    /// 游戏安装目录，为空时未找到
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="storageRemoved">可移动存储设备已移除</param>
    /// <returns></returns>
    public static string? GetGameInstallPath(GameId gameId, out bool storageRemoved)
    {
        storageRemoved = false;
        GameEntry? entry = GameEntryService.GetFromId(gameId);
        if (string.IsNullOrWhiteSpace(entry?.InstallPath))
        {
            return null;
        }
        string path = GetFullPathIfRelativePath(entry.InstallPath);
        if (Directory.Exists(path))
        {
            return path;
        }
        else if (entry.Removable)
        {
            storageRemoved = true;
            return path;
        }
        else
        {
            return null;
        }
    }

    /// <summary>手动定位已安装目录时核对游戏程序，首次安装和断点恢复不走此入口。</summary>
    public async Task ValidateLocatedGameAsync(GameId gameId, string path, CancellationToken cancellation)
    {
        if (!Directory.Exists(path) || (CanDirectLaunchGame(gameId.GameBiz)
            && !await IsGameExeExistsAsync(gameId, path, cancellation)))
        {
            throw new DirectoryNotFoundException(Lang.FindGamesDialog_NoGameFilesWereFound);
        }
    }


    public string? ChangeGameInstallPath(GameId gameId, string? path)
    {
        LauncherConfig? model = gameId.GameBiz.IsHypergryph()
            ? LauncherConfigModel.Hypergryph.ToLauncherConfig()
            : _hoYoPlayService.GetLauncherConfig(gameId);
        if (model is null)
        {
            throw new ArgumentNullException($"Cannot get LauncherConfig from GameId ({gameId}).");
        }
        if (path is not null)
        {
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException(path);
            path = Path.GetFullPath(path);
            string relativePath = GetRelativePathIfInRemovableStorage(path, out bool removable);
            GameEntryService.SetInstallPath(gameId, model.Id, relativePath, removable);
            WeakReferenceMessenger.Default.Send(new PinGameIconMessage(gameId, model, true));
        }
        else
        {
            GameEntryService.SetInstallPath(gameId, model.Id, null, false);
        }
        return path;
    }


    /// <summary>
    /// 如果安装在可移动存储设备中，获取相对路径
    /// </summary>
    /// <param name="path"></param>
    /// <param name="removableStorage"></param>
    /// <returns></returns>
    public static string GetRelativePathIfInRemovableStorage(string path, out bool removableStorage)
    {
        removableStorage = DriveHelper.IsDeviceRemovableOrOnUSB(path);
        if (removableStorage && Path.GetPathRoot(AppConfig.StarwardExecutePath) == Path.GetPathRoot(path))
        {
            path = Path.GetRelativePath(Path.GetDirectoryName(AppConfig.ConfigPath)!, path);
        }
        return path;
    }


    /// <summary>
    /// 如果安装在可移动存储设备中，获取完整路径
    /// </summary>
    /// <param name="path"></param>
    /// <returns></returns>
    public static string GetFullPathIfRelativePath(string path)
    {
        if (Path.IsPathFullyQualified(path))
        {
            return Path.GetFullPath(path);
        }
        else
        {
            return Path.GetFullPath(path, Path.GetDirectoryName(AppConfig.ConfigPath)!);
        }
    }


    public static List<GameInstallDirectory> GetAllGameInstallDirectories(GameId gameId)
    {
        return GameEntryService.GetInstallDirectories(gameId)
            .Select(x => new GameInstallDirectory(GetFullPathIfRelativePath(x.Path), x.Removable))
            .ToList();
    }


    public static List<string> GetAllGameInstallPaths(GameId gameId)
    {
        return GetAllGameInstallDirectories(gameId).Select(x => x.Path).ToList();
    }


    internal static void ValidateRegisteredPath(GameId gameId, string path)
    {
        if (!GetAllGameInstallDirectories(gameId).Any(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)
            && (x.Removable || Directory.Exists(path))))
        {
            throw new DirectoryNotFoundException(path);
        }
    }


    public string? SelectGameInstallPath(GameId gameId, string path)
    {
        ValidateRegisteredPath(gameId, path);
        if (!GameEntryService.SelectInstallDirectory(gameId, path)) throw new DirectoryNotFoundException(path);
        return GetGameInstallPath(gameId);
    }


    public string? RemoveGameInstallPath(GameId gameId, string path)
    {
        if (!GameEntryService.RemoveInstallDirectory(gameId, path)) throw new DirectoryNotFoundException(path);
        return GetGameInstallPath(gameId);
    }


    #endregion



    #region Game Version


    /// <summary>
    /// 本地游戏版本
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="installPath"></param>
    /// <returns></returns>
    public async Task<Version?> GetLocalGameVersionAsync(GameId gameId, string? installPath = null, CancellationToken cancellation = default)
    {
        installPath ??= GetGameInstallPath(gameId);
        if (string.IsNullOrWhiteSpace(installPath))
        {
            return null;
        }
        return (await GameConfigService.GetGameConfigIniAsync(installPath, cancellation))?.GameVersion;
    }


    /// <summary>
    /// 最新游戏版本
    /// </summary>
    /// <param name="gameBiz"></param>
    /// <returns></returns>
    public async Task<(Version? Latest, Version? Predownload)> GetLatestGameVersionAsync(GameId gameId, CancellationToken cancellation)
    {
        if (HypergryphGameId.FromGameBiz(gameId.GameBiz) is { HasVerifiedPackageContract: true } external)
        {
            var metadata = await _hypergryphClient.GetLatestGameAsync(external, cancellationToken: cancellation);
            if (!Version.TryParse(metadata.Version, out Version? externalLatestVersion))
            {
                throw new InvalidDataException($"Invalid latest game version for {external.GameBiz}.");
            }
            return (externalLatestVersion, null);
        }
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return (null, null);
        }
        LauncherConfig? launcher = _hoYoPlayService.GetLauncherConfig(gameId);
        GameConfig? config = await _hoYoPlayService.GetGameConfigAsync(gameId, cancellation);
        if (config is null)
        {
            throw new ArgumentOutOfRangeException($"Game config is null ({gameId.Id}, {gameId.GameBiz}).");
        }
        if (config.DefaultDownloadMode is DownloadMode.DOWNLOAD_MODE_FILE)
        {
            GamePackage? package = await _hoYoPlayService.GetGamePackageAsync(gameId, cancellation);
            _ = Version.TryParse(package?.Main.Major?.Version, out Version? latestVersion);
            _ = Version.TryParse(package?.PreDownload.Major?.Version, out Version? predownloadVersion);
            return (latestVersion, predownloadVersion);
        }
        else
        {
            GameBranch? gameBranch = await _hoYoPlayService.GetGameBranchAsync(gameId, cancellation);
            if (gameBranch is null)
            {
                throw new ArgumentOutOfRangeException($"Game branch is null ({gameId.Id}, {gameId.GameBiz}).");
            }
            if (launcher?.IsBeta is true)
            {
                await _hoYoPlayService.GetGameSophonChunkBuildAsync(gameId, gameBranch.Main, null, cancellation);
            }
            _ = Version.TryParse(gameBranch.Main.Tag, out Version? latestVersion);
            _ = Version.TryParse(gameBranch.PreDownload?.Tag, out Version? predownloadVersion);
            return (latestVersion, predownloadVersion);
        }
    }


    /// <summary>
    /// 检查预下载是否完成
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="installPath"></param>
    /// <returns></returns>
    public async Task<bool> CheckPreDownloadFinishedAsync(GameId gameId, string? installPath = null, CancellationToken cancellation = default)
    {
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return false;
        }
        installPath ??= GetGameInstallPath(gameId);
        if (string.IsNullOrWhiteSpace(installPath))
        {
            return false;
        }
        var config = await GameConfigService.GetGameConfigIniAsync(installPath, cancellation);
        if (config is null)
        {
            return false;
        }
        (_, Version? pre) = await GetLatestGameVersionAsync(gameId, cancellation);
        AudioLanguage language = await _gameConfigService.GetAudioLanguageAsync(gameId, installPath, cancellation);
        return config.Settings.GetValueOrDefault("predownload") == $"{config.GameVersion},{pre},{language}";
    }


    /// <summary>
    /// 检查插件更新
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="installPath"></param>
    /// <param name="cancellation"></param>
    /// <returns></returns>
    public async Task<bool> CheckPluginUpdateAsync(GameId gameId, string? installPath = null, CancellationToken cancellation = default)
    {
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return false;
        }
        installPath ??= GetGameInstallPath(gameId);
        if (string.IsNullOrWhiteSpace(installPath))
        {
            return false;
        }
        GamePluginRelease? pluginRelease = await _hoYoPlayService.GetGamePluginAsync(gameId, cancellation);
        if (pluginRelease is null)
        {
            return false;
        }
        GameConfigIni? configIni = await GameConfigService.GetGameConfigIniAsync(installPath, cancellation);
        foreach (var item in pluginRelease.Plugins)
        {
            if (item.PluginPackage.Url.Contains("DXSETUP", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            string key = $"plugin_{item.PluginId}_version";
            if (configIni?.Settings.GetValueOrDefault(key) == item.Version)
            {
                continue;
            }
            if (!string.IsNullOrWhiteSpace(item.PluginPackage.Command) || string.IsNullOrWhiteSpace(item.PluginPackage.Validation))
            {
                return true;
            }
            else if (!await GameResourceService.VerifyPluginAsync(installPath, item.PluginPackage, cancellation))
            {
                return true;
            }
        }
        return false;
    }



    public async Task<bool> CheckGenshinHotUpdateAsync(GameId gameId, string? installPath = null, CancellationToken cancellation = default)
    {
        if (!GenshinHotUpdateService.IsSupported(gameId.GameBiz) || !AppConfig.GetEnableCutsceneManage(gameId))
        {
            return false;
        }
        var launcher = _hoYoPlayService.GetLauncherConfig(gameId);
        if (launcher is null || launcher.IsBeta)
        {
            return false;
        }
        installPath ??= GetGameInstallPath(gameId);
        if (string.IsNullOrWhiteSpace(installPath))
        {
            return false;
        }
        return await _genshinHotUpdateService.CheckUpdateAsync(gameId, installPath, cancellation);
    }



    #endregion



    #region Start Game


    /// <summary>
    /// 游戏进程名，带 .exe 扩展名
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public async Task<string> GetGameExeNameAsync(GameId gameId, CancellationToken cancellation)
    {
        string? name = GetGameExeName(gameId.GameBiz);
        if (string.IsNullOrWhiteSpace(name) && GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            var config = await _hoYoPlayService.GetGameConfigAsync(gameId, cancellation);
            name = config?.ExeFileName;
        }
        return name ?? throw new ArgumentOutOfRangeException($"Unknown game ({gameId.Id}, {gameId.GameBiz}).");
    }


    /// <summary>
    /// 游戏进程名，带 .exe 扩展名
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public static string? GetGameExeName(GameBiz gameBiz)
    {
        if (GameSelectorCatalog.Current.FindLocalServer(gameBiz) is { } local)
        {
            return local.ExecutableName;
        }
        string? name = gameBiz.Value switch
        {
            GameBiz.hk4e_cn or GameBiz.hk4e_bilibili => "YuanShen.exe",
            GameBiz.hk4e_global => "GenshinImpact.exe",
            _ => gameBiz.Game switch
            {
                GameBiz.hkrpg => "StarRail.exe",
                GameBiz.bh3 => "BH3.exe",
                GameBiz.nap => "ZenlessZoneZero.exe",
                _ => HypergryphGameRegistry.FromGameBiz(gameBiz)?.LocalIdentity?.ExecutableName,
            },
        };
        return name;
    }


    /// <summary>
    /// 游戏进程文件是否存在
    /// </summary>
    /// <param name="biz"></param>
    /// <param name="installPath"></param>
    /// <returns></returns>
    public async Task<bool> IsGameExeExistsAsync(GameId gameId, string? installPath = null, CancellationToken cancellation = default)
    {
        installPath ??= GetGameInstallPath(gameId);
        if (!string.IsNullOrWhiteSpace(installPath))
        {
            var exe = Path.Join(installPath, await GetGameExeNameAsync(gameId, cancellation));
            return File.Exists(exe);
        }
        return false;
    }


    /// <summary>
    /// 获取游戏进程
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public async Task<Process?> GetGameProcessAsync(GameId gameId, CancellationToken cancellation, string? installPath = null)
    {
        if (gameId.GameBiz.IsHypergryph() && !CanDirectLaunchGame(gameId.GameBiz))
        {
            return null;
        }
        int currentSessionId = Process.GetCurrentProcess().SessionId;
        var name = Path.GetFileNameWithoutExtension(await GetGameExeNameAsync(gameId, cancellation));
        installPath ??= GetGameInstallPath(gameId);
        Process? found = null;
        foreach (Process process in Process.GetProcessesByName(name))
        {
            try
            {
                if (found is null && process.SessionId == currentSessionId && !TryHasProcessExited(process)
                    && MatchesInstallDirectory(process, installPath) && !IsProcessPending(process))
                {
                    found = process;
                }
            }
            catch (InvalidOperationException) { } // 枚举后进程已退出。
            finally
            {
                if (!ReferenceEquals(process, found)) process.Dispose();
            }
        }
        return found;
    }


    internal static bool MatchesInstallDirectory(Process process, string? installPath)
    {
        // 不同服区可能有同名程序。无权读取映像时沿用同名保护。
        if (string.IsNullOrWhiteSpace(installPath) || TryGetProcessImagePath(process.Id) is not { } image)
        {
            return true;
        }
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installPath));
        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return Path.GetFullPath(image).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }


    /// <summary>
    /// 检测进程挂起
    /// </summary>
    /// <param name="process"></param>
    /// <returns></returns>
    public static bool IsProcessPending(Process process)
    {
        try
        {
            if (process.HasExited)
            {
                return false;
            }
            foreach (ProcessThread thread in process.Threads)
            {
                if (thread.ThreadState is not System.Diagnostics.ThreadState.Wait)
                {
                    return false;
                }
                else if (thread.WaitReason is not ThreadWaitReason.Suspended)
                {
                    return false;
                }
            }
            return true;
        }
        catch { }
        return true;
    }


    private sealed class GameLaunchUninstallGate
    {
        public int ActiveLaunches;
        public bool IsUninstalling;
    }

    private sealed class ReleaseActionScope(Action onDispose) : IDisposable
    {
        private Action? _onDispose = onDispose;

        public void Dispose()
        {
            Interlocked.Exchange(ref _onDispose, null)?.Invoke();
        }
    }

    private static readonly ConcurrentDictionary<GameId, GameLaunchUninstallGate> _launchUninstallGates = new(GameInstallIdentity.Comparer);

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int ERROR_INSUFFICIENT_BUFFER = 122;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint hProcess, uint dwFlags, [Out] char[] lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint hObject);


    public static bool IsUninstalling(GameId gameId)
    {
        if (!_launchUninstallGates.TryGetValue(gameId, out GameLaunchUninstallGate? gate))
        {
            return false;
        }
        lock (gate)
        {
            return gate.IsUninstalling;
        }
    }


    public static IDisposable AcquireLaunchScope(GameId gameId)
    {
        GameLaunchUninstallGate gate = _launchUninstallGates.GetOrAdd(gameId, static _ => new GameLaunchUninstallGate());
        lock (gate)
        {
            if (gate.IsUninstalling)
            {
                throw new InvalidOperationException($"Game ({gameId}) is currently uninstalling.");
            }
            gate.ActiveLaunches++;
        }
        return new ReleaseActionScope(() =>
        {
            lock (gate)
            {
                if (gate.ActiveLaunches > 0)
                {
                    gate.ActiveLaunches--;
                }
            }
        });
    }


    public static bool TryAcquireUninstallScope(GameId gameId, out IDisposable? scope)
    {
        GameLaunchUninstallGate gate = _launchUninstallGates.GetOrAdd(gameId, static _ => new GameLaunchUninstallGate());
        lock (gate)
        {
            if (gate.IsUninstalling || gate.ActiveLaunches > 0)
            {
                scope = null;
                return false;
            }
            gate.IsUninstalling = true;
        }
        scope = new ReleaseActionScope(() =>
        {
            lock (gate)
            {
                gate.IsUninstalling = false;
            }
        });
        return true;
    }


    /// <summary>
    /// 检测阻止卸载的游戏或目录占用进程（包含挂起进程）。
    /// </summary>
    public async Task<bool> HasBlockingGameProcessAsync(GameId gameId, string? installPath, CancellationToken cancellation)
    {
        string? exeName = GetGameExeName(gameId.GameBiz);
        if (string.IsNullOrWhiteSpace(exeName) && GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            try
            {
                var config = await _hoYoPlayService.GetGameConfigAsync(gameId, cancellation);
                exeName = config?.ExeFileName;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "GetGameConfigAsync failed while checking blocking process for {GameId}.", gameId);
            }
        }
        return await HasBlockingGameProcessCoreAsync(exeName, installPath, cancellation);
    }


    internal static Task<bool> HasBlockingGameProcessCoreAsync(string? exeName, string? installPath, CancellationToken cancellation)
    {
        return Task.Run(() =>
        {
            cancellation.ThrowIfCancellationRequested();
            int currentSessionId = Process.GetCurrentProcess().SessionId;
            if (!string.IsNullOrWhiteSpace(exeName))
            {
                string processName = Path.GetFileNameWithoutExtension(exeName);
                Process[] named = Process.GetProcessesByName(processName);
                try
                {
                    foreach (Process process in named)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (process.SessionId == currentSessionId && !TryHasProcessExited(process) && MatchesInstallDirectory(process, installPath))
                        {
                            return true;
                        }
                    }
                }
                finally
                {
                    foreach (Process process in named)
                    {
                        process.Dispose();
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(installPath))
            {
                return false;
            }

            string normalizedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installPath));
            string root = Path.EndsInDirectorySeparator(normalizedRoot)
                ? normalizedRoot
                : normalizedRoot + Path.DirectorySeparatorChar;
            int currentProcessId = Environment.ProcessId;
            Process[] allProcesses = Process.GetProcesses();
            try
            {
                foreach (Process process in allProcesses)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (process.Id <= 4 || process.Id == currentProcessId || TryHasProcessExited(process))
                    {
                        continue;
                    }
                    string? imagePath = TryGetProcessImagePath(process.Id);
                    if (!string.IsNullOrWhiteSpace(imagePath)
                        && Path.GetFullPath(imagePath).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            finally
            {
                foreach (Process process in allProcesses)
                {
                    process.Dispose();
                }
            }
            return false;
        }, cancellation);
    }


    private static bool TryHasProcessExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch
        {
            return false;
        }
    }


    private static string? TryGetProcessImagePath(int processId)
    {
        nint handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (handle == 0)
        {
            return null;
        }
        try
        {
            int capacity = 1024;
            while (capacity <= 32768)
            {
                char[] buffer = new char[capacity];
                int size = buffer.Length;
                if (QueryFullProcessImageName(handle, 0, buffer, ref size))
                {
                    return new string(buffer, 0, size);
                }
                if (Marshal.GetLastWin32Error() != ERROR_INSUFFICIENT_BUFFER)
                {
                    return null;
                }
                capacity *= 2;
            }
            return null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }


    public async Task<Process?> StartGameAsync(GameBiz gameBiz, string? installPath = null, bool shadeConsent = false, CancellationToken cancellation = default)
    {
        if (GameId.FromAnyGameBiz(gameBiz) is { } gameId)
        {
            return await StartGameAsync(gameId, installPath, shadeConsent, cancellation);
        }
        // 本地服没有安装包身份，外部入口只认已配置的程序和指定的游戏目录。
        if (GameSelectorCatalog.Current.FindLocalServer(gameBiz)?.ExecutableName is not { Length: > 0 } name
            || Path.GetFileName(name) != name || !Path.GetExtension(name).Equals(".exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"{gameBiz} direct launch is not supported.");
        }
        if (AppConfig.GetService<ShadeService>().IsEnabled(gameBiz))
        {
            throw new ShadeLaunchException("请从 Starward 启动页确认着色器联动，或在着色器页关闭联动后使用快捷方式。");
        }
        string executable = ResolveExplicitExecutable(installPath, name);
        if (await HasBlockingGameProcessCoreAsync(name, installPath, cancellation))
        {
            throw new InvalidOperationException(Lang.LauncherPage_GameIsRunning);
        }
        cancellation.ThrowIfCancellationRequested();
        Process? process = Process.Start(new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable),
            UseShellExecute = true,
        });
        if (process is not null)
        {
            _playTimeRecorderService.StartProcessToLog(gameBiz, process.Id);
        }
        return process;
    }


    private static string ResolveExplicitExecutable(string? folder, string name)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder) || !Directory.Exists(folder))
        {
            throw new DirectoryNotFoundException(Lang.FindGamesDialog_NoGameFilesWereFound);
        }
        string executable = Path.Join(Path.GetFullPath(folder), name);
        return File.Exists(executable) ? executable : throw new FileNotFoundException("Game exe not found", executable);
    }


    /// <summary>
    /// 启动游戏
    /// </summary>
    /// <returns></returns>
    public async Task<Process?> StartGameAsync(GameId gameId, string? installPath = null, bool shadeConsent = false, CancellationToken cancellation = default)
    {
        const int ERROR_CANCELLED = 0x000004C7;
        using IDisposable launchScope = AcquireLaunchScope(gameId);
        try
        {
            string? targetFolder = installPath ?? GetGameInstallPath(gameId);
            if (await GetGameProcessAsync(gameId, cancellation, targetFolder) is Process existingProcess)
            {
                throw new Exception($"Game is running: {existingProcess.ProcessName}.exe ({existingProcess.Id}).");
            }
            var shade = AppConfig.GetService<ShadeService>();
            bool shadeEnabled = shade.IsEnabled(gameId.GameBiz);
            var shadeLauncher = AppConfig.GetService<ShadeLaunchService>();
            var standalone = await StartStandaloneShadeModeAsync(gameId, shadeEnabled ? shade.GetProfile(gameId.GameBiz) : null, shadeConsent, cancellation);
            if (standalone.Handled)
            {
                return standalone.Process;
            }
            string? exe = null, verb = null;
            if (installPath is not null)
            {
                exe = ResolveExplicitExecutable(installPath, await GetGameExeNameAsync(gameId, cancellation));
            }
            bool thirdPartyTool = false;
            if (string.IsNullOrWhiteSpace(exe) && AppConfig.GetEnableThirdPartyTool(gameId))
            {
                exe = GetThirdPartyToolPath(gameId);
                if (File.Exists(exe))
                {
                    thirdPartyTool = true;
                    verb = Path.GetExtension(exe) is ".exe" or ".bat" ? "runas" : "";
                }
                else
                {
                    exe = null;
                    SetThirdPartyToolPath(gameId, null);
                    _logger.LogWarning("Third party tool not found: {path}", exe);
                }
            }
            if (string.IsNullOrWhiteSpace(exe))
            {
                if (gameId.GameBiz.IsHypergryph() && !CanDirectLaunchGame(gameId.GameBiz))
                {
                    throw new NotSupportedException($"The executable for {gameId.GameBiz} is not verified. Configure a third-party launcher in game settings.");
                }
                var folder = targetFolder ?? throw new DirectoryNotFoundException(Lang.FindGamesDialog_NoGameFilesWereFound);
                var name = await GetGameExeNameAsync(gameId, cancellation);
                exe = Path.Join(folder, name);
                verb = "runas";
                if (!File.Exists(exe))
                {
                    _logger.LogWarning("Game exe not found: {path}", exe);
                    throw new FileNotFoundException("Game exe not found", name);
                }
            }
            if (shadeEnabled && (thirdPartyTool || AppConfig.StartGameWithCMD))
            {
                throw new ShadeLaunchException("着色器联动仅支持直接启动游戏，请关闭第三方工具启动和 CMD 中转，或关闭着色器联动。");
            }
            if (shadeEnabled && !shadeConsent)
            {
                throw new ShadeLaunchException("请从 Starward 启动页确认着色器联动，或在着色器页关闭联动后使用快捷方式。");
            }

            using var timeoutCts = new CancellationTokenSource(3000);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellation, timeoutCts.Token);
            CancellationToken token = linkedCts.Token;
            var sb = new StringBuilder();
            sb.Append(AppConfig.GetStartArgument(gameId)?.Trim());
            await AppendDX12Async(sb, gameId, token);
            await AppendLoginAuthTicketAsync(sb, gameId, token);
            cancellation.ThrowIfCancellationRequested();
            SetGenshinEnableHDR(gameId);
            string arg = sb.ToString();

            if (!thirdPartyTool && AppConfig.StartGameWithCMD)
            {
                arg = $"""/c start "" /d "{Path.GetDirectoryName(exe)}" "{exe}" {arg}""";
                exe = "cmd.exe";
            }
            var info = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arg,
                UseShellExecute = true,
                Verb = verb,
                WorkingDirectory = Path.GetDirectoryName(exe),
            };
            cancellation.ThrowIfCancellationRequested();
            ShadeLaunchResult? shadeResult = shadeEnabled ? await shadeLauncher.StartAsync(gameId.GameBiz, exe, info, shadeConsent) : null;
            Process? process = shadeEnabled ? shadeResult!.StartedProcess : Process.Start(info);
            if (process != null)
            {
                if (shadeResult?.DirectGame == false)
                {
                    return await RegisterShadeGameAsync(gameId, shadeLauncher, shadeResult.Session, targetFolder);
                }
                Process? gameProcess;
                if (gameId.GameBiz.IsHypergryph() || gameId.GameBiz.IsLocalOnly())
                {
                    if (!CanDirectLaunchGame(gameId.GameBiz))
                    {
                        _logger.LogInformation("Started third-party launcher for {GameBiz}; game process identity and play-time tracking are unavailable.", gameId.GameBiz);
                        return null;
                    }
                    if (thirdPartyTool || AppConfig.StartGameWithCMD)
                    {
                        gameProcess = await _playTimeRecorderService.StartProcessToLogAsync(gameId.GameBiz, targetFolder);
                    }
                    else
                    {
                        _playTimeRecorderService.StartProcessToLog(gameId.GameBiz, process.Id);
                        gameProcess = process;
                    }
                }
                else if (thirdPartyTool || AppConfig.StartGameWithCMD)
                {
                    gameProcess = await _playTimeRecorderService.StartProcessToLogAsync(gameId, targetFolder);
                }
                else
                {
                    await _playTimeRecorderService.StartProcessToLogAsync(gameId, process.Id);
                    gameProcess = process;
                }
                if (gameProcess is not null && shadeResult?.Session is ShadeLaunchSession session)
                {
                    _ = shadeLauncher.ObserveGameAsync(gameProcess, session, gameId.GameBiz);
                }
                else if (shadeResult?.Session is ShadeLaunchSession pending)
                {
                    _logger.LogWarning("Game process not detected; shader preset retained at {Runtime}", pending.Runtime);
                }
                return gameProcess;
            }
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_CANCELLED)
        {
            // Operation canceled
            _logger.LogInformation("Start game operation canceled.");
        }
        return null;
    }


    private async Task<(bool Handled, Process? Process)> StartStandaloneShadeModeAsync(GameId gameId, ShadeProfile? profile, bool consent, CancellationToken cancellation)
    {
        if (profile?.LaunchMode is not (ShadeLaunchMode.InjectorOnly or ShadeLaunchMode.CustomProcess or ShadeLaunchMode.PhotographyOnly))
        {
            return (false, null);
        }
        string target = "";
        if (profile.LaunchMode == ShadeLaunchMode.CustomProcess)
        {
            target = profile.CustomProcess!;
        }
        else if (profile.LaunchMode == ShadeLaunchMode.InjectorOnly)
        {
            target = await GetGameExeNameAsync(gameId, cancellation);
        }
        var launcher = AppConfig.GetService<ShadeLaunchService>();
        var result = await launcher.StartAsync(gameId.GameBiz, target, new ProcessStartInfo(), consent);
        return (true, result.WaitingForTarget ? null : await RegisterShadeGameAsync(gameId, launcher, result.Session, null));
    }


    private async Task<Process?> RegisterShadeGameAsync(GameId gameId, ShadeLaunchService launcher, ShadeLaunchSession? session, string? installPath)
    {
        var settings = ShadeSettings.Current;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(settings.GameDetectionTimeoutSeconds));
        // 启动器已接手外部进程，离开页面不能中断后续记录与退出清理。
        installPath ??= GetGameInstallPath(gameId);
        try
        {
            while (true)
            {
                var process = await GetGameProcessAsync(gameId, timeout.Token, installPath);
                if (process is not null)
                {
                    if (gameId.GameBiz.IsHypergryph() || gameId.GameBiz.IsLocalOnly())
                    {
                        _playTimeRecorderService.StartProcessToLog(gameId.GameBiz, process.Id);
                    }
                    else
                    {
                        await _playTimeRecorderService.StartProcessToLogAsync(gameId, process.Id);
                    }
                    if (session is not null)
                    {
                        _ = launcher.ObserveGameAsync(process, session, gameId.GameBiz);
                    }
                    return process;
                }
                await Task.Delay(settings.GameDetectionIntervalMilliseconds, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            _logger.LogWarning("Game not detected after shader/plugin launch for {GameBiz}; session retained at {Runtime}", gameId.GameBiz, session?.Runtime);
            throw new ShadeLaunchException("插件或外部启动器已请求启动，但在配置的等待时间内未找到游戏进程；请检查日志和插件状态。");
        }
    }


    private async Task AppendDX12Async(StringBuilder sb, GameId gameId, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested || !GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return;
        }
        try
        {
            var gameConfig = await _hoYoPlayService.GetGameConfigAsync(gameId, cancellation);
            if (gameConfig?.EnableDxSwitch is true)
            {
                var dxConfig = await _hoYoPlayService.GetDXConfigAsync(gameId, GPUInfoHelper.GetGPUInfos(), cancellation);
                if (dxConfig?.EnableDXSwitch is true)
                {
                    sb.Append(' ');
                    bool? enable = AppConfig.GetEnableDX12(gameId);
                    if (dxConfig.AutoMode && enable.HasValue)
                    {
                        sb.Append(enable.Value ? dxConfig.CmdArgs : dxConfig.DX11CmdArgs);
                    }
                    else if (enable.HasValue)
                    {
                        sb.Append(enable.Value ? dxConfig.CmdArgs : dxConfig.DX11CmdArgs);
                    }
                    else
                    {
                        sb.Append(dxConfig.UseDX12ByDefault ? dxConfig.CmdArgs : dxConfig.DX11CmdArgs);
                    }
                }
            }
        }
        catch { }
    }


    private async Task AppendLoginAuthTicketAsync(StringBuilder sb, GameId gameId, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested || !GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return;
        }
        try
        {
            if (AppConfig.AuthLoginGameByPassportAccount)
            {
                string? ticket = await _passportService.CreateAuthTicketAsync(gameId, cancellation);
                if (!string.IsNullOrWhiteSpace(ticket))
                {
                    sb.Append($" login_auth_ticket={ticket}");
                    if (AppConfig.IsAppInRemovableStorage)
                    {
                        sb.Append(" login_storage_type=session");
                    }
                    else
                    {
                        sb.Append(" login_storage_type=local");
                    }
                    if (gameId.GameBiz.IsGlobalServer())
                    {
                        sb.Append(" login_third_party=email");
                    }
                }
            }
        }
        catch { }
    }


    private void SetGenshinEnableHDR(GameId gameId)
    {
        if (gameId.GameBiz.Game is GameBiz.hk4e)
        {
            GameSettingService.SetGenshinEnableHDR(gameId.GameBiz, AppConfig.EnableGenshinHDR);
        }
    }


    #endregion



    #region Third Party Tool


    public static string? GetThirdPartyToolPath(GameBiz gameBiz)
    {
        return GameId.FromAnyGameBiz(gameBiz) is GameId gameId ? GetThirdPartyToolPath(gameId) : null;
    }


    /// <summary>
    /// 获取第三方工具路径
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public static string? GetThirdPartyToolPath(GameId gameId)
    {
        string? path = AppConfig.GetThirdPartyToolPath(gameId);
        if (!string.IsNullOrWhiteSpace(path))
        {
            path = GetFullPathIfRelativePath(path);
        }
        if (File.Exists(path))
        {
            return path;
        }
        else
        {
            AppConfig.SetThirdPartyToolPath(gameId, null);
            return null;
        }
    }


    /// <summary>
    /// 设置第三方工具路径
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="path"></param>
    /// <returns></returns>
    public static string? SetThirdPartyToolPath(GameId gameId, string? path)
    {
        if (File.Exists(path))
        {
            path = Path.GetFullPath(path);
            string relativePath = GetRelativePathIfInRemovableStorage(path, out bool removable);
            AppConfig.SetThirdPartyToolPath(gameId, relativePath);
        }
        else
        {
            path = null;
            AppConfig.SetThirdPartyToolPath(gameId, null);
        }
        return path;
    }


    #endregion



    #region Free Planet Clip Cursor


    private static SemaphoreSlim _planetClipCursorSemaphoreSlim = new(1, 1);


    public static bool AutoFreePlanetClipCursor { get; set; } = AppConfig.FreePlanetClipCursor;


    public static async void FreePlanetClipCursor()
    {
        if (!_planetClipCursorSemaphoreSlim.Wait(0))
        {
            return;
        }
        try
        {
            var ps = Process.GetProcessesByName("PetitPlanet");
            if (ps.Length is 0)
            {
                return;
            }
            var p = ps[0];
            while (AutoFreePlanetClipCursor && !p.HasExited)
            {
                if (User32.GetForegroundWindow() == p.MainWindowHandle && User32.GetClipCursor(out var rect))
                {
                    if (rect.Width > 0 && rect.Height > 0)
                    {
                        User32.ClipCursor(null);
                    }
                }
                await Task.Delay(100).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
        finally
        {
            _planetClipCursorSemaphoreSlim.Release();
        }
    }



    #endregion



}
