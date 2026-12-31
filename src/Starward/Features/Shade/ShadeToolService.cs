using Starward.Core;
using Starward.Features.GameLauncher;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Windows.System.Profile;

namespace Starward.Features.Shade;

internal sealed partial class ShadeToolService(ShadeService storage, ShadeNetworkService network)
{
    public ShadePluginDefinition GetPlugin(GameBiz biz) => ShadeSettings.Current.Plugins.SingleOrDefault(item => item.Game == biz.Game)
        ?? throw new NotSupportedException("当前游戏没有摄影插件定义。");

    public string GetPluginExecutable(GameBiz biz, string directory)
    {
        if (biz.Value.Contains("beta", StringComparison.OrdinalIgnoreCase)) throw new NotSupportedException("摄影插件仅支持非 Beta 客户端。");
        string path = Path.GetFullPath(Path.Join(directory, GetPlugin(biz).Executable));
        if (!File.Exists(path)) throw new FileNotFoundException("目录中缺少摄影插件可执行文件。", path);
        return path;
    }

    public IReadOnlyList<ShadePluginRepairTarget> GetPluginRepairTargets(GameBiz biz, string? directory, string file, bool includeSavedBindings)
    {
        var targets = storage.GetPluginBindings(biz, directory, includeSavedBindings).Select(binding =>
        {
            if (!GetPlugin(binding.GameBiz).ResetFiles.Contains(file, StringComparer.Ordinal))
                throw new InvalidOperationException("未定义的插件修复项。");
            return new ShadePluginRepairTarget(binding.GameBiz, Path.GetFullPath(binding.Directory), file);
        }).DistinctBy(target => target.Path, StringComparer.OrdinalIgnoreCase).ToArray();
        if (targets.Length == 0) throw new InvalidOperationException("请先绑定摄影插件目录，或选择已保存的区服绑定。");
        return targets;
    }

    public Task<IReadOnlyList<ShadePluginRepairResult>> ResetPluginsAsync(IReadOnlyList<ShadePluginRepairTarget> targets) => Task.Run<IReadOnlyList<ShadePluginRepairResult>>(() =>
    {
        var results = new List<ShadePluginRepairResult>();
        foreach (var target in targets)
        {
            try
            {
                _ = GetPluginExecutable(target.GameBiz, target.Directory);
                if (!GetPlugin(target.GameBiz).ResetFiles.Contains(target.File, StringComparer.Ordinal))
                    throw new InvalidOperationException("未定义的插件修复项。");
                FileAttributes attributes;
                try { attributes = File.GetAttributes(target.Path); }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    results.Add(new(target, ShadePluginRepairState.Missing, "文件不存在，目录保持原样。"));
                    continue;
                }
                if ((attributes & FileAttributes.Directory) != 0) throw new IOException("修复目标为目录，请手动检查，目录保持原样。");
                File.Delete(target.Path);
                results.Add(new(target, ShadePluginRepairState.Deleted, "文件已删除。"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
            {
                results.Add(new(target, ShadePluginRepairState.Failed, ex.Message));
            }
        }
        return results;
    });

    public void EnsureNoPluginRunning()
    {
        using var current = Process.GetCurrentProcess();
        var running = new List<string>();
        foreach (string name in ShadeSettings.Current.Plugins.Select(plugin => Path.GetFileNameWithoutExtension(plugin.Executable)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in processes)
                    if (process.SessionId == current.SessionId) running.Add($"{name}.exe (PID {process.Id})");
            }
            finally { foreach (var process in processes) process.Dispose(); }
        }
        if (running.Count > 0) throw new InvalidOperationException("当前 Windows 会话存在摄影插件同名进程，请先检查并手动退出后再启动：" + string.Join("、", running));
    }

    public async Task<ShadeTimeResult> GetTimeAsync(bool ntp, string source, CancellationToken token)
    {
        var start = Stopwatch.StartNew();
        DateTimeOffset time;
        if (!(ntp ? ShadeSettings.Current.NtpHosts : ShadeSettings.Current.HttpTimeUrls).Contains(source, StringComparer.Ordinal))
            throw new InvalidOperationException("请选择根参数中定义的时间源。");
        if (ntp)
        {
            using var udp = new UdpClient();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(ShadeSettings.Current.NetworkTimeoutSeconds));
            var addresses = await System.Net.Dns.GetHostAddressesAsync(source, timeout.Token);
            await udp.Client.ConnectAsync(addresses, 123, timeout.Token);
            byte[] request = new byte[48];
            request[0] = 0x23;
            await udp.SendAsync(request, timeout.Token);
            byte[] response = (await udp.ReceiveAsync(timeout.Token)).Buffer;
            if (response.Length < 48 || (response[0] & 7) != 4 || response[1] == 0 || (response[0] >> 6) == 3)
                throw new IOException("NTP 响应格式或服务器同步状态无效。");
            uint seconds = BinaryPrimitives.ReadUInt32BigEndian(response.AsSpan(40));
            uint fraction = BinaryPrimitives.ReadUInt32BigEndian(response.AsSpan(44));
            time = new DateTimeOffset(1900, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds + fraction / 4294967296d);
        }
        else
        {
            string text = await network.GetTextAsync(source, token);
            string stamp = text.Split('\n').SingleOrDefault(line => line.StartsWith("ts=", StringComparison.Ordinal))?[3..]
                ?? throw new IOException("HTTP 时间响应缺少 ts 字段。");
            time = DateTimeOffset.FromUnixTimeMilliseconds(checked((long)(double.Parse(stamp, System.Globalization.CultureInfo.InvariantCulture) * 1000)));
        }
        time += start.Elapsed / 2;
        return new(time, time - DateTimeOffset.UtcNow, source);
    }

    public async Task<ShadeTimeResult> SyncTimeAsync(bool ntp, string source, CancellationToken token)
    {
        var result = await GetTimeAsync(ntp, source, token);
        token.ThrowIfCancellationRequested();
        var value = new SystemTime(result.NetworkTime.UtcDateTime);
        if (!SetSystemTime(ref value)) throw new Win32Exception(Marshal.GetLastWin32Error(), "修改系统时间失败，请确认运行权限。");
        return result;
    }

    public async Task<string> BuildReportAsync(GameBiz biz, bool includeNetwork, CancellationToken token)
    {
        var text = new StringBuilder();
        text.AppendLine("Starward / HoYoShade 诊断报告");
        text.AppendLine($"生成：{DateTimeOffset.Now:O}");
        text.AppendLine($"应用：{AppConfig.AppVersion} · {RuntimeInformation.ProcessArchitecture}");
        text.AppendLine($"系统：{RuntimeInformation.OSDescription} · {RuntimeInformation.OSArchitecture}");
        text.AppendLine($"设备：{AnalyticsInfo.VersionInfo.DeviceFamily} · CPU逻辑核 {Environment.ProcessorCount}");
        text.AppendLine($"进程内存：{Process.GetCurrentProcess().WorkingSet64 / 1048576d:F1} MB");
        text.AppendLine($"管理员：{AppConfig.IsAdmin}");
        text.AppendLine($"游戏：{biz} · {GameLauncherService.GetGameInstallPath(biz)}");
        text.AppendLine($"着色器数据：{storage.Root}");
        var profile = storage.GetProfile(biz);
        text.AppendLine($"联动：{profile.Enabled} · {profile.LaunchMode} · 组件 {profile.PackageId}");
        text.AppendLine($"插件：{profile.PluginDirectory} · 目标进程：{profile.CustomProcess}");
        text.AppendLine($"ReShade DLL：{profile.ReShadeDll ?? "组件版本"}");
        foreach (var package in storage.GetPackages()) text.AppendLine(storage.GetPackageStatus(package));
        text.AppendLine("硬件信息：");
        AppendDiagnostics(await GetHardwareAsync(token));
        if (includeNetwork)
        {
            var options = network.GetOptions();
            text.AppendLine($"网络：代理 {DescribeProxy(options)} · DoH {options.DohUrl} · ECH {options.EnableEch}");
            AppendDiagnostics(await GetNetworkDiagnosticsAsync(token));
            foreach (string url in ShadeSettings.Current.DiagnosticUrls)
            {
                token.ThrowIfCancellationRequested();
                try { text.AppendLine($"[{url}]\n{await network.GetTextAsync(url, token)}"); }
                catch (OperationCanceledException) when (!token.IsCancellationRequested) { text.AppendLine($"[{url}] 查询超时：{ShadeSettings.Current.NetworkTimeoutSeconds} 秒"); }
                catch (Exception ex) when (ex is not OperationCanceledException) { text.AppendLine($"[{url}] 查询失败：{ex.Message}"); }
            }
        }
        text.AppendLine("最近应用日志（已处理已知用户路径、登录凭据和代理认证；分享前仍需检查）：");
        if (File.Exists(AppConfig.LogFile))
        {
            using var input = new FileStream(AppConfig.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(input);
            string log = await reader.ReadToEndAsync(token);
            text.AppendLine(string.Join('\n', log.Split('\n').TakeLast(ShadeSettings.Current.DiagnosticLogLines)));
        }
        return Sanitize(text.ToString());

        void AppendDiagnostics(System.Collections.Generic.IReadOnlyList<ShadeDiagnosticEntry> entries)
        {
            foreach (var entry in entries)
                text.AppendLine($"[{entry.Section}] {entry.Name}{(entry.Failed ? " · 读取失败" : "")}：{entry.Value}");
        }
    }

    public Task ExportReportAsync(string destination, string report) => Task.Run(() =>
    {
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
            {
                using (var writer = new StreamWriter(zip.CreateEntry("diagnostic.txt").Open(), Encoding.UTF8)) writer.Write(Sanitize(report));
                if (File.Exists(AppConfig.LogFile))
                {
                    using var input = new FileStream(AppConfig.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(input);
                    using var writer = new StreamWriter(zip.CreateEntry("Starward.log").Open(), Encoding.UTF8);
                    writer.Write(Sanitize(reader.ReadToEnd()));
                }
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    });

    public static string Sanitize(string text)
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(profile))
        {
            text = text.Replace(profile, "<USERPROFILE>", StringComparison.OrdinalIgnoreCase);
            text = text.Replace(profile.Replace('\\', '/'), "<USERPROFILE>", StringComparison.OrdinalIgnoreCase);
        }
        text = Regex.Replace(text, @"(?i)([a-z]:[\\/]Users[\\/])[^\\/\r\n""<>]+", "$1<USER>");
        text = Regex.Replace(text, @"(?i)((?:stoken|mid|cookie_token|ltoken|account_id)\s*[:=]\s*)[^;\s""'&]+", "$1<REDACTED>");
        return Regex.Replace(text, @"(?i)(https?://)[^/\s@]+@", "$1<REDACTED>@");
    }

    internal static string DescribeProxy(ShadeNetworkOptions options)
    {
        if (Uri.TryCreate(options.ProxyUrl, UriKind.Absolute, out var proxy))
            return proxy.GetComponents(UriComponents.SchemeAndServer, UriFormat.SafeUnescaped);
        if (options.EnableEch) return "curl 默认";
        return string.IsNullOrWhiteSpace(options.DohUrl) ? "系统默认" : "直连";
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetSystemTime(ref SystemTime time);

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemTime(DateTime time)
    {
        public ushort Year = (ushort)time.Year, Month = (ushort)time.Month, DayOfWeek = (ushort)time.DayOfWeek,
            Day = (ushort)time.Day, Hour = (ushort)time.Hour, Minute = (ushort)time.Minute,
            Second = (ushort)time.Second, Milliseconds = (ushort)time.Millisecond;
    }
}
