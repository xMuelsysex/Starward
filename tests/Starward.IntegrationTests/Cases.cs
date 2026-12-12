using Dapper;
using Microsoft.Data.Sqlite;
using Starward.Features.Database;
using Starward.Features.GameLauncher;
using Starward.Features.GameSelector;
using Starward.Features.Mods;
using System.Text.Json;

namespace Starward;

internal static partial class Cases
{
    private static void Check(bool ok, string detail)
    {
        if (!ok) throw new AssertionFailure(detail);
    }

    private static async Task<T> Reject<T>(Func<Task> action) where T : Exception
    {
        try { await action(); }
        catch (T ex) { return ex; }
        throw new AssertionFailure($"Expected {typeof(T).Name}");
    }

    public static IEnumerable<(string Name, Action Test)> All(string run, string suite)
    {
        string root = Path.Join(run, suite, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        if (suite == "Stability")
        {
            using var config = JsonDocument.Parse(File.ReadAllText("test.config.json"));
            int cycles = config.RootElement.GetProperty("toggleCycles").GetInt32();
            Check(cycles > 0, "Expected positive toggleCycles");
            foreach (string game in new[] { "hk4e", "hkrpg", "bh3", "nap", "endfield" })
                yield return ($"Mods: {game} {cycles} toggle cycles", () =>
                {
                    var f = new Fixture(root, game);
                    f.Bind().GetAwaiter().GetResult();
                    f.Import().GetAwaiter().GetResult();
                    for (int i = 0; i < cycles; i++)
                    {
                        f.Toggle(false).GetAwaiter().GetResult();
                        Check(!f.List().Single().Enabled, $"Disable failed: {i}");
                        f.Toggle(true).GetAwaiter().GetResult();
                        Check(f.List().Single() is { Enabled: true, Id: "sample" }, $"Restore failed: {i}");
                    }
                });
            yield break;
        }
        if (suite == "Performance")
        {
            using var config = JsonDocument.Parse(File.ReadAllText("test.config.json"));
            foreach (var size in config.RootElement.GetProperty("modCounts").EnumerateArray())
            {
                int count = size.GetInt32();
                var fixture = new Fixture(root, "hk4e");
                fixture.Bind().GetAwaiter().GetResult();
                for (int i = 0; i < count; i++) Directory.CreateDirectory(Path.Join(fixture.Mods, $"Item{i}"));
                for (int i = 1; i <= config.RootElement.GetProperty("samples").GetInt32(); i++)
                    yield return ($"Scan {count} mods #{i}", () => Check(fixture.List().Length == count, "Incomplete scan"));
            }
            yield break;
        }
        yield return ("SQLite: fresh and reopen", () =>
        {
            DatabaseService.SetDatabase(root);
            Check(!DatabaseService.TryGetValue<string>("sample", out _, out _), "Absent key found");
            DatabaseService.SetValue("sample", "first");
            DatabaseService.SetValue("sample", "");
            SqliteConnection.ClearAllPools();
            DatabaseService.SetDatabase(root);
            Check(DatabaseService.TryGetValue<string>("sample", out var value, out _) && value == "", "Empty value lost");
            using var db = DatabaseService.CreateConnection();
            Check(db.QuerySingle<int>("PRAGMA user_version") == 27, "Unexpected schema");
            Check(db.QuerySingle<int>("SELECT COUNT(*) FROM KVT WHERE Key='sample'") == 1, "Duplicate key");
        });
        foreach (var (biz, launcher) in new[] { ("hk4e_cn", "jGHBHlcOq1"), ("nap_global", "VYTpXlbWo8"),
            ("hk4e_bilibili", "umfgRO5gh5"), ("hkrpg_bilibili", "6P5gHMNyK3"), ("nap_bilibili", "xV0f4r1GT0"),
            ("arknights_cn", "hypergryph"), ("endfield_global", "hypergryph") })
            yield return ($"SQLite: legacy directories {biz}", () => Migrate(root, biz, launcher));
        foreach (var game in new[] { "hk4e", "hkrpg", "bh3", "nap", "endfield" })
        foreach (var (name, test) in ModCases())
            yield return ($"Mods: {game} {name}", () => test(new Fixture(root, game)).GetAwaiter().GetResult());
        foreach (var (name, test) in HttpCases())
            yield return ($"HTTP: {name}", () => test(new Fixture(root, "hk4e")).GetAwaiter().GetResult());
    }

    private static void Migrate(string root, string biz, string launcher)
    {
        string folder = Directory.CreateDirectory(Path.Join(root, biz)).FullName;
        string a = Path.Join(folder, "A"), b = Path.Join(folder, "B");
        var dirs = new GameInstallDirectories([new(a, false), new(a + Path.DirectorySeparatorChar, false), new(b, true)], b);
        // Replay the actual historical SQL rather than downgrading a current database.
        var field = typeof(DatabaseService).GetField("DatabaseSqls", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Join(folder, "StarwardDatabase.db") }.ToString()))
        {
            db.Open();
            foreach (string sql in ((List<string>)field.GetValue(null)!).Take(18)) db.Execute(sql);
            Check(db.QuerySingle<int>("PRAGMA user_version") == 18, "Invalid legacy fixture");
            db.Execute("INSERT INTO Setting(Key, Value) VALUES (@key, @value)", new { key = "install_directories_" + biz, value = JsonSerializer.Serialize(dirs) });
        }
        DatabaseService.SetDatabase(folder);
        DatabaseService.SetDatabase(folder);
        using var migrated = DatabaseService.CreateConnection();
        var entry = migrated.QuerySingle<GameEntry>("SELECT * FROM GameEntry WHERE GameBiz=@biz", new { biz });
        Check(entry.LauncherId == launcher && entry.InstallPath == b && entry.Removable, $"{entry.LauncherId}: {entry.InstallPath}");
        var saved = JsonSerializer.Deserialize<GameInstallDirectories>(entry.InstallDirectories!)!;
        Check(saved.SelectedPath == null && saved.Directories.SequenceEqual([new(a, false), new(b, true)]), entry.InstallDirectories!);
    }
}
