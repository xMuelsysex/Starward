using Microsoft.Graphics.Display;
using Microsoft.UI.Windowing;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Vanara.PInvoke;
using Windows.Devices.Enumeration;

namespace Starward.Features.Shade;

internal sealed partial class ShadeToolService
{
    public async Task<IReadOnlyList<ShadeDiagnosticEntry>> GetHardwareAsync(CancellationToken token)
    {
        var entries = await Task.Run(() =>
        {
            var result = new List<ShadeDiagnosticEntry>();
            Capture("CPU", "处理器", () =>
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                return RegistryValue(key, "ProcessorNameString") + $" · {Environment.ProcessorCount} 逻辑处理器";
            });
            Capture("主板", "厂商／产品", () =>
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
                return RegistryValue(key, "BaseBoardManufacturer") + " · " + RegistryValue(key, "BaseBoardProduct");
            });
            Capture("内存", "物理内存", () =>
            {
                var memory = new Kernel32.MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<Kernel32.MEMORYSTATUSEX>() };
                if (!Kernel32.GlobalMemoryStatusEx(ref memory)) throw new Win32Exception(Marshal.GetLastWin32Error());
                return $"总量 {memory.ullTotalPhys / 1073741824d:F2} GB · 可用 {memory.ullAvailPhys / 1073741824d:F2} GB · 使用率 {memory.dwMemoryLoad}%";
            });
            Capture("显卡", "注册表适配器", () =>
            {
                using var video = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Video")
                    ?? throw new IOException("显示适配器注册表项缺失。");
                var adapters = new List<string>();
                foreach (string id in video.GetSubKeyNames())
                {
                    token.ThrowIfCancellationRequested();
                    using var adapter = video.OpenSubKey(id + @"\0000");
                    if (adapter?.GetValue("DriverDesc") is string name)
                        adapters.Add(name + " · 驱动 " + (adapter.GetValue("DriverVersion")?.ToString() ?? "未提供"));
                }
                return adapters.Count > 0 ? string.Join(Environment.NewLine, adapters.Distinct()) : "注册表未提供适配器名称";
            });
            CaptureDevices("磁盘卷", DriveInfo.GetDrives, drive => drive.Name,
                drive => $"{drive.DriveType} · {drive.DriveFormat} · 总量 {drive.TotalSize / 1073741824d:F2} GB · 可用 {drive.AvailableFreeSpace / 1073741824d:F2} GB");
            CaptureDevices("网卡", NetworkInterface.GetAllNetworkInterfaces, adapter => adapter.Name,
                adapter => $"{adapter.Description} · {adapter.NetworkInterfaceType} · {adapter.OperationalStatus} · {adapter.Speed / 1_000_000d:F0} Mbps · IPv6 协议支持 {adapter.Supports(NetworkInterfaceComponent.IPv6)}");
            return result;

            void CaptureDevices<T>(string section, Func<T[]> enumerate, Func<T, string> name, Func<T, string> describe)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    foreach (var item in enumerate()) Capture(section, name(item), () => describe(item));
                }
                catch (Exception ex) when (ex is not OperationCanceledException) { result.Add(new(section, "设备枚举", ex.Message, true)); }
            }
            void Capture(string section, string name, Func<string> read)
            {
                token.ThrowIfCancellationRequested();
                try { result.Add(new(section, name, read())); }
                catch (Exception ex) when (ex is not OperationCanceledException) { result.Add(new(section, name, ex.Message, true)); }
            }
        }, token);
        // Display enumeration stays on the caller's UI context; individual devices remain independent.
        try
        {
            foreach (var area in DisplayArea.FindAll())
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    using var display = DisplayInformation.CreateForDisplayId(area.DisplayId);
                    var color = display.GetAdvancedColorInfo();
                    entries.Add(new("显示器", area.DisplayId.Value.ToString(),
                        $"{area.OuterBounds.Width} × {area.OuterBounds.Height} · {color.CurrentAdvancedColorKind} · SDR 白点 {color.SdrWhiteLevelInNits:F0} nits"));
                }
                catch (Exception ex) when (ex is not OperationCanceledException) { entries.Add(new("显示器", area.DisplayId.Value.ToString(), ex.Message, true)); }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { entries.Add(new("显示器", "设备枚举", ex.Message, true)); }
        try
        {
            var devices = await DeviceInformation.FindAllAsync(DeviceClass.AudioRender).AsTask(token);
            foreach (var device in devices) entries.Add(new("音频输出", device.Name, device.IsEnabled ? "已启用" : "已禁用"));
            if (devices.Count == 0) entries.Add(new("音频输出", "设备", "系统未返回音频输出设备"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { entries.Add(new("音频输出", "设备枚举", ex.Message, true)); }
        entries.Add(new("采集范围", "原生接口", "逻辑处理器、可用物理内存、注册表设备名和卷容量；物理核心、DIMM、物理盘型号、显存与 EDID 明细未采集。"));
        return entries;
    }

    private static string RegistryValue(RegistryKey? key, string name) => key?.GetValue(name)?.ToString()
        ?? throw new IOException("注册表未提供 " + name + "。");

    public async Task<IReadOnlyList<ShadeDiagnosticEntry>> GetNetworkDiagnosticsAsync(CancellationToken token)
    {
        var entries = new List<ShadeDiagnosticEntry>();
        var options = network.GetOptions();
        entries.Add(new("传输配置", "模块代理", RedactProxy(options.ProxyUrl)));
        entries.Add(new("传输配置", "DoH／ECH", $"{options.DohUrl ?? "系统 DNS"} · 自举 {options.DohBootstrapDns ?? "系统解析"} · ECH {options.EnableEch}"));
        try
        {
            var target = new Uri(ShadeSettings.Current.DiagnosticMetadataUrl);
            var proxy = HttpClient.DefaultProxy;
            string effective = proxy.IsBypassed(target) ? "直连" : RedactProxy(proxy.GetProxy(target)?.AbsoluteUri);
            entries.Add(new("传输配置", "系统默认代理（元数据地址）", effective));
        }
        catch (Exception ex) { entries.Add(new("传输配置", "系统默认代理解析", ex.Message, true)); }
        await Query("出口元数据", ShadeSettings.Current.DiagnosticMetadataUrl, async url =>
        {
            using var document = JsonDocument.Parse(await network.GetTextAsync(url, token));
            var root = document.RootElement;
            string ip = Required(root, "clientIp");
            _ = IPAddress.Parse(ip);
            entries.Add(new("出口元数据", "IP", ip));
            entries.Add(new("出口元数据", "国家／地区／城市", $"{Optional(root, "country")} / {Optional(root, "region")} / {Optional(root, "city")}"));
            entries.Add(new("出口元数据", "ASN／组织", $"{Optional(root, "asn")} · {Optional(root, "asOrganization")}"));
            entries.Add(new("出口元数据", "节点", root.TryGetProperty("colo", out var colo) ? Optional(colo, "iata") : "未提供"));
        });
        string? ipv6 = null;
        await Query("IPv6 出口", ShadeSettings.Current.DiagnosticIpv6Url, async url =>
        {
            var address = IPAddress.Parse((await network.GetTextAsync(url, token)).Trim());
            if (address.AddressFamily != AddressFamily.InterNetworkV6) throw new InvalidDataException("端点返回的地址为非 IPv6 地址。");
            ipv6 = address.ToString();
            entries.Add(new("IPv6 出口", "IP", ipv6));
        });
        if (ipv6 is not null)
            await Query("IPv6 地区", ShadeSettings.Current.DiagnosticIpInfoTemplate.Replace("{ip}", Uri.EscapeDataString(ipv6), StringComparison.Ordinal), async url =>
            {
                using var document = JsonDocument.Parse(await network.GetTextAsync(url, token));
                var root = document.RootElement;
                if (!root.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.True)
                    throw new InvalidDataException("地址信息服务未返回成功结果：" + Optional(root, "message"));
                entries.Add(new("IPv6 地区", "国家／地区／城市", $"{Optional(root, "country")} / {Optional(root, "region")} / {Optional(root, "city")}"));
                if (!root.TryGetProperty("connection", out var connection)) throw new InvalidDataException("地址信息缺少 connection。");
                entries.Add(new("IPv6 地区", "ASN／组织", $"{Optional(connection, "asn")} · {Optional(connection, "org")}"));
            });
        entries.Add(new("采集范围", "观测出口", "结果反映当前模块传输经过的出口与服务端估算地区；代理可改变出口，IPv6 请求失败保留原因，主机直连 IPv6 可用性需独立判断。"));
        return entries;

        async Task Query(string section, string url, Func<string, Task> query)
        {
            token.ThrowIfCancellationRequested();
            try { await query(url); }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            { entries.Add(new(section, url, $"请求超时（{ShadeSettings.Current.NetworkTimeoutSeconds} 秒）", true)); }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests)
            { entries.Add(new(section, url, "服务限流（HTTP 429），请稍后手动重试。", true)); }
            catch (Exception ex) when (ex is not OperationCanceledException) { entries.Add(new(section, url, ex.Message, true)); }
        }
    }

    private static string Required(JsonElement value, string name) => value.TryGetProperty(name, out var property)
        && property.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.GetString()) ? property.GetString()!
        : throw new InvalidDataException("响应缺少 " + name + "。");
    private static string Optional(JsonElement value, string name) => value.TryGetProperty(name, out var property)
        && property.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) ? property.ToString() : "未提供";
}
