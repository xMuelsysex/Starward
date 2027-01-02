// 文件说明：CloudGameService 业务服务，封装该功能域的数据访问、外部调用或流程编排。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using Microsoft.Win32;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using System;
using System.Diagnostics;
using System.IO;

namespace Starward.Features.CloudGame;

public class CloudGameService
{


    internal static string? GetExecutablePath(GameBiz biz)
    {
        const string uninstall = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\";
        if (biz.Value is GameBiz.hk4e_cn or GameBiz.nap_cn)
        {
            string product = biz.Value == GameBiz.hk4e_cn ? "GenshinImpactCloudGame" : "ZenlessZoneZeroCloud";
            string? icon = Registry.GetValue(uninstall + product, "DisplayIcon", null) as string;
            if (string.IsNullOrWhiteSpace(icon)) return null;
            int separator = icon.LastIndexOf(',');
            if (separator >= 0 && int.TryParse(icon[(separator + 1)..], out _)) icon = icon[..separator];
            string path = icon.Trim().Trim('"');
            return Path.GetExtension(path).Equals(".exe", System.StringComparison.OrdinalIgnoreCase) ? path : null;
        }
        if (biz.Value == GameBiz.hk4e_global)
        {
            const string key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Genshin Impact Cloud";
            string? folder = Registry.GetValue(key, "InstallPath", null) as string;
            string? exe = Registry.GetValue(key, "ExeName", null) as string;
            if (!string.IsNullOrWhiteSpace(folder) && !string.IsNullOrWhiteSpace(exe))
                return Path.Join(folder.Trim('"'), exe.Trim('"'));
        }
        return null;
    }


    private static string? GetProcessName(GameBiz biz, out string? path)
    {
        path = GetExecutablePath(biz);
        if (File.Exists(path)) return Path.GetFileNameWithoutExtension(path);
        path = null;
        return biz.Value switch
        {
            GameBiz.hk4e_cn => "Genshin Impact Cloud Game",
            GameBiz.hk4e_global => "Genshin Impact Cloud",
            GameBiz.nap_cn => "Zenless Zone Zero Cloud",
            _ => null,
        };
    }


    private static bool MatchesPath(Process process, string? path)
    {
        if (path is null) return true;
        return GameLauncherService.TryGetProcessImagePath(process.Id) is string image
            && string.Equals(Path.GetFullPath(image), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
    }


    internal static bool IsCloudGameProcess(GameBiz biz, Process process) =>
        GetProcessName(biz, out string? path) is string name
        && string.Equals(process.ProcessName, name, StringComparison.OrdinalIgnoreCase) && MatchesPath(process, path);


    public static Process? GetCloudGameProcess(GameId gameId)
    {
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return null;
        }
        string? exeName = GetProcessName(gameId.GameBiz, out string? path);
        if (exeName is null)
        {
            return null;
        }
        using Process current = Process.GetCurrentProcess();
        Process[] candidates = Process.GetProcessesByName(exeName);
        Process? found = null;
        try
        {
            foreach (var process in candidates)
            {
                try
                {
                    if (process.SessionId == current.SessionId && !process.HasExited && MatchesPath(process, path))
                    {
                        found = process;
                        return found;
                    }
                }
                catch (InvalidOperationException) { } // 枚举后进程已经退出。
            }
            return null;
        }
        finally
        {
            foreach (var process in candidates)
                if (process != found) process.Dispose();
        }
    }


}
