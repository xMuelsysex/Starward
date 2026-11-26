// 文件说明：ScreenshotHelper 辅助类，集中封装可复用的底层操作或格式处理。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Vanara.PInvoke;
using Windows.Graphics.Imaging;

namespace Starward.Features.Screenshot;

internal static class ScreenshotHelper
{

    public static bool IsSupportedExtension(string file)
    {
        return Path.GetExtension(file).ToLowerInvariant() is ".jpg" or ".png" or ".jxr" or ".webp" or ".heic" or ".avif" or ".jxl";
    }



    public static List<string> WatcherFilters { get; } = new List<string> { "*.jpg", "*.png", "*.jxr", "*.webp", "*.heic", "*.avif", "*.jxl" };



    public static async Task WaitForFileReleaseAsync(string filePath, CancellationToken cancellation = default)
    {
        int count = 0;
        while (count < 30)
        {
            using var handle = Kernel32.CreateFile2(filePath, Kernel32.FileAccess.GENERIC_READ, 0, Kernel32.CreationOption.OPEN_EXISTING);
            if (handle.IsNull || handle.IsInvalid)
            {
                await Task.Delay(100, cancellation);
                count++;
                continue;
            }
            break;
        }
    }


    private static string avifdec = Path.Combine(AppContext.BaseDirectory, "avifdec.exe");

    private static string djxl = Path.Combine(AppContext.BaseDirectory, "djxl.exe");


    public static async Task<string> ConvertToJpgAsync(string filePath)
    {
        if (Path.GetExtension(filePath).Equals(".jpg", StringComparison.OrdinalIgnoreCase))
        {
            return filePath;
        }
        string cacheFolder = Path.Combine(AppConfig.CacheFolder, "cache");
        Directory.CreateDirectory(cacheFolder);
        string jpgFilePath = Path.Combine(cacheFolder, Path.GetFileNameWithoutExtension(filePath) + ".jpg");
        string extension = Path.GetExtension(filePath).ToLowerInvariant();

        if (extension is ".avif" && File.Exists(avifdec))
        {
            await RunDecoderProcessAsync(avifdec, $"""
                  "{filePath}" "{jpgFilePath}" -q 90
                  """, "avifdec", jpgFilePath);
        }
        else if (extension is ".jxl" && File.Exists(djxl))
        {
            await RunDecoderProcessAsync(djxl, $"""
                  "{filePath}" "{jpgFilePath}" -q 90
                  """, "djxl", jpgFilePath);
        }
        else
        {
            using var fs = File.OpenRead(filePath);
            var decoder = await BitmapDecoder.CreateAsync(fs.AsRandomAccessStream());
            using var ms = new MemoryStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, ms.AsRandomAccessStream());
            encoder.SetSoftwareBitmap(await decoder.GetSoftwareBitmapAsync());
            await encoder.FlushAsync();
            await File.WriteAllBytesAsync(jpgFilePath, ms.ToArray());
        }
        return jpgFilePath;
    }


    private static async Task RunDecoderProcessAsync(string fileName, string arguments, string toolName, string outputPath)
    {
        using Process process = Process.Start(new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        }) ?? throw new NullReferenceException($"{toolName} process is null");
        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        await stdoutTask;
        string error = await stderrTask;
        if (process.ExitCode != 0 || !File.Exists(outputPath))
        {
            throw new Exception($"{toolName} failed: {error}");
        }
    }



}
