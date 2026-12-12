using Starward.Features.Mods;
using System.Text.Json;

namespace Starward;

internal static partial class Cases
{
    private sealed class Fixture
    {
        public readonly ModManagementService Service;
        public readonly ModInstallation Game;
        public readonly string Mods, Source, Launcher;
        public bool Running;
        public readonly Progress<string> Progress = new();

        public Fixture(string root, string game)
        {
            string dir = Directory.CreateDirectory(Path.Join(root, Guid.NewGuid().ToString("N"))).FullName;
            Service = new(Path.Join(dir, "store"), ModSettings.Current, (_, _) => Task.FromResult(Running));
            Game = Service.GetInstallation(game + "_cn", Directory.CreateDirectory(Path.Join(dir, "game")).FullName);
            string importer = Service.Settings.GetAdapter(Game.GameBiz).Importer;
            Check(importer is "GIMI" or "SRMI" or "ZZMI" or "HIMI" or "EFMI", importer);
            string env = Path.Join(dir, "env");
            Mods = Directory.CreateDirectory(Path.Join(env, importer, "Mods")).FullName;
            Source = Directory.CreateDirectory(Path.Join(dir, "sample")).FullName;
            File.WriteAllText(Path.Join(Source, "sample.ini"), "[Test]");
            Launcher = Path.Join(env, "XXMI Launcher.exe");
            File.WriteAllText(Launcher, "");
            Directory.CreateDirectory(Path.Join(env, "Resources/Packages/XXMI"));
            File.WriteAllText(Path.Join(env, "Resources/Packages/XXMI/3dmloader.dll"), "");
            foreach (string file in new[] { "d3d11.dll", "d3dcompiler_47.dll" }) File.WriteAllText(Path.Join(env, importer, file), "");
            File.WriteAllText(Path.Join(env, importer, "d3dx.ini"), "[Include]\ninclude_recursive=Mods\nexclude_recursive=DISABLED*");
            var package = new { Importer = new { game_folder = Game.InstallPath, importer_folder = importer } };
            File.WriteAllText(Path.Join(env, "XXMI Launcher Config.json"), JsonSerializer.Serialize(new { Importers = new Dictionary<string, object> { [importer] = package } }));
        }

        public Task Bind() => Service.BindEnvironmentAsync(Game, Launcher, default);
        public Task Import() => Service.ImportModAsync(Game, Source, Progress, default);
        public ModEntry[] List() => Service.GetMods(Game);
        public Task Toggle(bool enabled) => Service.SetEnabledAsync(Game, "sample", enabled, default);
    }

    private static IEnumerable<(string, Func<Fixture, Task>)> ModCases()
    {
        yield return ("unbound", f => Reject<InvalidOperationException>(f.Import));
        yield return ("wrong directory", async f =>
        {
            await f.Bind();
            var other = f.Service.GetInstallation(f.Game.GameBiz, f.Source);
            await Reject<InvalidDataException>(() => f.Service.BindEnvironmentAsync(other, f.Launcher, default));
            Check(f.Service.GetProfile(other).Environment == null && f.Service.GetBoundEnvironment(f.Game).ModsPath == f.Mods, "Profile contamination");
        });
        yield return ("market disabled", async f =>
        {
            await f.Bind();
            await f.Service.ImportMarketModAsync(f.Game, f.Source, f.Progress, default);
            await f.Toggle(false);
            Check(f.List().Single() is { Enabled: false, Id: "sample" } && Directory.Exists(Path.Join(f.Mods, "DISABLED_sample")), "Market import active or repeated prefix");
        });
        yield return ("no overwrite", async f =>
        {
            await f.Bind(); await f.Import(); await f.Toggle(false);
            File.WriteAllText(Path.Join(f.Source, "sample.ini"), "replacement");
            await Reject<IOException>(f.Import);
            Check(File.ReadAllText(Path.Join(f.List().Single().FullPath, "sample.ini")) == "[Test]", "Overwritten");
        });
        yield return ("running", async f =>
        {
            await f.Bind(); await f.Import(); f.Running = true;
            await Reject<InvalidOperationException>(() => f.Toggle(false));
            Check(f.List().Single().Enabled, "Changed during play");
        });
        yield return ("cancel", async f =>
        {
            await f.Bind();
            await Reject<OperationCanceledException>(() => f.Service.ImportModAsync(f.Game, f.Source, f.Progress, new(true)));
            Check(f.List().Length == 0, "Published after cancellation");
        });
        yield return ("preset", async f =>
        {
            await f.Bind(); await f.Import();
            await f.Service.SavePresetAsync(f.Game, "A", default);
            await f.Toggle(false);
            await f.Service.ApplyPresetAsync(f.Game, "a", default);
            Check(f.List().Single().Enabled, "Preset did not restore");
            Directory.Move(f.List().Single().FullPath, Path.Join(f.Mods, "other"));
            await Reject<IOException>(() => f.Service.ApplyPresetAsync(f.Game, "A", default));
            Check(f.List().Single().Enabled, "Partial preset applied");
        });
        yield return ("invalid ini", async f =>
        {
            await f.Bind();
            string source = Directory.CreateDirectory(Path.Join(f.Source, "empty")).FullName;
            File.WriteAllText(Path.Join(source, "desktop.ini"), "");
            await Reject<InvalidDataException>(() => f.Service.ImportModAsync(f.Game, source, f.Progress, default));
            Check(f.List().Length == 0, "Invalid import published");
        });
        yield return ("concurrent import", async f =>
        {
            await f.Bind();
            var tasks = new[] { f.Import(), f.Import() };
            await Reject<IOException>(() => Task.WhenAll(tasks));
            Check(tasks.Count(t => t.IsCompletedSuccessfully) == 1 && f.List().Length == 1, "Expected one winner");
        });
    }
}
