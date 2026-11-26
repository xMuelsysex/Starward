using Aprillz.MewUI;
using Starward.Setup.Locale;
using Starward.Setup.Views;
using Starward.Setup.Services;


if (args.Length > 0 && args[0] is "uninstall-clear")
{
    if (args.Length < 3 || !int.TryParse(args[1], out int parentId) || string.IsNullOrWhiteSpace(args[2]))
    {
        return 1;
    }
    await UninstallService.ClearAsync(parentId, args[2]);
    return 0;
}

if (args.Any(arg => string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase)))
{
    try
    {
        using var silentMutex = new Mutex(true, "Starward.Setup", out bool createdNew);
        if (!createdNew) throw new InvalidOperationException(Lang.ASetupIsAlreadyRunning);
        if (Environment.OSVersion.Version < new Version("10.0.17763"))
            throw new NotSupportedException(Lang.OSVersionLessThan17763);

        string[] command = args.Where(arg => !string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (command.Length == 0)
        {
            string folder = SetupApplicationService.NormalizeInstallFolder(SetupApplicationService.DefaultInstallFolder);
            SetupProcessService.RequireStopped(folder);
            await new InstallService().InstallAsync(folder);
        }
        else if (command.Length == 1 && command[0] == "uninstall")
        {
            string folder = SetupApplicationService.CurrentInstallFolder;
            SetupApplicationService.RequireUninstallLocation(folder);
            SetupProcessService.RequireStopped(folder);
            var cautions = UninstallService.GetCautions(folder, keepCachedData: false);
            if (cautions.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, cautions));
            await UninstallService.UninstallAsync(folder, keepCachedData: false);
        }
        else
        {
            throw new ArgumentException("Silent mode supports installation (/S) and uninstallation (uninstall /S).");
        }
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex);
        return 1;
    }
}

Win32Platform.Register();
Direct2DBackend.Register();
using var mutex = new Mutex(true, "Starward.Setup", out bool ownsMutex);
if (!ownsMutex)
{
    Application.Create().UseAccent(Accent.Orange).Run(new TextWindow(Lang.ASetupIsAlreadyRunning));
    return 1;
}

if (args.Length > 0 && args[0] == "uninstall")
{
    Application.Create().UseAccent(Accent.Orange).Run(new UninstallWindow());
}
else if (Environment.OSVersion.Version < new Version("10.0.17763"))
{
    Application.Create().UseAccent(Accent.Orange).Run(new TextWindow(Lang.OSVersionLessThan17763));
}
else if (args.Length > 0 && args[0] == "update")
{
    Application.Create().UseAccent(Accent.Orange).Run(new UpdateWindow());
}
else
{
    Application.Create().UseAccent(Accent.Orange).Run(new InstallWindow());
}


return 0;
