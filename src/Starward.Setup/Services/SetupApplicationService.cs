using Starward.Setup.Locale;
using WindowsShortcutFactory;

namespace Starward.Setup.Services;

internal static class SetupApplicationService
{
    internal static readonly EnumerationOptions InstallFiles = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
    };

    public static string DefaultInstallFolder => RegistryHelper.GetInstallLocation()
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Starward");

    public static string CurrentInstallFolder => Path.GetDirectoryName(Environment.ProcessPath!)!;

    public static string NormalizeInstallFolder(string folder)
    {
        string fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (!string.Equals(Path.GetFileName(fullPath), "Starward", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The installation directory must be named Starward.", nameof(folder));
        return fullPath;
    }

    public static bool CanUninstall(string folder)
    {
        string marker = Path.Combine(folder, "StarwardInstallFolder");
        return File.Exists(marker) && string.Equals(Path.GetFullPath(folder), File.ReadAllText(marker).Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static void RequireUninstallLocation(string folder)
    {
        if (!CanUninstall(folder) || File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidOperationException(Lang.UninstallPathCaution);
    }

    public static async Task CompleteInstallAsync(string folder, CancellationToken cancellation)
    {
        await File.WriteAllTextAsync(Path.Combine(folder, "StarwardInstallFolder"), folder, cancellation);
        try
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (!string.IsNullOrWhiteSpace(desktop) && Directory.Exists(desktop))
            {
                CreateShortcut(folder, Path.Combine(desktop, "Starward.lnk"));
            }
        }
        catch { }
        string programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Starward");
        Directory.CreateDirectory(programs);
        CreateShortcut(folder, Path.Combine(programs, "Starward.lnk"));
    }

    private static void CreateShortcut(string folder, string path)
    {
        using var shortcut = new WindowsShortcut
        {
            Path = Path.Combine(folder, "Starward.exe"),
            WorkingDirectory = folder,
        };
        shortcut.Save(path);
    }

    public static void RemoveShortcuts()
    {
        string desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "Starward.lnk");
        if (File.Exists(desktop)) File.Delete(desktop);
        string programs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Starward");
        if (Directory.Exists(programs)) Directory.Delete(programs, true);
    }
}
