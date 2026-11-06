using CommunityToolkit.Mvvm.ComponentModel;
using Starward.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Features.Shade;

public sealed class ShadeSettings
{
    private static readonly Lazy<ShadeSettings> _current = new(() =>
    {
        var value = JsonSerializer.Deserialize(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "shade.config.json")), ShadeJsonContext.Default.ShadeSettings)
                    ?? throw new InvalidDataException("着色器参数文件为空。");
        if (value.ReadyTimeoutSeconds <= 0 || value.NetworkTimeoutSeconds <= 0 || value.DownloadBufferBytes <= 0
            || value.GameDetectionTimeoutSeconds <= 0 || value.GameDetectionIntervalMilliseconds <= 0
            || value.DiagnosticLogLines <= 0 || value.BandwidthBytes <= 0
            || string.IsNullOrWhiteSpace(value.ReadyMarker) || string.IsNullOrWhiteSpace(value.DirectX12Argument)
            || value.SupportedGames.Length == 0 || value.Frameworks.Length != 2)
            throw new InvalidDataException("着色器参数文件缺少协议、网络参数或双框架定义。");
        foreach (string url in new[] { value.DiagnosticMetadataUrl, value.DiagnosticIpv6Url,
            value.DiagnosticIpInfoTemplate.Replace("{ip}", "::1", StringComparison.Ordinal),
            value.BandwidthUrlTemplate.Replace("{bytes}", value.BandwidthBytes.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal) })
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                throw new InvalidDataException("诊断地址需使用完整 HTTP/HTTPS URL。");
        if (!value.DiagnosticIpInfoTemplate.Contains("{ip}", StringComparison.Ordinal)
            || !value.BandwidthUrlTemplate.Contains("{bytes}", StringComparison.Ordinal))
            throw new InvalidDataException("诊断地址模板缺少 {ip} 或 {bytes} 参数。");
        if (value.TimeSyncMinIntervalSeconds <= 0 || value.TimeSyncMaxIntervalSeconds < value.TimeSyncMinIntervalSeconds
            || value.TimeSyncIntervalSeconds < value.TimeSyncMinIntervalSeconds || value.TimeSyncIntervalSeconds > value.TimeSyncMaxIntervalSeconds
            || value.TimeDisplayIntervalMilliseconds <= 0 || value.NtpHosts.Length == 0 || value.HttpTimeUrls.Length == 0)
            throw new InvalidDataException("校时参数缺少时间源或有效间隔范围。");
        foreach (string host in value.NtpHosts)
            if (Uri.CheckHostName(host) == UriHostNameType.Unknown) throw new InvalidDataException("NTP 时间源需使用主机名或 IP 地址。");
        foreach (string url in value.HttpTimeUrls)
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                throw new InvalidDataException("HTTP 时间源需使用完整 HTTP/HTTPS URL。");
        return value;
    });
    public static ShadeSettings Current => _current.Value;
    public int ReadyTimeoutSeconds { get; set; }
    public string ReadyMarker { get; set; } = "";
    public string DirectX12Argument { get; set; } = "";
    public string[] SupportedGames { get; set; } = [];
    public int NetworkTimeoutSeconds { get; set; }
    public int DownloadBufferBytes { get; set; }
    public int DiagnosticLogLines { get; set; }
    public int TimeSyncIntervalSeconds { get; set; }
    public int TimeSyncMinIntervalSeconds { get; set; }
    public int TimeSyncMaxIntervalSeconds { get; set; }
    public int TimeDisplayIntervalMilliseconds { get; set; }
    public int GameDetectionTimeoutSeconds { get; set; }
    public int GameDetectionIntervalMilliseconds { get; set; }
    public int MinimumReleaseMajor { get; set; }
    public string[] ExcludedReleases { get; set; } = [];
    public string ReleasesUrl { get; set; } = "";
    public string EffectsUrl { get; set; } = "";
    public string AddonsUrl { get; set; } = "";
    public string NetworkProbeUrl { get; set; } = "";
    public string[] HttpTimeUrls { get; set; } = [];
    public string[] NtpHosts { get; set; } = [];
    public string ReShadeReleasesUrl { get; set; } = "";
    public string ReShadeDownloadTemplate { get; set; } = "";
    public string ReShadeAddonDownloadTemplate { get; set; } = "";
    public string[] DiagnosticUrls { get; set; } = [];
    public string DiagnosticMetadataUrl { get; set; } = "";
    public string DiagnosticIpv6Url { get; set; } = "";
    public string DiagnosticIpInfoTemplate { get; set; } = "";
    public string BandwidthUrlTemplate { get; set; } = "";
    public long BandwidthBytes { get; set; }
    public ShadeFramework[] Frameworks { get; set; } = [];
    public ShadeEndpoint[] DownloadSources { get; set; } = [];
    public ShadeDohEndpoint[] DohProviders { get; set; } = [];
    public ShadePluginDefinition[] Plugins { get; set; } = [];
    public bool Supports(GameBiz gameBiz) => Array.IndexOf(SupportedGames, gameBiz.Game) >= 0;
}

public sealed class ShadeFramework
{
    public string Name { get; set; } = "";
    public string AssetKeyword { get; set; } = "";
    public string[] ExcludeKeywords { get; set; } = [];
}
public sealed record ShadeEndpoint(string Name, string Url)
{
    public string Name { get; } = Name;
    public string Url { get; } = Url;
}
public sealed record ShadeDohEndpoint(string Name, string Url, string BootstrapDns)
{
    public string Name { get; } = Name;
    public string Url { get; } = Url;
    public string BootstrapDns { get; } = BootstrapDns;
}
public sealed record ShadePluginDefinition(string Game, string Name, string Executable, string[] ResetFiles);

public enum ShadeLaunchMode { Game, InjectorOnly, CustomProcess, Photography, PhotographyOnly, ExternalStarward }
public enum ShadePresetPolicy { Replace, Keep, Versioned }

public sealed class ShadePackage
{
    // Schema 1 represents the original complete HoYoShade ZIP, which had no framework field.
    public int SchemaVersion { get; set; } = 1;
    public string Framework { get; set; } = "HoYoShade";
    public string Id { get; set; } = "";
    public string Version { get; set; } = "";
    public string Source { get; set; } = "";
    public DateTimeOffset ImportedAt { get; set; }
    public List<ShadeComponent> Components { get; set; } = [];
    public string DisplayName => $"{Framework} {Version} · {ImportedAt.LocalDateTime:g}";
}
public sealed class ShadeComponent
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Version { get; set; } = "";
    public string Source { get; set; } = "";
    public string[] Files { get; set; } = [];
}

public sealed record ShadeProfile
{
    public string? Revision { get; set; }
    public bool Enabled { get; set; }
    public string? PackageId { get; set; }
    public string? Preset { get; set; }
    public string? ReShadeDll { get; set; }
    public ShadeLaunchMode LaunchMode { get; set; }
    public string? PluginDirectory { get; set; }
    public string? CustomProcess { get; set; }
    public string? ExternalStarward { get; set; }
    public bool PopupWindow { get; set; }
    public bool DirectX12 { get; set; }
}

public sealed class ShadeNetworkOptions
{
    public string DownloadSource { get; set; } = "";
    public string? ProxyUrl { get; set; }
    public string? DohUrl { get; set; }
    public string? DohBootstrapDns { get; set; }
    public bool EnableEch { get; set; }
    public string? CurlPath { get; set; }
    public bool CheckUpdatesOnOpen { get; set; }
    public bool IncludePreviewUpdates { get; set; }
    public bool CheckHoYoShadeUpdates { get; set; } = true;
    public bool CheckOpenHoYoShadeUpdates { get; set; } = true;
}

public sealed record ShadePreset(string RelativePath, string? Label = null)
{
    public string DisplayName => Label ?? (RelativePath.StartsWith("session/", StringComparison.Ordinal)
        ? "历史会话 · " + RelativePath[8..] : Path.GetFileNameWithoutExtension(RelativePath));
}
public sealed class ShadeGameBackup
{
    public string Id { get; set; } = "";
    public string GameBiz { get; set; } = "";
    public string Target { get; set; } = "";
    public bool Existed { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string DisplayName => CreatedAt.LocalDateTime.ToString("g");
}
public enum ShadeBackupConflict { SeparateFolder, SkipExisting, Overwrite }
public sealed record ShadeBackupConflictOption(ShadeBackupConflict Conflict, string Name);
public sealed record ShadeBackupOptions(bool Presets, bool Configuration, bool Shaders, bool Screenshots);
public sealed class ShadeBackupManifest
{
    [JsonPropertyName("manifest_version")] public int ManifestVersion { get; set; }
    [JsonPropertyName("source_framework")] public string SourceFramework { get; set; } = "";
    [JsonPropertyName("framework_version")] public string FrameworkVersion { get; set; } = "";
    [JsonPropertyName("reshade_version")] public string ReShadeVersion { get; set; } = "";
    [JsonPropertyName("created_at")] public DateTimeOffset CreatedAt { get; set; }
    [JsonPropertyName("includes_presets")] public bool IncludesPresets { get; set; }
    [JsonPropertyName("preset_count")] public int PresetCount { get; set; }
    [JsonPropertyName("includes_reshade_ini")] public bool IncludesReShadeIni { get; set; }
    [JsonPropertyName("includes_shaders")] public bool IncludesShaders { get; set; }
    [JsonPropertyName("includes_screenshots")] public bool IncludesScreenshots { get; set; }
    [JsonIgnore] public bool HasContent => IncludesPresets || IncludesReShadeIni || IncludesShaders || IncludesScreenshots;
}
public sealed record ShadeBackupPreview(string ArchivePath, string Prefix, ShadeBackupManifest Manifest, int PresetCount,
    int ShaderFiles, int ScreenshotFiles, long ArchiveLength, DateTime ArchiveWrittenAt)
{
    public string Description => $"{Manifest.SourceFramework} {Manifest.FrameworkVersion} · ReShade {(string.IsNullOrEmpty(Manifest.ReShadeVersion) ? "未声明" : Manifest.ReShadeVersion)} · {Manifest.CreatedAt.LocalDateTime:g}\n"
        + $"预设 {PresetCount} 项 · 配置 {(Manifest.IncludesReShadeIni ? "有" : "无")} · 资源 {ShaderFiles} 文件 · 截图 {ScreenshotFiles} 文件\n{ArchivePath}";
}
public sealed class ShadeRelease
{
    [JsonPropertyName("tag_name")] public string Tag { get; set; } = "";
    [JsonPropertyName("prerelease")] public bool Preview { get; set; }
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("published_at")] public DateTimeOffset PublishedAt { get; set; }
    [JsonPropertyName("assets")] public List<ShadeReleaseAsset> Assets { get; set; } = [];
    public string DisplayName => Tag + (Preview ? " · 预览版" : " · 正式版");
}
public sealed class ShadeReleaseAsset
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("browser_download_url")] public string Url { get; set; } = "";
}
public sealed class ShadeCatalogItem : ObservableObject
{
    public string Id { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string Url { get; init; } = "";
    public string RepositoryUrl { get; init; } = "";
    public string InstallPath { get; init; } = "";
    public string TextureInstallPath { get; init; } = "";
    public string EffectInstallPath { get; init; } = "";
    public string[] DeniedEffects { get; init; } = [];
    public string[] EffectFiles { get; init; } = [];
    public string[] SelectedEffects { get; set; } = [];
    public bool Required { get; init; }
    public bool Enabled { get; init; }
    public bool CanDownload => !string.IsNullOrWhiteSpace(Url);
    public bool IncludeInFullInstall => CanDownload && (Kind == "Effect" || Enabled);
    public bool Basic { get; init; }
    public bool Selected { get; set { if (CanDownload && (!Required || value)) SetProperty(ref field, value); } }
    public bool CanChange => CanDownload && !Required;
}
public sealed class ShadeTransfer
{
    public string Url { get; set; } = "";
    public string? Validator { get; set; }
    public long? CompletedLength { get; set; }
}
public sealed record ShadeDownloadTask(string Name, long? Received, string Status, bool Active, bool Completed)
{
    public string DisplayName => $"{Name} · {(Received is long bytes ? $"{bytes / 1048576d:F1} MB" : "读取失败")} · {Status}";
}
public sealed record ShadeProgress(string Message, long Received = 0, long? Total = null, double BytesPerSecond = 0, double? CompletionPercent = null)
{
    public double Percent => CompletionPercent is double percent ? Math.Clamp(percent, 0, 100)
        : Total > 0 ? Math.Clamp(100d * Received / Total.Value, 0, 100) : 0;
    public string Detail => CompletionPercent.HasValue ? $"{Percent:F0}%"
        : Total > 0 ? $"{Received / 1048576d:F1} / {Total / 1048576d:F1} MB · {BytesPerSecond / 1048576d:F1} MB/s" : Message;
}
public sealed record ShadeLaunchOption(ShadeLaunchMode Mode, string Name);
public sealed record ShadePolicyOption(ShadePresetPolicy Policy, string Name);
public enum ShadeSpaceKind { Directory, DownloadTask, RetainedDownload, OrphanDownload }
public sealed record ShadeSpaceEntry(string Category, string Name, string Path, long? Bytes, string Detail,
    ShadeSpaceKind Kind = ShadeSpaceKind.Directory, bool CanClean = false)
{
    public string DisplayName => $"{Category} · {Name} · {(Bytes is long size ? $"{size / 1048576d:F1} MB" : "读取失败")} · {Detail}";
}
public sealed record ShadeSourceLatency(string Name, long Milliseconds, string Result);
public sealed record ShadeDiagnosticEntry(string Section, string Name, string Value, bool Failed = false);
public sealed record ShadeBandwidthResult(long Bytes, TimeSpan Duration, string Source)
{
    public string Description => $"单次下载：{Bytes:N0} 字节 · {Duration.TotalMilliseconds:F0} ms · {Bytes * 8 / Duration.TotalSeconds / 1_000_000:F2} Mbps（含请求与传输耗时）\n来源：{Source}";
}
public sealed record ShadeTimeResult(DateTimeOffset NetworkTime, TimeSpan Offset, string Source);
internal sealed record ShadePluginBinding(GameBiz GameBiz, string Directory);
internal sealed record ShadePluginRepairTarget(GameBiz GameBiz, string Directory, string File)
{
    public string Path => System.IO.Path.GetFullPath(System.IO.Path.Join(Directory, File));
}
internal enum ShadePluginRepairState { Deleted, Missing, Failed }
internal sealed record ShadePluginRepairResult(ShadePluginRepairTarget Target, ShadePluginRepairState State, string Detail);
internal sealed record ShadeLaunchSession(string GameBiz, string PackageId, string Runtime, ShadeGameBackup? Backup,
    string PresetReference, DateTime PresetWrittenAt, DateTimeOffset CreatedAt);
internal sealed record ShadeLaunchResult(Process? StartedProcess, ShadeLaunchSession? Session, bool DirectGame, bool WaitingForTarget);
public sealed record ShadeScreenshotDirectoryMessage(GameBiz GameBiz, string Directory);

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ShadeSettings))]
[JsonSerializable(typeof(ShadePackage))]
[JsonSerializable(typeof(ShadeProfile))]
[JsonSerializable(typeof(ShadeGameBackup))]
[JsonSerializable(typeof(ShadeNetworkOptions))]
[JsonSerializable(typeof(ShadeTransfer))]
[JsonSerializable(typeof(ShadeLaunchSession))]
[JsonSerializable(typeof(ShadeBackupManifest))]
[JsonSerializable(typeof(List<ShadeRelease>))]
internal partial class ShadeJsonContext : JsonSerializerContext { }
internal sealed class ShadeLaunchException(string message, Exception? innerException = null) : Exception(message, innerException) { }
internal sealed class ShadeDownloadInterruptedException(string message, Exception innerException) : Exception(message, innerException) { }
