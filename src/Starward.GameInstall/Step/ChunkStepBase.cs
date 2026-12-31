using Starward.GameInstall.Model;
using Starward.GameInstall.Service;

namespace Starward.GameInstall.Step;

internal class ChunkStepBase : StepBase
{

    public ChunkStepBase(GameInstallContext context, IServiceProvider serviceProvider) : base(context, serviceProvider)
    {
    }


    protected bool EnsureChunkDirectory(SophonChunkItem item)
    {
        if (item.ChunkFile.Type != 0x40)
        {
            return false;
        }
        Directory.CreateDirectory(Path.Join(_context.InstallPath, item.ChunkFile.File));
        item.IsFinished = true;
        return true;
    }


    public bool AddBytesIfFinished(SophonFileItem item)
    {
        if (item.IsFinished)
        {
            _context.AddNetworkBytes(item.NetworkSize);
            _context.AddStorageBytes(item.StorageSize);
            if (item.IsHardlinked)
            {
                _context.AddHardLinkBytes(item.StorageSize);
            }
            return true;
        }
        return false;
    }



    public async Task DownloadSophonChunkFileAsync(SophonChunkItem item, CancellationToken cancellation = default)
    {
        if (EnsureChunkDirectory(item))
        {
            return;
        }
        if (AddBytesIfFinished(item))
        {
            return;
        }
        long storageSize = item.ChunkFile.Size;
        long networkSize = item.ChunkFile.Chunks.Sum(x => x.CompressedSize);
        string fullPath = Path.Combine(_context.InstallPath, item.ChunkFile.File);
        if (await TryHardLinkAsync(item, fullPath, networkSize, storageSize, item.ChunkFile.Md5, cancellation).ConfigureAwait(false))
        {
            return;
        }
        if (await CheckFileMD5Async(item, fullPath, networkSize, storageSize, item.ChunkFile.Md5, cancellation).ConfigureAwait(false))
        {
            await HardLinkService.InsertGameFileItemAsync(_context.GameId, fullPath, storageSize, item.ChunkFile.Md5).ConfigureAwait(false);
            return;
        }

        string? folder = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Directory.CreateDirectory(folder);
        }
        string path_tmp = fullPath + ".tmp";
        long networkBytes = 0, storageBytes = 0;
        try
        {
            using FileStream fs = File.Open(path_tmp, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
            foreach (var chunk in item.ChunkFile.Chunks)
            {
                fs.Position = chunk.Offset;
                if (await HashService.CheckStreamMD5Async(fs, chunk.UncompressedSize, chunk.UncompressedMd5, cancellation).ConfigureAwait(false))
                {
                    _context.AddNetworkBytes(chunk.CompressedSize);
                    _context.AddStorageBytes(chunk.UncompressedSize);
                    networkBytes += chunk.CompressedSize;
                    storageBytes += chunk.UncompressedSize;
                }
                else
                {
                    fs.Position = chunk.Offset;
                    string url = item.ManifestUrl.BuildUrl(chunk.Id);
                    await _downloadService.DownloadAndDecompressZstdToStreamAsync(url, fs, _context, cancellation).ConfigureAwait(false);
                    networkBytes += chunk.CompressedSize;
                    storageBytes += chunk.UncompressedSize;
                }
            }
        }
        catch
        {
            _context.AddNetworkBytes(-networkBytes);
            _context.AddStorageBytes(-storageBytes);
            throw;
        }

        await CommitChunkFileAsync(item, path_tmp, fullPath, networkSize, storageSize, item.ChunkFile.Md5, cancellation).ConfigureAwait(false);
    }



    public async Task DownloadSophonChunkAsync(SophonChunkItem item, CancellationToken cancellation = default)
    {
        if (item.Chunk is null)
        {
            return;
        }
        if (AddBytesIfFinished(item))
        {
            return;
        }
        long size = item.Chunk.CompressedSize;
        string md5 = item.Chunk.CompressedMd5;
        string fullPath = Path.Combine(_context.InstallPath, "chunk", item.Chunk.Id);


        if (await TryHardLinkAsync(item, fullPath, size, size, md5, cancellation).ConfigureAwait(false))
        {
            return;
        }

        if (await CheckFileMD5Async(item, fullPath, size, size, md5, cancellation).ConfigureAwait(false))
        {
            await HardLinkService.InsertGameFileItemAsync(_context.GameId, fullPath, size, md5).ConfigureAwait(false);
            return;
        }

        string? folder = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Directory.CreateDirectory(folder);
        }
        string path_tmp = fullPath + ".tmp";
        string url = item.ManifestUrl.BuildUrl(item.Chunk.Id);
        await _downloadService.DownloadToFileAsync(path_tmp, url, size, _context, cancellation).ConfigureAwait(false);
        await CommitChunkFileAsync(item, path_tmp, fullPath, size, size, md5, cancellation).ConfigureAwait(false);
    }



    public async Task DownloadSophonDiffFileAsync(SophonPatchItem item, CancellationToken cancellation = default)
    {
        if (item.DiffFile is null)
        {
            return;
        }
        if (AddBytesIfFinished(item))
        {
            return;
        }
        long size = item.DiffFile.DiffFileSize;
        string fullPath = Path.Combine(_context.InstallPath, "ldiff", item.DiffFile.Id);

        if (await TryHardLinkAsync(item, fullPath, size, size, item.DiffFile.DiffFileMd5, cancellation).ConfigureAwait(false))
        {
            return;
        }

        if (await CheckFileMD5Async(item, fullPath, size, size, item.DiffFile.DiffFileMd5, cancellation).ConfigureAwait(false))
        {
            await HardLinkService.InsertGameFileItemAsync(_context.GameId, fullPath, size, item.DiffFile.DiffFileMd5).ConfigureAwait(false);
            return;
        }

        string? folder = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            Directory.CreateDirectory(folder);
        }
        string path_tmp = fullPath + ".tmp";
        string url = item.ManifestUrl.BuildUrl(item.DiffFile.Id);
        await _downloadService.DownloadToFileAsync(path_tmp, url, size, _context, cancellation).ConfigureAwait(false);
        await CommitChunkFileAsync(item, path_tmp, fullPath, size, size, item.DiffFile.DiffFileMd5, cancellation).ConfigureAwait(false);
    }



    protected async Task CommitChunkFileAsync(SophonFileItem item, string tempPath, string path, long networkSize, long storageSize, string md5, CancellationToken cancellation)
    {
        try
        {
            if (!await HashService.CheckFileMD5Async(tempPath, storageSize, md5, cancellation).ConfigureAwait(false))
            {
                File.Delete(tempPath);
                throw new FileMD5FailedException(path, md5);
            }
            File.Move(tempPath, path, true);
        }
        catch
        {
            _context.AddNetworkBytes(-networkSize);
            _context.AddStorageBytes(-storageSize);
            throw;
        }
        item.NetworkSize = networkSize;
        item.StorageSize = storageSize;
        item.IsFinished = true;
        await HardLinkService.InsertGameFileItemAsync(_context.GameId, path, storageSize, md5).ConfigureAwait(false);
    }


    protected async Task<bool> TryHardLinkAsync(SophonFileItem item, string path, long networkSize, long storageSize, string md5, CancellationToken cancellation = default)
    {
        if (await HardLinkService.TryHardLinkAsync(_context.GameId, path, storageSize, md5, cancellation).ConfigureAwait(false))
        {
            _context.AddNetworkBytes(networkSize);
            _context.AddStorageBytes(storageSize);
            _context.AddHardLinkBytes(storageSize);
            item.NetworkSize = networkSize;
            item.StorageSize = storageSize;
            item.IsFinished = true;
            item.IsHardlinked = true;
            return true;
        }
        return false;
    }



    protected async Task<bool> CheckFileMD5Async(SophonFileItem item, string path, long networkSize, long storageSize, string md5, CancellationToken cancellation = default)
    {
        if (await HashService.CheckFileMD5Async(path, storageSize, md5, cancellation).ConfigureAwait(false))
        {
            _context.AddNetworkBytes(networkSize);
            _context.AddStorageBytes(storageSize);
            item.NetworkSize = networkSize;
            item.StorageSize = storageSize;
            item.IsFinished = true;
            return true;
        }
        return false;
    }


}