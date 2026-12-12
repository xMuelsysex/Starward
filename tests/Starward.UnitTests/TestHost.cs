namespace Starward;

// 只替代 WinUI 宿主边界，配置读写仅在测试进程内有效。
internal static class AppConfig
{
    public static string? EnabledLauncherIds { get; set; }
    public static string? ExtraLauncherConfigModel { get; set; }
    public static string UserDataFolder => throw new InvalidOperationException("禁止访问用户目录");
}

internal static class Lang
{
    public const string LauncherConfigSettingDialog_BetaServer = "Beta";
    public const string LauncherConfigSettingDialog_AuthLogin = "Login";
}

internal sealed class AssertionFailure(string message) : Exception(message);
