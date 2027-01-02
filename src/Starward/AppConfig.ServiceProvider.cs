using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Starward.Core.DeviceFp;
using Starward.Core.Gacha.Arknights;
using Starward.Core.Gacha.Genshin;
using Starward.Core.Gacha.StarRail;
using Starward.Core.Gacha.ZZZ;
using Starward.Core.GameNotice;
using Starward.Core.GameRecord.BH3;
using Starward.Core.GameRecord.Genshin;
using Starward.Core.GameRecord.Planet;
using Starward.Core.GameRecord.StarRail;
using Starward.Core.GameRecord.ZZZ;
using Starward.Core.HoYoPlay;
using Starward.Core.Hypergryph;
using Starward.Core.Passport;
using Starward.Core.Skland;
using Starward.Features.Background;
using Starward.Features.Database;
using Starward.Features.Gacha;
using Starward.Features.Gacha.UIGF;
using Starward.Features.GameAccount;
using Starward.Features.GameInstall;
using Starward.Features.GameLauncher;
using Starward.Features.GameRecord;
using Starward.Features.GameRecord.BH3;
using Starward.Features.GameRecord.Genshin;
using Starward.Features.GameRecord.Planet;
using Starward.Features.GameRecord.StarRail;
using Starward.Features.GameRecord.ZZZ;
using Starward.Features.GameSelector;
using Starward.Features.Mods;
using Starward.Features.Passport;
using Starward.Features.PlayTime;
using Starward.Features.Screenshot;
using Starward.Features.SelfQuery;
using Starward.Features.Shade;
using Starward.Features.Skland;
using Starward.Features.Update;
using Starward.Features.Widget;
using Starward.GameInstall;
using Starward.GameInstall.HotUpdate;
using Starward.Setup.Core;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Serialization.SystemTextJson;

namespace Starward;

public static partial class AppConfig
{

    private static IServiceProvider _serviceProvider;


    private static GameId RequireModGame(ModInstallation installation)
    {
        // 工作区可独立于启动页存活。崩坏 3 国际服的多个包共用同一个 GameBiz。
        foreach (GameEntry entry in GameEntryService.GetAllEntries().Where(x => x.GameBiz == installation.GameBiz))
        {
            foreach (var directory in GameEntryService.ReadInstallDirectories(entry))
            {
                string folder = GameLauncherService.GetFullPathIfRelativePath(directory.Path);
                if (Directory.Exists(folder) && string.Equals(ModManagementService.ResolveDirectoryPath(folder),
                    installation.InstallPath, StringComparison.OrdinalIgnoreCase))
                {
                    return new GameId(entry.GameId, entry.GameBiz);
                }
            }
        }
        throw new InvalidOperationException("目标游戏安装目录已移除或不可用，请重新打开 Mod 工作区并选择目录。");
    }


    private static void BuildServiceProvider()
    {
        if (_serviceProvider == null)
        {
            var logFolder = Path.Combine(CacheFolder, "log");
            Directory.CreateDirectory(logFolder);
            LogFile = Path.Combine(logFolder, $"Starward_{DateTime.Now:yyMMdd}.log");
            Log.Logger = new LoggerConfiguration().WriteTo.File(path: LogFile, shared: true, outputTemplate: $$"""[{Timestamp:HH:mm:ss.fff}] [{Level:u4}] [{{Path.GetFileName(Environment.ProcessPath)}} ({{Environment.ProcessId}})] {SourceContext} {ExtraContext}{NewLine}{Message}{NewLine}{Exception}{NewLine}""")
                                                  .Enrich.FromLogContext()
                                                  .MinimumLevel.Override("ZiggyCreatures.Caching.Fusion", Serilog.Events.LogEventLevel.Error)
                                                  .CreateLogger();
            Log.Information($"Welcome to Starward v{AppVersion}\r\nSystem: {Environment.OSVersion}");


            var sc = new ServiceCollection();

            ConfigServiceCollection(sc);

            _serviceProvider = sc.BuildServiceProvider();
        }
    }


    public static void ConfigServiceCollection(IServiceCollection sc)
    {
        sc.AddLogging(c => c.AddSerilog(Log.Logger));
        sc.AddHttpClient().ConfigureHttpClientDefaults(ConfigDefaultHttpClient);

        sc.AddMemoryCache();
        sc.AddFusionCache().WithDistributedCache(new SqliteCache(), new FusionCacheSystemTextJsonSerializer())
                           .WithDefaultEntryOptions(op =>
                           {
                               op.Duration = TimeSpan.FromMinutes(5);
                               op.EagerRefreshThreshold = 0.1f;
                               op.IsFailSafeEnabled = true;
                               op.FailSafeMaxDuration = TimeSpan.FromDays(90);
                               op.FailSafeThrottleDuration = TimeSpan.FromSeconds(10);
                               op.AllowStaleOnReadOnly = true;
                               op.FactorySoftTimeout = TimeSpan.FromSeconds(5);
                           });

        sc.AddSingleton<HoYoPlayService>();
        sc.AddSingleton<HoYoPlayClient>();
        sc.AddSingleton<HoYoPlayBetaClient>();
        sc.AddSingleton<HypergryphClient>();
        sc.AddSingleton<HypergryphLauncherContentService>();
        sc.AddSingleton<HypergryphServerSwitchService>();
        sc.AddSingleton<GameNoticeClient>();
        sc.AddSingleton<BackgroundService>();
        sc.AddSingleton<GameLauncherService>();
        sc.AddSingleton(sp => new ModManagementService(Path.Join(UserDataFolder!, "Mods"), ModSettings.Current,
            async (installation, token) =>
            {
                GameId game = await Task.Run(() => RequireModGame(installation), token).ConfigureAwait(false);
                if (GameLauncherService.IsModLaunching(game))
                    throw new InvalidOperationException("正在等待 Mod 游戏启动，请稍后再修改环境。");
                return await sp.GetRequiredService<GameLauncherService>()
                    .HasBlockingGameProcessAsync(game, installation.InstallPath, token).ConfigureAwait(false);
            }));
        sc.AddHttpClient<ModMarketService>();
        sc.AddSingleton<ShadeService>();
        sc.AddSingleton<ShadeNetworkService>();
        sc.AddSingleton<ShadeInstallService>();
        sc.AddSingleton<ShadeToolService>();
        sc.AddSingleton<ShadeLaunchService>();
        sc.AddSingleton<PlayTimeRecordService>();
        sc.AddSingleton<PlayTimeStatsService>();
        sc.AddSingleton<GameNoticeService>();
        sc.AddSingleton<SetupService>();

        sc.AddSingleton<GenshinGachaClient>();
        sc.AddSingleton<StarRailGachaClient>();
        sc.AddSingleton<ZZZGachaClient>();
        sc.AddSingleton<ArknightsGachaClient>();
        sc.AddSingleton<GenshinGachaService>();
        sc.AddSingleton<StarRailGachaService>();
        sc.AddSingleton<ZZZGachaService>();
        sc.AddTransient<ArknightsGachaService>();
        sc.AddSingleton<UIGFGachaService>();
        sc.AddSingleton<GenshinBeyondGachaClient>();
        sc.AddSingleton<GenshinBeyondGachaService>();

        sc.AddSingleton<SklandClient>();
        sc.AddSingleton<SklandService>();

        sc.AddSingleton<DeviceFpClient>();
        sc.AddSingleton<HyperionBH3Client>();
        sc.AddSingleton<HoyolabBH3Client>();
        sc.AddSingleton<HyperionGenshinClient>();
        sc.AddSingleton<HoyolabGenshinClient>();
        sc.AddSingleton<HyperionStarRailClient>();
        sc.AddSingleton<HoyolabStarRailClient>();
        sc.AddSingleton<HyperionZZZClient>();
        sc.AddSingleton<HoyolabZZZClient>();
        sc.AddSingleton<HyperionPlanetClient>();
        sc.AddSingleton<HoyolabPlanetClient>();
        sc.AddSingleton<GameRecordRoleService>();
        sc.AddSingleton<GameRecordBH3Service>();
        sc.AddSingleton<GameRecordGenshinService>();
        sc.AddSingleton<GameRecordStarRailService>();
        sc.AddSingleton<GameRecordZZZService>();
        sc.AddSingleton<GameRecordPlanetService>();
        sc.AddSingleton<WindowsDeviceFpService>();
        sc.AddSingleton<PassportClient>();
        sc.AddSingleton<PassportService>();

        sc.AddSingleton<SelfQueryService>();

        sc.AddHttpClient<ReleaseClient>().ConfigStarwardHttpClient();
        sc.AddTransient<UpdateService>();

        sc.AddSingleton<GameInstallService>();
        sc.AddSingleton<GameResourceService>();
        sc.AddSingleton<GameConfigService>();
        sc.AddSingleton<GenshinDispatchClient>();
        sc.AddSingleton<GenshinHotUpdateService>();

        sc.AddSingleton<GameAccountService>();

        sc.AddSingleton<WidgetDataService>();

        sc.AddSingleton<ScreenCaptureService>();

        sc.AddHttpClient<LogUploadClient>().ConfigStarwardHttpClient();
    }





    public static T GetService<T>() where T : class
    {
        BuildServiceProvider();
        return _serviceProvider.GetRequiredService<T>();
    }

    public static ILogger<T> GetLogger<T>() where T : class
    {
        BuildServiceProvider();
        return _serviceProvider.GetRequiredService<ILogger<T>>();
    }

    public static SqliteConnection CreateDatabaseConnection()
    {
        return DatabaseService.CreateConnection();
    }


    internal sealed class DesktopTestHandler : HttpMessageHandler
    {
        protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, System.Threading.CancellationToken token)
            => throw new HttpRequestException("Network disabled for desktop tests.");
    }

    private static void ConfigDefaultHttpClient(this IHttpClientBuilder builder)
    {
        builder.RemoveAllLoggers();
        if (IsDesktopTest)
        {
            builder.ConfigurePrimaryHttpMessageHandler(() => new DesktopTestHandler());
            return;
        }
        builder.ConfigureHttpClient(client =>
        {
            client.DefaultRequestHeaders.Clear();
#if DEBUG
            client.DefaultRequestHeaders.Add("User-Agent", $"Starward.Debug/{AppVersion}");
#else
            client.DefaultRequestHeaders.Add("User-Agent", $"Starward/{AppVersion}");
#endif
            client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher;
        });
        builder.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            EnableMultipleHttp2Connections = true,
            EnableMultipleHttp3Connections = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        });
    }


    private static void ConfigStarwardHttpClient(this IHttpClientBuilder builder)
    {
        if (IsDesktopTest) return;
        builder.RemoveAllLoggers();
        builder.ConfigureHttpClient(client =>
        {
            client.DefaultRequestHeaders.Clear();
#if DEBUG
            client.DefaultRequestHeaders.Add("User-Agent", $"Starward.Debug/{AppVersion}");
#else
            client.DefaultRequestHeaders.Add("User-Agent", $"Starward/{AppVersion}");
#endif
            client.DefaultRequestHeaders.Add("X-Sw-Device-Id", DeviceId.ToString());
            client.DefaultRequestHeaders.Add("X-Sw-Session-Id", SessionId.ToString());
            client.DefaultRequestHeaders.Add("X-Sw-App-Version", AppVersion);
            client.DefaultRequestHeaders.Add("X-Sw-App-Type", "Desktop");
            client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher;
        });
        builder.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            EnableMultipleHttp2Connections = true,
            EnableMultipleHttp3Connections = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        });
    }


}
