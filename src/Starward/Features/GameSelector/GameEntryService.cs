using Dapper;
using Starward.Core.HoYoPlay;
using Starward.Features.Database;
using Starward.Features.GameLauncher;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Starward.Features.GameSelector;

public class GameEntryService
{


    public static List<GameEntry> GetAllEntries()
    {
        using var dapper = DatabaseService.CreateConnection();
        return dapper.Query<GameEntry>("SELECT * FROM GameEntry;").ToList();
    }


    public static List<GameEntry> GetPinnedEntries()
    {
        using var dapper = DatabaseService.CreateConnection();
        return dapper.Query<GameEntry>("SELECT * FROM GameEntry WHERE IsPinned > 0 ORDER BY PinnedOrder;").ToList();
    }


    public static List<GameEntry> GetInstalledEntries()
    {
        using var dapper = DatabaseService.CreateConnection();
        return dapper.Query<GameEntry>("SELECT * FROM GameEntry WHERE InstallPath IS NOT NULL ORDER BY GameBiz, LauncherId;").ToList();
    }


    public static GameEntry? GetFromId(GameId gameId)
    {
        using var dapper = DatabaseService.CreateConnection();
        return dapper.QuerySingleOrDefault<GameEntry>("SELECT * FROM GameEntry WHERE GameId = @Id;", gameId);
    }


    public static void SaveEntries(IList<GameEntry> entries)
    {
        using var dapper = DatabaseService.CreateConnection();
        using var t = dapper.BeginTransaction();
        dapper.Execute("""
            INSERT INTO GameEntry (GameId, GameBiz, LauncherId, InstallPath, InstallDirectories, Removable, IsPinned, PinnedOrder)
            VALUES (@GameId, @GameBiz, @LauncherId, @InstallPath, @InstallDirectories, @Removable, @IsPinned, @PinnedOrder)
            ON CONFLICT DO UPDATE SET InstallPath        = excluded.InstallPath,
                                      InstallDirectories = COALESCE(excluded.InstallDirectories, GameEntry.InstallDirectories),
                                      Removable          = excluded.Removable,
                                      IsPinned           = excluded.IsPinned,
                                      PinnedOrder        = excluded.PinnedOrder;
            """, entries, t);
        t.Commit();
    }



    public static void SetInstallPath(GameId gameId, string launcherId, string? installPath, bool removable)
    {
        using var dapper = DatabaseService.CreateConnection();
        using var t = dapper.BeginTransaction();
        GameEntry? existing = dapper.QuerySingleOrDefault<GameEntry>("SELECT * FROM GameEntry WHERE GameId = @Id;", new { gameId.Id }, t);
        if (string.IsNullOrWhiteSpace(installPath))
        {
            if (existing is not null)
            {
                dapper.Execute("UPDATE GameEntry SET InstallPath = NULL, Removable = 0 WHERE GameId = @Id;", new { gameId.Id }, t);
            }
            t.Commit();
            return;
        }

        string storedPath = Path.TrimEndingDirectorySeparator(installPath);
        List<GameInstallDirectory> directories = ReadInstallDirectories(existing);
        UpsertInstallDirectory(directories, storedPath, removable);
        string? serialized = SerializeInstallDirectories(directories);
        dapper.Execute("""
            INSERT INTO GameEntry (GameId, GameBiz, LauncherId, InstallPath, InstallDirectories, Removable, IsPinned, PinnedOrder)
            VALUES (@GameId, @GameBiz, @LauncherId, @InstallPath, @InstallDirectories, @Removable, @IsPinned, @PinnedOrder)
            ON CONFLICT DO UPDATE SET InstallPath        = excluded.InstallPath,
                                      InstallDirectories = excluded.InstallDirectories,
                                      Removable          = excluded.Removable;
            """, new GameEntry
        {
            GameId = gameId.Id,
            GameBiz = gameId.GameBiz,
            LauncherId = launcherId,
            InstallPath = storedPath,
            InstallDirectories = serialized,
            Removable = removable,
        }, t);
        t.Commit();
    }



    public static void SetInstallPathNull(GameId gameId)
    {
        try
        {
            using var dapper = DatabaseService.CreateConnection();
            dapper.Execute("UPDATE GameEntry SET InstallPath = NULL, Removable = 0 WHERE GameId = @gameId;", new { gameId = gameId.Id });
        }
        catch { }
    }


    internal static List<GameInstallDirectory> GetInstallDirectories(GameId gameId)
    {
        GameEntry? entry = GetFromId(gameId);
        return ReadInstallDirectories(entry);
    }


    public static bool SelectInstallDirectory(GameId gameId, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }
        using var dapper = DatabaseService.CreateConnection();
        using var t = dapper.BeginTransaction();
        GameEntry? existing = dapper.QuerySingleOrDefault<GameEntry>("SELECT * FROM GameEntry WHERE GameId = @Id;", new { gameId.Id }, t);
        if (existing is null)
        {
            return false;
        }
        List<GameInstallDirectory> directories = ReadInstallDirectories(existing);
        string targetKey = NormalizeDirectoryKey(path);
        GameInstallDirectory? matched = directories.FirstOrDefault(x => string.Equals(NormalizeDirectoryKey(x.Path), targetKey, StringComparison.OrdinalIgnoreCase));
        if (matched is null)
        {
            return false;
        }
        string? serialized = SerializeInstallDirectories(directories);
        dapper.Execute("""
            UPDATE GameEntry
            SET InstallPath = @InstallPath,
                InstallDirectories = @InstallDirectories,
                Removable = @Removable
            WHERE GameId = @Id;
            """, new
        {
            gameId.Id,
            InstallPath = matched.Path,
            InstallDirectories = serialized,
            matched.Removable,
        }, t);
        t.Commit();
        return true;
    }


    public static bool RemoveInstallDirectory(GameId gameId, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }
        using var dapper = DatabaseService.CreateConnection();
        using var t = dapper.BeginTransaction();
        GameEntry? existing = dapper.QuerySingleOrDefault<GameEntry>("SELECT * FROM GameEntry WHERE GameId = @Id;", new { gameId.Id }, t);
        if (existing is null)
        {
            return false;
        }
        List<GameInstallDirectory> directories = ReadInstallDirectories(existing);
        string targetKey = NormalizeDirectoryKey(path);
        int removedCount = directories.RemoveAll(x => string.Equals(NormalizeDirectoryKey(x.Path), targetKey, StringComparison.OrdinalIgnoreCase));
        bool clearCurrent = !string.IsNullOrWhiteSpace(existing.InstallPath)
            && string.Equals(NormalizeDirectoryKey(existing.InstallPath), targetKey, StringComparison.OrdinalIgnoreCase);
        if (removedCount == 0 && !clearCurrent)
        {
            return false;
        }
        string? serialized = SerializeInstallDirectories(directories);
        if (clearCurrent)
        {
            GameInstallDirectory? next = directories.FirstOrDefault();
            dapper.Execute("""
                UPDATE GameEntry
                SET InstallPath = @InstallPath,
                    Removable = @Removable,
                    InstallDirectories = @InstallDirectories
                WHERE GameId = @Id;
                """, new { gameId.Id, InstallPath = next?.Path, Removable = next?.Removable ?? false, InstallDirectories = serialized }, t);
        }
        else
        {
            dapper.Execute("""
                UPDATE GameEntry
                SET InstallDirectories = @InstallDirectories
                WHERE GameId = @Id;
                """, new { gameId.Id, InstallDirectories = serialized }, t);
        }
        t.Commit();
        return true;
    }


    public static void SavePinnedIcons(IList<PinnedGameIcon> icons, IEnumerable<string> removedIds)
    {
        List<GameEntry> list = new(icons.Count);
        for (int i = 0; i < icons.Count; i++)
        {
            PinnedGameIcon item = icons[i];
            list.Add(new GameEntry
            {
                GameId = item.GameId.Id,
                GameBiz = item.GameId.GameBiz,
                LauncherId = item.LauncherId,
                IsPinned = true,
                PinnedOrder = i + 1,
            });
        }
        using var dapper = DatabaseService.CreateConnection();
        using var t = dapper.BeginTransaction();
        // 未启用渠道和暂时取不到元数据的图标不在可见列表里，只有明确移除的项目才取消固定。
        string[] removed = removedIds.ToArray();
        dapper.Execute("UPDATE GameEntry SET IsPinned = 0, PinnedOrder = 0 WHERE GameId IN @removed;", new { removed }, t);
        dapper.Execute("""
                INSERT INTO GameEntry (GameId, GameBiz, LauncherId, InstallPath, Removable, IsPinned, PinnedOrder)
                VALUES (@GameId, @GameBiz, @LauncherId, @InstallPath, @Removable, @IsPinned, @PinnedOrder)
                ON CONFLICT DO UPDATE SET IsPinned = excluded.IsPinned, PinnedOrder = excluded.PinnedOrder;
                """, list, t);
        dapper.Execute("DELETE FROM GameEntry WHERE GameId IN @removed AND InstallPath IS NULL AND InstallDirectories IS NULL AND IsPinned = 0;", new { removed }, t);
        t.Commit();
    }


    private static List<GameInstallDirectory> ReadInstallDirectories(GameEntry? entry)
    {
        List<GameInstallDirectory> directories = [];
        if (entry is null)
        {
            return directories;
        }
        if (!string.IsNullOrWhiteSpace(entry.InstallDirectories))
        {
            GameInstallDirectories? state = JsonSerializer.Deserialize(entry.InstallDirectories, GameInstallDirectoriesJsonContext.Default.GameInstallDirectories);
            if (state?.Directories is not null)
            {
                foreach (GameInstallDirectory item in state.Directories)
                {
                    if (!string.IsNullOrWhiteSpace(item.Path))
                    {
                        UpsertInstallDirectory(directories, Path.TrimEndingDirectorySeparator(item.Path), item.Removable);
                    }
                }
            }
        }
        if (!string.IsNullOrWhiteSpace(entry.InstallPath))
        {
            string currentPath = Path.TrimEndingDirectorySeparator(entry.InstallPath);
            string currentKey = NormalizeDirectoryKey(currentPath);
            if (!directories.Any(x => string.Equals(NormalizeDirectoryKey(x.Path), currentKey, StringComparison.OrdinalIgnoreCase)))
            {
                directories.Add(new GameInstallDirectory(currentPath, entry.Removable));
            }
        }
        return directories;
    }


    private static void UpsertInstallDirectory(List<GameInstallDirectory> directories, string path, bool removable)
    {
        string key = NormalizeDirectoryKey(path);
        int index = directories.FindIndex(x => string.Equals(NormalizeDirectoryKey(x.Path), key, StringComparison.OrdinalIgnoreCase));
        GameInstallDirectory entry = new(path, removable);
        if (index >= 0)
        {
            directories[index] = entry;
        }
        else
        {
            directories.Add(entry);
        }
    }


    private static string? SerializeInstallDirectories(List<GameInstallDirectory> directories)
    {
        if (directories.Count == 0)
        {
            return null;
        }
        return JsonSerializer.Serialize(new GameInstallDirectories(directories, null), GameInstallDirectoriesJsonContext.Default.GameInstallDirectories);
    }


    private static string NormalizeDirectoryKey(string path)
    {
        return Path.TrimEndingDirectorySeparator(GameLauncherService.GetFullPathIfRelativePath(path));
    }


}