// 文件说明：CloudGameService 业务服务，封装该功能域的数据访问、外部调用或流程编排。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using Microsoft.Win32;
using Starward.Core;
using Starward.Core.HoYoPlay;
using System.Diagnostics;
using System.IO;
using System.Linq;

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


    internal static string? GetProcessName(GameBiz biz)
    {
        string? path = GetExecutablePath(biz);
        if (File.Exists(path)) return Path.GetFileNameWithoutExtension(path);
        return biz.Value switch
        {
            GameBiz.hk4e_cn => "Genshin Impact Cloud Game",
            GameBiz.hk4e_global => "Genshin Impact Cloud",
            GameBiz.nap_cn => "Zenless Zone Zero Cloud",
            _ => null,
        };
    }


    public static Process? GetCloudGameProcess(GameId gameId)
    {
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return null;
        }
        string? exeName = GetProcessName(gameId.GameBiz);
        if (exeName is null)
        {
            return null;
        }
        int sessionId = Process.GetCurrentProcess().SessionId;
        return Process.GetProcessesByName(exeName).FirstOrDefault(x => x.SessionId == sessionId);
    }


}
