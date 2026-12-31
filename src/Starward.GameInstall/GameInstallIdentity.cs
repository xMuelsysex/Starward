using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.GameInstall.HotUpdate;

namespace Starward.GameInstall;

/// <summary>
/// 安装任务同时按渠道和包标识区分，不沿用 GameId 仅比较 Id 的展示层语义。
/// </summary>
public sealed class GameInstallIdentity : IEqualityComparer<GameId>
{
    public static GameInstallIdentity Comparer { get; } = new();

    private GameInstallIdentity() { }

    public bool Equals(GameId? x, GameId? y) => x?.GameBiz == y?.GameBiz && x?.Id == y?.Id;

    public int GetHashCode(GameId obj) => HashCode.Combine(obj.GameBiz, obj.Id);


    public static bool IsSupported(GameId? gameId, GameInstallOperation operation)
    {
        if (gameId is null || string.IsNullOrWhiteSpace(gameId.Id))
        {
            return false;
        }
        GameBiz biz = gameId.GameBiz;
        if (biz.IsHypergryph())
        {
            return operation is GameInstallOperation.Install or GameInstallOperation.Update or GameInstallOperation.Uninstall
                && HypergryphGameId.FromGameBiz(biz) is { HasVerifiedPackageContract: true }
                && GameId.FromHypergryphGameBiz(biz)?.Id == gameId.Id;
        }
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            return false;
        }
        // 崩坏 3 的国际服子服共享 GameBiz，各有独立安装目录和任务。
        if (GameId.FromGameBiz(biz)?.Id != gameId.Id
            && !(biz.Value == GameBiz.bh3_global && gameId.Id is GameId.bh3_jp or GameId.bh3_kr or GameId.bh3_os or GameId.bh3_asia))
        {
            return false;
        }
        return operation switch
        {
            GameInstallOperation.UpdateCutscene or GameInstallOperation.HotUpdate => GenshinHotUpdateService.IsSupported(biz),
            GameInstallOperation.Install or GameInstallOperation.Update or GameInstallOperation.Predownload
                or GameInstallOperation.Repair or GameInstallOperation.UpdatePlugin or GameInstallOperation.PreMerge
                or GameInstallOperation.Uninstall => true,
            _ => false,
        };
    }


    public static void ValidateTask(GameId gameId, GameInstallOperation operation)
    {
        if (operation == GameInstallOperation.Uninstall || !IsSupported(gameId, operation))
        {
            throw new NotSupportedException($"Unsupported package task: {gameId} ({operation}).");
        }
    }


    public static void ValidateUninstall(GameId gameId)
    {
        if (!IsSupported(gameId, GameInstallOperation.Uninstall))
        {
            throw new NotSupportedException($"Uninstall is not verified for {gameId}.");
        }
    }
}
