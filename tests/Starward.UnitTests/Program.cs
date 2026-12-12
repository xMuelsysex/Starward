using System.Text.Json;
using Starward;

var results = new List<Result>();
foreach (var (name, test) in Cases.All())
{
    try
    {
        test();
        results.Add(new(name, "PASS", null));
    }
    catch (Exception ex)
    {
        results.Add(new(name, ex is AssertionFailure ? "FAIL" : "ERROR", ex.ToString()));
        Console.Error.WriteLine($"{name}: {ex}");
    }
}
File.WriteAllText(args[0], JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
int passed = results.Count(x => x.Status == "PASS");
Console.WriteLine($"Quick: {passed}/{results.Count} PASS");
if (results.Count == 0 || results.Any(x => x.Status == "ERROR")) return 2;
return passed == results.Count ? 0 : 1;

internal record Result(string Name, string Status, string? Detail);
