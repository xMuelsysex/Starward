using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.Gacha;
using Starward.Features.GameLauncher;
using Starward.Features.GameRecord;
using Starward.Features.Screenshot;
using Starward.Features.SelfQuery;
using Starward.Features.Shade;
using Starward.Features.Skland;
using System.Collections.Generic;

namespace Starward.Features;

internal partial class GameFeatureConfig
{

    private GameFeatureConfig()
    {

    }


    /// <summary>
    /// 支持的页面
    /// </summary>
    public List<string> SupportedPages { get; init; } = [];

    /// <summary>
    /// 游戏内通知内容
    /// </summary>
    public bool InGameNoticesWindow { get; init; }

    /// <summary>
    /// 支持云游戏
    /// </summary>
    public bool SupportCloudGame { get; init; }

    /// <summary>
    /// 支持实时便笺
    /// </summary>
    public bool SupportDailyNote { get; init; }


    public static GameFeatureConfig FromGameBiz(GameBiz gameBiz)
    {
        return FromGameId(GameId.FromAnyGameBiz(gameBiz));
    }


    public static GameFeatureConfig FromGameId(GameId? gameId)
    {
        if (gameId is null)
        {
            return None;
        }
        GameFeatureConfig config;
        if (gameId.GameBiz.IsHypergryph())
        {
            config = gameId.GameBiz.Value switch
            {
                GameBiz.arknights_cn => arknights_cn,
                GameBiz.arknights_global => arknights_global,
                GameBiz.arknights_bilibili => arknights_bilibili,
                GameBiz.endfield_cn => endfield_cn,
                GameBiz.endfield_global => endfield_global,
                GameBiz.endfield_bilibili => endfield_bilibili,
                _ => None,
            };
        }
        else if (GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            config = gameId.Id switch
            {
                GameId.bh3_cn => bh3_cn,
                GameId.bh3_glb or GameId.bh3_jp or GameId.bh3_kr or GameId.bh3_os or GameId.bh3_asia => bh3_global,
                GameId.hk4e_cn => hk4e_cn,
                GameId.hk4e_global => hk4e_global,
                GameId.hk4e_bili => hk4e_bilibili,
                GameId.hkrpg_cn => hkrpg_cn,
                GameId.hkrpg_global => hkrpg_global,
                GameId.hkrpg_bili => hkrpg_bilibili,
                GameId.nap_cn => nap_cn,
                GameId.nap_global => nap_global,
                GameId.nap_bili => nap_bilibili,
                GameId.hyg_cn or GameId.hyg_global => hyg,
                _ => Default,
            };
        }
        else
        {
            return None;
        }
        if (ShadeSettings.Current.Supports(gameId.GameBiz.Value) && !config.SupportedPages.Contains(nameof(ShadePage)))
        {
            return new()
            {
                SupportedPages = [.. config.SupportedPages, nameof(ShadePage)],
                InGameNoticesWindow = config.InGameNoticesWindow,
                SupportCloudGame = config.SupportCloudGame,
                SupportDailyNote = config.SupportDailyNote,
            };
        }
        return config;
    }


    private static readonly GameFeatureConfig None = new();


    private static readonly GameFeatureConfig Default = new()
    {
        SupportedPages = [nameof(GameLauncherPage)]
    };


    private static readonly GameFeatureConfig arknights_cn = CreateHypergryphSklandConfig();


    private static readonly GameFeatureConfig arknights_global = CreateHypergryphGachaConfig();


    private static readonly GameFeatureConfig arknights_bilibili = CreateHypergryphSklandConfig();


    private static readonly GameFeatureConfig endfield_cn = CreateHypergryphSklandConfig();


    private static readonly GameFeatureConfig endfield_global = CreateHypergryphGachaConfig();


    private static readonly GameFeatureConfig endfield_bilibili = CreateHypergryphSklandConfig();


    private static GameFeatureConfig CreateHypergryphGachaConfig()
    {
        return new()
        {
            SupportedPages =
            [
                nameof(GameLauncherPage),
                nameof(ScreenshotPage),
                nameof(GachaLogPage),
            ],
        };
    }


    private static GameFeatureConfig CreateHypergryphSklandConfig()
    {
        var config = CreateHypergryphGachaConfig();
        config.SupportedPages.Add(nameof(SklandPage));
        return config;
    }


    private static readonly GameFeatureConfig bh3_cn = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GameRecordPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig bh3_global = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GameRecordPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig hk4e_cn = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
            nameof(GenshinBeyondGachaPage),
        ],
        InGameNoticesWindow = true,
        SupportCloudGame = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig hk4e_global = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
            nameof(GenshinBeyondGachaPage),
        ],
        InGameNoticesWindow = true,
        SupportCloudGame = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig hk4e_bilibili = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
            nameof(GenshinBeyondGachaPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig hkrpg_cn = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig hkrpg_global = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig hkrpg_bilibili = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };



    private static readonly GameFeatureConfig nap_cn = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
        SupportCloudGame = true,
    };


    private static readonly GameFeatureConfig nap_global = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig nap_bilibili = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            nameof(GachaLogPage),
            nameof(GameRecordPage),
            nameof(SelfQueryPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = true,
    };


    private static readonly GameFeatureConfig hyg = new()
    {
        SupportedPages =
        [
            nameof(GameLauncherPage),
            nameof(ScreenshotPage),
            //nameof(GachaLogPage),
            nameof(GameRecordPage),
            //nameof(SelfQueryPage),
        ],
        InGameNoticesWindow = true,
        SupportDailyNote = false,
    };



}
