using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Windows.AppLifecycle;
using Serilog;
using Starward.Features.GameInstall;
using Starward.GameInstall;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Net;
using System.Net.Http;
using System.Security.AccessControl;
using System.Security.Principal;
using ZiggyCreatures.Caching.Fusion;

namespace Starward.Features.RPC;

public static class RpcRunner
{

    public static void Run(string[] args)
    {
        if (args.Length < 4 || args[1] is not RpcService.StartupMagic || string.IsNullOrWhiteSpace(args[3]))
        {
            return;
        }
        if (!AppConfig.IsAdmin || !AppInstance.FindOrRegisterForKey("Starward.RPC").IsCurrent)
        {
            return;
        }

        if (!int.TryParse(args[2], out int pid))
        {
            return;
        }
        Process parent;
        try
        {
            parent = Process.GetProcessById(pid);
        }
        catch (ArgumentException)
        {
            return;
        }
        using var parentProcess = parent;
        string authorization = args[3];

        var builder = WebApplication.CreateBuilder(args);

        var logFolder = Path.Combine(AppConfig.CacheFolder, "log");
        Directory.CreateDirectory(logFolder);
        var logFile = Path.Combine(logFolder, $"Starward_{DateTime.Now:yyMMdd}.log");
        Log.Logger = new LoggerConfiguration().WriteTo.File(path: logFile, shared: true, outputTemplate: $$"""[{Timestamp:HH:mm:ss.fff}] [{Level:u4}] [Starward RPC ({{Environment.ProcessId}})] {SourceContext} {ExtraContext}{NewLine}{Message}{NewLine}{Exception}{NewLine}""")
                                              .Enrich.FromLogContext()
                                              .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
                                              .MinimumLevel.Override("Microsoft.Hosting.Lifetime", Serilog.Events.LogEventLevel.Warning)
                                              .MinimumLevel.Override("ZiggyCreatures.Caching.Fusion", Serilog.Events.LogEventLevel.Error)
                                              .CreateLogger();
        Log.Information($"Welcome to Starward RPC v{AppConfig.AppVersion}\r\nSystem: {Environment.OSVersion}");

        builder.WebHost.ConfigureKestrel(serverOptions =>
        {
            serverOptions.ListenNamedPipe(RpcService.PipeName, listenOptions =>
            {
                listenOptions.Protocols = HttpProtocols.Http2;
            });
        }).UseNamedPipes(options =>
        {
            var defaultSecurity = new PipeSecurity();
            var usersGroup = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
            defaultSecurity.AddAccessRule(new PipeAccessRule(usersGroup, PipeAccessRights.ReadWrite | PipeAccessRights.CreateNewInstance, AccessControlType.Allow));
            options.PipeSecurity = defaultSecurity;
            options.CurrentUserOnly = false;
        });

        builder.Services.AddGrpc(options =>
        {
            options.EnableDetailedErrors = true;
            options.ResponseCompressionLevel = CompressionLevel.NoCompression;
        });

        builder.Services.AddHttpClient().ConfigureHttpClientDefaults(config =>
        {
            config.RemoveAllLoggers();
            config.ConfigureHttpClient(client =>
            {
                client.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher;
                client.DefaultRequestHeaders.Add("User-Agent", $"Starward.RPC/{AppConfig.AppVersion}");
            });
            config.ConfigurePrimaryHttpMessageHandler(GetDefaultSocketsHttpHandler);
        });

        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(Log.Logger, dispose: true);

        builder.Services.AddMemoryCache();
        builder.Services.AddStarwardGameInstall();
        builder.Services.AddFusionCache().WithDefaultEntryOptions(op =>
                                         {
                                             op.Duration = TimeSpan.FromMinutes(5);
                                             op.EagerRefreshThreshold = 0.6f;
                                             op.AllowStaleOnReadOnly = true;
                                         });


        var app = builder.Build();

        app.Use(async (context, next) =>
        {
            if (context.Request.Headers.Authorization.ToString() != authorization)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next(context);
        });

        app.MapGrpcService<GameInstallController>();

        var installer = app.Services.GetRequiredService<GameInstallRunner>();
        using var stopping = app.Lifetime.ApplicationStopping.Register(() => installer.ShutdownAsync().GetAwaiter().GetResult());
        parentProcess.Exited += (_, _) => app.Lifetime.StopApplication();
        parentProcess.EnableRaisingEvents = true;
        if (parentProcess.HasExited) return;
        app.Run();
    }



    private static SocketsHttpHandler GetDefaultSocketsHttpHandler()
    {
        return new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            EnableMultipleHttp2Connections = true,
            EnableMultipleHttp3Connections = true,
        };
    }




}