using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Core;

public sealed class GameSelectorCatalog
{
    private static readonly Lazy<GameSelectorCatalog> _current = new(() =>
        JsonSerializer.Deserialize(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "game-selector.config.json")),
            GameSelectorJsonContext.Default.GameSelectorCatalog)
        ?? throw new InvalidDataException("Game selector configuration is empty."));

    public static GameSelectorCatalog Current => _current.Value;

    public GameSelectorEntry[] Games { get; set; } = [];

    public GameSelectorEntry? FindGame(GameBiz gameBiz) => Games.FirstOrDefault(x => x.Matches(gameBiz.Game));

    public LocalGameServer? FindLocalServer(GameBiz gameBiz) => FindGame(gameBiz)?.LocalServers.FirstOrDefault(x => x.Server == gameBiz.Server);
}

public sealed class GameSelectorEntry
{
    public string Game { get; set; } = "";
    public string[] Aliases { get; set; } = [];
    public string? Name { get; set; }
    public string? ChineseName { get; set; }
    public string? TraditionalChineseName { get; set; }
    public LocalGameServer[] LocalServers { get; set; } = [];

    public bool Matches(string game) => Game == game || Aliases.Contains(game);

    public string? DisplayName => GameSelectorText.Localize(Name, ChineseName, TraditionalChineseName);
}

public sealed class LocalGameServer
{
    public string Server { get; set; } = "";
    public string Name { get; set; } = "";
    public string ChineseName { get; set; } = "";
    public string TraditionalChineseName { get; set; } = "";
    public bool Beta { get; set; }
    public string? ExecutableName { get; set; }

    public string DisplayName => GameSelectorText.Localize(Name, ChineseName, TraditionalChineseName)!;
}

internal static class GameSelectorText
{
    public static string? Localize(string? english, string? chinese, string? traditionalChinese) => CultureInfo.CurrentUICulture.Name switch
    {
        "zh-CN" or "zh-Hans" => chinese,
        "zh-TW" or "zh-HK" or "zh-Hant" => traditionalChinese,
        _ => english,
    };
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GameSelectorCatalog))]
internal partial class GameSelectorJsonContext : JsonSerializerContext
{
}
