using Microsoft.Extensions.Logging;
using Starward.Core.HoYoPlay;
using Starward.Features.Mods;
using Starward.GameInstall;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.GameLauncher;

internal partial class GameLauncherService
{
    internal async Task<Process> StartModGameAsync(GameId game, ModInstallation target, ModEnvironment confirmed, CancellationToken cancellation)
    {
        using var scope = AcquireLaunchScope(game, modLaunch: true);
        using var directoryLease = GameDirectory.BeginLaunch(target.InstallPath);
        var mods = AppConfig.GetService<ModManagementService>();
        string name = await GetGameExeNameAsync(game, cancellation);
        if (!CanDirectLaunchGame(game.GameBiz) || !File.Exists(Path.Join(target.InstallPath, name)))
            throw new FileNotFoundException("无法确认目标游戏程序：" + Path.Join(target.InstallPath, name));
        if (await HasBlockingGameProcessCoreAsync(name, null, cancellation))
            throw new InvalidOperationException("同名游戏进程已存在，请退出后再启动。");

        var path = GetGameInstallPath(game);
        if (path is null || mods.GetInstallation(game.GameBiz, path) != target)
            throw new InvalidOperationException("当前游戏安装目录已改变，请重新选择后启动。");
        cancellation.ThrowIfCancellationRequested();
        using var launcher = mods.StartLauncher(target, confirmed);
        _logger.LogInformation("Requested XXMI launch for {Game}, launcher PID {Pid}", game, launcher.Id);

        // 交接后独立等待，切换页面不应释放启动范围或丢失计时。
        var settings = mods.Settings;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(settings.GameDetectionTimeoutSeconds));
        Process process;
        try
        {
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                if (await Task.Run(() => FindModGameProcess(name, target.InstallPath), timeout.Token) is { } found)
                {
                    process = found;
                    break;
                }
                await Task.Delay(settings.GameDetectionIntervalMilliseconds, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"未能在指定目录确认游戏进程：{target.InstallPath}。请检查 XXMI 提示、进程权限及游戏目录。外部启动未被终止。");
        }
        _logger.LogInformation("Matched Mod game {Game}, PID {Pid} at {Path}", game, process.Id, target.InstallPath);
        await RegisterGameTimeAsync(game, process);
        return process;
    }

    private static Process? FindModGameProcess(string name, string directory)
    {
        using var self = Process.GetCurrentProcess();
        var candidates = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name));
        Process? match = null;
        try
        {
            foreach (var process in candidates)
            {
                if (TryHasProcessExited(process) || process.SessionId != self.SessionId || IsProcessPending(process)) continue;
                string? image = TryGetProcessImagePath(process.Id);
                if (image is null || !string.Equals(Path.GetFileName(image), name, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(ModManagementService.ResolveDirectoryPath(Path.GetDirectoryName(image)!), directory, StringComparison.OrdinalIgnoreCase)) continue;
                if (TryHasProcessExited(process)) continue;
                match = process;
                break;
            }
            return match;
        }
        finally
        {
            foreach (var process in candidates)
                if (process != match) process.Dispose();
        }
    }

    private async Task RegisterGameTimeAsync(GameId game, Process process)
    {
        if (game.GameBiz.IsHypergryph() || game.GameBiz.IsLocalOnly())
            _playTimeRecorderService.StartProcessToLog(game.GameBiz, process.Id);
        else
            await _playTimeRecorderService.StartProcessToLogAsync(game, process.Id);
    }
}
