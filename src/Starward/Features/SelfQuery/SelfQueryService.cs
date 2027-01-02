// 文件说明：SelfQueryService 业务服务，封装该功能域的数据访问、外部调用或流程编排。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using Dapper;
using Microsoft.Extensions.Logging;
using Starward.Core;
using Starward.Core.SelfQuery;
using Starward.Features.Database;
using Starward.Features;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.SelfQuery;

internal class SelfQueryService
{


    private readonly ILogger<SelfQueryService> _logger;


    private readonly HttpClient _httpClient;
    private SelfQueryClient? _session;


    public SelfQueryService(ILogger<SelfQueryService> logger, HttpClient httpClient)
    {
        _logger = logger;
        _httpClient = httpClient;
    }


    public SelfQueryUserInfo? UserInfo => _session?.UserInfo;


    private static void EnsureSelfQuerySupported(GameBiz gameBiz)
    {
        if (!GameFeatureConfig.FromGameBiz(gameBiz).SupportedPages.Contains(nameof(SelfQueryPage)))
        {
            throw new NotSupportedException($"SelfQuery is not supported for {gameBiz}.");
        }
    }


    private static void EnsureSelfQueryGame(GameBiz gameBiz, GameBiz game)
    {
        EnsureSelfQuerySupported(gameBiz);
        if (gameBiz.ToGame() != game)
        {
            throw new NotSupportedException($"{gameBiz} is not supported for {game} SelfQuery data.");
        }
    }


    public async Task<SelfQueryUserInfo> InitializeAsync(string url, GameBiz gameBiz)
    {
        EnsureSelfQuerySupported(gameBiz);
        var session = _session = new SelfQueryClient(_httpClient);
        var info = await session.InitializeAsync(url, gameBiz);
        EnsureCurrent(session, default);
        if (info.Uid <= 0 || info.GameBiz != gameBiz)
        {
            Reset();
            throw new InvalidOperationException("Invalid query account.");
        }
        return info;
    }


    private SelfQueryClient GetSession(GameBiz gameBiz, GameBiz game, long uid)
    {
        EnsureSelfQueryGame(gameBiz, game);
        var session = _session;
        if (session?.UserInfo is not { } info || info.GameBiz != gameBiz || uid <= 0 || info.Uid != uid)
        {
            throw new InvalidOperationException("Not initialized.");
        }
        return session;
    }


    private void EnsureCurrent(SelfQueryClient session, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(session, _session))
        {
            throw new OperationCanceledException("Query account changed.");
        }
    }


    public void Reset()
    {
        _session = null;
    }


    #region Genshin



    public List<long> GetGenshinUids(GameBiz gameBiz)
    {
        EnsureSelfQueryGame(gameBiz, GameBiz.hk4e);
        using var dapper = DatabaseService.CreateConnection();
        return dapper.Query<long>("SELECT DISTINCT Uid FROM GenshinQueryItem;").ToList();
    }



    public (long Add, long Sub) GetGenshinQueryItemsNumSum(GameBiz gameBiz, long uid, GenshinQueryType type)
    {
        EnsureSelfQueryGame(gameBiz, GameBiz.hk4e);
        using var dapper = DatabaseService.CreateConnection();
        long add = dapper.QueryFirstOrDefault<long>("""
            SELECT IFNULL(SUM(AddNum), 0) FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type AND AddNum>0;
            """, new { uid, type });
        long sub = dapper.QueryFirstOrDefault<long>("""
            SELECT IFNULL(SUM(AddNum), 0) FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type AND AddNum<0;
            """, new { uid, type });
        return (add, sub);
    }




    private long GetGenshinLastId(long uid, GenshinQueryType type)
    {
        using var dapper = DatabaseService.CreateConnection();
        return dapper.QueryFirstOrDefault<long>("""
            SELECT Id FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type ORDER BY Id DESC LIMIT 1;
            """, new { uid, type });
    }




    private int InsertGenshinQueryItems(long uid, GenshinQueryType type, List<GenshinQueryItem> items, bool all = false)
    {
        using var dapper = DatabaseService.CreateConnection();
        int oldCount = dapper.QueryFirstOrDefault<int>("""
            SELECT COUNT(*) FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type;
            """, new { uid, type });
        using var t = dapper.BeginTransaction();
        if (all)
        {
            var months = items.GroupBy(x => (x.DateTime.Year, x.DateTime.Month)).Select(x => $"{x.Key.Year}-{x.Key.Month:D2}").Distinct().ToList();
            foreach (var month in months)
            {
                dapper.Execute($"""
                DELETE FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type AND DateTime LIKE @time;
                """, new { uid, type, time = month + "%" }, t);
            }
        }
        dapper.Execute("""
            INSERT OR REPLACE INTO GenshinQueryItem (Uid, Id, AddNum, Reason, DateTime, Type, Icon, Level, Quality, Name)
            VALUES (@Uid, @Id, @AddNum, @Reason, @DateTime, @Type, @Icon, @Level, @Quality, @Name);
            """, items, t);
        t.Commit();
        int newCount = dapper.QueryFirstOrDefault<int>("""
            SELECT COUNT(*) FROM GenshinQueryItem WHERE Uid=@uid AND Type=@type;
            """, new { uid, type });
        return newCount - oldCount;
    }






    public async Task<(long Add, long Sub)> UpdateGenshinQueryItemsAsync(GameBiz gameBiz, long uid, GenshinQueryType type, IProgress<int> progress, bool all = false, CancellationToken cancellationToken = default)
    {
        var session = GetSession(gameBiz, GameBiz.hk4e, uid);
        long lastId = GetGenshinLastId(uid, type);
        long endId = 0;
        var list = new List<GenshinQueryItem>(20);
        for (int i = 1; ; i++)
        {
            progress.Report(i);
            EnsureCurrent(session, cancellationToken);
            var temp_list = await session.GetGenshinQueryItemsAsync(type, endId, cancellationToken);
            EnsureCurrent(session, cancellationToken);
            foreach (var item in temp_list)
            {
                if (item.Uid != 0 && item.Uid != uid)
                {
                    throw new InvalidOperationException("Query account mismatch.");
                }
                item.Uid = uid;
            }
            list.AddRange(temp_list);
            if (temp_list.Count < 20)
            {
                break;
            }
            long nextId = temp_list[^1].Id;
            if (nextId == 0 || (endId != 0 && nextId >= endId))
            {
                throw new InvalidOperationException("Query pagination did not advance.");
            }
            endId = nextId;
            if (!all && endId <= lastId)
            {
                break;
            }
        }
        EnsureCurrent(session, cancellationToken);
        InsertGenshinQueryItems(uid, type, list, all);
        return GetGenshinQueryItemsNumSum(gameBiz, uid, type);
    }



    #endregion




    #region Star Rail



    public List<long> GetStarRailUids(GameBiz gameBiz)
    {
        EnsureSelfQueryGame(gameBiz, GameBiz.hkrpg);
        using var dapper = DatabaseService.CreateConnection();
        return dapper.Query<long>("SELECT DISTINCT Uid FROM StarRailQueryItem;").ToList();
    }




    public (long Add, long Sub) GetStarRailQueryItemsNumSum(GameBiz gameBiz, long uid, StarRailQueryType type)
    {
        EnsureSelfQueryGame(gameBiz, GameBiz.hkrpg);
        using var dapper = DatabaseService.CreateConnection();
        long add = dapper.QueryFirstOrDefault<long>("""
            SELECT IFNULL(SUM(AddNum), 0) FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type AND AddNum>0;
            """, new { uid, type });
        long sub = dapper.QueryFirstOrDefault<long>("""
            SELECT IFNULL(SUM(AddNum), 0) FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type AND AddNum<0;
            """, new { uid, type });
        return (add, sub);
    }



    private long GetStarRailLastId(long uid, StarRailQueryType type)
    {
        using var dapper = DatabaseService.CreateConnection();
        return dapper.QueryFirstOrDefault<long>("""
            SELECT Id FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type ORDER BY Id DESC LIMIT 1;
            """, new { uid, type });
    }




    private int InsertStarRailQueryItems(long uid, StarRailQueryType type, List<StarRailQueryItem> items, bool all = false)
    {
        using var dapper = DatabaseService.CreateConnection();
        int oldCount = dapper.QueryFirstOrDefault<int>("""
            SELECT COUNT(*) FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type;
            """, new { uid, type });
        using var t = dapper.BeginTransaction();
        if (all)
        {
            var months = items.GroupBy(x => (x.Time.Year, x.Time.Month)).Select(x => $"{x.Key.Year}-{x.Key.Month:D2}").Distinct().ToList();
            foreach (var month in months)
            {
                dapper.Execute($"""
                DELETE FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type AND Time LIKE @time;
                """, new { uid, type, time = month + "%" }, t);
            }
        }
        dapper.Execute("""
            INSERT OR REPLACE INTO StarRailQueryItem(Id, Uid, Type, Action, AddNum, Time, RelicName, RelicLevel, RelicRarity, EquipmentName, EquipmentLevel, EquipmentRarity)
            VALUES (@Id, @Uid, @Type, @Action, @AddNum, @Time, @RelicName, @RelicLevel, @RelicRarity, @EquipmentName, @EquipmentLevel, @EquipmentRarity);
            """, items, t);
        t.Commit();
        int newCount = dapper.QueryFirstOrDefault<int>("""
            SELECT COUNT(*) FROM StarRailQueryItem WHERE Uid=@uid AND Type=@type;
            """, new { uid, type });
        return newCount - oldCount;
    }




    public async Task<(long Add, long Sub)> UpdateStarRailQueryItemsAsync(GameBiz gameBiz, long uid, StarRailQueryType type, IProgress<int> progress, bool all = false, CancellationToken cancellationToken = default)
    {
        var session = GetSession(gameBiz, GameBiz.hkrpg, uid);
        long lastId = GetStarRailLastId(uid, type);
        var list = new List<StarRailQueryItem>(20);
        long endId = 0;
        for (int i = 1; ; i++)
        {
            progress.Report(i);
            EnsureCurrent(session, cancellationToken);
            var temp_list = await session.GetStarRailQueryItemsAsync(type, endId, 20, null, null, cancellationToken);
            EnsureCurrent(session, cancellationToken);
            foreach (var item in temp_list)
            {
                if (item.Uid != 0 && item.Uid != uid)
                {
                    throw new InvalidOperationException("Query account mismatch.");
                }
                item.Uid = uid;
            }
            list.AddRange(temp_list);
            if (temp_list.Count < 20)
            {
                break;
            }
            long nextId = temp_list[^1].Id;
            if (nextId == 0 || (endId != 0 && nextId >= endId))
            {
                throw new InvalidOperationException("Query pagination did not advance.");
            }
            endId = nextId;
            if (!all && endId <= lastId)
            {
                break;
            }
        }
        EnsureCurrent(session, cancellationToken);
        InsertStarRailQueryItems(uid, type, list, all);
        return GetStarRailQueryItemsNumSum(gameBiz, uid, type);
    }





    #endregion




    #region ZZZ



    public List<long> GetZZZUids(GameBiz gameBiz)
    {
        EnsureSelfQueryGame(gameBiz, GameBiz.nap);
        using var dapper = DatabaseService.CreateConnection();
        return dapper.Query<long>("SELECT DISTINCT Uid FROM ZZZQueryItem;").ToList();
    }



    public (long Add, long Sub) GetZZZQueryItemsNumSum(GameBiz gameBiz, long uid, ZZZQueryType type)
    {
        EnsureSelfQueryGame(gameBiz, GameBiz.nap);
        using var dapper = DatabaseService.CreateConnection();
        long add = 0, sub = 0;
        if (type is ZZZQueryType.PurchaseGift)
        {
            add = dapper.QueryFirstOrDefault<long>("""
                SELECT COUNT(*) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type;
                """, new { uid, type });
        }
        else
        {
            add = dapper.QueryFirstOrDefault<long>("""
                SELECT IFNULL(SUM(AddNum), 0) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type AND AddNum>0;
                """, new { uid, type });
            sub = dapper.QueryFirstOrDefault<long>("""
                SELECT IFNULL(SUM(AddNum), 0) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type AND AddNum<0;
                """, new { uid, type });
        }
        return (add, sub);
    }




    private long GetZZZLastId(long uid, ZZZQueryType type)
    {
        using var dapper = DatabaseService.CreateConnection();
        return dapper.QueryFirstOrDefault<long>("""
            SELECT Id FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type ORDER BY Id DESC LIMIT 1;
            """, new { uid, type });
    }




    private int InsertZZZQueryItems(long uid, ZZZQueryType type, List<ZZZQueryItem> items, bool all = false)
    {
        using var dapper = DatabaseService.CreateConnection();
        int oldCount = dapper.QueryFirstOrDefault<int>("""
            SELECT COUNT(*) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type;
            """, new { uid, type });
        using var t = dapper.BeginTransaction();
        if (all)
        {
            var months = items.GroupBy(x => (x.DateTime.Year, x.DateTime.Month)).Select(x => $"{x.Key.Year}-{x.Key.Month:D2}").Distinct().ToList();
            foreach (var month in months)
            {
                dapper.Execute($"""
                DELETE FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type AND DateTime LIKE @time;
                """, new { uid, type, time = month + "%" }, t);
            }
        }
        dapper.Execute("""
            INSERT OR REPLACE INTO ZZZQueryItem(Id, Uid, Type, Reason, AddNum, DateTime, EquipName, EquipRarity, EquipLevel, WeaponName, WeaponRarity, WeaponLevel, ClientIp, ActionName, CardType, ItemName)
            VALUES (@Id, @Uid, @Type, @Reason, @AddNum, @DateTime, @EquipName, @EquipRarity, @EquipLevel, @WeaponName, @WeaponRarity, @WeaponLevel, @ClientIp, @ActionName, @CardType, @ItemName);
            """, items, t);
        t.Commit();
        int newCount = dapper.QueryFirstOrDefault<int>("""
            SELECT COUNT(*) FROM ZZZQueryItem WHERE Uid=@uid AND Type=@type;
            """, new { uid, type });
        return newCount - oldCount;
    }






    public async Task<(long Add, long Sub)> UpdateZZZQueryItemsAsync(GameBiz gameBiz, long uid, ZZZQueryType type, IProgress<int> progress, bool all = false, CancellationToken cancellationToken = default)
    {
        var session = GetSession(gameBiz, GameBiz.nap, uid);
        long lastId = GetZZZLastId(uid, type);
        long endId = 0;
        var list = new List<ZZZQueryItem>(20);
        for (int i = 1; ; i++)
        {
            progress.Report(i);
            EnsureCurrent(session, cancellationToken);
            var temp_list = await session.GetZZZQueryItemsAsync(type, endId, 20, null, null, cancellationToken);
            EnsureCurrent(session, cancellationToken);
            foreach (var item in temp_list)
            {
                if (item.Uid != 0 && item.Uid != uid)
                {
                    throw new InvalidOperationException("Query account mismatch.");
                }
                item.Uid = uid;
            }
            list.AddRange(temp_list);
            if (temp_list.Count < 20)
            {
                break;
            }
            long nextId = temp_list[^1].Id;
            if (nextId == 0 || (endId != 0 && nextId >= endId))
            {
                throw new InvalidOperationException("Query pagination did not advance.");
            }
            endId = nextId;
            if (!all && endId <= lastId)
            {
                break;
            }
        }
        EnsureCurrent(session, cancellationToken);
        InsertZZZQueryItems(uid, type, list, all);
        return GetZZZQueryItemsNumSum(gameBiz, uid, type);
    }



    #endregion


}
