using System;
using System.Collections.Generic;

namespace Starward.Features.Mods;

public sealed record ModMarketSettings(Uri GameBananaApi, int GameBananaPageSize,
    Dictionary<string, int> GameBananaGames, Uri GitHubApi, ModMarketRepository[] GitHubRepositories)
{
    public ModMarketSite[] ExternalSites { get; init; } = [];
}

public sealed record ModMarketSite(string Name, Dictionary<string, Uri> Games);

public sealed record ModMarketRepository(string Game, string Repository, string Name, string License, string Asset);

internal enum ModMarketSource { GameBanana, GitHub }

public sealed record ModMarketItem(string Id, string Name, Uri Site, ModMarketRepository? Repository = null);

internal sealed record ModMarketListing(ModMarketItem[] Items, bool HasNextPage);

internal sealed record ModMarketDetail(string Description, string DownloadNote, ModMarketAsset? Asset);

internal sealed record ModMarketAsset(ModMarketRepository Repository, long Id, Uri Url, long Size);

public sealed record ModMarketDownload(string Path, string DisplayName)
{
    public string FileName => System.IO.Path.GetFileName(Path);
}
