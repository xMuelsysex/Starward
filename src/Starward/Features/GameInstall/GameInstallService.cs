using CommunityToolkit.Mvvm.Messaging;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using Starward.Features.GameSelector;
using Starward.Core.Passport;
using Starward.Features.RPC;
using Starward.Features.Screenshot;
using Starward.GameInstall;
using Starward.GameInstall.HotUpdate;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.GameInstall;

internal class GameInstallService
{

    private readonly ILogger<GameInstallService> _logger;

    private readonly GameInstaller.GameInstallerClient _gameInstallerClient;

    private readonly HoYoPlayService _hoYoPlayService;

    private readonly SemaphoreSlim _getProgressSemaphore = new(1, 1);


    public GameInstallService(ILogger<GameInstallService> logger, HoYoPlayService hoYoPlayService)
    {
        _logger = logger;
        _hoYoPlayService = hoYoPlayService;
        _gameInstallerClient = RpcService.CreateRpcClient<GameInstaller.GameInstallerClient>();
    }



    private readonly ConcurrentDictionary<GameId, GameInstallProgress> _tasks = new(GameInstallIdentity.Comparer);
    private readonly Dictionary<GameId, GameInstallProgress> _completedTasks = new(GameInstallIdentity.Comparer);
    private readonly object _progressLock = new();

    private readonly ConcurrentDictionary<GameId, byte> _changingTasks = new(GameInstallIdentity.Comparer);


    private sealed class TaskChange(GameInstallService owner, GameId gameId) : IDisposable
    {
        public void Dispose() => owner._changingTasks.TryRemove(gameId, out _);
    }


    private TaskChange BeginTaskChange(GameId gameId)
    {
        if (!_changingTasks.TryAdd(gameId, 0))
        {
            throw new InvalidOperationException($"An installation operation for {gameId} is already in progress.");
        }
        return new TaskChange(this, gameId);
    }


    public GameInstallProgress? GetGameInstallTask(GameId gameId)
    {
        return _tasks.GetValueOrDefault(gameId);
    }


    public async Task ChangePathAsync(GameId gameId, string? newPath, Action applyChange)
    {
        using var change = BeginTaskChange(gameId);
        if (GetGameInstallTask(gameId) is { State: not (RunnerState.Stop or RunnerState.Finish) } task
            && (newPath is null || !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(newPath)),
                Path.TrimEndingDirectorySeparator(task.InstallPath), StringComparison.OrdinalIgnoreCase)))
        {
            await StopTaskCoreAsync(task);
            if (GetGameInstallTask(gameId) is { State: not (RunnerState.Stop or RunnerState.Finish) })
            {
                throw new InvalidOperationException($"The installation task for {gameId} is still active.");
            }
        }
        applyChange();
    }


    private static async Task EnsureGameStoppedAsync(GameId gameId, GameInstallOperation operation, string path, CancellationToken cancellation)
    {
        if (operation != GameInstallOperation.Predownload
            && await GameLauncherService.HasBlockingGameProcessCoreAsync(GameLauncherService.GetGameExeName(gameId.GameBiz), path, cancellation))
        {
            throw new InvalidOperationException(Lang.LauncherPage_GameIsRunning);
        }
    }


    public async void StartUpdateTaskProgress()
    {
        if (_getProgressSemaphore.CurrentCount == 0)
        {
            return;
        }
        try
        {
            await _getProgressSemaphore.WaitAsync().ConfigureAwait(false);
            if (RpcService.CheckRpcServerRunning())
            {
                using var call = _gameInstallerClient.GetProgress(new EmptyMessage());
                await foreach (GameInstallProgressList? list in call.ResponseStream.ReadAllAsync().ConfigureAwait(false))
                {
                    foreach (GameInstallProgressDTO? item in list.List)
                    {
                        if (item.Operation is (int)GameInstallOperation.PreMerge)
                        {
                            continue;
                        }
                        if (item.GameId is null || item.Operation == (int)GameInstallOperation.Uninstall
                            || !GameInstallIdentity.IsSupported(new GameId(item.GameId.GameId, item.GameId.GameBiz), (GameInstallOperation)item.Operation))
                        {
                            _logger.LogWarning("Ignoring unsupported install progress.");
                            continue;
                        }
                        AddOrUpdateTask(item);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetTaskProgress");
        }
        finally
        {
            _getProgressSemaphore.Release();
            if (!_tasks.IsEmpty)
            {
                if (RpcService.CheckRpcServerRunning())
                {
                    await Task.Delay(1000);
                    StartUpdateTaskProgress();
                }
                else
                {
                    _logger.LogWarning("RPC server is not running, set {count} running install tasks state to error.", _tasks.Count);
                    lock (_progressLock)
                    {
                        foreach (GameInstallProgress item in _tasks.Values)
                        {
                            item.State = RunnerState.Error;
                            item.ErrorMessage = Lang.RPCServiceExitedUnexpectedly;
                            item.NetworkDownloadSpeed = 0;
                            item.RemainTimeSeconds = 0;
                        }
                    }
                }
            }
        }
    }


    private GameInstallProgress AddOrUpdateTask(GameInstallProgressDTO dto)
    {
        GameInstallProgress task;
        bool notify;
        lock (_progressLock)
        {
            (task, notify) = UpdateTaskLocked(dto);
        }
        if (notify)
        {
            WeakReferenceMessenger.Default.Send(new GameInstallCompletedMessage());
        }
        return task;
    }


    private (GameInstallProgress Task, bool Notify) UpdateTaskLocked(GameInstallProgressDTO dto)
    {
        GameInstallProgress value = GameInstallProgress.FromDTO(dto);
        GameId gameId = value.GameId;
        GameInstallIdentity.ValidateTask(gameId, value.Operation);
        if (_completedTasks.TryGetValue(gameId, out GameInstallProgress? completed) && completed.Generation >= value.Generation)
        {
            return (completed.Generation == value.Generation ? completed : value, false);
        }
        bool tracked = _tasks.TryGetValue(gameId, out GameInstallProgress? task);
        if (tracked && value.Generation < task!.Generation)
        {
            return (value, false);
        }
        bool sameGeneration = tracked && task!.Generation == value.Generation;
        if (sameGeneration)
        {
            if (value.Timestamp != 0 && value.Timestamp < task!.Timestamp)
            {
                return (task, false);
            }
            task!.LauncherConfig = value.LauncherConfig;
            task.GameId = value.GameId;
            task.InstallPath = value.InstallPath;
            task.Operation = value.Operation;
            task.AudioLanguage = value.AudioLanguage;
            task.CategoryScenario = value.CategoryScenario;
            task.Timestamp = Math.Max(task.Timestamp, value.Timestamp);
            task.CurrentStep = value.CurrentStep;
            task.TotalStep = value.TotalStep;
            task.Step = value.Step;
            task.State = value.State;
            task.ErrorMessage = value.ErrorMessage;
            task.PercentProgress = value.PercentProgress;
            task.ProgressDisplay = value.ProgressDisplay;
            task.NetworkTotalBytes = value.NetworkTotalBytes;
            task.NetworkFinishedBytes = value.NetworkFinishedBytes;
            task.StorageTotalBytes = value.StorageTotalBytes;
            task.StorageFinishedBytes = value.StorageFinishedBytes;
            task.HardLinkBytes = value.HardLinkBytes;
            task.NetworkDownloadSpeed = value.NetworkDownloadSpeed;
            task.RemainTimeSeconds = value.RemainTimeSeconds;
            if (task.State is RunnerState.Stop or RunnerState.Finish)
            {
                RecordCompletedTaskLocked(gameId, task);
                _tasks.TryRemove(gameId, out _);
            }
            return (task, task.Generation > 0 && task.State == RunnerState.Finish && task.Operation != GameInstallOperation.Predownload);
        }
        if (tracked)
        {
            task!.State = RunnerState.Stop;
        }
        if (value.State is RunnerState.Stop or RunnerState.Finish)
        {
            RecordCompletedTaskLocked(gameId, value);
            _tasks.TryRemove(gameId, out _);
            return (value, value.Generation > 0 && value.State == RunnerState.Finish && value.Operation != GameInstallOperation.Predownload);
        }
        _tasks[gameId] = value;
        return (value, false);
    }


    private void RecordCompletedTaskLocked(GameId gameId, GameInstallProgress task)
    {
        if (task.Generation > 0 && (!_completedTasks.TryGetValue(gameId, out GameInstallProgress? existing) || task.Generation >= existing.Generation))
        {
            _completedTasks[gameId] = task;
        }
    }


    private void MarkTaskStoppedLocallyLocked(GameInstallProgress task)
    {
        task.State = RunnerState.Stop;
        task.ErrorMessage = Lang.RPCServiceExitedUnexpectedly;
        task.NetworkDownloadSpeed = 0;
        task.RemainTimeSeconds = 0;
        if (_tasks.TryGetValue(task.GameId, out GameInstallProgress? tracked) && tracked.Generation == task.Generation)
        {
            tracked.State = RunnerState.Stop;
            tracked.ErrorMessage = Lang.RPCServiceExitedUnexpectedly;
            tracked.NetworkDownloadSpeed = 0;
            tracked.RemainTimeSeconds = 0;
            _tasks.TryRemove(task.GameId, out _);
            RecordCompletedTaskLocked(task.GameId, tracked);
        }
        else
        {
            RecordCompletedTaskLocked(task.GameId, task);
        }
    }


    private GameInstallRequestDTO ToRequestDTO(GameInstallProgress task)
    {
        GameInstallIdentity.ValidateTask(task.GameId, task.Operation);
        return new GameInstallRequestDTO
        {
            GameId = new GameIdDTO
            {
                GameBiz = task.GameId.GameBiz,
                GameId = task.GameId.Id,
                LauncherId = task.LauncherConfig.Id,
                Channel = task.LauncherConfig.Channel,
                SubChannel = task.LauncherConfig.SubChannel,
                Region = (int)task.LauncherConfig.Region,
                IsBeta = task.LauncherConfig.IsBeta,
            },
            InstallPath = task.InstallPath,
            Generation = task.Generation,
            Operation = (int)task.Operation,
            AudioLanguage = (int)task.AudioLanguage,
            CategoryScenario = task.CategoryScenario,
            Passport = task.LauncherConfig.IsBeta ? ToPassportDTO(_hoYoPlayService.PassportUserInfo) : null,
        };
    }


    private static PassportUserInfoDTO? ToPassportDTO(PassportUserInfo? passportUserInfo)
    {
        return passportUserInfo is null ? null : new PassportUserInfoDTO
        {
            Aid = passportUserInfo.Aid,
            Mid = passportUserInfo.Mid,
            Stoken = passportUserInfo.Stoken,
        };
    }


    public async Task<GameInstallProgress?> StartInstallAsync(GameId gameId, string installPath, string categoryScenario, AudioLanguage audioLanguage, CancellationToken cancellation, Action onStarted)
    {
        return await StartOrContinueTaskAsync(GameInstallOperation.Install, gameId, installPath, categoryScenario, audioLanguage, cancellation, onStarted: onStarted);
    }


    public async Task<GameInstallProgress?> ResumeDownloadAsync(GameId gameId, string installPath, CancellationToken cancellation)
    {
        return await StartOrContinueTaskAsync(GameInstallOperation.Install, gameId, installPath, null, AudioLanguage.None, cancellation);
    }


    public async Task<GameInstallProgress?> StartPredownloadAsync(GameId gameId, string installPath, CancellationToken cancellation)
    {
        return await StartOrContinueTaskAsync(GameInstallOperation.Predownload, gameId, installPath, null, AudioLanguage.None, cancellation);
    }


    public async Task<GameInstallProgress?> StartUpdateAsync(GameId gameId, string installPath, CancellationToken cancellation)
    {
        return await StartOrContinueTaskAsync(GameInstallOperation.Update, gameId, installPath, null, AudioLanguage.None, cancellation);
    }


    public async Task<GameInstallProgress?> StartRepairAsync(GameId gameId, string installPath, CancellationToken cancellation)
    {
        return await StartOrContinueTaskAsync(GameInstallOperation.Repair, gameId, installPath, null, AudioLanguage.None, cancellation);
    }


    public async Task<GameInstallProgress?> StarUpdatePluginAsync(GameId gameId, string installPath, CancellationToken cancellation)
    {
        return await StartOrContinueTaskAsync(GameInstallOperation.UpdatePlugin, gameId, installPath, null, AudioLanguage.None, cancellation);
    }


    public async Task<GameInstallProgress?> StarHotUpdateAsync(GameId gameId, string installPath, CancellationToken cancellation)
    {
        if (GenshinHotUpdateService.IsSupported(gameId.GameBiz))
        {
            return await StartOrContinueTaskAsync(GameInstallOperation.HotUpdate, gameId, installPath, null, AudioLanguage.None, cancellation);
        }
        else
        {
            throw new NotSupportedException($"Hot update operation is not support for ({gameId})");
        }
    }


    public async Task<GameInstallProgress?> UpdateCutsceneAsync(GameId gameId, string installPath, List<string> blockList, CancellationToken cancellation)
    {
        if (GenshinHotUpdateService.IsSupported(gameId.GameBiz))
        {
            return await StartOrContinueTaskAsync(GameInstallOperation.UpdateCutscene, gameId, installPath, null, AudioLanguage.None, cancellation, blockList);
        }
        else
        {
            throw new NotSupportedException($"Update cutscene operation is not support for ({gameId})");
        }
    }


    private async Task<GameInstallProgress?> StartOrContinueTaskAsync(GameInstallOperation operation, GameId gameId, string installPath, string? categoryScenario, AudioLanguage audioLanguage, CancellationToken cancellation, List<string>? blockList = null, Action? onStarted = null)
    {
        GameInstallIdentity.ValidateTask(gameId, operation);
        using var change = BeginTaskChange(gameId);
        await EnsureGameStoppedAsync(gameId, operation, installPath, cancellation);
        LauncherConfig? launcher;
        if (gameId.GameBiz.IsHypergryph())
        {
            launcher = LauncherConfigModel.Hypergryph.ToLauncherConfig();
        }
        else
        {
            launcher = _hoYoPlayService.GetLauncherConfig(gameId);
        }
        if (launcher is null)
        {
            throw new ArgumentNullException($"LauncherConfig of game ({gameId}) is null");
        }
        var request = new GameInstallRequestDTO
        {
            GameId = new GameIdDTO
            {
                GameBiz = gameId.GameBiz,
                GameId = gameId.Id,
                LauncherId = launcher.Id,
                Channel = launcher.Channel,
                SubChannel = launcher.SubChannel,
                Region = (int)launcher.Region,
                IsBeta = launcher.IsBeta,
            },
            InstallPath = installPath,
            Operation = (int)operation,
            CategoryScenario = categoryScenario,
            AudioLanguage = (int)audioLanguage,
            Passport = launcher.IsBeta ? ToPassportDTO(_hoYoPlayService.PassportUserInfo) : null,
        };
        if (blockList?.Count > 0)
        {
            request.CutsceneBlockList.AddRange(blockList);
        }
        if (await RpcService.EnsureRpcServerRunningAsync())
        {
            _logger.LogInformation("""
                Start game install task: 
                Operation: {operation}
                GameId: {gameId} {gameBiz}
                InstallPath: {installPath}
                AudioLanguage: {audioLanguage}
                """, operation, gameId.Id, gameId.GameBiz, installPath, audioLanguage);
            int limit = (int)Math.Clamp(AppConfig.SpeedLimitKBPerSecond * 1024L, 0, int.MaxValue);
            await _gameInstallerClient.SetRateLimiterAsync(new RateLimiterMessage { Enable = limit > 0, BytesPerSecond = limit }, cancellationToken: cancellation);
            var created = await _gameInstallerClient.CreateContextAsync(request, cancellationToken: cancellation);
            var prepared = AddOrUpdateTask(created);
            request.Generation = created.Generation;
            try
            {
                await EnsureGameStoppedAsync(gameId, operation, installPath, cancellation);
            }
            catch
            {
                if (prepared.State == RunnerState.Queue) await StopTaskCoreAsync(prepared);
                throw;
            }
            GameInstallProgressDTO dto;
            try
            {
                dto = await _gameInstallerClient.StartOrContinueTaskAsync(request, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: cancellation);
            }
            catch
            {
                StartUpdateTaskProgress();
                throw;
            }
            var task = AddOrUpdateTask(dto);
            StartUpdateTaskProgress();
            if (task.State is not (RunnerState.Stop or RunnerState.Error)) onStarted?.Invoke();
            return task;
        }
        else
        {
            _logger.LogInformation("RPC server is not running, can't start game install task ({GameBiz}, {Operation}).", gameId.GameBiz, operation);
            return null;
        }
    }


    public async Task<GameInstallProgress> PauseTaskAsync(GameInstallProgress task)
    {
        if (RpcService.CheckRpcServerRunning())
        {
            await RpcService.EnsureRpcServerRunningAsync();
            _logger.LogInformation("Pause game install task: {gameId} {gameBiz}", task.GameId.Id, task.GameId.GameBiz);
            var dto = await _gameInstallerClient.PauseTaskAsync(ToRequestDTO(task), deadline: DateTime.UtcNow.AddSeconds(3));
            task = AddOrUpdateTask(dto);
            StartUpdateTaskProgress();
        }
        else
        {
            lock (_progressLock)
            {
                MarkTaskStoppedLocallyLocked(task);
            }
        }
        return task;
    }


    public async Task<GameInstallProgress> ContinueTaskAsync(GameInstallProgress task)
    {
        GameInstallIdentity.ValidateTask(task.GameId, task.Operation);
        using var change = BeginTaskChange(task.GameId);
        await EnsureGameStoppedAsync(task.GameId, task.Operation, task.InstallPath, CancellationToken.None);
        if (await RpcService.EnsureRpcServerRunningAsync())
        {
            _logger.LogInformation("Continue game install task: {gameId} {gameBiz}", task.GameId.Id, task.GameId.GameBiz);
            var dto = await _gameInstallerClient.StartOrContinueTaskAsync(ToRequestDTO(task), deadline: DateTime.UtcNow.AddSeconds(3));
            task = AddOrUpdateTask(dto);
            StartUpdateTaskProgress();
        }
        else
        {
            lock (_progressLock)
            {
                task.State = RunnerState.Error;
                task.ErrorMessage = Lang.GachaLogPage_OperationCanceled;
                task.NetworkDownloadSpeed = 0;
                task.RemainTimeSeconds = 0;
            }
        }
        return task;
    }


    public async Task<GameInstallProgress> StopTaskAsync(GameInstallProgress task)
    {
        using var change = BeginTaskChange(task.GameId);
        return await StopTaskCoreAsync(task);
    }


    private async Task<GameInstallProgress> StopTaskCoreAsync(GameInstallProgress task)
    {
        if (RpcService.CheckRpcServerRunning())
        {
            await RpcService.EnsureRpcServerRunningAsync();
            _logger.LogInformation("Stop game install task: {gameId} {gameBiz}", task.GameId.Id, task.GameId.GameBiz);
            var dto = await _gameInstallerClient.StopTaskAsync(ToRequestDTO(task));
            task = AddOrUpdateTask(dto);
            StartUpdateTaskProgress();
        }
        else
        {
            lock (_progressLock)
            {
                MarkTaskStoppedLocallyLocked(task);
            }
        }
        return task;
    }


    public async Task<bool> StartUninstallAsync(GameId gameId, string installPath, CancellationToken cancellation = default)
    {
        GameInstallIdentity.ValidateUninstall(gameId);
        using var change = BeginTaskChange(gameId);
        bool external = gameId.GameBiz.IsHypergryph();
        cancellation.ThrowIfCancellationRequested();
        if (!GameLauncherService.TryAcquireUninstallScope(gameId, out IDisposable? uninstallScope))
        {
            throw new InvalidOperationException(GameLauncherService.IsUninstalling(gameId)
                ? $"Game ({gameId}) is currently uninstalling."
                : Lang.LauncherPage_GameIsRunning);
        }
        bool uninstalled = false;
        try
        {
            string? exeName = GameLauncherService.GetGameExeName(gameId.GameBiz);
            if (string.IsNullOrWhiteSpace(exeName) && !external && GameId.IsSupportedHoYoPlayGameId(gameId))
            {
                try
                {
                    exeName = (await _hoYoPlayService.GetGameConfigAsync(gameId, CancellationToken.None))?.ExeFileName;
                }
                catch { }
            }
            if (await GameLauncherService.HasBlockingGameProcessCoreAsync(exeName, installPath, CancellationToken.None))
            {
                throw new InvalidOperationException(Lang.LauncherPage_GameIsRunning);
            }
            if (await RpcService.EnsureRpcServerRunningAsync())
            {
                _logger.LogInformation("""
                    Start uninstall game:
                    GameId: {gameId}
                    InstallPath: {installPath}
                    """, gameId, installPath);
                var request = new UninstallGameRequestDTO
                {
                    GameId = new GameIdDTO { GameBiz = gameId.GameBiz, GameId = gameId.Id },
                    InstallPath = installPath,
                };
                if (!external)
                {
                    string? relativePath = ScreenshotFolderResolver.GetKnownInGameScreenshotRelativePath(gameId.GameBiz);
                    if (relativePath is null && GameId.IsSupportedHoYoPlayGameId(gameId))
                    {
                        var config = await _hoYoPlayService.GetGameConfigAsync(gameId, CancellationToken.None);
                        relativePath = config?.GameScreenshotDir;
                        exeName ??= config?.ExeFileName;
                    }
                    if (!string.IsNullOrWhiteSpace(relativePath))
                    {
                        request.ScreenshotPath = Path.GetFullPath(Path.Combine(installPath, relativePath));
                        string? folder = AppConfig.ScreenshotFolder;
                        if (!Directory.Exists(folder) && !string.IsNullOrWhiteSpace(AppConfig.UserDataFolder))
                        {
                            folder = Path.Combine(AppConfig.UserDataFolder, "Screenshots");
                        }
                        if (!string.IsNullOrWhiteSpace(folder))
                        {
                            request.ScreenshotBackupPath = Path.Combine(folder, ScreenshotFolderResolver.GetBackupFolderName(gameId.GameBiz, exeName));
                        }
                    }
                }
                var response = await _gameInstallerClient.UninstallGameAsync(request, cancellationToken: CancellationToken.None);
                if (response.Success)
                {
                    lock (_progressLock)
                    {
                        if (_tasks.TryRemove(gameId, out GameInstallProgress? removed))
                        {
                            removed.State = RunnerState.Stop;
                            removed.NetworkDownloadSpeed = 0;
                            removed.RemainTimeSeconds = 0;
                            RecordCompletedTaskLocked(gameId, removed);
                        }
                    }
                    GameEntryService.RemoveInstallDirectory(gameId, installPath);
                    uninstalled = true;
                    return true;
                }
                else
                {
                    if (_tasks.ContainsKey(gameId))
                    {
                        StartUpdateTaskProgress();
                    }
                    throw new Exception(response.ErrorMessage);
                }
            }
            else
            {
                return false;
            }
        }
        catch when (!uninstalled)
        {
            if (_tasks.ContainsKey(gameId))
            {
                StartUpdateTaskProgress();
            }
            throw;
        }
        finally
        {
            uninstallScope?.Dispose();
            if (uninstalled)
            {
                WeakReferenceMessenger.Default.Send(new GameInstallPathChangedMessage());
            }
        }
    }


}
