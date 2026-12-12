using Starward.Features.Mods;
using Starward.Features.GameSelector;
using Starward.Core.Hypergryph;
using Starward.Core.HoYoPlay;
using System.Net;
using System.Text.Json;

namespace Starward;

internal static partial class Cases
{
    private sealed class Offline(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(respond(request.RequestUri!));
        }
    }

    private static IEnumerable<(string, Func<Fixture, Task>)> HttpCases()
    {
        foreach (var (model, host) in new[] { (LauncherConfigModel.miHoYo, "hyp-api.mihoyo.com"), (LauncherConfigModel.HoYoverse, "sg-hyp-api.hoyoverse.com") })
            yield return ($"HoYo {host}", async f =>
            {
                using var client = new HttpClient(new Offline(uri =>
                {
                    Check(uri.Host == host && uri.AbsolutePath.EndsWith("/getGames") && uri.Query.Contains("launcher_id=" + model.Id), uri.ToString());
                    return new() { Content = new StringContent("""{"retcode":0,"message":"OK","data":{"games":[]}}""") };
                }));
                var api = new HoYoPlayClient(client) { LauncherConfig = model.ToLauncherConfig() };
                Check((await api.GetGameInfoAsync()).Count == 0, "Expected empty games");
            });
        foreach (string biz in new[] { "arknights_cn", "arknights_bilibili", "endfield_cn", "endfield_global", "endfield_bilibili" })
            yield return ($"Hypergryph {biz}", async f =>
            {
                int calls = 0;
                using var client = new HttpClient(new Offline(uri =>
                {
                    calls++;
                    Check(uri.Host == "launcher.hypergryph.com" && uri.AbsolutePath == "/api/game/get_latest", uri.ToString());
                    return new() { Content = new StringContent("{}") };
                }));
                var api = new HypergryphClient(client);
                Task Fetch() => api.GetLatestGameAsync(HypergryphGameId.FromGameBiz(biz)!);
                if (biz is "endfield_global" or "endfield_bilibili")
                {
                    await Reject<NotSupportedException>(Fetch);
                    Check(calls == 0, "Unsupported route issued a request");
                }
                else
                {
                    await Reject<InvalidDataException>(Fetch);
                    Check(calls == 1, "Expected a single metadata request");
                }
            });
        foreach (int code in new[] { 403, 404, 429, 500 })
            yield return ($"GameBanana {code}", async f =>
            {
                using var client = new HttpClient(new Offline(_ => new((HttpStatusCode)code)));
                var market = new ModMarketService(client, f.Service);
                var ex = await Reject<HttpRequestException>(() => market.BrowseAsync("hk4e_cn", ModMarketSource.GameBanana, "", 1, default));
                Check((int?)ex.StatusCode == code, ex.Message);
            });
        foreach (string game in new[] { "hk4e", "hkrpg", "nap", "bh3", "endfield" })
            yield return ($"GameBanana search {game}", async f =>
            {
                using var client = new HttpClient(new Offline(uri =>
                {
                    Check(uri.Host == "gamebanana.com" && uri.Query.Contains("_nPage=2") && uri.Query.Contains("a%26b") &&
                        uri.Query.Contains($"={f.Service.Settings.Market.GameBananaGames[game]}&"), uri.ToString());
                    return new() { Content = new StringContent("""{"_aRecords":[{"_idRow":1,"_sName":"test","_sProfileUrl":"https://example.invalid"}],"_aMetadata":{"_bIsComplete":false}}""") };
                }));
                var list = await new ModMarketService(client, f.Service).BrowseAsync(game + "_cn", ModMarketSource.GameBanana, "a&b", 2, default);
                Check(list.HasNextPage && list.Items.Single().Name == "test", "Search result mismatch");
            });
        yield return ("GameBanana malformed", async f =>
        {
            using var client = new HttpClient(new Offline(_ => new() { Content = new StringContent("{") }));
            await Reject<JsonException>(() => new ModMarketService(client, f.Service).BrowseAsync("hk4e_cn", ModMarketSource.GameBanana, "", 1, default));
        });
        yield return ("GameBanana timeout", async f =>
        {
            using var client = new HttpClient(new Offline(_ => throw new TaskCanceledException()));
            await Reject<OperationCanceledException>(() => new ModMarketService(client, f.Service).BrowseAsync("hk4e_cn", ModMarketSource.GameBanana, "", 1, default));
        });
        foreach (int size in new[] { 0, 3, 4 })
            yield return ($"GitHub release size {size}", async f =>
            {
                var repo = new ModMarketRepository("hk4e", "sample/repo", "sample", "MIT", "sample.zip");
                var item = new ModMarketItem("test", "test", new("https://example.invalid"), repo);
                using var client = new HttpClient(new Offline(uri =>
                {
                    if (uri.Host == "example.invalid") return new() { Content = new StringContent("abc") };
                    Check(uri.AbsolutePath == "/repos/sample/repo/releases/latest", uri.ToString());
                    if (size == 0) return new(HttpStatusCode.NotFound);
                    var asset = new { name = repo.Asset, state = "uploaded", id = 1, browser_download_url = item.Site, size };
                    return new() { Content = new StringContent(JsonSerializer.Serialize(new { assets = new[] { asset } })) };
                }));
                var market = new ModMarketService(client, f.Service);
                var detail = await market.GetDetailAsync(item, default);
                if (size == 0) Check(detail.Asset == null, "404 offered download");
                else if (size == 4) await Reject<IOException>(() => market.DownloadAsync(detail.Asset!, default));
                else Check(File.ReadAllText((await market.DownloadAsync(detail.Asset!, default)).Path) == "abc", "Invalid payload");
                Check(market.GetDownloads("hk4e_cn").Length == (size == 3 ? 1 : 0), "Incomplete file published");
            });
    }
}
