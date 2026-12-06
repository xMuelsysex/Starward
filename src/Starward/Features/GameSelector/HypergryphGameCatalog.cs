using Starward.Core;
using Starward.Core.HoYoPlay;
using System.Collections.Generic;
using System.Linq;

namespace Starward.Features.GameSelector;

internal static class HypergryphGameCatalog
{

    private static readonly GameBiz[] SupportedGames =
    [
        GameBiz.arknights_cn,
        GameBiz.arknights_bilibili,
        GameBiz.arknights_global,
        GameBiz.endfield_cn,
        GameBiz.endfield_bilibili,
        GameBiz.endfield_global,
    ];


    public static List<GameInfo> GetGameInfos()
    {
        return SupportedGames.Select(CreateGameInfo).ToList();
    }


    public static GameInfo? GetGameInfo(GameId? gameId)
    {
        if (gameId is null || !gameId.GameBiz.IsHypergryph())
        {
            return null;
        }
        return SupportedGames.Contains(gameId.GameBiz) ? CreateGameInfo(gameId.GameBiz) : null;
    }


    private static GameInfo CreateGameInfo(GameBiz gameBiz)
    {
        GameId gameId = GameId.FromHypergryphGameBiz(gameBiz)!;
        bool isEndfield = gameBiz.Game is GameBiz.endfield;
        string icon = isEndfield ? "ms-appx:///Assets/Image/icon_endfield.jpg" : "ms-appx:///Assets/Image/icon_arknights.jpg";
        string background = isEndfield ? "ms-appx:///Assets/Image/bg_endfield.jpg" : "ms-appx:///Assets/Image/bg_arknights.png";
        string thumbnail = isEndfield ? "ms-appx:///Assets/Image/thumbnail_endfield.jpg" : "ms-appx:///Assets/Image/thumbnail_arknights.jpg";
        string logo = isEndfield ? "ms-appx:///Assets/Image/logo_endfield.png" : "ms-appx:///Assets/Image/logo_arknights.png";
        string gameName = gameBiz.ToGameName();
        string serverName = gameBiz.ToGameServerName();
        string displayName = string.IsNullOrWhiteSpace(serverName) ? gameName : $"{gameName} ({serverName})";

        return new GameInfo
        {
            Id = gameId.Id,
            GameBiz = gameBiz,
            DisplayStatus = GameInfoDisplayStatus.LAUNCHER_GAME_DISPLAY_STATUS_AVAILABLE,
            Display = new GameInfoDisplay
            {
                Name = displayName,
                Title = gameName,
                Subtitle = serverName,
                Introduction = displayName,
                Icon = new GameImage { Url = icon },
                Background = new GameImage { Url = background },
                Thumbnail = new GameImage { Url = thumbnail },
                Logo = new GameImage { Url = logo },
                Shortcut = new GameImage { Url = icon },
                WpfIcon = new GameImage { Url = icon },
            },
            GameServerConfigs = [],
        };
    }

}
