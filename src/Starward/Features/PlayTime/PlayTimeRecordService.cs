using Dapper;
using Microsoft.Extensions.Logging;
using Microsoft.Windows.AppLifecycle;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Features.CloudGame;
using Starward.Features.Database;
using Starward.Features.GameLauncher;
using Starward.GameInstall;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Starward.Features.PlayTime;

internal class PlayTimeRecordService
{

    private readonly ILogger<PlayTimeRecordService> _logger;

    private readonly HoYoPlayService _hoYoPlayService;

    private readonly PlayTimeStatsService _playTimeStatsService;



    public PlayTimeRecordService(ILogger<PlayTimeRecordService> logger, HoYoPlayService hoYoPlayService, PlayTimeStatsService playTimeStatsService)
    {
        _logger = logger;
        _hoYoPlayService = hoYoPlayService;
        _playTimeStatsService = playTimeStatsService;
    }


    private static void EnsureHoYoPlayGame(GameId gameId)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        if (!GameId.IsSupportedHoYoPlayGameId(gameId))
        {
            throw new NotSupportedException($"{gameId.GameBiz} is not a HoYoPlay game.");
        }
    }


    private static bool IsGameBizPlayTimeWorkerSupported(GameBiz gameBiz)
    {
        return GameLauncherService.IsHoYoPlayGame(gameBiz)
            || GameLauncherService.IsHypergryphGame(gameBiz) || gameBiz.IsLocalOnly();
    }


    private static void EnsureLocalGameBizPlayTimeSupported(GameBiz gameBiz)
    {
        if (!(GameLauncherService.IsHypergryphGame(gameBiz) || gameBiz.IsLocalOnly()))
        {
            throw new NotSupportedException($"{gameBiz} playtime is not supported.");
        }
    }



    public async Task LogPlayTimeAsync(GameBiz biz, int pid)
    {
        try
        {
            if (!IsGameBizPlayTimeWorkerSupported(biz))
            {
                _logger.LogWarning("Playtime worker is not supported for {biz}.", biz);
                return;
            }
            var process = Process.GetProcessById(pid);
            if (!IsExpectedGameProcess(biz, process))
            {
                return;
            }
            biz = biz.IsHoYoPlayBilibili() ? $"{biz.Game}_cn" : biz;
            var instance = AppInstance.FindOrRegisterForKey($"Starward.PlayTime.{pid}");
            if (!instance.IsCurrent)
            {
                _logger.LogWarning("Game process ({biz}, {gamePid}) has been recorded by process ({playtimePid})", biz, pid, instance.ProcessId);
                return;
            }
            _logger.LogInformation("Start to log playtime ({biz}, {pid})", biz, pid);
            LogStartState(biz, process);
            var sw = Stopwatch.StartNew();
            long last = 0;
            while (true)
            {
                await Task.Delay(Random.Shared.Next(800, 1200));
                if (process.HasExited)
                {
                    var now = DateTimeOffset.Now;
                    Log(biz, pid, PlayTimeState.Stop, now.ToUnixTimeMilliseconds(), $"{process.ProcessName} [{now}]");
                    SavePlayTimeStats(biz, pid, process.StartTime, now.DateTime);
                    break;
                }
                else
                {
                    if (sw.ElapsedMilliseconds - last > 30000)
                    {
                        Log(biz, pid, PlayTimeState.Play);
                        last = sw.ElapsedMilliseconds;
                    }
                }
            }
            DatabaseService.SetValue($"playtime_total_{biz}", _playTimeStatsService.GetPlayTimeTotal(biz));
            _logger.LogInformation("End log playtime ({biz}, {pid})", biz, pid);
        }
        catch (Exception ex)
        {
            Log(biz, pid, PlayTimeState.Error, 0, ex.Message);
            _logger.LogError(ex, "Log play time: GameBiz {biz}, Pid {pid}", biz, pid);
        }
    }


    private bool IsExpectedGameProcess(GameBiz biz, Process process)
    {
        if (!IsGameBizPlayTimeWorkerSupported(biz))
        {
            _logger.LogWarning("Game process ({biz}, {gamePid}) is not a supported GameBiz.", biz, process.Id);
            return false;
        }

        string? exeName = GameLauncherService.GetGameExeName(biz);
        string? processName = System.IO.Path.GetFileNameWithoutExtension(exeName);
        if (string.IsNullOrWhiteSpace(processName))
        {
            _logger.LogWarning("Game process ({biz}, {gamePid}) has no verified executable identity.", biz, process.Id);
            return false;
        }
        if (!string.Equals(process.ProcessName, processName, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(process.ProcessName, CloudGameService.GetProcessName(biz), StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Game process ({biz}, {gamePid}) is not the expected process ({name})", biz, process.Id, process.ProcessName);
            return false;
        }
        return true;
    }


    private void LogStartState(GameBiz biz, Process process)
    {
        var startTime = new DateTimeOffset(process.StartTime);
        Log(biz, process.Id, PlayTimeState.Start, startTime.ToUnixTimeMilliseconds(), $"{process.ProcessName} [{startTime}]");
        using var dapper = DatabaseService.CreateConnection();
        var last = dapper.QueryFirstOrDefault<PlayTimeItemStruct>("SELECT * FROM PlayTimeItem WHERE GameBiz = @biz AND Pid = @Id ORDER BY TimeStamp DESC LIMIT 1;", new { biz = biz.ToString(), process.Id });
        DateTimeOffset time = startTime;
        if (last.TimeStamp > startTime.ToUnixTimeMilliseconds())
        {
            time = DateTimeOffset.FromUnixTimeMilliseconds(last.TimeStamp);
        }

        var now = DateTimeOffset.Now;
        if (now - time >= TimeSpan.FromSeconds(60))
        {
            // 补全从开始游戏到开始记录游戏时间之间的记录
            List<PlayTimeItem> list = new List<PlayTimeItem>();
            while (true)
            {
                time = time.AddMilliseconds(Random.Shared.Next(30_000, 32_000));
                if (time < now)
                {
                    list.Add(new PlayTimeItem
                    {
                        TimeStamp = time.ToUnixTimeMilliseconds(),
                        GameBiz = biz,
                        Pid = process.Id,
                        State = PlayTimeState.Play,
                    });
                }
                else
                {
                    break;
                }
            }
            using var t = dapper.BeginTransaction();
            dapper.Execute("INSERT OR REPLACE INTO PlayTimeItem (TimeStamp, GameBiz, Pid, State, CursorPos, Message) VALUES (@TimeStamp, @GameBiz, @Pid, @State, @CursorPos, @Message);", list, t);
            t.Commit();
        }
    }



    private void Log(GameBiz biz, int pid, PlayTimeState state, long ts = 0, string? message = null)
    {
        try
        {
            using var dapper = DatabaseService.CreateConnection();
            var item = new PlayTimeItem
            {
                TimeStamp = ts == 0 ? DateTimeOffset.Now.ToUnixTimeMilliseconds() : ts,
                GameBiz = biz,
                Pid = pid,
                State = state,
                Message = message,
            };
            dapper.Execute("INSERT OR REPLACE INTO PlayTimeItem (TimeStamp, GameBiz, Pid, State, CursorPos, Message) VALUES (@TimeStamp, @GameBiz, @Pid, @State, @CursorPos, @Message);", item);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Log play time: GameBiz {biz}, Pid {pid}, State {state}, Message {message}", biz, pid, state, message);
        }
    }



    private void SavePlayTimeStats(GameBiz biz, int pid, DateTime startTime, DateTime endTime)
    {
        try
        {
            using var dapper = DatabaseService.CreateConnection();
            var stats = new PlayTimeStats
            {
                GameBiz = biz,
                Pid = pid,
                StartTime = new DateTimeOffset(startTime).ToUnixTimeMilliseconds(),
                EndTime = new DateTimeOffset(endTime).ToUnixTimeMilliseconds(),
            };
            using var t = dapper.BeginTransaction();
            dapper.Execute("INSERT OR REPLACE INTO PlayTimeStats (GameBiz, Pid, StartTime, EndTime, Interruption, Type) VALUES (@GameBiz, @Pid, @StartTime, @EndTime, @Interruption, @Type);", stats, t);
            dapper.Execute("DELETE FROM PlayTimeItem WHERE GameBiz = @GameBiz AND Pid = @Pid AND TimeStamp >= @StartTime AND TimeStamp <= @EndTime;", stats, t);
            t.Commit();
            _logger.LogInformation("Save play time stats: GameBiz {biz}, Pid {pid}, StartTime {startTime}, EndTime {endTime}, Interruption {interruption}", biz, pid, startTime, endTime, false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save play time stats: GameBiz {biz}, Pid {pid}, StartTime {startTime}, EndTime {endTime}, Interruption {interruption}", biz, pid, startTime, endTime, false);
        }
    }




    #region Start process to log playtime



    /// <summary>
    /// 启动进程记录游戏时间，返回游戏进程
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public async Task<Process?> StartProcessToLogAsync(GameId gameId, string? installPath = null)
    {
        try
        {
            EnsureHoYoPlayGame(gameId);
            var biz = gameId.GameBiz;
            string name = await GetGameExeNameWithoutExtensionAsync(gameId);
            return await StartProcessToLogAsync(biz, name, installPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Start process to log play time");
        }
        return null;
    }


    /// <summary>
    /// 启动进程记录游戏时间，返回游戏进程
    /// </summary>
    /// <param name="gameBiz"></param>
    /// <returns></returns>
    public async Task<Process?> StartProcessToLogAsync(GameBiz gameBiz, string? installPath = null)
    {
        try
        {
            EnsureLocalGameBizPlayTimeSupported(gameBiz);
            string name = GetGameExeNameWithoutExtension(gameBiz);
            return await StartProcessToLogAsync(gameBiz, name, installPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Start process to log play time: GameBiz {biz}", gameBiz);
        }
        return null;
    }


    private async Task<Process?> StartProcessToLogAsync(GameBiz biz, string name, string? installPath)
    {
        for (int i = 0; i < 15; i++)
        {
            await Task.Delay(2000);
            var processes = Process.GetProcessesByName(name);
            if (processes.Length == 0)
            {
                if (i < 5)
                {
                    continue;
                }
                // 未找到游戏进程
                return null;
            }
            foreach (var process in processes)
            {
                if (!GameLauncherService.MatchesInstallDirectory(process, installPath)) continue;
                var instance = App.FindInstanceForKey($"Starward.PlayTime.{process.Id}");
                if (instance != null)
                {
                    // 已经有进程在记录该游戏
                    _logger.LogInformation("Game process ({biz}, {gamePid}) has been recorded by process ({playtimePid})", biz, process.Id, instance.ProcessId);
                    continue;
                }
                if (process.SessionId != Process.GetCurrentProcess().SessionId)
                {
                    // 游戏进程不在当前会话
                    _logger.LogWarning("Game process ({biz}, {gamePid}) is not in the current session", biz, process.Id);
                    continue;
                }
                _logger.LogInformation("Start to log playtime ({biz}, {pid})", biz, process.Id);
                Process.Start(new ProcessStartInfo
                {
                    FileName = AppConfig.StarwardExecutePath,
                    Arguments = $"playtime --biz {biz} --pid {process.Id}",
                    CreateNoWindow = true,
                });
                return process;
            }
        }
        return null;
    }


    /// <summary>
    /// 启动进程记录游戏时间
    /// </summary>
    /// <param name="gameId"></param>
    /// <param name="pid"></param>
    /// <returns></returns>
    public async Task StartProcessToLogAsync(GameId gameId, int pid)
    {
        try
        {
            EnsureHoYoPlayGame(gameId);
            var biz = gameId.GameBiz;
            string name = await GetGameExeNameWithoutExtensionAsync(gameId);
            StartProcessToLog(biz, name, pid);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Start process to log play time: GameBiz {biz}, Pid {pid}", gameId.GameBiz, pid);
        }
    }


    /// <summary>
    /// 启动进程记录游戏时间
    /// </summary>
    /// <param name="gameBiz"></param>
    /// <param name="pid"></param>
    public void StartProcessToLog(GameBiz gameBiz, int pid)
    {
        try
        {
            EnsureLocalGameBizPlayTimeSupported(gameBiz);
            string name = GetGameExeNameWithoutExtension(gameBiz);
            StartProcessToLog(gameBiz, name, pid);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Start process to log play time: GameBiz {biz}, Pid {pid}", gameBiz, pid);
        }
    }


    private void StartProcessToLog(GameBiz biz, string name, int pid)
    {
        Process process = Process.GetProcessById(pid);
        if (!string.Equals(process.ProcessName, name, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Game process ({biz}, {gamePid}) is not the expected process ({name})", biz, pid, process.ProcessName);
            return;
        }
        var instance = App.FindInstanceForKey($"Starward.PlayTime.{pid}");
        if (instance != null)
        {
            _logger.LogWarning("Game process ({biz}, {gamePid}) has been recorded by process ({playtimePid})", biz, pid, instance.ProcessId);
            return;
        }

        Process? p = Process.Start(new ProcessStartInfo
        {
            FileName = AppConfig.StarwardExecutePath,
            Arguments = $"playtime --biz {biz} --pid {process.Id}",
            CreateNoWindow = true,
        });
        _logger.LogInformation("Start process to log play time: GameBiz {biz}, Pid {pid}, ProcessId {processId}", biz, pid, p?.Id);
    }




    /// <summary>
    /// 游戏进程名，不带 .exe 扩展名
    /// </summary>
    /// <param name="gameId"></param>
    /// <returns></returns>
    public async Task<string> GetGameExeNameWithoutExtensionAsync(GameId gameId)
    {
        EnsureHoYoPlayGame(gameId);
        string? name = GameLauncherService.GetGameExeName(gameId.GameBiz);
        if (string.IsNullOrWhiteSpace(name))
        {
            var config = await _hoYoPlayService.GetGameConfigAsync(gameId);
            name = config?.ExeFileName;
        }
        return System.IO.Path.GetFileNameWithoutExtension(name) ?? throw new ArgumentOutOfRangeException($"Unknown game ({gameId.Id}, {gameId.GameBiz}).");
    }


    private static string GetGameExeNameWithoutExtension(GameBiz gameBiz)
    {
        string? name = GameLauncherService.GetGameExeName(gameBiz);
        return System.IO.Path.GetFileNameWithoutExtension(name) ?? throw new ArgumentOutOfRangeException($"Unknown game ({gameBiz}).");
    }



    #endregion



}
