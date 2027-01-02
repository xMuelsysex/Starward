using Starward.Setup.Locale;
using System.Diagnostics;

namespace Starward.Setup.Services;

internal static class UninstallService
{
    private static string CacheFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Starward");

    public static List<string> GetCautions(string folder, bool keepCachedData)
    {
        var cautions = new List<string>();
        string[] folders = keepCachedData ? [folder] : [folder, CacheFolder];
        foreach (string root in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            if (Directory.EnumerateFiles(root, "*.db", SetupApplicationService.InstallFiles)
                .Any(f => Path.GetFileName(f).Equals("StarwardDatabase.db", StringComparison.OrdinalIgnoreCase)))
                cautions.Add($"{root}: {Lang.UnstallDatabaseCaution}");
            if (Directory.EnumerateDirectories(root, "ScreenShot*", SetupApplicationService.InstallFiles)
                .Any(d => Directory.EnumerateFiles(d).Any()))
                cautions.Add($"{root}: {Lang.UnstallScreenshotCaution}");
        }
        return cautions;
    }

    public static async Task UninstallAsync(string folder, bool keepCachedData)
    {
        SetupApplicationService.RequireUninstallLocation(folder);
        await PackageService.UnregisterAsync();
        await Task.Run(() =>
        {
            string marker = Path.Combine(folder, "StarwardInstallFolder");
            foreach (string file in Directory.GetFiles(folder, "*", SetupApplicationService.InstallFiles))
            {
                if (!string.Equals(file, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(file, marker, StringComparison.OrdinalIgnoreCase)) File.Delete(file);
            }
            if (!keepCachedData && !string.Equals(folder, CacheFolder, StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(CacheFolder)) Directory.Delete(CacheFolder, true);
            RegistryHelper.DeleteUninstallInfo();
            RegistryHelper.DeleteUrlProtocol();
            RegistryHelper.DeleteRegistrySetting();
            SetupApplicationService.RemoveShortcuts();
            StartClearProcess(folder);
        });
    }

    private static void StartClearProcess(string folder)
    {
        string exe = Path.Combine(Path.GetTempPath(), $"Starward-Uninstall-{Guid.NewGuid():N}.exe");
        File.Copy(Environment.ProcessPath!, exe);
        var start = new ProcessStartInfo { FileName = exe, CreateNoWindow = true };
        start.ArgumentList.Add("uninstall-clear");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        start.ArgumentList.Add(folder);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start uninstall cleanup.");
    }

    public static async Task ClearAsync(int parentId, string folder)
    {
        SetupApplicationService.RequireUninstallLocation(folder);
        Process? parent;
        try { parent = Process.GetProcessById(parentId); }
        catch (ArgumentException) { parent = null; } // The parent may already have exited before the helper starts.
        if (parent is not null)
        {
            using (parent) await parent.WaitForExitAsync();
        }
        await Task.Delay(1000);
        Directory.Delete(folder, true);
        using var clear = Process.Start(new ProcessStartInfo
        {
            FileName = "cmd",
            Arguments = $"/C ping 127.0.0.1 -n 3 >nul & del /f /q \"{Environment.ProcessPath}\"",
            CreateNoWindow = true,
        }) ?? throw new InvalidOperationException("Could not schedule cleanup of the uninstall helper.");
    }
}
