// 文件说明：UIGF3File 属于 Features 功能模块，承担该模块的界面、模型或业务辅助职责。
// 注意：此注释仅用于帮助理解代码，不改变程序行为。
using Starward.Core.Gacha;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;

namespace Starward.Features.Gacha.UIGF;

public class UIGF3File<T> where T : GachaLogItem
{

    [JsonPropertyName("info")]
    public UIAF3FileInfo Info { get; set; }


    [JsonPropertyName("list")]
    public List<T> List { get; set; }

    internal void ValidateAndFillIdentity()
    {
        if (Info?.Uid is not > 0)
        {
            throw new InvalidDataException(string.Format(Lang.UIGFGachaService_0FieldIsMissingInAGachaRecord, "uid"));
        }
        foreach (T item in List)
        {
            if (item.Uid != 0 && item.Uid != Info.Uid)
            {
                throw new InvalidDataException(string.Format(Lang.UIGFGachaService_UidMismatchDetectedExpected0ButFound1, Info.Uid, item.Uid));
            }
            item.Uid = Info.Uid;
            item.Lang ??= Info.Lang ?? "";
        }
    }

}



public class UIAF3FileInfo
{

    [JsonPropertyName("uid")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
    public long Uid { get; set; }

    [JsonPropertyName("lang")]
    public string Lang { get; set; }

    [JsonPropertyName("export_timestamp")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long ExportTimestamp { get; set; }

    [JsonPropertyName("export_time")]
    public string ExportTime { get; set; }

    [JsonPropertyName("export_app")]
    public string ExportApp { get; set; } = "Starward";

    [JsonPropertyName("export_app_version")]
    public string ExportAppVersion { get; set; }

    [JsonPropertyName("uigf_version")]
    public string UigfVersion { get; set; } = "v3.0";

    [JsonPropertyName("srgf_version")]
    public string SrgfVersion { get; set; } = "v1.0";

    [JsonPropertyName("region_time_zone")]
    public int? RegionTimeZone { get; set; }

}