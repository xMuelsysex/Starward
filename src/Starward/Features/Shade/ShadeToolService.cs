using Starward.Core;
using Starward.Features.GameLauncher;
using System;
using System.Buffers.Binary;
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

internal sealed class ShadeToolService(ShadeService storage, ShadeNetworkService network)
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

    public Task ResetPluginAsync(GameBiz biz, string directory, string file) => Task.Run(() =>
    {
        _ = GetPluginExecutable(biz, directory);
        if (!GetPlugin(biz).ResetFiles.Contains(file, StringComparer.Ordinal)) throw new InvalidOperationException("未定义的插件修复项。");
        string path = Path.Join(directory, file);
        // Upstream repair targets are files; directories are kept intact and reported.
        if (Directory.Exists(path)) throw new IOException("修复目标为目录，请手动确认其内容：" + path);
        if (!File.Exists(path)) throw new FileNotFoundException("修复目标不存在。", path);
        File.Delete(path);
    });

    public async Task<ShadeTimeResult> GetTimeAsync(bool ntp, CancellationToken token)
    {
        var start = Stopwatch.StartNew();
        DateTimeOffset time;
        string source;
        if (ntp)
        {
            source = ShadeSettings.Current.NtpHost;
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
            source = ShadeSettings.Current.HttpTimeUrl;
            string text = await network.GetTextAsync(source, token);
            string stamp = text.Split('\n').SingleOrDefault(line => line.StartsWith("ts=", StringComparison.Ordinal))?[3..]
                ?? throw new IOException("HTTP 时间响应缺少 ts 字段。");
            time = DateTimeOffset.FromUnixTimeMilliseconds(checked((long)(double.Parse(stamp, System.Globalization.CultureInfo.InvariantCulture) * 1000)));
        }
        time += start.Elapsed / 2;
        return new(time, time - DateTimeOffset.UtcNow, source);
    }

    public async Task<ShadeTimeResult> SyncTimeAsync(bool ntp, CancellationToken token)
    {
        var result = await GetTimeAsync(ntp, token);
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
        text.AppendLine("显示适配器：");
        using (var video = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Video"))
        {
            foreach (string id in video?.GetSubKeyNames() ?? [])
            {
                using var adapter = video!.OpenSubKey(id + @"\0000");
                if (adapter?.GetValue("DriverDesc") is string name) text.AppendLine(name);
            }
        }
        using (var cpu = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
            text.AppendLine("CPU：" + cpu?.GetValue("ProcessorNameString"));
        if (includeNetwork)
        {
            var options = network.GetOptions();
            text.AppendLine($"网络：代理 {RedactProxy(options.ProxyUrl)} · DoH {options.DohUrl} · ECH {options.EnableEch}");
            foreach (string url in ShadeSettings.Current.DiagnosticUrls)
            {
                token.ThrowIfCancellationRequested();
                try { text.AppendLine($"[{url}]\n{await network.GetTextAsync(url, token)}"); }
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
    }

    public Task ExportReportAsync(string destination, string report) => Task.Run(() =>
    {
        using var zip = ZipFile.Open(destination, ZipArchiveMode.Create);
        using (var writer = new StreamWriter(zip.CreateEntry("diagnostic.txt").Open(), Encoding.UTF8)) writer.Write(Sanitize(report));
        if (File.Exists(AppConfig.LogFile))
        {
            using var input = new FileStream(AppConfig.LogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(input);
            using var writer = new StreamWriter(zip.CreateEntry("Starward.log").Open(), Encoding.UTF8);
            writer.Write(Sanitize(reader.ReadToEnd()));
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
        foreach (string? secret in new[] { AppConfig.stoken, AppConfig.mid })
            if (!string.IsNullOrEmpty(secret)) text = text.Replace(secret, "<REDACTED>", StringComparison.Ordinal);
        return Regex.Replace(text, @"(?i)(https?://)[^/\s@]+@", "$1<REDACTED>@");
    }

    private static string RedactProxy(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        ? uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.SafeUnescaped) : "系统默认";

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
