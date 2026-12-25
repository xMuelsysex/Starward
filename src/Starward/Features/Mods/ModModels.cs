using Starward.Core;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Features.Mods;

public sealed class ModSettings
{
    private static readonly Lazy<ModSettings> _current = new(() =>
    {
        var settings = JsonSerializer.Deserialize(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "mod.config.json")), ModJsonContext.Default.ModSettings)
            ?? throw new InvalidDataException("Mod 参数文件为空。");
        settings.Validate();
        return settings;
    });

    public static ModSettings Current => _current.Value;
    public required int GameDetectionTimeoutSeconds { get; set; }
    public required int GameDetectionIntervalMilliseconds { get; set; }
    public string? PortableVersion { get; set; }
    public string? PortableSha256 { get; set; }
    public string? PortableBin { get; set; }
    public required string LauncherExecutable { get; set; }
    public required string LauncherConfigFile { get; set; }
    public required string[] LaunchArguments { get; set; }
    public required string OfficialDownloadUrl { get; set; }
    public required string ModsDirectory { get; set; }
    public required string ImportStagingDirectory { get; set; }
    public required string DisabledPrefix { get; set; }
    public required string ExcludedPrefix { get; set; }
    public required string[] ExcludedIniFiles { get; set; }
    public required string[] RequiredLauncherFiles { get; set; }
    public required string[] RequiredImporterFiles { get; set; }
    public required string[] ArchiveExtensions { get; set; }
    public required ModPackageSource Libraries { get; set; }
    public required ModGameAdapter[] Games { get; set; }
    public required ModMarketSettings Market { get; set; }

    public void Validate()
    {
        if (GameDetectionTimeoutSeconds <= 0 || GameDetectionTimeoutSeconds * 1000L >= uint.MaxValue
            || GameDetectionIntervalMilliseconds <= 0
            || GameDetectionIntervalMilliseconds >= GameDetectionTimeoutSeconds * 1000L)
            throw new InvalidDataException("游戏进程检测间隔和等待时间配置无效。");
        if (string.IsNullOrWhiteSpace(ExcludedPrefix) || string.IsNullOrWhiteSpace(DisabledPrefix)
            || !DisabledPrefix.StartsWith(ExcludedPrefix, StringComparison.Ordinal))
            throw new InvalidDataException("Mod 停用前缀需符合 importer 的排除规则。");
    }

    public ModGameAdapter? FindAdapter(GameBiz biz) => Games.SingleOrDefault(game => game.Game == biz.Game && game.Servers.Contains(biz.Server));

    public ModGameAdapter GetAdapter(GameBiz biz) => FindAdapter(biz)
        ?? throw new NotSupportedException($"当前 Mod 模块尚未适配 {biz.Value}。");
}

public sealed record ModGameAdapter(string Game, string Importer, string[] Servers, string Note, ModPackageSource Package);

public sealed record ModPackageSource(string Repository, string AssetPrefix, ModPackageRelease? Release = null);

public sealed record ModPackageRelease(string Version, string Sha256, string PublicKey, string Signature, string? ManifestSha256 = null);

public sealed record ModInstallation(string GameBiz, string InstallPath);

public sealed class ModProfile
{
    public required ModInstallation Installation { get; set; }
    public ModEnvironment? Environment { get; set; }
    public bool LaunchConfirmed { get; set; }
    public string? BoundVersion { get; set; }
    public ModHistoryItem[] History { get; set; } = [];
    public ModPreset[] Presets { get; set; } = [];
}

public sealed record ModEnvironment([property: JsonRequired] string? LauncherPath, string ImporterPath, string ModsPath);

public sealed record ModHistoryItem(ModEnvironment Environment, string DisplayName);

public sealed record ModPreset(string Name, string[] EnabledMods);

public sealed record ModEntry(string Id, string Name, string FullPath, bool Enabled, bool CanToggle, string Detail)
{
    public string DisplayName => $"{(Enabled ? "已启用" : "已停用")} · {Name}";
}

[JsonSerializable(typeof(ModSettings))]
[JsonSerializable(typeof(ModProfile))]
internal partial class ModJsonContext : JsonSerializerContext { }
