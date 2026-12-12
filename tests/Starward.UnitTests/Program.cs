using System.Text.Json;
using Starward;

var run = Path.GetDirectoryName(Path.GetFullPath(args[0]))!;
var results = new List<Result>();
foreach (var (name, test) in Cases.All(run, args[1]))
{
    if (args.ElementAtOrDefault(2) is { Length: > 0 } feature && !(feature switch
    {
        "Mods" => name.StartsWith("Mod") || name.StartsWith("HTTP: GameBanana") || name.StartsWith("HTTP: GitHub"),
        "Hypergryph" => name.Contains("Hypergryph") || name.Contains("arknights_") || name.Contains("endfield_"),
        "GameSelector" => name.StartsWith("Channels:") || name.StartsWith("Catalog:") || name.StartsWith("Alias:"),
        _ => throw new ArgumentException(feature)
    })) continue;
    var timer = System.Diagnostics.Stopwatch.StartNew();
    try
    {
        test();
        results.Add(new(name, "PASS", null, timer.Elapsed.TotalMilliseconds));
    }
    catch (Exception ex)
    {
        results.Add(new(name, ex is AssertionFailure ? "FAIL" : "ERROR", ex.ToString(), timer.Elapsed.TotalMilliseconds));
        Console.Error.WriteLine($"{name}: {ex}");
    }
}
File.WriteAllText(args[0], JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
int passed = results.Count(x => x.Status == "PASS");
Console.WriteLine($"{args[1]}: {passed}/{results.Count} PASS");
if (results.Count == 0 || results.Any(x => x.Status == "ERROR")) return 2;
return passed == results.Count ? 0 : 1;

internal record Result(string Name, string Status, string? Detail, double DurationMs);
