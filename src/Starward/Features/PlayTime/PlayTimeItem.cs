// 文件说明：PlayTimeItem 数据项模型，表示列表、记录或接口响应中的单个条目。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using Starward.Core;
using System;

namespace Starward.Features.PlayTime;

public class PlayTimeItem
{
    public long TimeStamp { get; set; }

    public GameBiz GameBiz { get; set; }

    public int Pid { get; set; }

    public PlayTimeState State { get; set; }

    public long CursorPos { get; set; }

    public string? Message { get; set; }
}


internal struct PlayTimeItemStruct
{
    public long TimeStamp { get; set; }

    public GameBiz GameBiz { get; set; }

    public int Pid { get; set; }

    public PlayTimeState State { get; set; }
}


public class PlayTimeStats
{
    public GameBiz GameBiz { get; set; }

    public int Pid { get; set; }

    public long StartTime { get; set; }

    public long EndTime { get; set; }

    public bool Interruption { get; set; }

    public int Type { get; set; }
}


public class PlayTimeDayItem
{
    public DateTimeOffset Date { get; set; }

    public TimeSpan PlayTime { get; set; }
}
