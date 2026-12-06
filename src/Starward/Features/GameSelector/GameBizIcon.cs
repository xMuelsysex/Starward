// 文件说明：GameBizIcon 属于 Features 功能模块，承担该模块的界面、模型或业务辅助职责。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using CommunityToolkit.Mvvm.ComponentModel;
using Starward.Core;
using Starward.Core.Hypergryph;
using Starward.Core.HoYoPlay;
using System;


namespace Starward.Features.GameSelector;

public partial class GameBizIcon : ObservableObject, IEquatable<GameBizIcon>
{


    private const double GB = 1 << 30;


    public GameId? GameId { get; set; }

    public GameBiz GameBiz { get; set; }


    public string GameIcon { get; set => SetProperty(ref field, value); }

    public string GameName { get; set => SetProperty(ref field, value); }

    public string ServerIcon { get; set => SetProperty(ref field, value); }

    public string ServerName { get; set => SetProperty(ref field, value); }

    public bool ShowServerTextBadge => HypergryphGameRegistry.IsKnown(GameBiz) && GameBiz.Server is "global";

    public string ServerTextBadge => ShowServerTextBadge ? "GL" : "";

    public double MaskOpacity { get; set => SetProperty(ref field, value); } = 1.0;

    public bool IsPinned { get; set => SetProperty(ref field, value); }

    public string? InstallPath { get; set => SetProperty(ref field, value); }

    public long TotalSize
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(TotalSizeText));
            }
        }
    }

    public string? TotalSizeText => TotalSize == 0 ? null : $"{TotalSize / GB:F2}GB";


    public bool IsSelected
    {
        get;
        set
        {
            field = value;
            MaskOpacity = value ? 0 : 1;
        }
    }



    public GameBizIcon(GameBiz gameBiz, GameInfo? presentation = null)
    {
        GameBiz = gameBiz;
        UpdateInfo(presentation);
    }


    public GameBizIcon(GameInfo gameInfo) : this(gameInfo.GameBiz, gameInfo)
    {
    }


    public void UpdateInfo(GameInfo? presentation = null)
    {
        // Local servers share artwork while retaining their own identity and launch settings.
        GameId = GameBiz.IsLocalOnly() ? null : GameId.FromGameBiz(GameBiz)
            ?? (presentation?.GameBiz == GameBiz ? GameId.NormalizeHoYoPlayGameId(presentation) : null);
        GameIcon = presentation?.Display.Icon.Url ?? GameBizToIcon(GameBiz);
        ServerIcon = GameBizToServerIcon(GameBiz);
        GameName = presentation?.Display.Name ?? GameBiz.ToGameName();
        ServerName = GameBiz.ToGameServerName();
        OnPropertyChanged(nameof(ShowServerTextBadge));
        OnPropertyChanged(nameof(ServerTextBadge));
    }



    private static string GameBizToIcon(GameBiz gameBiz)
    {
        return gameBiz.Game switch
        {
            GameBiz.bh3 => "ms-appx:///Assets/Image/icon_bh3.jpg",
            GameBiz.hk4e => "ms-appx:///Assets/Image/icon_ys.jpg",
            GameBiz.hkrpg => "ms-appx:///Assets/Image/icon_sr.jpg",
            GameBiz.nap => "ms-appx:///Assets/Image/icon_zzz.jpg",
            GameBiz.arknights => "ms-appx:///Assets/Image/icon_arknights.jpg",
            GameBiz.endfield => "ms-appx:///Assets/Image/icon_endfield.jpg",
            _ => "ms-appx:///Assets/Image/Transparent.png",
        };
    }


    private static string GameBizToServerIcon(GameBiz gameBiz)
    {
        bool isHypergryph = HypergryphGameRegistry.IsKnown(gameBiz);
        return gameBiz.Server switch
        {
            "cn" => isHypergryph ? "ms-appx:///Assets/Image/gameicon_skland.png"
                                 : "ms-appx:///Assets/Image/gameicon_hyperion.png",
            "global" => isHypergryph ? "ms-appx:///Assets/Image/Transparent.png"
                                     : "ms-appx:///Assets/Image/gameicon_hoyolab.png",
            "bilibili" => "ms-appx:///Assets/Image/gameicon_bilibili.png",
            _ => "ms-appx:///Assets/Image/Transparent.png",
        };
    }


    public bool Equals(GameBizIcon? other)
    {
        return ReferenceEquals(this, other) || GameBiz == other?.GameBiz;
    }

}
