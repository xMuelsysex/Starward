using Microsoft.Extensions.Logging;
using Starward.Core;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Shade;

internal sealed class ShadeLaunchService(ShadeService service, ShadeToolService tools, ILogger<ShadeLaunchService> logger)
{
    public async Task<ShadeLaunchResult> StartAsync(GameBiz biz, string gameExecutable, ProcessStartInfo gameStartInfo, bool consent, Action? externalHandoff = null)
    {
        if (!service.IsEnabled(biz)) throw new InvalidOperationException("当前区服尚未启用着色器联动。");
        if (!consent) throw new ShadeLaunchException("请在 Starward 启动页确认联动后启动。");
        ShadeLaunchSession? session = null;
        bool handedOff = false;
        try
        {
            var profile = service.GetProfile(biz);
            if (profile.LaunchMode is ShadeLaunchMode.InjectorOnly or ShadeLaunchMode.CustomProcess or ShadeLaunchMode.Photography or ShadeLaunchMode.PhotographyOnly)
                tools.EnsureNoPluginRunning();
            if (profile.LaunchMode is ShadeLaunchMode.Photography or ShadeLaunchMode.PhotographyOnly)
            {
                string exe = tools.GetPluginExecutable(biz, profile.PluginDirectory ?? throw new InvalidOperationException("未绑定摄影插件。"));
                gameStartInfo = new ProcessStartInfo(exe) { WorkingDirectory = profile.PluginDirectory, UseShellExecute = true };
                if (profile.LaunchMode == ShadeLaunchMode.PhotographyOnly)
                    return new(Process.Start(gameStartInfo) ?? throw new IOException("摄影插件启动未返回进程。"), null, false, true);
            }
            if (profile.LaunchMode == ShadeLaunchMode.ExternalStarward)
            {
                string external = Path.GetFullPath(profile.ExternalStarward ?? throw new InvalidOperationException("未选择外部 Starward。"));
                if (external.Equals(AppConfig.StarwardExecutePath, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("外部 Starward 不能选择当前程序，否则会循环启动。");
                gameStartInfo = new ProcessStartInfo(external) { WorkingDirectory = Path.GetDirectoryName(external), UseShellExecute = true };
                gameStartInfo.ArgumentList.Add("startgame");
                gameStartInfo.ArgumentList.Add("--biz");
                gameStartInfo.ArgumentList.Add(biz);
                gameStartInfo.ArgumentList.Add("--install_path");
                gameStartInfo.ArgumentList.Add(Path.GetDirectoryName(Path.GetFullPath(gameExecutable))!);
            }
            if (profile.LaunchMode == ShadeLaunchMode.Game)
            {
                if (profile.PopupWindow) gameStartInfo.Arguments += " -popupwindow";
                if (profile.DirectX12) gameStartInfo.Arguments += " " + ShadeSettings.Current.DirectX12Argument;
            }
            bool injectorOnly = profile.LaunchMode is ShadeLaunchMode.InjectorOnly or ShadeLaunchMode.CustomProcess;
            string target = profile.LaunchMode == ShadeLaunchMode.CustomProcess ? profile.CustomProcess! : Path.GetFileName(gameExecutable);
            session = await service.PrepareLaunchAsync(biz, gameExecutable, configureGame: !injectorOnly);
            string runtime = session.Runtime;
            var info = new ProcessStartInfo
            {
                FileName = Path.Join(runtime, "inject.exe"), WorkingDirectory = runtime,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
            };
            info.ArgumentList.Add(target);
            Process injector = new() { StartInfo = info, EnableRaisingEvents = true };
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            injector.OutputDataReceived += (_, args) => { if (args.Data is not null) logger.LogInformation("{Framework} {GameBiz}: {Output}", profile.PackageId, biz, args.Data); };
            injector.ErrorDataReceived += (_, args) =>
            {
                if (args.Data is null) return;
                logger.LogInformation("HoYoShade {GameBiz}: {Output}", biz, args.Data);
                if (args.Data.Contains(ShadeSettings.Current.ReadyMarker, StringComparison.Ordinal)) ready.TrySetResult();
            };
            injector.Exited += (_, _) => ready.TrySetException(new IOException($"注入器在就绪前退出：{ExitMessage(injector.ExitCode)}"));
            bool started = false;
            try
            {
                started = injector.Start();
                if (!started) throw new IOException("无法启动着色器运行时。");
                injector.BeginOutputReadLine(); injector.BeginErrorReadLine();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(ShadeSettings.Current.ReadyTimeoutSeconds));
                await ready.Task.WaitAsync(timeout.Token);
                if (injector.HasExited) throw new IOException("注入器已退出：" + ExitMessage(injector.ExitCode));
                if (injectorOnly)
                {
                    handedOff = true;
                    _ = ObserveExitAsync(injector, biz, session, target);
                    return new(null, session, false, true);
                }
                if (profile.LaunchMode == ShadeLaunchMode.ExternalStarward)
                {
                    if (externalHandoff is null) throw new InvalidOperationException("外部启动模式已改变，请重新发起启动。");
                    externalHandoff();
                }
                Process process = Process.Start(gameStartInfo) ?? throw new IOException("启动未返回进程。");
                handedOff = true;
                _ = ObserveExitAsync(injector, biz, null, target);
                logger.LogInformation("Shader READY for {GameBiz}; {Mode} requested. Runtime outcome remains external. Session: {Runtime}", biz, profile.LaunchMode, runtime);
                return new(process, session, profile.LaunchMode == ShadeLaunchMode.Game, false);
            }
            finally
            {
                if (!handedOff)
                {
                    if (started && !injector.HasExited) injector.Kill(entireProcessTree: true);
                    injector.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            if (session is not null && !handedOff)
            {
                try { service.RollbackLaunch(session); }
                catch (Exception restoreError) { throw new ShadeLaunchException("联动与游戏 INI 恢复均失败，请使用配置备份。", new AggregateException(ex, restoreError)); }
            }
            throw new ShadeLaunchException("着色器联动失败：" + ex.Message, ex);
        }
    }

    private static string ExitMessage(int code) => code switch
    {
        0 => "0：运行时正常结束",
        1 => "1：运行时报告失败，请检查权限、组件与目标进程日志",
        1001 => "1001：运行时文件完整性检查失败，请检查组件清单和资源",
        1002 => "1002：目标进程位于运行时禁止列表，请更换目标进程",
        1003 => "1003：运行时参数无效，请检查目标进程参数",
        1004 => "1004：目标进程名缺少 .exe 后缀",
        _ => code + "：查看运行时日志确认失败阶段",
    };

    public async Task ObserveGameAsync(Process process, ShadeLaunchSession session, GameBiz biz)
    {
        try
        {
            await process.WaitForExitAsync();
            service.SaveSessionPreset(session);
            logger.LogInformation("Saved shader preset for {GameBiz} from {Runtime}", biz, session.Runtime);
        }
        catch (Exception ex) { logger.LogError(ex, "Save shader session for {GameBiz}; session retained: {Runtime}", biz, session.Runtime); }
    }

    private async Task ObserveExitAsync(Process injector, GameBiz biz, ShadeLaunchSession? session, string target)
    {
        try
        {
            await injector.WaitForExitAsync();
            logger.LogInformation("Shader runtime {GameBiz}: {Exit}", biz, ExitMessage(injector.ExitCode));
            if (session is not null)
            {
                var targets = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(target));
                Process? process = Array.Find(targets, item => item.SessionId == Process.GetCurrentProcess().SessionId);
                foreach (var candidate in targets) if (candidate != process) candidate.Dispose();
                if (process is not null)
                {
                    using (process) await ObserveGameAsync(process, session, biz);
                }
                else logger.LogWarning("Target {Target} exited or was not found; preset retained at {Runtime}", target, session.Runtime);
            }
        }
        catch (Exception ex) { logger.LogError(ex, "Observe shader runtime for {GameBiz}", biz); }
        finally { injector.Dispose(); }
    }
}
