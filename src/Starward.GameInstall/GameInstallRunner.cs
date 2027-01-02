using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.GameInstall.HotUpdate;
using Starward.GameInstall.Model;
using Starward.GameInstall.Service;
using Starward.GameInstall.Step;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Vanara.PInvoke;

namespace Starward.GameInstall;

public class GameInstallRunner
{

    private readonly ILogger<GameInstallRunner> _logger;

    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ConcurrentDictionary<GameId, GameLifecycleSlot> _slots = new(GameInstallIdentity.Comparer);

    private volatile bool _stopping;

    private static long _generation = Stopwatch.GetTimestamp();



    public GameInstallRunner(ILogger<GameInstallRunner> logger, IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;

    }


    public async Task ShutdownAsync()
    {
        _stopping = true;
        List<Task> pending = [];
        foreach (var slot in _slots.Values)
        {
            lock (slot.Sync)
            {
                slot.PrepareCancel?.Cancel();
                slot.RunningCancel?.Cancel();
                slot.PendingStartContext = null;
                slot.PendingStartToken = 0;
                if (slot.PrepareTask is { } preparing) pending.Add(preparing);
                if (slot.RunningTask is { } running) pending.Add(running);
            }
        }
        await Task.WhenAll(pending.Select(AwaitTaskExitAsync)).ConfigureAwait(false);
        foreach (var slot in _slots.Values)
        {
            lock (slot.Sync)
            {
                slot.ActiveContext?.DisposeServiceScope();
                slot.ActiveContext = null;
            }
        }
    }


    private void ThrowIfStopping()
    {
        if (_stopping) throw new InvalidOperationException("The installer is shutting down.");
    }


    private GameLifecycleSlot GetSlot(GameId gameId)
    {
        return _slots.GetOrAdd(gameId, static _ => new GameLifecycleSlot());
    }


    private GameLifecycleSlot GetTaskSlot(GameInstallRequest request)
    {
        GameInstallIdentity.ValidateTask(request.GameId, request.Operation);
        return GetSlot(request.GameId);
    }


    /// <summary>
    /// 获取限速
    /// </summary>
    /// <returns></returns>
    public (bool Enable, int BytePerSecond) GetRateLimiter()
    {
        return (RateLimiter.EnableLimit, RateLimiter.BytesPerSecond);
    }


    /// <summary>
    /// 设置限速
    /// </summary>
    /// <param name="enable"></param>
    /// <param name="bytesPerSecond"></param>
    /// <returns></returns>
    public int SetRateLimiter(bool enable, int bytesPerSecond)
    {
        return RateLimiter.SetLimit(enable ? bytesPerSecond : 0);
    }


    /// <summary>
    /// 创建任务
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    public async Task<GameInstallProgress> CreateContextAsync(GameInstallRequest request, CancellationToken cancellation = default)
    {
        GameLifecycleSlot slot = GetTaskSlot(request);
        var externalProvider = HypergryphGameId.FromGameBiz(request.GameId.GameBiz);
        string normalizedInstallPath = Path.GetFullPath(request.InstallPath);

        CancellationHandle prepareCancel;
        TaskCompletionSource prepareCompletion;
        long prepareVersion;

        while (true)
        {
            cancellation.ThrowIfCancellationRequested();

            Task? waitTask = null;

            lock (slot.Sync)
            {
                slot.ReleaseCompletedExecution();
                ThrowIfStopping();
                if (slot.IsUninstalling)
                {
                    throw new InvalidOperationException($"Game ({request.GameId}) is currently uninstalling.");
                }

                GameInstallOperation activeOperation = slot.PrepareTask is not null
                    ? slot.PreparingOperation
                    : slot.ActiveContext is { State: RunnerState.Queue or RunnerState.Running or RunnerState.Paused } active
                        ? active.Operation : GameInstallOperation.None;
                if (activeOperation != GameInstallOperation.None
                    && (activeOperation == GameInstallOperation.PreMerge) != (request.Operation == GameInstallOperation.PreMerge))
                {
                    throw new InvalidOperationException($"Stop the active {activeOperation} task for {request.GameId} before starting {request.Operation}.");
                }

                if (slot.PrepareTask is not null)
                {
                    slot.PrepareCancel!.Cancel();
                    waitTask = slot.PrepareTask;
                }
                else if (slot.ActiveContext is GameInstallContext existing)
                {
                    if (existing.State is not (RunnerState.Finish or RunnerState.Stop)
                        && existing.Operation == request.Operation
                        && existing.LauncherConfig == request.LauncherConfig
                        && (!existing.LauncherConfig.IsBeta || existing.PassportUserInfo?.Aid == request.PassportUserInfo?.Aid)
                        && (string.IsNullOrWhiteSpace(request.CategoryScenario) || existing.CategoryScenario == request.CategoryScenario)
                        && (request.AudioLanguage == AudioLanguage.None || existing.AudioLanguage == request.AudioLanguage)
                        && existing.MergeMode == request.MergeMode
                        && (request.Operation != GameInstallOperation.UpdateCutscene
                            || (existing.CutsceneBlockList ?? []).SequenceEqual(request.CutsceneBlockList ?? []))
                        && string.Equals(existing.InstallPath, normalizedInstallPath, StringComparison.OrdinalIgnoreCase))
                    {
                        return GameInstallProgress.FromContext(existing);
                    }

                    // 操作不一样，则取消上次任务
                    _logger.LogInformation("Task state is {state} or operation changed from {previousOperation} to {newOperation}, cancel the previous task, GameBiz: {game_biz}", existing.State, existing.Operation, request.Operation, existing.GameId.GameBiz);
                    if (existing.State is not RunnerState.Finish)
                    {
                        existing.State = RunnerState.Stop;
                    }
                    ArchiveTerminalContextLocked(slot, existing);
                    slot.PendingStartContext = null;
                    slot.PendingStartToken = 0;
                    slot.ActiveContext = null;

                    if (ReferenceEquals(slot.RunningContext, existing) && slot.RunningTask is not null)
                    {
                        slot.RunningCancel!.Cancel();
                        waitTask = slot.RunningTask;
                    }
                    else
                    {
                        existing.DisposeServiceScope();
                    }
                }
                else if (slot.RunningTask is not null)
                {
                    slot.RunningCancel!.Cancel();
                    waitTask = slot.RunningTask;
                }
                else
                {
                    prepareVersion = ++slot.PrepareVersion;
                    prepareCancel = new CancellationHandle(CancellationTokenSource.CreateLinkedTokenSource(cancellation));
                    prepareCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    slot.PreparingOperation = request.Operation;
                    slot.PrepareCancel = prepareCancel;
                    slot.PrepareTask = prepareCompletion.Task;
                    break;
                }
            }

            if (waitTask is not null)
            {
                await waitTask.WaitAsync(cancellation).ConfigureAwait(false);
            }
        }

        GameInstallContext? preparedContext = null;
        try
        {
            preparedContext = await PrepareContextAsync(request, externalProvider, slot, prepareVersion, prepareCancel.Token).ConfigureAwait(false);

            lock (slot.Sync)
            {
                ThrowIfStopping();
                if (slot.IsUninstalling)
                {
                    throw new InvalidOperationException($"Game ({request.GameId}) is currently uninstalling.");
                }
                prepareCancel.Token.ThrowIfCancellationRequested();
                if (slot.PrepareVersion != prepareVersion)
                {
                    throw new OperationCanceledException(prepareCancel.Token);
                }

                _logger.LogInformation("Create game install task, GameBiz: {game_biz}, Operation: {operation}, path: {path}", preparedContext.GameId.GameBiz, preparedContext.Operation, preparedContext.InstallPath);
                preparedContext.Generation = Interlocked.Increment(ref _generation);
                preparedContext.State = RunnerState.Queue;
                slot.LastTerminalProgress = null;
                slot.ActiveContext = preparedContext;
                GameInstallProgress progress = GameInstallProgress.FromContext(preparedContext);
                preparedContext = null;
                return progress;
            }
        }
        finally
        {
            try
            {
                preparedContext?.DisposeServiceScope();
            }
            finally
            {
                try
                {
                    await prepareCancel.DisposeAsync().ConfigureAwait(false);
                }
                finally
                {
                    lock (slot.Sync)
                    {
                        slot.PreparingOperation = GameInstallOperation.None;
                        slot.PrepareTask = null;
                        slot.PrepareCancel = null;
                        prepareCompletion.SetResult();
                    }
                }
            }
        }
    }


    /// <summary>
    /// 开始或继续任务
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    public GameInstallProgress StartOrContinueTask(GameInstallRequest request)
    {
        GameLifecycleSlot slot = GetTaskSlot(request);

        lock (slot.Sync)
        {
            slot.ReleaseCompletedExecution();
            ThrowIfStopping();
            if (slot.IsUninstalling)
            {
                throw new InvalidOperationException($"Game ({request.GameId}) is currently uninstalling.");
            }

            if (slot.ActiveContext is not GameInstallContext context || context.Generation != request.Generation)
            {
                if (slot.ActiveContext is null && slot.LastTerminalProgress is GameInstallProgress terminal && terminal.Generation == request.Generation)
                {
                    return terminal;
                }
                return GetStoppedProgress(request);
            }

            if (context.State is RunnerState.Running or RunnerState.Stop or RunnerState.Finish)
            {
                return GameInstallProgress.FromContext(context);
            }

            if (context.LauncherConfig.IsBeta)
            {
                if (context.PassportUserInfo?.Aid != request.PassportUserInfo?.Aid)
                {
                    throw new InvalidOperationException("The beta account has changed. Start a new task.");
                }
                context.PassportUserInfo = request.PassportUserInfo;
            }
            context.State = RunnerState.Running;
            context.Step = RunnerStep.Pending;
            context.ErrorMessage = null;

            if (slot.RunningTask is null)
            {
                StartExecutionLocked(slot, context);
            }
            else
            {
                Task priorTask = slot.RunningTask;
                long pendingToken = ++slot.PendingStartSequence;
                slot.PendingStartContext = context;
                slot.PendingStartToken = pendingToken;
                _ = Task.Run(() => ContinueAfterPriorExitAsync(slot, context, priorTask, pendingToken));
            }

            return GameInstallProgress.FromContext(context);
        }
    }


    /// <summary>
    /// 暂停任务
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    public GameInstallProgress PauseTask(GameInstallRequest request)
    {
        GameLifecycleSlot slot = GetTaskSlot(request);
        GameInstallProgress progress;

        lock (slot.Sync)
        {
            slot.ReleaseCompletedExecution();
            if (slot.ActiveContext is GameInstallContext context && context.Generation == request.Generation)
            {
                if (context.State is RunnerState.Stop or RunnerState.Finish)
                {
                    return GameInstallProgress.FromContext(context);
                }

                _logger.LogInformation("Pause game install task, GameBiz: {game_biz}, Operation: {operation}", context.GameId.GameBiz, context.Operation);
                context.RefreshSpeed();
                context.State = RunnerState.Paused;
                slot.PendingStartContext = null;
                slot.PendingStartToken = 0;

                if (ReferenceEquals(slot.RunningContext, context))
                {
                    slot.RunningCancel?.Cancel();
                }

                progress = GameInstallProgress.FromContext(context);
            }
            else if (slot.ActiveContext is null && slot.LastTerminalProgress is GameInstallProgress terminal && terminal.Generation == request.Generation)
            {
                progress = terminal;
            }
            else
            {
                progress = GetStoppedProgress(request);
            }
        }

        return progress;
    }


    /// <summary>
    /// 停止任务
    /// </summary>
    /// <param name="request"></param>
    /// <returns></returns>
    public GameInstallProgress StopTask(GameInstallRequest request) => StopTask(request, out _);


    public async Task<GameInstallProgress> StopTaskAsync(GameInstallRequest request)
    {
        GameInstallProgress progress = StopTask(request, out Task? running);
        if (running is not null)
        {
            await running.ConfigureAwait(false);
        }
        return progress;
    }


    private GameInstallProgress StopTask(GameInstallRequest request, out Task? running)
    {
        running = null;
        GameLifecycleSlot slot = GetTaskSlot(request);
        GameInstallProgress progress;

        lock (slot.Sync)
        {
            slot.ReleaseCompletedExecution();
            if (slot.ActiveContext is GameInstallContext context && context.Generation == request.Generation)
            {
                slot.PendingStartContext = null;
                slot.PendingStartToken = 0;
                _logger.LogInformation("Stop game install task, GameBiz: {game_biz}, Operation: {operation}", context.GameId.GameBiz, context.Operation);
                context.RefreshSpeed();
                if (context.State is not RunnerState.Finish)
                {
                    context.State = RunnerState.Stop;
                }
                progress = GameInstallProgress.FromContext(context);

                if (ReferenceEquals(slot.RunningContext, context) && slot.RunningTask is not null)
                {
                    running = slot.RunningTask;
                    slot.RunningCancel?.Cancel();
                }
                else
                {
                    ArchiveTerminalContextLocked(slot, context);
                    slot.ActiveContext = null;
                    context.DisposeServiceScope();
                }
            }
            else if (slot.ActiveContext is null && slot.LastTerminalProgress is GameInstallProgress terminal && terminal.Generation == request.Generation)
            {
                progress = terminal;
            }
            else
            {
                progress = GetStoppedProgress(request);
            }
        }

        return progress;
    }


    private static GameInstallProgress GetStoppedProgress(GameInstallRequest request)
    {
        GameInstallContext context = request.ToContext();
        context.State = RunnerState.Stop;
        return GameInstallProgress.FromContext(context);
    }


    private async Task<GameInstallContext> PrepareContextAsync(GameInstallRequest request, HypergryphGameId? externalProvider, GameLifecycleSlot slot, long prepareVersion, CancellationToken cancellation = default)
    {
        IServiceScope serviceScope = _scopeFactory.CreateScope();
        GameInstallContext? context = null;
        try
        {
            context = request.ToContext();
            context.ServiceScope = serviceScope;
            context.DirectoryLease = GameDirectory.BeginWrite(context.InstallPath,
                allowLaunch: context.Operation is GameInstallOperation.Predownload or GameInstallOperation.PreMerge);

            GameConfigIni config = await GameConfigService.GetGameConfigIniAsync(context.InstallPath, cancellation).ConfigureAwait(false) ?? new();
            config.GameBiz = context.GameId.GameBiz;
            context.ConfigIni = config;
            if (externalProvider is not null)
            {
                config.Channel = externalProvider.Channel;
                config.SubChannel = externalProvider.SubChannel;
                context.ExternalProvider = externalProvider;
            }
            else
            {
                HoYoPlayService hoYoPlayService = serviceScope.ServiceProvider.GetRequiredService<HoYoPlayService>();
                if (context.LauncherConfig.IsBeta)
                {
                    context.PassportUserInfo = request.PassportUserInfo;
                    hoYoPlayService.PassportUserInfo = context.PassportUserInfo;
                }
                config.Channel = context.LauncherConfig.Channel;
                config.SubChannel = context.LauncherConfig.SubChannel;

                await hoYoPlayService.GetGameInfosAsync(context.LauncherConfig, cancellation).ConfigureAwait(false);
                context.GameConfig = (await hoYoPlayService.GetGameConfigAsync(context.GameId, cancellation).ConfigureAwait(false)).EnsureNotNull(context.GameId);
                if (context.GameConfig.DefaultDownloadMode is DownloadMode.DOWNLOAD_MODE_CHUNK)
                {
                    GameBranch branch = (await hoYoPlayService.GetGameBranchAsync(context.GameId, cancellation).ConfigureAwait(false)).EnsureNotNull(context.GameId);
                    (await hoYoPlayService.GetGameSophonChunkBuildAsync(context.GameId, branch.Main, null, cancellation).ConfigureAwait(false)).EnsureNotNull(context.GameId);
                }
                else
                {
                    (await hoYoPlayService.GetGamePackageAsync(context.GameId, cancellation).ConfigureAwait(false)).EnsureNotNull(context.GameId);
                }
                var gameConfigService = serviceScope.ServiceProvider.GetRequiredService<GameConfigService>();
                if (context.AudioLanguage is Core.AudioLanguage.None)
                {
                    context.AudioLanguage = await gameConfigService.GetAudioLanguageAsync(context.GameId, context.InstallPath, cancellation).ConfigureAwait(false);
                }
                if (string.IsNullOrWhiteSpace(request.CategoryScenario))
                {
                    context.CategoryScenario = await gameConfigService.GetCategoryScenarioAsync(context.GameId, context.InstallPath, cancellation).ConfigureAwait(false);
                }
            }

            lock (slot.Sync)
            {
                ThrowIfStopping();
                if (slot.IsUninstalling)
                {
                    throw new InvalidOperationException($"Game ({request.GameId}) is currently uninstalling.");
                }
                cancellation.ThrowIfCancellationRequested();
                if (slot.PrepareVersion != prepareVersion)
                {
                    throw new OperationCanceledException(cancellation);
                }
                Directory.CreateDirectory(context.InstallPath);
            }
            bool isHdd = Helper.IsDeviceSeekPenalty(context.InstallPath) ?? false;
            int cpuCount = Environment.ProcessorCount;
            context.IsHddStorage = isHdd;
            context.DownloadParallelism = isHdd ? 2 : cpuCount;
            context.PatchParallelism = isHdd ? 1 : cpuCount;
            _logger.LogInformation("Storage type: {storageType}, download parallelism: {downloadParallelism}, patch parallelism: {patchParallelism}.", isHdd ? "HDD" : "SSD or unknown", context.DownloadParallelism, context.PatchParallelism);
            return context;
        }
        catch
        {
            if (context is not null)
            {
                context.DisposeServiceScope();
            }
            else
            {
                serviceScope.Dispose();
            }
            throw;
        }
    }


    private void StartExecutionLocked(GameLifecycleSlot slot, GameInstallContext context)
    {
        if (context.LauncherConfig.IsBeta)
        {
            context.ServiceScope.ServiceProvider.GetRequiredService<HoYoPlayService>().PassportUserInfo = context.PassportUserInfo;
        }
        CancellationHandle runCancel = new(new CancellationTokenSource());
        slot.RunningContext = context;
        slot.RunningCancel = runCancel;
        slot.PendingStartContext = null;
        slot.PendingStartToken = 0;
        slot.RunningTask = Task.Run(() => ExecuteContextAsync(slot, context, runCancel));
    }


    private async Task ContinueAfterPriorExitAsync(GameLifecycleSlot slot, GameInstallContext context, Task priorTask, long pendingToken)
    {
        try
        {
            await priorTask.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (context.ExternalProvider is not null)
            {
                _logger.LogError("Game install execution cleanup failed. Error: {error}", Helper.FormatSafeExceptionSummary(ex));
            }
            else
            {
                _logger.LogError(ex, "Game install execution cleanup failed.");
            }
            lock (slot.Sync)
            {
                if (slot.PendingStartToken == pendingToken)
                {
                    slot.PendingStartContext = null;
                    slot.PendingStartToken = 0;
                    context.State = RunnerState.Error;
                    context.ErrorMessage = context.ExternalProvider is not null ? Helper.SanitizeText(ex.Message) : ex.Message;
                }
            }
            return;
        }

        lock (slot.Sync)
        {
            slot.ReleaseCompletedExecution();
            if (slot.PendingStartToken != pendingToken)
            {
                return;
            }
            slot.PendingStartContext = null;
            slot.PendingStartToken = 0;

            if (_stopping || slot.IsUninstalling
                || !ReferenceEquals(slot.ActiveContext, context)
                || context.State != RunnerState.Running
                || slot.RunningTask is not null)
            {
                return;
            }

            StartExecutionLocked(slot, context);
        }
    }


    private async Task ExecuteContextAsync(GameLifecycleSlot slot, GameInstallContext context, CancellationHandle runCancel)
    {
        using IDisposable? scope = _logger.BeginScope(new Dictionary<string, object?> { ["ExtraContext"] = $"[GameBiz={context.GameId.GameBiz}, Operation={context.Operation}]" });
        try
        {
            CancellationToken cancellation = runCancel.Token;
            lock (slot.Sync)
            {
                cancellation.ThrowIfCancellationRequested();
                context.Step = RunnerStep.Pending;
                context.CurrentStep = 0;
                context.ExternalPackageCommitted = false;
            }

            _logger.LogInformation("GameInstallTask started.");
            if (context.ExternalProvider is HypergryphGameId provider)
            {
                await PrepareExternalPackageAsync(context, provider, cancellation).ConfigureAwait(false);
                context.StepList = null;
            }
            await PrepareContextStepsAsync(context, cancellation).ConfigureAwait(false);
            List<StepBase> steps = context.StepList ?? throw new InvalidOperationException("Installation steps were not prepared.");

            foreach (StepBase step in steps)
            {
                cancellation.ThrowIfCancellationRequested();
                context.CurrentStep++;
                await step.ExecuteAsync(cancellation).ConfigureAwait(false);
            }

            lock (slot.Sync)
            {
                if (!cancellation.IsCancellationRequested || (context.ExternalPackageCommitted && context.State is not RunnerState.Stop))
                {
                    slot.PendingStartContext = null;
                    slot.PendingStartToken = 0;
                    context.State = RunnerState.Finish;
                    ArchiveTerminalContextLocked(slot, context);
                    _logger.LogInformation("GameInstallTask finished.");
                }
            }
        }
        catch (GameFileRollbackException ex)
        {
            bool handoff;
            lock (slot.Sync)
            {
                handoff = context.State == RunnerState.Stop || !ReferenceEquals(slot.ActiveContext, context);
                slot.PendingStartContext = null;
                slot.PendingStartToken = 0;
                context.State = RunnerState.Error;
                context.ErrorMessage = ex.Message;
                if (handoff)
                {
                    slot.LastTerminalProgress = null;
                    slot.ActiveContext = context;
                }
            }
            _logger.LogError(ex, "Game file rollback failed.");
            // 暂停期间不能自动重试，停止、替换和卸载的等待方也必须收到恢复错误。
            if (handoff) throw;
        }
        catch (OperationCanceledException) when (runCancel.Token.IsCancellationRequested)
        {
            bool preservedFinish = false;
            lock (slot.Sync)
            {
                if (context.ExternalPackageCommitted && context.State is not RunnerState.Stop)
                {
                    slot.PendingStartContext = null;
                    slot.PendingStartToken = 0;
                    context.State = RunnerState.Finish;
                    ArchiveTerminalContextLocked(slot, context);
                    preservedFinish = true;
                }
            }
            if (preservedFinish)
            {
                _logger.LogWarning("GameInstallTask was canceled during post-commit cleanup; preserving committed Finish state.");
            }
            else
            {
                _logger.LogInformation("GameInstallTask canceled.");
            }
        }
        catch (Exception ex)
        {
            bool preservedFinish = false;
            lock (slot.Sync)
            {
                if (context.ExternalPackageCommitted && context.State is not RunnerState.Stop)
                {
                    slot.PendingStartContext = null;
                    slot.PendingStartToken = 0;
                    context.State = RunnerState.Finish;
                    ArchiveTerminalContextLocked(slot, context);
                    preservedFinish = true;
                }
                else if (!runCancel.Token.IsCancellationRequested)
                {
                    context.State = RunnerState.Error;
                    string message = ex is TaskCanceledException { InnerException: TimeoutException timeout } ? timeout.Message : ex.Message;
                    context.ErrorMessage = context.ExternalProvider is not null ? Helper.SanitizeText(message) : message;
                }
            }
            if (preservedFinish)
            {
                _logger.LogWarning("External package cleanup failed after version commit; preserving Finish state. Error: {error}", Helper.FormatSafeExceptionSummary(ex));
            }
            else if (context.ExternalProvider is not null)
            {
                _logger.LogError("GameInstallTask failed. Error: {error}", Helper.FormatSafeExceptionSummary(ex));
            }
            else
            {
                _logger.LogError(ex, "GameInstallTask failed.");
            }
        }
        finally
        {
            try
            {
                await runCancel.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                lock (slot.Sync)
                {
                    if (!ReferenceEquals(slot.ActiveContext, context))
                    {
                        context.DisposeServiceScope();
                    }
                    else if (context.State is RunnerState.Finish or RunnerState.Stop)
                    {
                        ArchiveTerminalContextLocked(slot, context);
                        slot.ActiveContext = null;
                        if (ReferenceEquals(slot.PendingStartContext, context))
                        {
                            slot.PendingStartContext = null;
                            slot.PendingStartToken = 0;
                        }
                        context.DisposeServiceScope();
                    }
                }
            }
        }
    }


    private static async Task PrepareExternalPackageAsync(GameInstallContext context, HypergryphGameId provider, CancellationToken cancellation)
    {
        GameConfigIni diskConfig = await GameConfigService.GetGameConfigIniAsync(context.InstallPath, cancellation).ConfigureAwait(false) ?? new();
        diskConfig.GameBiz = context.GameId.GameBiz;
        diskConfig.Channel = provider.Channel;
        diskConfig.SubChannel = provider.SubChannel;
        context.ConfigIni = diskConfig;

        string? localVersion = context.Operation is GameInstallOperation.Update ? diskConfig.GameVersion?.ToString() : null;
        var client = context.ServiceScope.ServiceProvider.GetRequiredService<HypergryphClient>();
        var metadata = await client.GetLatestGameAsync(provider, localVersion, cancellation).ConfigureAwait(false);
        if (!Version.TryParse(metadata.Version, out Version? latestVersion))
        {
            throw new InvalidDataException($"Invalid latest game version for {provider.GameBiz}.");
        }
        var package = HypergryphGamePackageConverter.ToGamePackage(metadata, context.GameId, localVersion);
        var selected = localVersion is null ? package.Main.Major! : package.Main.Patches.FirstOrDefault() ?? package.Main.Major!;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in selected.GamePackages)
        {
            string name = UrlFileName.GetFromUrlPath(file.Url);
            string tempName = PackageStepBase.GetExternalTempPackageFileName(name, file.Size, file.MD5);
            if (string.IsNullOrWhiteSpace(name) || name.EndsWith('.') || name.EndsWith(' ')
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !names.Add(name) || !names.Add(name + ".tmp") || !names.Add(tempName))
            {
                throw new InvalidDataException($"Invalid or duplicate fragment file name for {provider.GameBiz}.");
            }
        }
        context.ExternalPackage = selected;
        context.ExternalTargetVersion = latestVersion;
    }


    private async Task PrepareContextStepsAsync(GameInstallContext context, CancellationToken cancellation = default)
    {
        if (context.StepList is not null)
        {
            return;
        }
        List<StepBase> steps = new();
        if (context.Operation is GameInstallOperation.PreMerge)
        {
            steps.Add(new PreMergeStep(context, context.ServiceScope.ServiceProvider));
            await steps[0].PrepareAsync(cancellation).ConfigureAwait(false);
            context.StepList = steps.Where(x => !x.SkipStep).ToList();
            context.TotalStep = context.StepList.Count;
            return;
        }
        if (context.ExternalPackage is not null)
        {
            steps.Add(new PackageInstallStep(context, context.ServiceScope.ServiceProvider));
        }
        else
        {
            bool chunkMode = context.GameConfig.DefaultDownloadMode is DownloadMode.DOWNLOAD_MODE_CHUNK;

            steps.Add(new PrepareStep(context, context.ServiceScope.ServiceProvider));
            if (context.GameId.GameBiz.Game is GameBiz.hk4e && context.Operation is GameInstallOperation.HotUpdate)
            {
                steps.Add(new GenshinHotUpdateStep(context, context.ServiceScope.ServiceProvider));
            }
            else if (context.GameId.GameBiz.Game is GameBiz.hk4e && context.Operation is GameInstallOperation.UpdateCutscene)
            {
                steps.Add(new CutsceneManageStep(context, context.ServiceScope.ServiceProvider));
            }
            else
            {
                if (context.Operation is GameInstallOperation.Install)
                {
                    if (chunkMode)
                    {
                        steps.Add(new ChunkInstallStep(context, context.ServiceScope.ServiceProvider));
                    }
                    else
                    {
                        steps.Add(new PackageInstallStep(context, context.ServiceScope.ServiceProvider));
                    }
                }
                else if (context.Operation is GameInstallOperation.Predownload)
                {
                    if (chunkMode)
                    {
                        steps.Add(new ChunkPredownloadStep(context, context.ServiceScope.ServiceProvider));
                    }
                    else
                    {
                        steps.Add(new PackagePredownloadStep(context, context.ServiceScope.ServiceProvider));
                    }
                }
                else if (context.Operation is GameInstallOperation.Update)
                {
                    if (chunkMode)
                    {
                        steps.Add(new ChunkUpdateStep(context, context.ServiceScope.ServiceProvider));
                        steps.Add(new ChunkRepairStep(context, context.ServiceScope.ServiceProvider));
                    }
                    else
                    {
                        steps.Add(new PackageUpdateStep(context, context.ServiceScope.ServiceProvider));
                        steps.Add(new PackageRepairStep(context, context.ServiceScope.ServiceProvider));
                    }
                }
                else if (context.Operation is GameInstallOperation.Repair)
                {
                    if (chunkMode)
                    {
                        steps.Add(new ChunkRepairStep(context, context.ServiceScope.ServiceProvider));
                    }
                    else
                    {
                        steps.Add(new PackageRepairStep(context, context.ServiceScope.ServiceProvider));
                    }
                }
                else
                {
                    _logger.LogWarning("Unsupported game install operation.");
                }
                if (context.Operation is not GameInstallOperation.Predownload)
                {
                    steps.Add(new WpfPackageStep(context, context.ServiceScope.ServiceProvider));
                    steps.Add(new GameChannelSdkStep(context, context.ServiceScope.ServiceProvider));
                    steps.Add(new PluginStep(context, context.ServiceScope.ServiceProvider));
                    steps.Add(new DeprecatedFileStep(context, context.ServiceScope.ServiceProvider));
                }
                steps.Add(new ConfigIniStep(context, context.ServiceScope.ServiceProvider));
            }
        }

        await Parallel.ForEachAsync(steps, cancellation, async (step, token) =>
        {
            await step.PrepareAsync(token).ConfigureAwait(false);
        }).ConfigureAwait(false);

        context.StepList = steps.Where(x => !x.SkipStep).ToList();
        context.TotalStep = context.StepList.Count;
    }


    public List<GameInstallProgressDTO> GetAllProgress()
    {
        List<GameInstallProgressDTO> list = new();
        foreach (GameLifecycleSlot slot in _slots.Values)
        {
            GameInstallProgressDTO? dto = null;

            lock (slot.Sync)
            {
                slot.ReleaseCompletedExecution();
                if (slot.ActiveContext is GameInstallContext context)
                {
                    // 清理期间仍可能回退失败，客户端一旦收到 Stop 就不再接受同代错误。
                    if (context.State is RunnerState.Stop or RunnerState.Finish
                        && ReferenceEquals(slot.RunningContext, context) && slot.RunningTask is not null) continue;
                    context.RefreshSpeed();
                    GameInstallProgress snapshot = GameInstallProgress.FromContext(context);
                    dto = snapshot.ToDTO();
                    if (context.State is RunnerState.Stop or RunnerState.Finish)
                    {
                        if (snapshot.Generation > 0
                            && (slot.LastTerminalProgress is null || snapshot.Generation >= slot.LastTerminalProgress.Generation))
                        {
                            slot.LastTerminalProgress = snapshot;
                        }
                        slot.ActiveContext = null;
                        if (ReferenceEquals(slot.PendingStartContext, context))
                        {
                            slot.PendingStartContext = null;
                            slot.PendingStartToken = 0;
                        }
                        context.DisposeServiceScope();
                    }
                }
                else if (!slot.IsUninstalling && slot.RunningTask is null && slot.LastTerminalProgress is GameInstallProgress terminal)
                {
                    dto = terminal.ToDTO();
                }
            }

            if (dto is not null)
            {
                list.Add(dto);
            }
        }
        return list;
    }


    private static void ArchiveTerminalContextLocked(GameLifecycleSlot slot, GameInstallContext context)
    {
        if (context.Generation > 0 && context.State is RunnerState.Finish or RunnerState.Stop)
        {
            context.RefreshSpeed();
            GameInstallProgress snapshot = GameInstallProgress.FromContext(context);
            if (slot.LastTerminalProgress is null || snapshot.Generation >= slot.LastTerminalProgress.Generation)
            {
                slot.LastTerminalProgress = snapshot;
            }
        }
    }


    public async Task<UninstallGameResponse> UninstallGameAsync(UninstallGameRequest request, CancellationToken cancellation = default)
    {
        GameInstallIdentity.ValidateUninstall(request.GameId);
        GameLifecycleSlot slot = GetSlot(request.GameId);
        bool uninstallRegistered = false;
        bool stoppedActiveTask = false;
        Task? prepareTask = null;
        Task? runningTask = null;
        try
        {
            string installPath = Path.GetFullPath(request.InstallPath);
            string? pathRoot = Path.GetPathRoot(installPath);
            if (!string.IsNullOrEmpty(pathRoot)
                && string.Equals(Path.TrimEndingDirectorySeparator(installPath), Path.TrimEndingDirectorySeparator(pathRoot), StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogError("Game folder is the root of drive.");
                throw new InvalidOperationException("Game folder is the root of drive.");
            }
            _logger.LogInformation("Start to uninstall game ({GameId}): {installPath}", request.GameId, installPath);

            cancellation.ThrowIfCancellationRequested();

            lock (slot.Sync)
            {
                ThrowIfStopping();
                if (slot.IsUninstalling)
                {
                    throw new InvalidOperationException($"Game ({request.GameId}) is currently uninstalling.");
                }

                slot.ReleaseCompletedExecution();
                slot.IsUninstalling = true;
                uninstallRegistered = true;

                slot.PrepareCancel?.Cancel();
                prepareTask = slot.PrepareTask;
                slot.RunningCancel?.Cancel();
                runningTask = slot.RunningTask;

                slot.PendingStartContext = null;
                slot.PendingStartToken = 0;

                if (slot.ActiveContext is GameInstallContext activeContext)
                {
                    if (activeContext.State is not RunnerState.Finish)
                    {
                        activeContext.State = RunnerState.Stop;
                    }
                    ArchiveTerminalContextLocked(slot, activeContext);
                    stoppedActiveTask = true;
                    slot.ActiveContext = null;

                    if (!(ReferenceEquals(slot.RunningContext, activeContext) && runningTask is not null))
                    {
                        activeContext.DisposeServiceScope();
                    }
                }

                if (slot.RunningContext is GameInstallContext runningContext)
                {
                    if (runningContext.State is not RunnerState.Finish)
                    {
                        runningContext.State = RunnerState.Stop;
                    }
                    ArchiveTerminalContextLocked(slot, runningContext);
                    stoppedActiveTask = true;
                }
            }

            if (prepareTask is not null)
            {
                await AwaitTaskExitAsync(prepareTask).ConfigureAwait(false);
                prepareTask = null;
            }
            if (runningTask is not null)
            {
                await runningTask.ConfigureAwait(false);
                runningTask = null;
            }
            lock (slot.Sync)
            {
                slot.ReleaseCompletedExecution();
            }

            cancellation.ThrowIfCancellationRequested();

            using var directoryLease = GameDirectory.BeginWrite(installPath);
            if (!Directory.Exists(installPath))
            {
                _logger.LogWarning("Game folder does not exist: {installPath}", installPath);
                HardLinkService.DeleteGameFolder(installPath);
                if (!stoppedActiveTask)
                {
                    lock (slot.Sync)
                    {
                        slot.LastTerminalProgress = null;
                    }
                }
                return new UninstallGameResponse { Success = true };
            }

            if (TryFindBlockingProcessInDirectory(installPath, cancellation) is string blockingProcess)
            {
                string message = $"Cannot uninstall game while process '{blockingProcess}' is running inside the install directory.";
                _logger.LogWarning("Abort uninstall ({GameId}): {message}", request.GameId, message);
                return new UninstallGameResponse { Success = false, ErrorMessage = message };
            }

            cancellation.ThrowIfCancellationRequested();
            if ((File.GetAttributes(installPath) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException($"Cannot uninstall through a directory link: {installPath}");
            }
            int backedUp = ScreenshotBackup.BeforeUninstall(installPath, request.ScreenshotPath, request.ScreenshotBackupPath, cancellation);
            _logger.LogInformation("Backed up {count} screenshots.", backedUp);
            cancellation.ThrowIfCancellationRequested();
            int deletedFiles = DeleteDirectoryCancelable(installPath, cancellation);
            _logger.LogInformation("Finished uninstall game ({GameId}): {installPath} ({count} files deleted).", request.GameId, installPath, deletedFiles);
            HardLinkService.DeleteGameFolder(installPath);
            if (!stoppedActiveTask)
            {
                lock (slot.Sync)
                {
                    slot.LastTerminalProgress = null;
                }
            }
            return new UninstallGameResponse { Success = true };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Uninstall game failed");
            return new UninstallGameResponse { Success = false, ErrorMessage = ex.Message };
        }
        finally
        {
            if (uninstallRegistered)
            {
                if (prepareTask is not null)
                {
                    await AwaitTaskExitAsync(prepareTask).ConfigureAwait(false);
                }
                if (runningTask is not null)
                {
                    await AwaitTaskExitAsync(runningTask).ConfigureAwait(false);
                }
                lock (slot.Sync)
                {
                    slot.ReleaseCompletedExecution();
                    slot.IsUninstalling = false;
                }
            }
        }
    }


    private static async Task AwaitTaskExitAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch
        {
            // Prior task logs its own failure; uninstall only waits for complete exit and scope disposal.
        }
    }


    private static int DeleteDirectoryCancelable(string rootDirectory, CancellationToken cancellation)
    {
        int deletedFiles = 0;
        foreach (FileSystemInfo entry in new DirectoryInfo(rootDirectory).EnumerateFileSystemInfos())
        {
            cancellation.ThrowIfCancellationRequested();
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                // 只移除链接本身，不能遍历或修改目标。
                entry.Delete();
            }
            else if (entry is DirectoryInfo directory)
            {
                deletedFiles += DeleteDirectoryCancelable(directory.FullName, cancellation);
            }
            else
            {
                entry.Attributes = FileAttributes.Normal;
                entry.Delete();
                deletedFiles++;
            }
        }

        cancellation.ThrowIfCancellationRequested();
        ClearDirectoryReadOnlyAttribute(rootDirectory);
        Directory.Delete(rootDirectory, false);
        return deletedFiles;
    }


    private static void ClearDirectoryReadOnlyAttribute(string directory)
    {
        FileAttributes attributes = File.GetAttributes(directory);
        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(directory, attributes & ~FileAttributes.ReadOnly);
        }
    }


    private static string? TryFindBlockingProcessInDirectory(string installPath, CancellationToken cancellation)
    {
        const int ERROR_INSUFFICIENT_BUFFER = 122;
        var inGameDirectory = GameDirectory.CreateFileMatcher(installPath);
        int currentProcessId = Environment.ProcessId;
        Process[] allProcesses = Process.GetProcesses();
        try
        {
            foreach (Process process in allProcesses)
            {
                cancellation.ThrowIfCancellationRequested();
                if (process.Id == currentProcessId || process.Id <= 4 || TryHasProcessExited(process))
                {
                    continue;
                }
                string? imagePath = TryGetProcessImagePath(process.Id, ERROR_INSUFFICIENT_BUFFER);
                if (string.IsNullOrWhiteSpace(imagePath))
                {
                    continue;
                }
                string fullImagePath;
                try
                {
                    fullImagePath = Path.GetFullPath(imagePath);
                }
                catch
                {
                    continue;
                }
                if (inGameDirectory(fullImagePath))
                {
                    return $"{Path.GetFileName(fullImagePath)} (PID {process.Id})";
                }
            }
            return null;
        }
        finally
        {
            foreach (Process process in allProcesses)
            {
                process.Dispose();
            }
        }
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


    private static string? TryGetProcessImagePath(int processId, int insufficientBufferError)
    {
        using Kernel32.SafeHPROCESS handle = Kernel32.OpenProcess(
            (uint)Kernel32.ProcessAccess.PROCESS_QUERY_LIMITED_INFORMATION,
            false,
            (uint)processId);
        if (handle.IsInvalid)
        {
            return null;
        }
        int capacity = 1024;
        while (capacity <= 32768)
        {
            StringBuilder buffer = new(capacity);
            uint size = (uint)buffer.Capacity;
            if (Kernel32.QueryFullProcessImageName(handle, Kernel32.PROCESS_NAME.PROCESS_NAME_WIN32, buffer, ref size))
            {
                return buffer.ToString();
            }
            if (Marshal.GetLastWin32Error() != insufficientBufferError)
            {
                return null;
            }
            capacity *= 2;
        }
        return null;
    }


    private sealed class GameLifecycleSlot
    {
        public object Sync { get; } = new();

        public bool IsUninstalling { get; set; }

        public long PrepareVersion { get; set; }

        public GameInstallOperation PreparingOperation { get; set; }

        public Task? PrepareTask { get; set; }

        public CancellationHandle? PrepareCancel { get; set; }

        public GameInstallContext? ActiveContext { get; set; }

        public GameInstallProgress? LastTerminalProgress { get; set; }

        public GameInstallContext? RunningContext { get; set; }

        public Task? RunningTask { get; set; }

        public CancellationHandle? RunningCancel { get; set; }

        public long PendingStartSequence { get; set; }

        public long PendingStartToken { get; set; }

        public GameInstallContext? PendingStartContext { get; set; }

        public void ReleaseCompletedExecution()
        {
            if (RunningTask is { IsCompleted: true })
            {
                RunningTask = null;
                RunningContext = null;
                RunningCancel = null;
            }
        }
    }


    private sealed class CancellationHandle(CancellationTokenSource source)
    {
        private readonly object _sync = new();
        private Task? _callbacks;
        private bool _closed;

        public CancellationToken Token { get; } = source.Token;

        public void Cancel()
        {
            lock (_sync)
            {
                if (!_closed)
                {
                    _callbacks ??= source.CancelAsync();
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            Task? callbacks;
            lock (_sync)
            {
                _closed = true;
                callbacks = _callbacks;
            }
            try
            {
                if (callbacks is not null)
                {
                    await callbacks.ConfigureAwait(false);
                }
            }
            finally
            {
                source.Dispose();
            }
        }
    }

}
