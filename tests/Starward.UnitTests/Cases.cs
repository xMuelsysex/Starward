using System.Globalization;
using System.Text.Json;
using Starward.Core;
using Starward.Core.Hypergryph;
using Starward.Features.GameSelector;
using static Starward.Core.Hypergryph.HypergryphGameRegistry;
using Cap = Starward.Core.Hypergryph.HypergryphGameCapabilityKind;

namespace Starward;

internal sealed class AssertionFailure(string message) : Exception(message);

internal static class Cases
{
    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new AssertionFailure($"Expected [{expected}], got [{actual}]");
    }

    public static IEnumerable<(string Name, Action Test)> All()
    {
        const string cn = "jGHBHlcOq1", os = "VYTpXlbWo8", hg = "hypergryph";
        const string defaults = $"{cn},{os},{hg}";
        (string? saved, string expected)[] channels = [
            (null, defaults), ("", ""), (cn, cn), (hg, hg), ($"{hg},{cn}", $"{hg},{cn}"),
            ("unknown", defaults), ($"unknown,{os}", os), ("foobar", "foobar"),
            ("HYPERGRYPH", defaults), ($",{hg},,", hg), ("foo,foobar", "foo,foobar")
        ];
        foreach (var (saved, expected) in channels)
            yield return ($"Channels: [{saved ?? "null"}] => [{expected}]", () => CheckChannels("zh-CN", saved, expected));
        yield return ("Channels: English", () => CheckChannels("en-US", null, $"{os},{cn},{hg}"));

        foreach (string game in new[] { "hk4e", "nap", "hkrpg", "bh3", "hyg" })
        foreach (string server in new[] { "cn", "global", "bilibili" })
        {
            yield return ($"HoYo: {game}_{server}", () =>
            {
                bool bili = server == "bilibili";
                bool supported = !bili || game is not ("bh3" or "hyg");
                Equal(supported, GameBiz.TryParse($"{game}_{server}", out var biz));
                Equal(bili && supported, biz.IsHoYoPlayBilibili());
                Equal(false, biz.IsHypergryph());
                Equal(false, IsKnown(biz));
            });
        }
        foreach (string id in new[] { "", "unknown_cn", "endfield_unknown" })
            yield return ($"Unknown: [{id}]", () =>
            {
                Equal(false, GameBiz.TryParse(id, out _));
                Equal(false, HasCapability(id, Cap.PackageInstall));
            });

        (string id, int? channel, bool install, bool feed, bool news)[] providers = [
            ("arknights_cn", 1, true, true, false), ("arknights_bilibili", 2, true, false, false),
            ("arknights_global", null, false, false, true), ("endfield_cn", 1, true, true, true),
            ("endfield_bilibili", 2, false, false, false), ("endfield_global", 6, false, true, true)
        ];
        foreach (var (id, channel, install, feed, news) in providers)
            yield return ($"Hypergryph: {id}", () =>
            {
                Equal(true, GameBiz.TryParse(id, out var biz));
                Equal(true, biz.IsHypergryph());
                Equal(false, biz.IsHoYoPlayBilibili());
                var descriptor = FromGameBiz(biz);
                Equal(id, descriptor?.GameBiz.Value);
                Equal(channel, descriptor?.LauncherIdentity?.Channel);
                Equal(install, HasCapability(biz, Cap.PackageInstall));
                Equal(install, HasCapability(biz, Cap.PackageMetadata));
                Equal(feed, HasCapability(biz, Cap.LauncherFeed));
                Equal(news, HasCapability(biz, Cap.OfficialNewsFeed));
                Equal(false, HasCapability(biz, Cap.Repair));
                Equal(false, HasCapability(biz, Cap.Predownload));
            });

        (string game, string servers)[] catalog = [
            ("hyg", "cbt1,cn,global"), ("abc", "cbt1,cn,global"), ("nap", "beta_postbeta,beta_prebeta"),
            ("hkrpg", "beta"), ("hk4e", "cn_beta,os_beta"), ("bh3", "beta"), ("arknights", ""), ("endfield", "")
        ];
        foreach (var (game, servers) in catalog)
            yield return ($"Catalog: {game}", () => CheckCatalog(game, servers));
        foreach (var (alias, game) in new[] { ("pp", "hyg"), ("hna", "abc") })
            yield return ($"Alias: {alias}", () =>
            {
                GameBiz biz = new($"{alias}_cbt1");
                Equal(game, GameSelectorCatalog.Current.FindGame(biz)?.Game);
                Equal(true, biz.IsBetaServer());
            });

        foreach (var (game, importer) in new[] { ("hk4e", "GIMI"), ("hkrpg", "SRMI"), ("nap", "ZZMI"), ("bh3", "HIMI"), ("endfield", "EFMI") })
            yield return ($"Mod config: {game}", () =>
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "mod.config.json")));
                var games = doc.RootElement.GetProperty("Games");
                Equal(5, games.GetArrayLength());
                var entry = games.EnumerateArray().Single(x => x.GetProperty("Game").GetString() == game);
                Equal(importer, entry.GetProperty("Importer").GetString());
                Equal("cn,global", string.Join(',', entry.GetProperty("Servers").EnumerateArray().Select(x => x.GetString()).Order()));
                Equal(true, doc.RootElement.GetProperty("Market").GetProperty("GameBananaGames").GetProperty(game).GetInt32() > 0);
            });
    }

    private static void CheckChannels(string culture, string? saved, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new(culture);
            AppConfig.ExtraLauncherConfigModel = """[{"Id":"foo"},{"Id":"foobar"}]""";
            AppConfig.EnabledLauncherIds = saved;
            Equal(expected, string.Join(',', LauncherConfigModel.GetEnabled().Select(x => x.Id)));
            var checkedIds = LauncherConfigModel.GetEditable().Where(x => x.IsSelected).Select(x => x.Id);
            Equal(string.Join(',', expected.Split(',').Order()), string.Join(',', checkedIds.Order()));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            AppConfig.EnabledLauncherIds = AppConfig.ExtraLauncherConfigModel = null;
        }
    }

    private static void CheckCatalog(string game, string servers)
    {
        var catalog = GameSelectorCatalog.Current;
        var entry = catalog.Games.Single(x => x.Game == game);
        Equal(servers, string.Join(',', entry.LocalServers.Select(x => x.Server).Order(StringComparer.Ordinal)));
        foreach (var server in entry.LocalServers)
        {
            Equal(true, GameBiz.TryParse($"{game}_{server.Server}", out var biz));
            Equal(server.Server, biz.Server);
            Equal(true, biz.IsLocalOnly());
            Equal(server.Server is not ("cn" or "global"), biz.IsBetaServer());
            Equal(false, string.IsNullOrWhiteSpace(server.ExecutableName));
        }
    }
}
