// 文件说明：GameInstallController gRPC/服务控制器，接收请求并委托具体服务执行。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Starward.Core.HoYoPlay;
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.RPC.GameInstall;

internal class GameInstallController : GameInstaller.GameInstallerBase
{

    private readonly ILogger<GameInstallController> _logger;

    private readonly GameInstallService _gameInstallService;

    private readonly GameInstallHelper _gameInstallHelper;

    private readonly GameUninstallService _gameUninstallService;


    public GameInstallController(ILogger<GameInstallController> logger, GameInstallService gameInstallService, GameInstallHelper gameInstallHelper, GameUninstallService gameUninstallService)
    {
        _logger = logger;
        _gameInstallService = gameInstallService;
        _gameInstallHelper = gameInstallHelper;
        _gameUninstallService = gameUninstallService;
    }






    public override Task<GameInstallContextDTO> StartOrContinueTask(GameInstallRequest request, ServerCallContext context)
    {
        return Task.FromResult(_gameInstallService.StartOrContinueTask(request));
    }




    public override Task<GameInstallContextDTO> PauseTask(GameInstallRequest request, ServerCallContext context)
    {
        return Task.FromResult(_gameInstallService.PauseTask(request));
    }




    public override Task<GameInstallContextDTO> StopTask(GameInstallRequest request, ServerCallContext context)
    {
        return Task.FromResult(_gameInstallService.StopTask(request));
    }




    public override Task<RateLimiterMessage> SetRateLimiter(RateLimiterMessage request, ServerCallContext context)
    {
        int limit = _gameInstallHelper.SetRateLimiter(request.BytesPerSecond);
        return Task.FromResult(new RateLimiterMessage { BytesPerSecond = limit });
    }




    public override async Task<UninstallGameResponse> UninstallGame(UninstallGameRequest request, ServerCallContext context)
    {
        try
        {
            GameId gameId = new GameId { GameBiz = request.GameBiz, Id = request.GameId };
            GameInstallIdentityValidator.ValidatePackageTaskIdentity(gameId);
            await _gameInstallService.UninstallGameAsync(gameId,
                () => _gameUninstallService.UninstallGameAsync(request, context.CancellationToken));
            return new UninstallGameResponse { Success = true };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Uninstall game ({gameBiz}): {path}", request.GameBiz, request.InstallPath);
            return new UninstallGameResponse { Success = false, ErrorMessage = ex.Message };
        }
    }




    #region GetTaskProgress



    public override async Task GetTaskProgress(EmptyMessage request, IServerStreamWriter<GameInstallContextDTO> responseStream, ServerCallContext context)
    {
        var changes = new ConcurrentQueue<GameInstallContextDTO>();
        void OnTaskStateChanged(object? sender, GameInstallContext task) => changes.Enqueue(GameInstallContextDTO.FromTask(task));
        try
        {
            _gameInstallService.TaskStateChanged += OnTaskStateChanged;
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
            while (await timer.WaitForNextTickAsync(context.CancellationToken))
            {
                var task = _gameInstallService.CurrentTask;
                while (changes.TryDequeue(out var change)) await responseStream.WriteAsync(change);
                if (task is null) return;
                task.RefreshSpeed();
                await responseStream.WriteAsync(GameInstallContextDTO.FromTask(task));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Report game install task progress");
        }
        finally
        {
            _gameInstallService.TaskStateChanged -= OnTaskStateChanged;
        }
    }







    #endregion





}
