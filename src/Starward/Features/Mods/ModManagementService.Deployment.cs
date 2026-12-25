using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Mods;

public sealed partial class ModManagementService
{
    private async Task DeployPackagesAsync(string root, ModInstallation target, ModGameAdapter adapter,
        ModMarketService downloads, CancellationToken token)
    {
        string importer = ChildPath(root, adapter.Importer);
        string packages = ChildPath(root, "Resources/Packages");
        string libraries = ChildPath(packages, "XXMI");
        EnsureDestinationAvailable(importer);
        EnsureDestinationAvailable(libraries);
        await InstallPackageAsync(adapter.Package, importer, ChildPath(packages, adapter.Importer), downloads, token);
        Directory.CreateDirectory(ChildPath(importer, _settings.ModsDirectory));
        _ = ReadImporterVersion(importer, adapter.Importer);
        await InstallPackageAsync(_settings.Libraries, libraries, libraries, downloads, token);

        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Join(libraries, "Manifest.json")));
        if (manifest.RootElement.GetProperty("version").GetString() != _settings.Libraries.Release!.Version)
            throw new InvalidDataException("XXMI 运行库清单与指定版本不一致。");
        var signatures = manifest.RootElement.GetProperty("signatures");
        var deployed = new JsonObject();
        foreach (string name in new[] { "3dmloader.dll", "d3d11.dll", "d3dcompiler_47.dll" })
        {
            token.ThrowIfCancellationRequested();
            string source = Path.Join(libraries, name);
            string signature = signatures.GetProperty(name).GetString()!;
            VerifyLibrary(source, signature);
            if (name == "3dmloader.dll") continue;
            string destination = Path.Join(importer, name);
            File.Copy(source, destination);
            VerifyLibrary(destination, signature);
            deployed[name] = signature;
        }
        WriteLauncherConfig(root, target, adapter.Importer, deployed);
    }

    private void VerifyLibrary(string path, string signature)
    {
        using var file = File.OpenRead(path);
        VerifyPackageSignature(_settings.Libraries.Release!, SHA256.HashData(file), signature, path);
    }

    private static void VerifyPackageSignature(ModPackageRelease release, byte[] digest, string signature, string name)
    {
        using var key = ECDsa.Create();
        byte[] encoded = Convert.FromBase64String(release.PublicKey);
        key.ImportSubjectPublicKeyInfo(encoded, out int consumed);
        if (consumed != encoded.Length || !key.VerifyHash(digest, Convert.FromBase64String(signature), DSASignatureFormat.Rfc3279DerSequence))
            throw new InvalidDataException("官方组件签名无效，已停止安装：" + name);
    }

    private static async Task InstallPackageAsync(ModPackageSource source, string destination, string metadata,
        ModMarketService downloads, CancellationToken token)
    {
        var release = source.Release ?? throw new InvalidDataException("请更新 Mod 参数文件，缺少固定版本：" + source.Repository);
        if (!Version.TryParse(release.Version, out var version) || version.Build < 0 || version.ToString(3) != release.Version)
            throw new InvalidDataException("组件版本无效：" + source.Repository);
        string tag = "v" + release.Version;
        string name = source.AssetPrefix + tag + ".zip";
        var baseUri = new Uri($"https://github.com/{source.Repository}/releases/download/{tag}/");
        Directory.CreateDirectory(metadata);
        Directory.CreateDirectory(destination);
        await using var file = new FileStream(Path.Join(metadata, "package.partial"), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await downloads.DownloadReleaseAsync(new Uri(baseUri, name), file, token);
        byte[] digest = await VerifyDigestAsync(file, release.Sha256, name, token);
        VerifyPackageSignature(release, digest, release.Signature, name);
        ExtractRelease(file, destination, token);
        CheckInstallCommands(destination);
        await using var manifest = new FileStream(Path.Join(metadata, "Manifest.json"), FileMode.CreateNew, FileAccess.ReadWrite);
        if (release.ManifestSha256 is { } expected)
        {
            await downloads.DownloadReleaseAsync(new Uri(baseUri, "Manifest.json"), manifest, token);
            await VerifyDigestAsync(manifest, expected, "Manifest.json", token);
        }
        else
        {
            var data = new JsonObject { ["version"] = release.Version, ["signatures"] = new JsonObject { [name] = release.Signature } };
            using var writer = new Utf8JsonWriter(manifest);
            data.WriteTo(writer);
        }
    }

    private static void ExtractRelease(Stream file, string destination, CancellationToken token)
    {
        using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            string path = ChildPath(destination, entry.FullName);
            if (entry.Name.Length == 0) Directory.CreateDirectory(path);
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                entry.ExtractToFile(path);
            }
        }
    }

    private static void CheckInstallCommands(string destination)
    {
        string path = Path.Join(destination, "Core", "auto_update.xcmd");
        if (!File.Exists(path)) return;
        string section = "";
        foreach (string line in File.ReadLines(path))
        {
            string text = line.Trim();
            if (text.Length == 0 || text.StartsWith(';')) continue;
            if (text.StartsWith('[') && text.EndsWith(']')) { section = text; continue; }
            // 安装前目标为空，清理旧文件无效果；启动指令仍由官方 Launcher 处理。
            if (section == "[PreLaunch]" || (section == "[PreInstall]" && text.StartsWith("delete = ", StringComparison.Ordinal))) continue;
            throw new InvalidDataException("组件包含额外安装指令，请改用官方安装器并在工作区绑定：" + path);
        }
    }

    private static async Task<byte[]> VerifyDigestAsync(Stream file, string expected, string name, CancellationToken token)
    {
        file.Position = 0;
        byte[] digest = await SHA256.HashDataAsync(file, token);
        if (!Convert.ToHexString(digest).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("下载内容与官方发布摘要不符：" + name);
        file.Position = 0;
        return digest;
    }
}
