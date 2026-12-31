using Dapper;
using Starward.Core.HoYoPlay;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Vanara.PInvoke;

namespace Starward.GameInstall.Service;

public static class HardLinkService
{


    public static async Task<bool> TryHardLinkAsync(GameId gameId, string path, long size, string md5, CancellationToken cancellation = default)
    {
        try
        {
            if (size < (1 << 10))
            {
                return false;
            }
            path = Path.GetFullPath(path);
            if (path.StartsWith(@"\\", StringComparison.Ordinal)
                || new DriveInfo(path).DriveFormat is not "NTFS" and not "ReFS")
            {
                return false;
            }
            using var con = GameFileDatabase.CreateConnection();
            IEnumerable<GameFileItem> list = con.Query<GameFileItem>("SELECT * FROM GameFile WHERE Path != @path COLLATE NOCASE AND Size = @size AND MD5 = @md5 COLLATE NOCASE ORDER BY LastWriteTime;", new { path, size, md5 });
            foreach (GameFileItem item in list)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!File.Exists(item.Path))
                {
                    DeleteGameFileItem(item.Path);
                    continue;
                }
                if (!string.Equals(Path.GetPathRoot(path), Path.GetPathRoot(item.Path), StringComparison.OrdinalIgnoreCase)
                    || File.GetAttributes(item.Path).HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string link = path + $".{Guid.NewGuid():N}.link";
                if (!Kernel32.CreateHardLink(link, item.Path)) continue;
                try
                {
                    // 先固定候选文件，再验证实际要发布的链接。验证期间不允许第三方改写其内容。
                    using FileStream source = File.Open(link, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                    if (source.Length != size || !await HashService.CheckStreamMD5Async(source, size, md5, cancellation).ConfigureAwait(false))
                    {
                        DeleteGameFileItem(item.Path);
                        continue;
                    }
                    cancellation.ThrowIfCancellationRequested();
                    File.Move(link, path, true);
                    await InsertGameFileItemAsync(gameId, path, size, md5).ConfigureAwait(false);
                    return true;
                }
                finally
                {
                    File.Delete(link);
                }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            // 硬链是可选优化，候选不可用时继续常规下载。
        }
        return false;
    }


    public static async Task InsertGameFileItemAsync(GameId gameId, string path, long size, string md5)
    {
        await Task.Run(() =>
        {
            try
            {
                FileInfo info = new(path);
                if (size != info.Length)
                {
                    return;
                }
                GameFileItem item = new GameFileItem()
                {
                    Path = path,
                    GameId = gameId.Id,
                    Size = size,
                    MD5 = md5,
                    LastWriteTime = info.LastWriteTime.ToFileTimeUtc(),
                };
                if (new DriveInfo(path).DriveFormat is "NTFS" or "ReFS")
                {
                    using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    var id = Kernel32.GetFileInformationByHandleEx<Kernel32.FILE_ID_INFO>(handle, Kernel32.FILE_INFO_BY_HANDLE_CLASS.FileIdInfo);
                    item.VolumeSerialNumber = id.VolumeSerialNumber;
                    item.FileId = id.FileId;
                }
                InsertGameFileItem(item);
            }
            catch { }
        }).ConfigureAwait(false);
    }


    private static void InsertGameFileItem(GameFileItem item)
    {
        item.Path = Path.GetFullPath(item.Path);
        using var con = GameFileDatabase.CreateConnection();
        con.Execute(""""
            INSERT INTO GameFile (Path, GameId, VolumeId, FileIdLow, FileIdHigh, Size, MD5, LastWriteTime)
            VALUES (@Path, @GameId, @VolumeId, @FileIdLow, @FileIdHigh, @Size, @MD5, @LastWriteTime)
            ON CONFLICT (Path) DO UPDATE SET GameId        = excluded.GameId,
                                             VolumeId      = excluded.VolumeId,
                                             FileIdLow     = excluded.FileIdLow,
                                             FileIdHigh    = excluded.FileIdHigh,
                                             Size          = excluded.Size,
                                             MD5           = excluded.MD5,
                                             LastWriteTime = excluded.LastWriteTime;
            """", item);
    }


    public static void DeleteGameFileItem(string path)
    {
        try
        {
            path = Path.GetFullPath(path);
            using var con = GameFileDatabase.CreateConnection();
            con.Execute("DELETE FROM GameFile WHERE Path = @path;", new { path });
        }
        catch { }
    }


    public static void DeleteGameFolder(string folder)
    {
        try
        {
            string prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
            using var con = GameFileDatabase.CreateConnection();
            var list = con.Query<string>("SELECT Path FROM GameFile WHERE substr(Path, 1, length(@prefix)) = @prefix COLLATE NOCASE;", new { prefix });
            using var t = con.BeginTransaction();
            foreach (string item in list)
            {
                con.Execute("DELETE FROM GameFile WHERE Path = @item;", new { item }, t);
            }
            t.Commit();
        }
        catch { }
    }


    public static void DeleteGameFileItem(GameId gameId)
    {
        try
        {
            using var con = GameFileDatabase.CreateConnection();
            con.Execute("DELETE FROM GameFile WHERE GameId = @Id;", new { gameId.Id });
        }
        catch { }
    }



}

public class GameFileItem
{

    public string Path { get; set; }

    public string? GameId { get; set; }

    public long VolumeId { get; set; }

    public ulong VolumeSerialNumber { get => unchecked((ulong)VolumeId); set => VolumeId = unchecked((long)value); }

    public long FileIdLow { get; set; }

    public long FileIdHigh { get; set; }

    public Kernel32.FILE_ID_128 FileId
    {
        get
        {
            Kernel32.FILE_ID_128 id = new();
            Span<byte> span = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref id, 1));
            BinaryPrimitives.WriteInt64LittleEndian(span[..8], FileIdLow);
            BinaryPrimitives.WriteInt64LittleEndian(span[8..], FileIdHigh);
            return id;
        }
        set
        {
            ReadOnlySpan<byte> span = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref value, 1));
            FileIdLow = BinaryPrimitives.ReadInt64LittleEndian(span[..8]);
            FileIdHigh = BinaryPrimitives.ReadInt64LittleEndian(span[8..]);
        }
    }

    public long Size { get; set; }

    public string? MD5 { get; set; }

    /// <summary>
    /// Windows FileTime: FileInfo.LastWriteTime.ToFileTimeUtc()
    /// </summary>
    public long LastWriteTime { get; set; }

}