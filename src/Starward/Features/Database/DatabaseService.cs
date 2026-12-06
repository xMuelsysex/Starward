using Dapper;
using Microsoft.Data.Sqlite;
using SharpSevenZip;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.GameLauncher;
using Starward.Features.GameSelector;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.IO.Hashing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text.Json;

namespace Starward.Features.Database;

internal static class DatabaseService
{


    private static string _databasePath;


    private static string _connectionString;


    private static Lock _lock = new();


    static DatabaseService()
    {
        SqlMapper.AddTypeHandler(new DapperSqlMapper.DateTimeOffsetHandler());
        SqlMapper.AddTypeHandler(new DapperSqlMapper.TravelersDiaryPrimogemsMonthGroupStatsListHandler());
        SqlMapper.AddTypeHandler(new DapperSqlMapper.TrailblazeCalendarMonthDataGroupByListHandler());
        SqlMapper.AddTypeHandler(new DapperSqlMapper.StringListHandler());
        SqlMapper.AddTypeHandler(new DapperSqlMapper.GameBizHandler());
    }




    public static SqliteConnection CreateConnection()
    {
        var con = new SqliteConnection(_connectionString);
        con.Open();
        con.Execute("PRAGMA busy_timeout = 5000;");
        return con;
    }



    public static void SetDatabase(string folder)
    {
        if (Directory.Exists(folder))
        {
            _databasePath = Path.GetFullPath(Path.Combine(folder, "StarwardDatabase.db"));
            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = true,
                DefaultTimeout = 10,
            }.ToString();
            InitializeDatabase();
        }
    }



    private const int TargetDatabaseVersion = 27;


    private static void InitializeDatabase()
    {
        lock (_lock)
        {
            using var con = CreateConnection();
            int version = con.QueryFirstOrDefault<int>("PRAGMA USER_VERSION;");
            if (version == 0)
            {
                con.Execute("PRAGMA JOURNAL_MODE = WAL;");
            }
            foreach (var sql in DatabaseSqls.Skip(version))
            {
                con.Execute(sql);
            }
            if (version < TargetDatabaseVersion)
            {
                ConvergeToV27(con);
            }
        }
    }


    private static void ConvergeToV27(SqliteConnection con)
    {
        using var tx = con.BeginTransaction();

        const string zeroInteger = "INTEGER DEFAULT 0 NOT NULL";
        EnsureColumns(con, tx, "StarRailApocalypticShadowInfo", ("ExtraStarNum", zeroInteger), ("TierceBossIcon", "TEXT"));
        EnsureColumns(con, tx, "StarRailPureFictionInfo", ("ExtraStarNum", zeroInteger));
        EnsureColumns(con, tx, "StarRailForgottenHallInfo", ("ExtraStarNum", zeroInteger));
        EnsureColumns(con, tx, "ZZZDeadlyAssaultInfo", ("HasHard", zeroInteger), ("HardTotalScore", zeroInteger), ("HardTotalStar", zeroInteger));

        con.Execute(Sql_EnsurePlayTimeStats, transaction: tx);

        var settingColumns = GetTableColumns(con, tx, "Setting");
        if (!settingColumns.Contains("GameId"))
        {
            con.Execute(Sql_MigrateSettingToGameId, transaction: tx);
        }

        con.Execute(Sql_EnsureCacheGamePassportTables, transaction: tx);
        EnsureColumns(con, tx, "GameEntry", ("InstallDirectories", "TEXT"));

        MigrateLegacySelections(con, tx);

        EnsureColumns(con, tx, "GameRecordRole", ("Aid", zeroInteger));
        con.Execute(Sql_EnsureArknightsGachaTables, transaction: tx);
        EnsureArknightsGachaRecordSchemaAndMigrate(con, tx);

        con.Execute($"PRAGMA USER_VERSION = {TargetDatabaseVersion};", transaction: tx);
        tx.Commit();
    }


    private static void EnsureArknightsGachaRecordSchemaAndMigrate(SqliteConnection con, SqliteTransaction tx)
    {
        var gachaColumns = GetTableColumns(con, tx, "ArknightsGachaRecord");
        bool missingGameBiz = !gachaColumns.Contains("GameBiz");
        bool hasLegacyTableUnique = con.QueryFirstOrDefault<int>("""
            SELECT COUNT(*)
            FROM pragma_index_list('ArknightsGachaRecord')
            WHERE origin = 'u';
            """, transaction: tx) > 0;

        if (missingGameBiz || hasLegacyTableUnique)
        {
            string gameBizExpr = gachaColumns.Contains("GameBiz") ? "COALESCE(NULLIF(GameBiz, ''), 'arknights_cn')" : "'arknights_cn'";
            string gachaPoolIdExpr = gachaColumns.Contains("GachaPoolId") ? "GachaPoolId" : "NULL";
            string itemIdExpr = gachaColumns.Contains("ItemId") ? "ItemId" : "NULL";
            string itemTypeExpr = gachaColumns.Contains("ItemType") ? "ItemType" : "NULL";
            string seqIdExpr = gachaColumns.Contains("SeqId") ? "SeqId" : "NULL";

            con.Execute($"""
                DROP TABLE IF EXISTS ArknightsGachaRecord_dg_tmp;
                CREATE TABLE ArknightsGachaRecord_dg_tmp
                (
                    GameBiz      TEXT    NOT NULL DEFAULT 'arknights_cn',
                    Uid          INTEGER NOT NULL,
                    CategoryId   TEXT,
                    CategoryName TEXT,
                    PoolName     TEXT,
                    GachaPoolId  TEXT,
                    ItemId       TEXT,
                    ItemType     TEXT,
                    CharName     TEXT    NOT NULL,
                    Rarity       INTEGER NOT NULL,
                    IsNew        INTEGER,
                    Position     INTEGER NOT NULL,
                    GachaTs      INTEGER NOT NULL,
                    SeqId        TEXT,
                    Lang         TEXT
                );
                INSERT INTO ArknightsGachaRecord_dg_tmp
                    (GameBiz, Uid, CategoryId, CategoryName, PoolName, GachaPoolId, ItemId, ItemType, CharName, Rarity, IsNew, Position, GachaTs, SeqId, Lang)
                SELECT
                    {gameBizExpr}, Uid, CategoryId, CategoryName, PoolName, {gachaPoolIdExpr}, {itemIdExpr}, {itemTypeExpr}, CharName, Rarity, IsNew, Position, GachaTs, {seqIdExpr}, Lang
                FROM ArknightsGachaRecord;
                DROP TABLE ArknightsGachaRecord;
                ALTER TABLE ArknightsGachaRecord_dg_tmp RENAME TO ArknightsGachaRecord;
                """, transaction: tx);
        }
        else
        {
            EnsureColumns(con, tx, "ArknightsGachaRecord", ("GachaPoolId", "TEXT"), ("ItemId", "TEXT"), ("ItemType", "TEXT"), ("SeqId", "TEXT"));
        }

        con.Execute("""
            DROP INDEX IF EXISTS IX_ArknightsGachaRecord_Uid_Cursor;
            DROP INDEX IF EXISTS IX_ArknightsGachaRecord_GameBiz_Uid_Cursor;
            """, transaction: tx);
        con.Execute(Sql_EnsureArknightsGachaRecordIndexes, transaction: tx);

        if (GetTableColumns(con, tx, "ArknightsGachaItem").Count > 0)
        {
            bool hasCategory = GetTableColumns(con, tx, "ArknightsGachaCategory").Count > 0;
            string categoryName = hasCategory ? "(SELECT Name FROM ArknightsGachaCategory WHERE Id = item.GachaType)" : "NULL";
            con.Execute($"""
                INSERT OR IGNORE INTO ArknightsGachaRecord
                    (GameBiz, Uid, CategoryId, CategoryName, PoolName, ItemId, ItemType, CharName, Rarity, IsNew, Position, GachaTs, Lang)
                SELECT
                    'arknights_cn',
                    Uid,
                    CASE GachaType
                        WHEN @hNormal THEN 'normal'
                        WHEN @hClassic THEN 'classic'
                        WHEN @hSpecial THEN 'special'
                        WHEN @hSpringFest THEN 'spring_fest'
                        WHEN @hSummerFest THEN 'summer_fest'
                        WHEN @hAnniverFest THEN 'anniver_fest'
                        ELSE CAST(GachaType AS TEXT)
                    END,
                    {categoryName},
                    PoolName,
                    NULL,
                    ItemType,
                    Name,
                    CASE WHEN RankType > 0 THEN RankType - 1 ELSE 0 END,
                    IsNew,
                    Position,
                    GachaTs,
                    Lang
                FROM ArknightsGachaItem AS item;
                """, new
            {
                hNormal = GetStableArknightsCategoryHash("normal"),
                hClassic = GetStableArknightsCategoryHash("classic"),
                hSpecial = GetStableArknightsCategoryHash("special"),
                hSpringFest = GetStableArknightsCategoryHash("spring_fest"),
                hSummerFest = GetStableArknightsCategoryHash("summer_fest"),
                hAnniverFest = GetStableArknightsCategoryHash("anniver_fest"),
            }, transaction: tx);
        }
    }


    private static int GetStableArknightsCategoryHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char ch in value)
            {
                hash ^= ch;
                hash *= 16777619;
            }
            int result = (int)(hash & 0x7FFFFFFF);
            return result == 0 ? 1 : result;
        }
    }


    private sealed class LegacyInstallMergeState(GameId gameId)
    {
        public GameId GameId { get; } = gameId;

        public GameEntry? ExistingEntry { get; set; }

        public string? UpperInstallPath { get; set; }

        public bool? UpperRemovable { get; set; }

        public bool HasLegacyDirectoriesRecord { get; set; }

        public string? LegacyDirectoriesSelectedPath { get; set; }

        public bool LegacyDirectoriesSelectedRemovable { get; set; }

        public List<GameInstallDirectory> LegacyDirectories { get; } = [];

        public List<GameInstallDirectory> LegacySingleCandidates { get; } = [];
    }


    private static void MigrateLegacySelections(SqliteConnection con, SqliteTransaction tx)
    {
        con.Execute("""
            INSERT OR IGNORE INTO Setting (Key, GameId, Value)
            SELECT 'LastSelectGameRecordRole', substr(Key, length('last_select_game_record_role_') + 1), Value
            FROM Setting WHERE GameId = '' AND Key GLOB 'last_select_game_record_role_*';

            INSERT OR IGNORE INTO Setting (Key, GameId, Value)
            SELECT 'ArknightsGachaUid', CASE WHEN Key IN ('arknights_gacha_uid', 'arknights_gacha_uid_arknights_cn') THEN ''
                                            ELSE substr(Key, length('arknights_gacha_uid_') + 1) END, Value
            FROM Setting WHERE GameId = '' AND (Key = 'arknights_gacha_uid' OR Key GLOB 'arknights_gacha_uid_*')
            ORDER BY Key;

            INSERT OR IGNORE INTO Setting (Key, GameId, Value)
            SELECT 'HypergryphServerSwitchPayloadPath', substr(Key, length('hypergryph_server_switch_payload_path_') + 1), Value
            FROM Setting WHERE GameId = '' AND Key GLOB 'hypergryph_server_switch_payload_path_*';
            """, transaction: tx);

        var existingEntries = con.Query<GameEntry>("SELECT * FROM GameEntry;", transaction: tx)
            .ToDictionary(x => x.GameId, StringComparer.Ordinal);

        var settings = con.Query<(string Key, string GameId, string? Value)>("""
            SELECT Key, GameId, Value FROM Setting
            WHERE Key IN ('InstallPath', 'InstallPathRemovable')
               OR (GameId = '' AND (Key GLOB 'install_path_*' OR Key GLOB 'install_directories_*'));
            """, transaction: tx).ToDictionary(x => (x.Key, x.GameId), x => x.Value);

        var states = new Dictionary<string, LegacyInstallMergeState>(StringComparer.Ordinal);

        LegacyInstallMergeState GetOrAddState(GameId gameId)
        {
            if (!states.TryGetValue(gameId.Id, out LegacyInstallMergeState? state))
            {
                state = new LegacyInstallMergeState(gameId);
                if (existingEntries.TryGetValue(gameId.Id, out GameEntry? existing))
                {
                    state.ExistingEntry = existing;
                }
                states[gameId.Id] = state;
            }
            return state;
        }

        foreach (var (key, identity) in settings.Keys.Where(x => x.Key == "InstallPath").OrderBy(x => x.GameId, StringComparer.Ordinal))
        {
            int separator = identity.IndexOf('-');
            if (separator <= 0 || separator >= identity.Length - 1)
            {
                continue;
            }
            string? path = NormalizeDirectoryPath(settings[(key, identity)]);
            if (path is null)
            {
                continue;
            }
            GameId gameId = new(identity[(separator + 1)..], identity[..separator]);
            var state = GetOrAddState(gameId);
            state.UpperInstallPath ??= path;
            if (settings.TryGetValue(("InstallPathRemovable", identity), out string? rawRemovable) && bool.TryParse(rawRemovable, out bool parsedRemovable))
            {
                state.UpperRemovable = parsedRemovable;
            }
        }

        const string directoriesPrefix = "install_directories_";
        const string pathPrefix = "install_path_";
        const string removablePrefix = "install_path_removable_";
        var games = settings.Keys.Where(x => x.GameId.Length == 0)
            .Select(x => x.Key.StartsWith(directoriesPrefix, StringComparison.Ordinal) ? x.Key[directoriesPrefix.Length..]
                       : x.Key.StartsWith(pathPrefix, StringComparison.Ordinal) && !x.Key.StartsWith(removablePrefix, StringComparison.Ordinal) ? x.Key[pathPrefix.Length..] : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal);

        foreach (string game in games)
        {
            if (ResolveLegacyGameId(game) is not GameId gameId)
            {
                continue;
            }
            var state = GetOrAddState(gameId);
            if (settings.TryGetValue((directoriesPrefix + game, ""), out string? json)
                && TryDeserializeInstallDirectories(json, out GameInstallDirectories? legacyDirs)
                && legacyDirs is not null)
            {
                state.HasLegacyDirectoriesRecord = true;
                var normalizedList = new List<GameInstallDirectory>();
                if (legacyDirs.Directories is not null)
                {
                    foreach (GameInstallDirectory? dir in legacyDirs.Directories)
                    {
                        if (dir is not null && NormalizeDirectoryPath(dir.Path) is string normalizedPath)
                        {
                            UpsertCandidate(normalizedList, normalizedPath, dir.Removable, overwriteExisting: true);
                            UpsertCandidate(state.LegacyDirectories, normalizedPath, dir.Removable, overwriteExisting: false);
                        }
                    }
                }
                string? normalizedSelected = NormalizeDirectoryPath(legacyDirs.SelectedPath);
                if (normalizedSelected is not null && state.LegacyDirectoriesSelectedPath is null)
                {
                    GameInstallDirectory? matched = normalizedList.FirstOrDefault(x => string.Equals(x.Path, normalizedSelected, StringComparison.OrdinalIgnoreCase));
                    state.LegacyDirectoriesSelectedPath = matched?.Path ?? normalizedSelected;
                    state.LegacyDirectoriesSelectedRemovable = matched?.Removable ?? false;
                }
                continue;
            }

            if (NormalizeDirectoryPath(settings.GetValueOrDefault((pathPrefix + game, ""))) is string singlePath)
            {
                bool removable = bool.TryParse(settings.GetValueOrDefault((removablePrefix + game, "")), out bool parsed) && parsed;
                UpsertCandidate(state.LegacySingleCandidates, singlePath, removable, overwriteExisting: false);
            }
        }

        foreach (LegacyInstallMergeState state in states.Values)
        {
            var candidates = new List<GameInstallDirectory>();
            if (state.ExistingEntry is GameEntry existing)
            {
                if (TryDeserializeInstallDirectories(existing.InstallDirectories, out GameInstallDirectories? existingDirs)
                    && existingDirs?.Directories is not null)
                {
                    foreach (GameInstallDirectory? dir in existingDirs.Directories)
                    {
                        if (dir is not null && NormalizeDirectoryPath(dir.Path) is string normalizedPath)
                        {
                            UpsertCandidate(candidates, normalizedPath, dir.Removable, overwriteExisting: false);
                        }
                    }
                }
                if (NormalizeDirectoryPath(existing.InstallPath) is string existingPath)
                {
                    UpsertCandidate(candidates, existingPath, existing.Removable, overwriteExisting: false);
                }
            }

            foreach (GameInstallDirectory dir in state.LegacyDirectories)
            {
                UpsertCandidate(candidates, dir.Path, dir.Removable, overwriteExisting: false);
            }
            if (state.LegacyDirectoriesSelectedPath is not null)
            {
                UpsertCandidate(candidates, state.LegacyDirectoriesSelectedPath, state.LegacyDirectoriesSelectedRemovable, overwriteExisting: false);
            }
            if (state.UpperInstallPath is not null)
            {
                bool upperRemovable = state.UpperRemovable ?? FindCandidateRemovable(candidates, state.UpperInstallPath);
                UpsertCandidate(candidates, state.UpperInstallPath, upperRemovable, overwriteExisting: state.UpperRemovable.HasValue);
            }
            foreach (GameInstallDirectory dir in state.LegacySingleCandidates)
            {
                UpsertCandidate(candidates, dir.Path, dir.Removable, overwriteExisting: false);
            }

            string? selectedPath = null;
            bool selectedRemovable = false;
            if (state.ExistingEntry is not null && NormalizeDirectoryPath(state.ExistingEntry.InstallPath) is string currentPath)
            {
                selectedPath = currentPath;
                selectedRemovable = state.ExistingEntry.Removable;
            }
            else if (state.UpperInstallPath is not null)
            {
                selectedPath = state.UpperInstallPath;
                selectedRemovable = state.UpperRemovable ?? FindCandidateRemovable(candidates, state.UpperInstallPath);
            }
            else if (state.HasLegacyDirectoriesRecord)
            {
                if (state.LegacyDirectoriesSelectedPath is not null)
                {
                    selectedPath = state.LegacyDirectoriesSelectedPath;
                    selectedRemovable = state.LegacyDirectoriesSelectedRemovable;
                }
                else
                {
                    selectedPath = null;
                    selectedRemovable = false;
                }
            }
            else if (state.LegacySingleCandidates.Count > 0)
            {
                selectedPath = state.LegacySingleCandidates[0].Path;
                selectedRemovable = state.LegacySingleCandidates[0].Removable;
            }

            string? serializedDirectories = candidates.Count > 0
                ? JsonSerializer.Serialize(new GameInstallDirectories(candidates, null), GameInstallDirectoriesJsonContext.Default.GameInstallDirectories)
                : null;

            if (selectedPath is null && serializedDirectories is null)
            {
                continue;
            }

            GameId gameId = state.GameId;
            string launcherId = gameId.GameBiz.Value switch
            {
                GameBiz.hk4e_bilibili => LauncherConfigModel.BiliGI.Id,
                GameBiz.hkrpg_bilibili => LauncherConfigModel.BiliHSR.Id,
                GameBiz.nap_bilibili => LauncherConfigModel.BiliZZZ.Id,
                _ when gameId.GameBiz.IsHypergryph() => LauncherConfigModel.HypergryphLauncherId,
                _ when gameId.GameBiz.Server == "cn" => LauncherConfigModel.miHoYo.Id,
                _ => LauncherConfigModel.HoYoverse.Id,
            };

            con.Execute("""
                INSERT INTO GameEntry (GameId, GameBiz, LauncherId, InstallPath, InstallDirectories, Removable, IsPinned, PinnedOrder)
                VALUES (@Id, @GameBiz, @launcherId, @selectedPath, @serializedDirectories, @selectedRemovable, 0, 0)
                ON CONFLICT (GameId) DO UPDATE SET
                    InstallPath        = CASE WHEN GameEntry.InstallPath IS NULL THEN excluded.InstallPath ELSE GameEntry.InstallPath END,
                    Removable          = CASE WHEN GameEntry.InstallPath IS NULL THEN excluded.Removable ELSE GameEntry.Removable END,
                    InstallDirectories = excluded.InstallDirectories;
                """, new { gameId.Id, GameBiz = gameId.GameBiz.Value, launcherId, selectedPath, serializedDirectories, selectedRemovable }, tx);
        }
    }


    private static bool TryDeserializeInstallDirectories(string? json, out GameInstallDirectories? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }
        try
        {
            result = JsonSerializer.Deserialize(json, GameInstallDirectoriesJsonContext.Default.GameInstallDirectories);
            return result is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }


    private static string? NormalizeDirectoryPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        return Path.TrimEndingDirectorySeparator(path.Trim());
    }


    private static void UpsertCandidate(List<GameInstallDirectory> list, string normalizedPath, bool removable, bool overwriteExisting)
    {
        int index = list.FindIndex(x => string.Equals(x.Path, normalizedPath, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            if (overwriteExisting)
            {
                list[index] = new GameInstallDirectory(normalizedPath, removable);
            }
        }
        else
        {
            list.Add(new GameInstallDirectory(normalizedPath, removable));
        }
    }


    private static bool FindCandidateRemovable(List<GameInstallDirectory> list, string normalizedPath)
    {
        return list.FirstOrDefault(x => string.Equals(x.Path, normalizedPath, StringComparison.OrdinalIgnoreCase))?.Removable ?? false;
    }


    private static GameId? ResolveLegacyGameId(string gameBiz)
    {
        return gameBiz switch
        {
            "hk4e_cn" => new GameId(GameId.hk4e_cn, GameBiz.hk4e_cn),
            "hk4e_global" => new GameId(GameId.hk4e_global, GameBiz.hk4e_global),
            "hk4e_bilibili" => new GameId(GameId.hk4e_bili, GameBiz.hk4e_bilibili),
            "hkrpg_cn" => new GameId(GameId.hkrpg_cn, GameBiz.hkrpg_cn),
            "hkrpg_global" => new GameId(GameId.hkrpg_global, GameBiz.hkrpg_global),
            "hkrpg_bilibili" => new GameId(GameId.hkrpg_bili, GameBiz.hkrpg_bilibili),
            "nap_cn" => new GameId(GameId.nap_cn, GameBiz.nap_cn),
            "nap_global" => new GameId(GameId.nap_global, GameBiz.nap_global),
            "nap_bilibili" => new GameId(GameId.nap_bili, GameBiz.nap_bilibili),
            "bh3_cn" => new GameId(GameId.bh3_cn, GameBiz.bh3_cn),
            "bh3_global" => new GameId(GameId.bh3_glb, GameBiz.bh3_global),
            "bh3_jp" => new GameId(GameId.bh3_jp, GameBiz.bh3_global),
            "bh3_kr" => new GameId(GameId.bh3_kr, GameBiz.bh3_global),
            "bh3_os" or "bh3_overseas" => new GameId(GameId.bh3_os, GameBiz.bh3_global),
            "bh3_asia" or "bh3_tw" => new GameId(GameId.bh3_asia, GameBiz.bh3_global),
            "hyg_cn" => new GameId(GameId.hyg_cn, GameBiz.hyg_cn),
            "hyg_global" => new GameId(GameId.hyg_global, GameBiz.hyg_global),
            "abc_cn" => new GameId(GameId.abc_cn, "abc_cn"),
            "abc_global" => new GameId(GameId.abc_global, "abc_global"),
            "arknights_cn" => new GameId(GameId.arknights_cn, GameBiz.arknights_cn),
            "arknights_global" => new GameId(GameId.arknights_global, GameBiz.arknights_global),
            "arknights_bilibili" => new GameId(GameId.arknights_bilibili, GameBiz.arknights_bilibili),
            "endfield_cn" => new GameId(GameId.endfield_cn, GameBiz.endfield_cn),
            "endfield_global" => new GameId(GameId.endfield_global, GameBiz.endfield_global),
            "endfield_bilibili" => new GameId(GameId.endfield_bilibili, GameBiz.endfield_bilibili),
            _ => GameId.FromAnyGameBiz(gameBiz),
        };
    }


    private static void EnsureColumns(SqliteConnection con, SqliteTransaction tx, string table, params (string Name, string Definition)[] required)
    {
        var existing = GetTableColumns(con, tx, table);
        foreach (var (name, definition) in required)
        {
            if (!existing.Contains(name))
            {
                con.Execute($"ALTER TABLE {table} ADD COLUMN {name} {definition};", transaction: tx);
            }
        }
    }


    private static HashSet<string> GetTableColumns(SqliteConnection con, SqliteTransaction tx, string tableName)
    {
        var columns = con.Query<string>(
            "SELECT name FROM pragma_table_info(@tableName);",
            new { tableName },
            transaction: tx);
        return new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);
    }



    public static void BackupDatabase(string file)
    {
        using var backupCon = new SqliteConnection($"DataSource={file}; Pooling=False;");
        backupCon.Open();
        using var con = CreateConnection();
        con.Execute("VACUUM;", commandType: CommandType.Text);
        con.BackupDatabase(backupCon);
    }



    public static void AutoBackupToAppDataLocal()
    {
        try
        {
#if DEBUG
            return;
#endif
#pragma warning disable CS0162 // 检测到无法访问的代码
            string folder = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Starward\DatabaseBackup");
#pragma warning restore CS0162 // 检测到无法访问的代码
            Directory.CreateDirectory(folder);
            string hash = Convert.ToHexStringLower(XxHash3.Hash(MemoryMarshal.AsBytes(AppConfig.UserDataFolder.AsSpan())));
            string file = Path.Combine(folder, $"StarwardDatabase_AutoBackup_{hash}_{DateTime.Now:yyyyMMdd_HHmmss}.db");
            string archive = Path.ChangeExtension(file, ".7z");
            string archive_tmp = archive + ".tmp";
            string[] files = Directory.GetFiles(folder, $"StarwardDatabase_AutoBackup_{hash}_*.7z");
            if (files.Length == 0)
            {
                BackupDatabase(file);
                new SharpSevenZipCompressor().CompressFiles(archive_tmp, file);
                File.Move(archive_tmp, archive, true);
            }
            else
            {
                string last = files.OrderByDescending(File.GetLastWriteTime).First();
                if (DateTime.Now - File.GetLastWriteTime(last) > TimeSpan.FromDays(7))
                {
                    BackupDatabase(file);
                    new SharpSevenZipCompressor().CompressFiles(archive_tmp, file);
                    File.Move(archive_tmp, archive, true);
                    File.Delete(last);
                }
            }
            files = Directory.GetFiles(folder, $"StarwardDatabase_AutoBackup_{hash}_*.db");
            foreach (string item in files)
            {
                File.Delete(item);
            }
            files = Directory.GetFiles(folder, $"StarwardDatabase_AutoBackup_{hash}_*.tmp");
            foreach (string item in files)
            {
                File.Delete(item);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }




    private class KVT
    {

        public KVT() { }


        public KVT(string key, string value, DateTime time)
        {
            Key = key;
            Value = value;
            Time = time;
        }

        public string Key { get; set; }

        public string Value { get; set; }

        public DateTime Time { get; set; }
    }





    public static T? GetValue<T>(string key, out DateTime time, T? defaultValue = default)
    {
        time = DateTime.MinValue;
        try
        {
            using var con = CreateConnection();
            var kvt = con.QueryFirstOrDefault<KVT>("SELECT * FROM KVT WHERE Key = @key LIMIT 1;", new { key });
            if (kvt != null)
            {
                time = kvt.Time;
                var converter = TypeDescriptor.GetConverter(typeof(T));
                if (converter == null)
                {
                    return defaultValue;
                }
                return (T?)converter.ConvertFromString(kvt.Value);
            }
            else
            {
                return defaultValue;
            }
        }
        catch
        {
            return defaultValue;
        }
    }



    public static bool TryGetValue<T>(string key, out T? result, out DateTime time, T? defaultValue = default)
    {
        result = defaultValue;
        time = DateTime.MinValue;
        try
        {
            using var con = CreateConnection();
            var kvt = con.QueryFirstOrDefault<KVT>("SELECT * FROM KVT WHERE Key = @key LIMIT 1;", new { key });
            if (kvt != null)
            {
                time = kvt.Time;
                var converter = TypeDescriptor.GetConverter(typeof(T));
                if (converter == null)
                {
                    return false;
                }
                result = (T?)converter.ConvertFromString(kvt.Value);
                return true;
            }
            else
            {
                return false;
            }
        }
        catch
        {
            return false;
        }
    }



    public static void SetValue<T>(string key, T value, DateTime? time = null)
    {
        try
        {
            using var con = CreateConnection();
            con.Execute("INSERT OR REPLACE INTO KVT (Key, Value, Time) VALUES (@Key, @Value, @Time);", new KVT(key, value?.ToString() ?? "", time ?? DateTime.Now));

        }
        catch { }
    }





    #region Database Structure


    private static readonly List<string> DatabaseSqls =
    [
        Sql_v1,
        Sql_v2,
        Sql_v3,
        Sql_v4,
        Sql_v5,
        Sql_v6,
        Sql_v7,
        Sql_v8,
        Sql_v9,
        Sql_v10,
        Sql_v11,
        Sql_v12,
        Sql_v13,
        Sql_v14,
        Sql_v15,
        Sql_v16,
        Sql_v17,
        Sql_v18,
    ];


    private const string Sql_v1 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS KVT
        (
            Key   TEXT NOT NULL PRIMARY KEY,
            Value TEXT NOT NULL,
            Time  TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS GameAccount
        (
            SHA256  TEXT    NOT NULL PRIMARY KEY,
            GameBiz INTEGER NOT NULL,
            Uid     INTEGER NOT NULL,
            Name    TEXT    NOT NULL,
            Value   BLOB    NOT NULL,
            Time    TEXT    NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_GameAccount_GameBiz ON GameAccount (GameBiz);

        CREATE TABLE IF NOT EXISTS GachaLogUrl
        (
            GameBiz INTEGER NOT NULL,
            Uid     INTEGER NOT NULL,
            Url     TEXT    NOT NULL,
            Time    TEXT    NOT NULL,
            PRIMARY KEY (GameBiz, Uid)
        );

        CREATE TABLE IF NOT EXISTS GenshinGachaItem
        (
            Uid       INTEGER NOT NULL,
            Id        INTEGER NOT NULL,
            Name      TEXT    NOT NULL,
            Time      TEXT    NOT NULL,
            ItemId    INTEGER NOT NULL,
            ItemType  TEXT    NOT NULL,
            RankType  INTEGER NOT NULL,
            GachaType INTEGER NOT NULL,
            Count     INTEGER NOT NULL,
            Lang      TEXT,
            PRIMARY KEY (Uid, Id)
        );
        CREATE INDEX IF NOT EXISTS IX_GenshinGachaItem_Id ON GenshinGachaItem (Id);
        CREATE INDEX IF NOT EXISTS IX_GenshinGachaItem_RankType ON GenshinGachaItem (RankType);
        CREATE INDEX IF NOT EXISTS IX_GenshinGachaItem_GachaType ON GenshinGachaItem (GachaType);

        CREATE TABLE IF NOT EXISTS StarRailGachaItem
        (
            Uid       INTEGER NOT NULL,
            Id        INTEGER NOT NULL,
            Name      TEXT    NOT NULL,
            Time      TEXT    NOT NULL,
            ItemId    INTEGER NOT NULL,
            ItemType  TEXT    NOT NULL,
            RankType  INTEGER NOT NULL,
            GachaType INTEGER NOT NULL,
            GachaId   INTEGER NOT NULL,
            Count     INTEGER NOT NULL,
            Lang      TEXT,
            PRIMARY KEY (Uid, Id)
        );
        CREATE INDEX IF NOT EXISTS IX_StarRailGachaItem_Id ON StarRailGachaItem (Id);
        CREATE INDEX IF NOT EXISTS IX_StarRailGachaItem_RankType ON StarRailGachaItem (RankType);
        CREATE INDEX IF NOT EXISTS IX_StarRailGachaItem_GachaType ON StarRailGachaItem (GachaType);

        PRAGMA USER_VERSION = 1;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v2 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS PlayTimeItem
        (
            TimeStamp INTEGER PRIMARY KEY,
            GameBiz   INTEGER NOT NULL,
            Pid       INTEGER NOT NULL,
            State     INTEGER NOT NULL,
            CursorPos INTEGER NOT NULL,
            Message   TEXT
        );
        CREATE INDEX IF NOT EXISTS IX_PlayTimeItem_GameBiz ON PlayTimeItem(GameBiz);
        CREATE INDEX IF NOT EXISTS IX_PlayTimeItem_Pid ON PlayTimeItem(Pid);
        CREATE INDEX IF NOT EXISTS IX_PlayTimeItem_State ON PlayTimeItem(State);

        PRAGMA USER_VERSION = 2;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v3 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS GameAccount_dg_tmp
        (
            SHA256  TEXT    NOT NULL,
            GameBiz INTEGER NOT NULL,
            Uid     INTEGER NOT NULL,
            Name    TEXT    NOT NULL,
            Value   BLOB    NOT NULL,
            Time    TEXT    NOT NULL,
            PRIMARY KEY (SHA256, GameBiz)
        );

        INSERT INTO GameAccount_dg_tmp(SHA256, GameBiz, Uid, Name, Value, Time)
        SELECT SHA256, GameBiz, Uid, Name, Value, Time
        FROM GameAccount;

        DROP TABLE IF EXISTS GameAccount;
        ALTER TABLE GameAccount_dg_tmp RENAME TO GameAccount;
        CREATE INDEX IF NOT EXISTS IX_GameAccount_GameBiz ON GameAccount (GameBiz);

        PRAGMA USER_VERSION = 3;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v4 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS Setting
        (
            Key   TEXT NOT NULL PRIMARY KEY,
            Value TEXT
        );

        CREATE TABLE IF NOT EXISTS GameRecordUser
        (
            Uid       INTEGER NOT NULL,
            IsHoyolab INTEGER NOT NULL,
            Nickname  TEXT,
            Avatar    TEXT,
            Introduce TEXT,
            Gender    INTEGER NOT NULL,
            AvatarUrl TEXT,
            Pendant   TEXT,
            Cookie    TEXT,
            PRIMARY KEY (Uid, IsHoyolab)
        );

        CREATE TABLE IF NOT EXISTS GameRecordRole
        (
            Uid        INTEGER NOT NULL,
            GameBiz    TEXT    NOT NULL,
            Nickname   TEXT,
            Level      INTEGER NOT NULL,
            Region     TEXT    NOT NULL,
            RegionName TEXT,
            Cookie     TEXT,
            PRIMARY KEY (Uid, GameBiz)
        );
        CREATE INDEX IF NOT EXISTS IX_GameRecordRole_GameBiz ON GameRecordRole (GameBiz);

        CREATE TABLE IF NOT EXISTS SpiralAbyssInfo
        (
            Uid              INTEGER NOT NULL,
            ScheduleId       INTEGER NOT NULL,
            StartTime        TEXT    NOT NULL,
            EndTime          TEXT    NOT NULL,
            TotalBattleCount INTEGER NOT NULL,
            TotalWinCount    INTEGER NOT NULL,
            MaxFloor         TEXT,
            TotalStar        INTEGER NOT NULL,
            Value            TEXT    NOT NULL,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_SpiralAbyssInfo_ScheduleId ON SpiralAbyssInfo (ScheduleId);

        CREATE TABLE IF NOT EXISTS TravelersDiaryMonthData
        (
            Uid                   INTEGER NOT NULL,
            Year                  INTEGER NOT NULL,
            Month                 INTEGER NOT NULL,
            CurrentPrimogems      INTEGER NOT NULL,
            CurrentMora           INTEGER NOT NULL,
            LastPrimogems         INTEGER NOT NULL,
            LastMora              INTEGER NOT NULL,
            CurrentPrimogemsLevel INTEGER NOT NULL,
            PrimogemsChangeRate   INTEGER NOT NULL,
            MoraChangeRate        INTEGER NOT NULL,
            PrimogemsGroupBy      TEXT    NOT NULL,
            PRIMARY KEY (Uid, Year, Month)
        );

        CREATE TABLE IF NOT EXISTS TravelersDiaryAwardItem
        (
            Id         INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
            Uid        INTEGER NOT NULL,
            Year       INTEGER NOT NULL,
            Month      INTEGER NOT NULL,
            Type       INTEGER NOT NULL,
            ActionId   INTEGER NOT NULL,
            ActionName TEXT,
            Time       TEXT    NOT NULL,
            Number     INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_TravelersDiaryAwardItem_Uid_Year_Month ON TravelersDiaryAwardItem (Uid, Year, Month);
        CREATE INDEX IF NOT EXISTS IX_TravelersDiaryAwardItem_Type ON TravelersDiaryAwardItem (Type);
        CREATE INDEX IF NOT EXISTS IX_TravelersDiaryAwardItem_Time ON TravelersDiaryAwardItem (Time);

        CREATE TABLE IF NOT EXISTS ForgottenHallInfo
        (
            Uid        INTEGER NOT NULL,
            ScheduleId INTEGER NOT NULL,
            BeginTime  TEXT    NOT NULL,
            EndTime    TEXT    NOT NULL,
            StarNum    INTEGER NOT NULL,
            MaxFloor   TEXT,
            BattleNum  INTEGER NOT NULL,
            HasData    INTEGER NOT NULL,
            Value      TEXT    NOT NULL,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_ForgottenHallInfo_ScheduleId ON ForgottenHallInfo (ScheduleId);

        CREATE TABLE IF NOT EXISTS SimulatedUniverseRecord
        (
            Uid           INTEGER NOT NULL,
            ScheduleId    INTEGER NOT NULL,
            FinishCount   INTEGER NOT NULL,
            ScheduleBegin TEXT    NOT NULL,
            ScheduleEnd   TEXT    NOT NULL,
            HasData       INTEGER NOT NULL,
            Value         TEXT    NOT NULL,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_SimulatedUniverseRecord_ScheduleId ON SimulatedUniverseRecord (ScheduleId);

        CREATE TABLE IF NOT EXISTS TrailblazeCalendarMonthData
        (
            Uid              INTEGER NOT NULL,
            Month            TEXT    NOT NULL,
            CurrentHcoin     INTEGER NOT NULL,
            CurrentRailsPass INTEGER NOT NULL,
            LastHcoin        INTEGER NOT NULL,
            LastRailsPass    INTEGER NOT NULL,
            HcoinRate        INTEGER NOT NULL,
            RailsRate        INTEGER NOT NULL,
            GroupBy          TEXT    NOT NULL,
            PRIMARY KEY (Uid, Month)
        );

        CREATE TABLE IF NOT EXISTS TrailblazeCalendarDetailItem
        (
            Id         INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
            Uid        INTEGER NOT NULL,
            Month      TEXT    NOT NULL,
            Type       INTEGER NOT NULL,
            Action     TEXT    NOT NULL,
            ActionName TEXT    NOT NULL,
            Time       TEXT    NOT NULL,
            Number     INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_TrailblazeCalendarDetailItem_Uid_Month ON TrailblazeCalendarDetailItem (Uid, Month);
        CREATE INDEX IF NOT EXISTS IX_TrailblazeCalendarDetailItem_Type ON TrailblazeCalendarDetailItem (Type);
        CREATE INDEX IF NOT EXISTS IX_TrailblazeCalendarDetailItem_Time ON TrailblazeCalendarDetailItem (Time);

        PRAGMA USER_VERSION = 4;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v5 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS GenshinGachaInfo
        (
            Id          INTEGER NOT NULL PRIMARY KEY,
            Name        TEXT,
            Icon        TEXT,
            Element     INTEGER NOT NULL,
            Level       INTEGER NOT NULL,
            CatId       INTEGER NOT NULL,
            WeaponCatId INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_GenshinGachaInfo_Name ON GenshinGachaInfo (Name);

        CREATE TABLE IF NOT EXISTS StarRailGachaInfo
        (
            ItemId         INTEGER NOT NULL PRIMARY KEY,
            ItemName       TEXT,
            IconUrl        TEXT,
            DamageType     INTEGER NOT NULL,
            Rarity         INTEGER NOT NULL,
            AvatarBaseType INTEGER NOT NULL,
            WikiUrl        TEXT,
            IsSystem       INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_StarRailGachaInfo_Name ON StarRailGachaInfo (ItemName);

        PRAGMA USER_VERSION = 5;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v6 = """
        BEGIN TRANSACTION;

        CREATE INDEX IF NOT EXISTS IX_GenshinGachaItem_Name ON GenshinGachaItem (Name);
        CREATE INDEX IF NOT EXISTS IX_GenshinGachaItem_ItemId ON GenshinGachaItem (ItemId);
        CREATE INDEX IF NOT EXISTS IX_StarRailGachaItem_Name ON StarRailGachaItem (Name);
        CREATE INDEX IF NOT EXISTS IX_StarRailGachaItem_ItemId ON StarRailGachaItem (ItemId);

        PRAGMA USER_VERSION = 6;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v7 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS GenshinQueryItem
        (
            Uid      INTEGER NOT NULL,
            Id       INTEGER NOT NULL,
            AddNum   INTEGER NOT NULL,
            Reason   TEXT,
            DateTime TEXT,
            Type     INTEGER NOT NULL,
            Icon     TEXT,
            Level    INTEGER NOT NULL,
            Quality  INTEGER NOT NULL,
            Name     TEXT,
            PRIMARY KEY (Uid, Id)
        );
        CREATE INDEX IF NOT EXISTS IX_GenshinQueryItem_Id ON GenshinQueryItem (Id);
        CREATE INDEX IF NOT EXISTS IX_GenshinQueryItem_AddNum ON GenshinQueryItem (AddNum);
        CREATE INDEX IF NOT EXISTS IX_GenshinQueryItem_Reason ON GenshinQueryItem (Reason);
        CREATE INDEX IF NOT EXISTS IX_GenshinQueryItem_DateTime ON GenshinQueryItem (DateTime);
        CREATE INDEX IF NOT EXISTS IX_GenshinQueryItem_Type ON GenshinQueryItem (Type);

        CREATE TABLE IF NOT EXISTS StarRailQueryItem
        (
            Id              INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
            Uid             INTEGER NOT NULL,
            Type            INTEGER NOT NULL,
            Action          TEXT,
            AddNum          INTEGER NOT NULL,
            Time            TEXT,
            RelicName       TEXT,
            RelicLevel      INTEGER NOT NULL,
            RelicRarity     INTEGER NOT NULL,
            EquipmentName   TEXT,
            EquipmentLevel  INTEGER NOT NULL,
            EquipmentRarity INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_StarRailQueryItem_Uid ON StarRailQueryItem (Uid);
        CREATE INDEX IF NOT EXISTS IX_StarRailQueryItem_Type ON StarRailQueryItem (Type);
        CREATE INDEX IF NOT EXISTS IX_StarRailQueryItem_Action ON StarRailQueryItem (Action);
        CREATE INDEX IF NOT EXISTS IX_StarRailQueryItem_AddNum ON StarRailQueryItem (AddNum);
        CREATE INDEX IF NOT EXISTS IX_StarRailQueryItem_Time ON StarRailQueryItem (Time);

        PRAGMA USER_VERSION = 7;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v8 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS PureFictionInfo
        (
            Uid        INTEGER NOT NULL,
            ScheduleId INTEGER NOT NULL,
            BeginTime  TEXT    NOT NULL,
            EndTime    TEXT    NOT NULL,
            StarNum    INTEGER NOT NULL,
            MaxFloor   TEXT,
            BattleNum  INTEGER NOT NULL,
            HasData    INTEGER NOT NULL,
            Value      TEXT    NOT NULL,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_PureFictionInfo_ScheduleId ON PureFictionInfo (ScheduleId);

        PRAGMA USER_VERSION = 8;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v9 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS ZZZGachaItem
        (
            Uid       INTEGER NOT NULL,
            Id        INTEGER NOT NULL,
            Name      TEXT    NOT NULL,
            Time      TEXT    NOT NULL,
            ItemId    INTEGER NOT NULL,
            ItemType  TEXT    NOT NULL,
            RankType  INTEGER NOT NULL,
            GachaType INTEGER NOT NULL,
            Count     INTEGER NOT NULL,
            Lang      TEXT,
            PRIMARY KEY (Uid, Id)
        );
        CREATE INDEX IF NOT EXISTS IX_ZZZGachaItem_Id ON ZZZGachaItem (Id);
        CREATE INDEX IF NOT EXISTS IX_ZZZGachaItem_RankType ON ZZZGachaItem (RankType);
        CREATE INDEX IF NOT EXISTS IX_ZZZGachaItem_GachaType ON ZZZGachaItem (GachaType);

        CREATE TABLE IF NOT EXISTS ApocalypticShadowInfo
        (
            Uid           INTEGER NOT NULL,
            ScheduleId    INTEGER NOT NULL,
            BeginTime     TEXT    NOT NULL,
            EndTime       TEXT    NOT NULL,
            UpperBossIcon TEXT    NOT NULL,
            LowerBossIcon TEXT    NOT NULL,
            StarNum       INTEGER NOT NULL,
            MaxFloor      TEXT,
            BattleNum     INTEGER NOT NULL,
            HasData       INTEGER NOT NULL,
            Value         TEXT    NOT NULL,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_ApocalypticShadowInfo_ScheduleId ON ApocalypticShadowInfo (ScheduleId);

        PRAGMA USER_VERSION = 9;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v10 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS ZZZQueryItem
        (
            Id           INTEGER NOT NULL,
            Uid          INTEGER NOT NULL,
            Type         INTEGER NOT NULL,
            Reason       TEXT,
            AddNum       INTEGER NOT NULL,
            DateTime     TEXT,
            EquipName    TEXT,
            EquipRarity  INTEGER NOT NULL,
            EquipLevel   INTEGER NOT NULL,
            WeaponName   TEXT,
            WeaponRarity INTEGER NOT NULL,
            WeaponLevel  INTEGER NOT NULL,
            ClientIp     TEXT,
            ActionName   TEXT,
            CardType     INTEGER NOT NULL,
            ItemName     TEXT,
            PRIMARY KEY (Uid, Id)
        );
        CREATE INDEX IF NOT EXISTS IX_ZZZQueryItem_Id ON ZZZQueryItem (Id);
        CREATE INDEX IF NOT EXISTS IX_ZZZQueryItem_Type ON ZZZQueryItem (Type);
        CREATE INDEX IF NOT EXISTS IX_ZZZQueryItem_Reason ON ZZZQueryItem (Reason);
        CREATE INDEX IF NOT EXISTS IX_ZZZQueryItem_AddNum ON ZZZQueryItem (AddNum);
        CREATE INDEX IF NOT EXISTS IX_ZZZQueryItem_DateTime ON ZZZQueryItem (DateTime);

        CREATE TABLE IF NOT EXISTS ImaginariumTheaterInfo
        (
            Uid          INTEGER NOT NULL,
            ScheduleId   INTEGER NOT NULL,
            StartTime    TEXT,
            EndTime      TEXT,
            DifficultyId INTEGER NOT NULL,
            MaxRoundId   INTEGER NOT NULL,
            Heraldry     INTEGER NOT NULL,
            MedalNum     INTEGER NOT NULL,
            Value        TEXT,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_ImaginariumTheaterInfo_ScheduleId ON ImaginariumTheaterInfo (ScheduleId);

        PRAGMA USER_VERSION = 10;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v11 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS InterKnotReportSummary
        (
            Uid       INTEGER NOT NULL,
            DataMonth TEXT    NOT NULL,
            Value     TEXT,
            PRIMARY KEY (Uid, DataMonth)
        );

        CREATE TABLE IF NOT EXISTS InterKnotReportDetailItem
        (
            Uid       INTEGER NOT NULL,
            Id        INTEGER NOT NULL,
            DataMonth TEXT    NOT NULL,
            DataType  TEXT    NOT NULL,
            Action    TEXT    NOT NULL,
            Time      TEXT    NOT NULL,
            Number       INTEGER NOT NULL,
            PRIMARY KEY (Uid, Id)
        );
        CREATE INDEX IF NOT EXISTS IX_InterKnotReportDetailItem_DataMonth ON InterKnotReportDetailItem (DataMonth);
        CREATE INDEX IF NOT EXISTS IX_InterKnotReportDetailItem_DataType ON InterKnotReportDetailItem (DataType);
        CREATE INDEX IF NOT EXISTS IX_InterKnotReportDetailItem_Time ON InterKnotReportDetailItem (Time);

        PRAGMA USER_VERSION = 11;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v12 = """
        BEGIN TRANSACTION;

        UPDATE PlayTimeItem SET GameBiz = 'hk4e_cn' WHERE GameBiz IN (11, 13);
        UPDATE PlayTimeItem SET GameBiz = 'hk4e_global' WHERE GameBiz = 12;
        UPDATE PlayTimeItem SET GameBiz = 'hk4e_bilibili' WHERE GameBiz = 14;
        UPDATE PlayTimeItem SET GameBiz = 'hkrpg_cn' WHERE GameBiz = 21;
        UPDATE PlayTimeItem SET GameBiz = 'hkrpg_global' WHERE GameBiz = 22;
        UPDATE PlayTimeItem SET GameBiz = 'hkrpg_bilibili' WHERE GameBiz = 24;
        UPDATE PlayTimeItem SET GameBiz = 'bh3_cn' WHERE GameBiz = 31;
        UPDATE PlayTimeItem SET GameBiz = 'bh3_global' WHERE GameBiz IN (32, 33, 34, 35, 36);
        UPDATE PlayTimeItem SET GameBiz = 'nap_cn' WHERE GameBiz = 41;
        UPDATE PlayTimeItem SET GameBiz = 'nap_global' WHERE GameBiz = 42;
        UPDATE PlayTimeItem SET GameBiz = 'nap_bilibili' WHERE GameBiz = 44;

        CREATE TABLE IF NOT EXISTS PlayTimeItem_dg_tmp
        (
            TimeStamp INTEGER PRIMARY KEY,
            GameBiz   TEXT    NOT NULL,
            Pid       INTEGER NOT NULL,
            State     INTEGER NOT NULL,
            CursorPos INTEGER NOT NULL,
            Message   TEXT
        );
        INSERT INTO PlayTimeItem_dg_tmp(TimeStamp, GameBiz, Pid, State, CursorPos, Message) SELECT TimeStamp, GameBiz, Pid, State, CursorPos, Message FROM PlayTimeItem;
        DROP TABLE IF EXISTS PlayTimeItem;
        ALTER TABLE PlayTimeItem_dg_tmp RENAME TO PlayTimeItem;
        CREATE INDEX IF NOT EXISTS IX_PlayTimeItem_GameBiz ON PlayTimeItem(GameBiz);
        CREATE INDEX IF NOT EXISTS IX_PlayTimeItem_Pid ON PlayTimeItem(Pid);
        CREATE INDEX IF NOT EXISTS IX_PlayTimeItem_State ON PlayTimeItem(State);

        DROP TABLE IF EXISTS GachaLogUrl;
        CREATE TABLE IF NOT EXISTS GachaLogUrl
        (
            GameBiz TEXT    NOT NULL,
            Uid     INTEGER NOT NULL,
            Url     TEXT    NOT NULL,
            Time    TEXT    NOT NULL,
            PRIMARY KEY (GameBiz, Uid)
        );

        ALTER TABLE GameRecordRole ADD COLUMN HeadIcon TEXT;

        PRAGMA USER_VERSION = 12;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v13 = """
        BEGIN TRANSACTION;

        DROP TABLE IF EXISTS GameAccount;
        CREATE TABLE IF NOT EXISTS GameAccount
        (
            SHA256  TEXT    NOT NULL,
            GameBiz INTEGER NOT NULL,
            Uid     TEXT    NOT NULL,
            Name    TEXT    NOT NULL,
            Value   BLOB    NOT NULL,
            Time    TEXT    NOT NULL,
            PRIMARY KEY (SHA256, GameBiz)
        );
        CREATE INDEX IF NOT EXISTS IX_GameAccount_GameBiz ON GameAccount (GameBiz);

        CREATE TABLE IF NOT EXISTS ZZZGachaInfo
        (
            Id          INTEGER NOT NULL PRIMARY KEY,
            Name        TEXT,
            Icon        TEXT,
            Rarity      INTEGER NOT NULL,
            ElementType INTEGER NOT NULL,
            Profession  INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_ZZZGachaInfo_Name ON ZZZGachaInfo (Name);

        PRAGMA USER_VERSION = 13;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v14 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS ShiyuDefenseInfo
        (
            Uid            INTEGER NOT NULL,
            ScheduleId     INTEGER NOT NULL,
            BeginTime      TEXT    NOT NULL,
            EndTime        TEXT    NOT NULL,
            HasData        INTEGER NOT NULL,
            MaxRating      Text,
            MaxRatingTimes INTEGER NOT NULL,
            MaxLayer       INTEGER NOT NULL,
            Value          TEXT,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_ShiyuDefenseInfo_ScheduleId ON ShiyuDefenseInfo (ScheduleId);

        CREATE TABLE IF NOT EXISTS DeadlyAssaultInfo
        (
            Uid            INTEGER NOT NULL,
            ZoneId         INTEGER NOT NULL,
            StartTime      TEXT    NOT NULL,
            EndTime        TEXT    NOT NULL,
            HasData        INTEGER NOT NULL,
            RankPercent    INTEGER NOT NULL,
            TotalScore     INTEGER NOT NULL,
            TotalStar      INTEGER NOT NULL,
            Value          TEXT,
            PRIMARY KEY (Uid, ZoneId)
        );
        CREATE INDEX IF NOT EXISTS IX_DeadlyAssaultInfo_ZoneId ON DeadlyAssaultInfo (ZoneId);

        PRAGMA USER_VERSION = 14;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v15 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS StygianOnslaughtInfo
        (
            Uid           INTEGER NOT NULL,
            ScheduleId    INTEGER NOT NULL,
            StartDateTime TEXT    NOT NULL,
            EndDateTime   TEXT    NOT NULL,
            Difficulty    INTEGER NOT NULL,
            Second        INTEGER NOT NULL,
            Value         TEXT,
            PRIMARY KEY (Uid, ScheduleId)
        );
        CREATE INDEX IF NOT EXISTS IX_StygianOnslaughtInfo_ScheduleId ON StygianOnslaughtInfo (ScheduleId);

        PRAGMA USER_VERSION = 15;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v16 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS GenshinBeyondGachaItem
        (
            Uid         INTEGER,
            Id          INTEGER,
            Region      TEXT,
            OpGachaType INTEGER,
            ScheduleId  INTEGER,
            ItemType    TEXT,
            ItemId      INTEGER,
            ItemName    TEXT,
            RankType    INTEGER,
            IsUp        INTEGER,
            Time        TEXT,
            PRIMARY KEY (Uid, Id)
        );
        CREATE INDEX IF NOT EXISTS IX_GenshinBeyondGachaItem_Id ON GenshinBeyondGachaItem (Id);
        CREATE INDEX IF NOT EXISTS IX_GenshinBeyondGachaItem_OpGachaType ON GenshinBeyondGachaItem (OpGachaType);

        ALTER TABLE ImaginariumTheaterInfo RENAME TO GenshinImaginariumTheaterInfo;
        ALTER TABLE SpiralAbyssInfo RENAME TO GenshinSpiralAbyssInfo;
        ALTER TABLE StygianOnslaughtInfo RENAME TO GenshinStygianOnslaughtInfo;
        ALTER TABLE TravelersDiaryAwardItem RENAME TO GenshinTravelersDiaryAwardItem;
        ALTER TABLE TravelersDiaryMonthData RENAME TO GenshinTravelersDiaryMonthData;

        ALTER TABLE ApocalypticShadowInfo RENAME TO StarRailApocalypticShadowInfo;
        ALTER TABLE ForgottenHallInfo RENAME TO StarRailForgottenHallInfo;
        ALTER TABLE PureFictionInfo RENAME TO StarRailPureFictionInfo;
        ALTER TABLE SimulatedUniverseRecord RENAME TO StarRailSimulatedUniverseRecord;
        ALTER TABLE TrailblazeCalendarMonthData RENAME TO StarRailTrailblazeCalendarMonthData;
        ALTER TABLE TrailblazeCalendarDetailItem RENAME TO StarRailTrailblazeCalendarDetailItem;

        ALTER TABLE DeadlyAssaultInfo RENAME TO ZZZDeadlyAssaultInfo;
        ALTER TABLE InterKnotReportSummary RENAME TO ZZZInterKnotReportSummary;
        ALTER TABLE InterKnotReportDetailItem RENAME TO ZZZInterKnotReportDetailItem;
        ALTER TABLE ShiyuDefenseInfo RENAME TO ZZZShiyuDefenseInfo;

        PRAGMA USER_VERSION = 16;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v17 = """
        BEGIN TRANSACTION;

        CREATE TABLE IF NOT EXISTS GenshinBeyondGachaInfo
        (
            Id   INTEGER PRIMARY KEY,
            Name TEXT,
            Rank INTEGER NOT NULL,
            Icon TEXT
        );
        CREATE INDEX IF NOT EXISTS IX_GenshinBeyondGachaInfo_Name ON GenshinBeyondGachaInfo (Name);

        PRAGMA USER_VERSION = 17;
        COMMIT TRANSACTION;
        """;

    private const string Sql_v18 = """
        BEGIN TRANSACTION;

        CREATE TABLE GenshinQueryItem_dg_tmp
        (
            Uid      INTEGER NOT NULL,
            Id       INTEGER NOT NULL,
            AddNum   INTEGER NOT NULL,
            Reason   TEXT,
            DateTime TEXT,
            Type     INTEGER NOT NULL,
            Icon     TEXT,
            Level    INTEGER NOT NULL,
            Quality  INTEGER NOT NULL,
            Name     TEXT,
            PRIMARY KEY (Uid, Id, Type)
        );
        INSERT INTO GenshinQueryItem_dg_tmp(Uid, Id, AddNum, Reason, DateTime, Type, Icon, Level, Quality, Name)
        SELECT Uid, Id, AddNum, Reason, DateTime, Type, Icon, Level, Quality, Name FROM GenshinQueryItem;
        DROP TABLE GenshinQueryItem;
        ALTER TABLE GenshinQueryItem_dg_tmp RENAME TO GenshinQueryItem;
        CREATE INDEX IX_GenshinQueryItem_AddNum ON GenshinQueryItem (AddNum);
        CREATE INDEX IX_GenshinQueryItem_DateTime ON GenshinQueryItem (DateTime);
        CREATE INDEX IX_GenshinQueryItem_Id ON GenshinQueryItem (Id);
        CREATE INDEX IX_GenshinQueryItem_Reason ON GenshinQueryItem (Reason);
        CREATE INDEX IX_GenshinQueryItem_Type ON GenshinQueryItem (Type);

        CREATE TABLE ZZZShiyuDefenseInfo_dg_tmp
        (
            Uid            INTEGER           NOT NULL,
            ScheduleId     INTEGER           NOT NULL,
            BeginTime      TEXT              NOT NULL,
            EndTime        INTEGER           NOT NULL,
            Version        TEXT,
            HasData        INTEGER           NOT NULL,
            MaxRating      TEXT,
            MaxRatingTimes INTEGER DEFAULT 0 NOT NULL,
            MaxLayer       INTEGER DEFAULT 0 NOT NULL,
            V2Score        INTEGER DEFAULT 0 NOT NULL,
            Value          TEXT,
            PRIMARY KEY (Uid, ScheduleId)
        );
        INSERT INTO ZZZShiyuDefenseInfo_dg_tmp(Uid, ScheduleId, BeginTime, EndTime, Version, HasData, MaxRating, MaxRatingTimes, MaxLayer, Value)
        SELECT Uid, ScheduleId, BeginTime, EndTime, 'v1', HasData, MaxRating, MaxRatingTimes, MaxLayer, Value FROM ZZZShiyuDefenseInfo;
        DROP TABLE ZZZShiyuDefenseInfo;
        ALTER TABLE ZZZShiyuDefenseInfo_dg_tmp RENAME TO ZZZShiyuDefenseInfo;

        CREATE TABLE IF NOT EXISTS StarRailChallengePeakData
        (
            Uid         INTEGER NOT NULL,
            GroupId     INTEGER NOT NULL,
            GameVersion TEXT    NOT NULL,
            BossStars   INTEGER NOT NULL DEFAULT 0,
            MobStars    INTEGER NOT NULL DEFAULT 0,
            BossIcon    TEXT,
            Value       TEXT,
            PRIMARY KEY (Uid, GroupId)
        );

        PRAGMA USER_VERSION = 18;
        COMMIT TRANSACTION;
        """;

    // Post-v18 schema convergence (unified to USER_VERSION = 27 by actual layout)

    private const string Sql_EnsurePlayTimeStats = """
        UPDATE PlayTimeItem SET GameBiz = REPLACE(GameBiz, '_bilibili', '_cn') WHERE GameBiz IN ('hk4e_bilibili', 'hkrpg_bilibili', 'nap_bilibili');

        CREATE TABLE IF NOT EXISTS PlayTimeStats
        (
            Id           INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
            GameBiz      TEXT    NOT NULL,
            Pid          INTEGER NOT NULL,
            StartTime    INTEGER NOT NULL,
            EndTime      INTEGER NOT NULL,
            Interruption INTEGER NOT NULL DEFAULT 0,
            Type         INTEGER NOT NULL DEFAULT 0
        );
        CREATE UNIQUE INDEX IF NOT EXISTS IX_PlayTimeStats_GameBiz_StartTime_Pid ON PlayTimeStats (GameBiz, StartTime, Pid);
        """;

    private const string Sql_MigrateSettingToGameId = """
        DROP TABLE IF EXISTS Setting_dg_tmp;
        CREATE TABLE Setting_dg_tmp
        (
            Key    TEXT NOT NULL,
            GameId TEXT NOT NULL DEFAULT '',
            Value  TEXT NULL,
            PRIMARY KEY (Key, GameId)
        );

        DROP TABLE IF EXISTS temp.GameBizSplit_tmp;
        CREATE TEMP TABLE GameBizSplit_tmp
        (
            Suffix TEXT NOT NULL PRIMARY KEY,
            GameId TEXT NOT NULL
        );
        INSERT INTO GameBizSplit_tmp (Suffix, GameId) VALUES
            ('_hk4e_cn',       'hk4e_cn-1Z8W5NHUQb'),
            ('_hk4e_global',   'hk4e_global-gopR6Cufr3'),
            ('_hk4e_bilibili', 'hk4e_bilibili-T2S0Gz4Dr2'),
            ('_hkrpg_cn',      'hkrpg_cn-64kMb5iAWu'),
            ('_hkrpg_global',  'hkrpg_global-4ziysqXOQ8'),
            ('_hkrpg_bilibili','hkrpg_bilibili-EdtUqXfCHh'),
            ('_nap_cn',        'nap_cn-x6znKlJ0xK'),
            ('_nap_global',    'nap_global-U5hbdsT9W7'),
            ('_nap_bilibili',  'nap_bilibili-HXAFlmYa17'),
            ('_bh3_cn',        'bh3_cn-osvnlOc0S8'),
            ('_bh3_global',    'bh3_global-5TIVvvcwtM'),
            ('_bh3_jp',        'bh3_global-g0mMIvshDb'),
            ('_bh3_kr',        'bh3_global-uxB4MC7nzC'),
            ('_bh3_os',        'bh3_global-bxPTXSET5t'),
            ('_bh3_asia',      'bh3_global-wkE5P5WsIf'),
            ('_bh3_overseas',  'bh3_global-bxPTXSET5t'),
            ('_bh3_tw',        'bh3_global-wkE5P5WsIf'),
            ('_hyg_cn',        'hyg_cn-ERYDdvf0w8'),
            ('_hyg_global',    'hyg_global-viiywh5G2H'),
            ('_abc_cn',        'abc_cn-m8TGERqknS'),
            ('_abc_global',    'abc_global-yneO4yGc4x'),
            ('_arknights_cn',       'arknights_cn-hypergryph_arknights_cn'),
            ('_arknights_global',   'arknights_global-hypergryph_arknights_global'),
            ('_arknights_bilibili', 'arknights_bilibili-hypergryph_arknights_bilibili'),
            ('_endfield_cn',        'endfield_cn-hypergryph_endfield_cn'),
            ('_endfield_global',    'endfield_global-hypergryph_endfield_global'),
            ('_endfield_bilibili',  'endfield_bilibili-hypergryph_endfield_bilibili'),
            ('_hk4e',          'hk4e'),
            ('_hkrpg',         'hkrpg'),
            ('_nap',           'nap'),
            ('_bh3',           'bh3'),
            ('_arknights',     'arknights'),
            ('_endfield',      'endfield');

        DROP TABLE IF EXISTS temp.KeyRename_tmp;
        CREATE TEMP TABLE KeyRename_tmp
        (
            Old TEXT NOT NULL PRIMARY KEY,
            New TEXT NOT NULL
        );
        INSERT INTO KeyRename_tmp (Old, New) VALUES
            ('bg',                           'Bg'),
            ('custom_bg',                    'CustomBg'),
            ('enable_third_party_tool',      'EnableThirdPartyTool'),
            ('third_party_tool_path',        'ThirdPartyToolPath'),
            ('start_argument',               'StartArgument'),
            ('external_screenshot_folder',   'ExternalScreenshotFolder'),
            ('enable_dx12',                  'EnableDX12'),
            ('last_gacha_uid',               'LastGachaUid'),
            ('display_gacha_banners',        'DisplayGachaBanners');

        INSERT OR REPLACE INTO Setting_dg_tmp (Key, GameId, Value)
        SELECT CASE
            WHEN sp.Suffix IS NULL THEN s.Key ELSE substr(s.Key, 1, length(s.Key) - length(sp.Suffix)) END,
            IFNULL(sp.GameId, ''),
            s.Value
        FROM Setting AS s
        LEFT JOIN GameBizSplit_tmp AS sp
               ON substr(s.Key, -length(sp.Suffix)) = sp.Suffix
              AND substr(s.Key, 1, length(s.Key) - length(sp.Suffix)) IN (SELECT Old FROM KeyRename_tmp)
        WHERE sp.Suffix IS NOT NULL
           OR s.Key IN (SELECT Old FROM KeyRename_tmp);

        UPDATE Setting_dg_tmp
        SET Key = (SELECT New FROM KeyRename_tmp WHERE Old = Key)
        WHERE Key IN (SELECT Old FROM KeyRename_tmp);

        INSERT OR REPLACE INTO Setting_dg_tmp (Key, GameId, Value)
        SELECT Key, '', Value
        FROM Setting
        WHERE Key GLOB '[A-Z]*';

        INSERT OR IGNORE INTO Setting_dg_tmp (Key, GameId, Value)
        SELECT s.Key, '', s.Value
        FROM Setting AS s
        LEFT JOIN GameBizSplit_tmp AS sp
               ON substr(s.Key, -length(sp.Suffix)) = sp.Suffix
              AND substr(s.Key, 1, length(s.Key) - length(sp.Suffix)) IN (SELECT Old FROM KeyRename_tmp)
        WHERE sp.Suffix IS NULL
          AND s.Key NOT IN (SELECT Old FROM KeyRename_tmp);

        DROP TABLE temp.GameBizSplit_tmp;
        DROP TABLE temp.KeyRename_tmp;
        DROP TABLE IF EXISTS Setting;
        ALTER TABLE Setting_dg_tmp RENAME TO Setting;
        """;

    private const string Sql_EnsureCacheGamePassportTables = """
        CREATE TABLE IF NOT EXISTS CacheEntry
        (
            Key        TEXT    NOT NULL PRIMARY KEY,
            Value      BLOB    NULL,
            ExpireTime INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_CacheEntry_ExpireTime ON CacheEntry (ExpireTime);

        CREATE TABLE IF NOT EXISTS GameEntry
        (
            GameId             TEXT    NOT NULL PRIMARY KEY,
            GameBiz            TEXT    NOT NULL,
            LauncherId         TEXT    NOT NULL,
            InstallPath        TEXT    NULL,
            InstallDirectories TEXT    NULL,
            Removable          INTEGER NOT NULL,
            IsPinned           INTEGER NOT NULL,
            PinnedOrder        INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_GameEntry_LauncherId ON GameEntry (LauncherId);
        CREATE INDEX IF NOT EXISTS IX_GameEntry_IsPinned ON GameEntry (IsPinned);

        CREATE TABLE IF NOT EXISTS PassportUserInfo
        (
            Region     INTEGER NOT NULL,
            Aid        INTEGER NOT NULL,
            Mid        TEXT    NOT NULL,
            Stoken     BLOB    NOT NULL,
            SecretType INTEGER NOT NULL,
            Nickname   TEXT    NULL,
            AvatarUrl  TEXT    NULL,
            Pendant    TEXT    NULL,
            PRIMARY KEY (Region, Aid)
        );
        """;

    private const string Sql_EnsureArknightsGachaTables = """
        CREATE TABLE IF NOT EXISTS ArknightsGachaInfo
        (
            CharId   TEXT    NOT NULL PRIMARY KEY,
            Name     TEXT    NOT NULL,
            Icon     TEXT    NOT NULL,
            Rarity   INTEGER NOT NULL,
            Priority INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_ArknightsGachaInfo_Name_Rarity_Priority ON ArknightsGachaInfo (Name, Rarity, Priority);
        CREATE INDEX IF NOT EXISTS IX_ArknightsGachaInfo_CharId ON ArknightsGachaInfo (CharId);

        CREATE TABLE IF NOT EXISTS ArknightsGachaRecord
        (
            GameBiz      TEXT    NOT NULL DEFAULT 'arknights_cn',
            Uid          INTEGER NOT NULL,
            CategoryId   TEXT,
            CategoryName TEXT,
            PoolName     TEXT,
            GachaPoolId  TEXT,
            ItemId       TEXT,
            ItemType     TEXT,
            CharName     TEXT    NOT NULL,
            Rarity       INTEGER NOT NULL,
            IsNew        INTEGER,
            Position     INTEGER NOT NULL,
            GachaTs      INTEGER NOT NULL,
            SeqId        TEXT,
            Lang         TEXT
        );

        CREATE TABLE IF NOT EXISTS ArknightsGachaPool
        (
            GachaPoolId   TEXT    NOT NULL PRIMARY KEY,
            GachaPoolName TEXT    NOT NULL,
            OpenTime      INTEGER NOT NULL,
            EndTime       INTEGER NOT NULL,
            GachaRuleType INTEGER,
            GuaranteeName TEXT
        );
        CREATE INDEX IF NOT EXISTS IX_ArknightsGachaPool_Name_Time ON ArknightsGachaPool (GachaPoolName, OpenTime, EndTime);
        CREATE INDEX IF NOT EXISTS IX_ArknightsGachaPool_RuleType ON ArknightsGachaPool (GachaRuleType);
        """;

    private const string Sql_EnsureArknightsGachaRecordIndexes = """
        CREATE INDEX IF NOT EXISTS IX_ArknightsGachaRecord_GameBiz_Uid_Cursor ON ArknightsGachaRecord (GameBiz, Uid, GachaTs, Position, COALESCE(CategoryId, ''), CharName);
        CREATE INDEX IF NOT EXISTS IX_ArknightsGachaRecord_CharName ON ArknightsGachaRecord (CharName);
        CREATE INDEX IF NOT EXISTS IX_ArknightsGachaRecord_PoolName_GachaTs ON ArknightsGachaRecord (PoolName, GachaTs);
        CREATE UNIQUE INDEX IF NOT EXISTS UX_ArknightsGachaRecord_GameBiz_Uid_Category_Pool_SeqId ON ArknightsGachaRecord (GameBiz, Uid, COALESCE(CategoryId, ''), COALESCE(GachaPoolId, ''), SeqId) WHERE SeqId IS NOT NULL AND SeqId <> '';
        CREATE UNIQUE INDEX IF NOT EXISTS UX_ArknightsGachaRecord_NaturalKey ON ArknightsGachaRecord (GameBiz, Uid, COALESCE(CategoryId, ''), Position, GachaTs, CharName) WHERE SeqId IS NULL OR SeqId = '';
        """;

    #endregion



}
