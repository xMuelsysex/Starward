using CommunityToolkit.Mvvm.ComponentModel;
using Starward.Core;
using Starward.Core.Skland;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Skland;

internal sealed class SklandService
{
    private readonly SklandClient _client = AppConfig.GetService<SklandClient>();


    public async Task<string> CreateLoginScanUrlAsync(CancellationToken cancellationToken = default)
    {
        string scanId = await _client.CreateScanAsync(cancellationToken);
        return $"hypergryph://scan_login?scanId={Uri.EscapeDataString(scanId)}";
    }


    public async Task<SklandLoginResult> CompleteLoginAsync(GameBiz gameBiz, string scanUrl, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        string scanId = GetScanId(scanUrl);
        progress?.Report("等待扫码确认...");
        string scanCode = await WaitScanCodeAsync(scanId, cancellationToken);
        progress?.Report("正在获取登录令牌...");
        string oauthToken = await _client.GetTokenByScanCodeAsync(scanCode, cancellationToken);
        progress?.Report("正在获取森空岛凭据...");
        string grantCode = await _client.GetGrantCodeAsync(oauthToken, cancellationToken);
        SklandCredential credential = await _client.GenerateCredentialByCodeAsync(grantCode, cancellationToken);
        progress?.Report("正在获取绑定角色...");
        SklandBindingData binding = await _client.GetBindingAsync(credential, cancellationToken);
        if (IsEndfield(gameBiz))
        {
            progress?.Report("正在获取终末地角色资料...");
            return await CompleteEndfieldLoginAsync(gameBiz, credential, binding, cancellationToken);
        }
        return await CompleteArknightsLoginAsync(gameBiz, credential, binding, progress, cancellationToken);
    }


    public async Task<SklandLoginResult> RefreshPlayerInfoAsync(SklandLoginResult current, CancellationToken cancellationToken = default)
    {
        if (current.IsEndfield)
        {
            return await RefreshEndfieldAsync(current, cancellationToken);
        }
        SklandPlayerInfo playerInfo = await _client.GetPlayerInfoAsync(current.Credential, current.Uid, cancellationToken);
        SklandCardsData cards = await _client.GetCardsAsync(current.Credential, cancellationToken);
        return CreateArknightsResult(current.GameBiz, current.Credential, current.Uid, current.Binding, playerInfo, cards);
    }


    private async Task<SklandLoginResult> CompleteArknightsLoginAsync(GameBiz gameBiz, SklandCredential credential, SklandBindingData binding, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        SklandBindingCharacter character = PickArknightsBinding(binding, gameBiz);
        string uid = character.Uid ?? throw new InvalidOperationException("Skland binding uid is empty.");
        progress?.Report("正在获取角色练度...");
        SklandPlayerInfo playerInfo = await _client.GetPlayerInfoAsync(credential, uid, cancellationToken);
        progress?.Report("正在获取收藏进度...");
        SklandCardsData cards = await _client.GetCardsAsync(credential, cancellationToken);
        return CreateArknightsResult(gameBiz, credential, uid, character, playerInfo, cards);
    }


    private async Task<SklandLoginResult> CompleteEndfieldLoginAsync(GameBiz gameBiz, SklandCredential credential, SklandBindingData binding, CancellationToken cancellationToken)
    {
        var selection = PickEndfieldBinding(binding, gameBiz);
        string userId = await GetSklandUserIdAsync(credential, cancellationToken);
        SklandEndfieldCard card = await _client.GetEndfieldCardAsync(credential, selection.RoleId, selection.ServerId, userId, cancellationToken);
        return CreateEndfieldResult(gameBiz, credential, userId, selection.Binding, selection.Role, card);
    }


    private async Task<SklandLoginResult> RefreshEndfieldAsync(SklandLoginResult current, CancellationToken cancellationToken)
    {
        SklandBindingRole role = current.EndfieldRole ?? throw new InvalidOperationException("Endfield binding role is missing.");
        string roleId = RequireText(role.RoleId, "Endfield role id is empty.");
        string serverId = RequireText(role.ServerId, "Endfield server id is empty.");
        SklandEndfieldCard card = await _client.GetEndfieldCardAsync(current.Credential, roleId, serverId, current.Uid, cancellationToken);
        return CreateEndfieldResult(current.GameBiz, current.Credential, current.Uid, current.Binding, role, card);
    }


    private async Task<string> GetSklandUserIdAsync(SklandCredential credential, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(credential.UserId))
        {
            return credential.UserId!;
        }
        return await _client.GetUserIdAsync(credential, cancellationToken);
    }


    private async Task<string> WaitScanCodeAsync(string scanId, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        while (true)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), linked.Token);
                string? scanCode = await _client.GetScanCodeAsync(scanId, linked.Token);
                if (!string.IsNullOrWhiteSpace(scanCode))
                {
                    return scanCode;
                }
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Skland scan login timed out.");
            }
        }
    }


    private static string GetScanId(string scanUrl)
    {
        if (!Uri.TryCreate(scanUrl, UriKind.Absolute, out Uri? uri))
        {
            throw new ArgumentException("Skland scan url is invalid.", nameof(scanUrl));
        }
        string query = uri.Query.TrimStart('?');
        foreach (string part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = part.Split('=', 2);
            if (pair.Length == 2 && string.Equals(pair[0], "scanId", StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(pair[1]);
            }
        }
        throw new ArgumentException("Skland scan url does not contain scanId.", nameof(scanUrl));
    }


    private static SklandBindingCharacter PickArknightsBinding(SklandBindingData binding, GameBiz gameBiz)
    {
        string channelMasterId = gameBiz.Value switch
        {
            GameBiz.arknights_cn => "1",
            GameBiz.arknights_bilibili => "2",
            _ => throw new NotSupportedException($"Skland does not support {gameBiz}.")
        };
        var app = binding.List.FirstOrDefault(x => string.Equals(x.AppCode, "arknights", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Skland account does not have an Arknights {gameBiz.Server} binding.");
        var channelBindings = app.BindingList.Where(x => string.Equals(x.ChannelMasterId, channelMasterId, StringComparison.OrdinalIgnoreCase)
                                                      && !string.IsNullOrWhiteSpace(x.Uid)).ToList();
        if (!string.IsNullOrWhiteSpace(app.DefaultUid))
        {
            var match = channelBindings.FirstOrDefault(x => string.Equals(x.Uid, app.DefaultUid, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }
        return channelBindings.FirstOrDefault()
            ?? throw new InvalidOperationException($"Skland account does not have an Arknights {gameBiz.Server} binding.");
    }


    private static EndfieldBindingSelection PickEndfieldBinding(SklandBindingData binding, GameBiz gameBiz)
    {
        if (!IsEndfield(gameBiz))
        {
            throw new NotSupportedException($"Skland Endfield does not support {gameBiz}.");
        }
        var app = binding.List.FirstOrDefault(x => string.Equals(x.AppCode, "endfield", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("森空岛账号未绑定终末地角色。");
        var candidates = app.BindingList.Where(x => !x.IsDelete && !string.IsNullOrWhiteSpace(x.Uid)).ToList();
        if (candidates.Count == 0)
        {
            throw new InvalidOperationException("森空岛账号未绑定终末地角色。");
        }
        SklandBindingCharacter character = candidates.FirstOrDefault(x => string.Equals(x.Uid, app.DefaultUid, StringComparison.OrdinalIgnoreCase)) ?? candidates[0];
        SklandBindingRole role = PickEndfieldRole(character)
            ?? throw new InvalidOperationException("终末地角色信息不完整，请在森空岛 App 中确认绑定后重试。");
        string roleId = RequireText(role.RoleId, "终末地角色信息不完整，请在森空岛 App 中确认绑定后重试。");
        string serverId = RequireText(role.ServerId, "终末地角色信息不完整，请在森空岛 App 中确认绑定后重试。");
        return new(character, role, roleId, serverId);
    }


    private static SklandBindingRole? PickEndfieldRole(SklandBindingCharacter character)
    {
        if (TryReadDefaultRole(character.DefaultRole, out var defaultRole))
        {
            return defaultRole;
        }
        return character.Roles.FirstOrDefault(x => x.IsDefault && !string.IsNullOrWhiteSpace(x.RoleId) && !string.IsNullOrWhiteSpace(x.ServerId))
            ?? character.Roles.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.RoleId) && !string.IsNullOrWhiteSpace(x.ServerId));
    }


    private static bool TryReadDefaultRole(JsonElement? element, out SklandBindingRole role)
    {
        role = new();
        if (element is not { ValueKind: JsonValueKind.Object } value)
        {
            return false;
        }
        role.RoleId = ReadString(value, "roleId");
        role.ServerId = ReadString(value, "serverId");
        role.Nickname = ReadString(value, "nickname");
        role.ServerName = ReadString(value, "serverName");
        role.ServerType = ReadString(value, "serverType");
        if (value.TryGetProperty("level", out var level) && level.TryGetInt32(out int levelValue))
        {
            role.Level = levelValue;
        }
        if (value.TryGetProperty("isDefault", out var isDefault) && isDefault.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            role.IsDefault = isDefault.GetBoolean();
        }
        if (value.TryGetProperty("isBanned", out var isBanned) && isBanned.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            role.IsBanned = isBanned.GetBoolean();
        }
        return !string.IsNullOrWhiteSpace(role.RoleId) && !string.IsNullOrWhiteSpace(role.ServerId);
    }


    private static string? ReadString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind is JsonValueKind.String ? property.GetString() : null;
    }


    private static SklandLoginResult CreateArknightsResult(GameBiz gameBiz, SklandCredential credential, string uid, SklandBindingCharacter binding, SklandPlayerInfo playerInfo, SklandCardsData cards)
    {
        var characters = CreateArknightsCharacters(playerInfo);
        var overview = SklandOverview.FromArknights(uid, binding, playerInfo, cards, characters);
        return new(gameBiz, credential, uid, binding, null, playerInfo, cards, null, overview, characters);
    }


    private static SklandLoginResult CreateEndfieldResult(GameBiz gameBiz, SklandCredential credential, string userId, SklandBindingCharacter binding, SklandBindingRole role, SklandEndfieldCard card)
    {
        var characters = CreateEndfieldCharacters(card);
        var overview = SklandOverview.FromEndfield(userId, binding, role, card, characters);
        return new(gameBiz, credential, userId, binding, role, null, null, card, overview, characters);
    }


    private static List<SklandCharacterView> CreateArknightsCharacters(SklandPlayerInfo playerInfo)
    {
        var list = new List<SklandCharacterView>();
        foreach (var character in playerInfo.Characters)
        {
            if (string.IsNullOrWhiteSpace(character.CharId))
            {
                continue;
            }
            playerInfo.CharacterInfoMap.TryGetValue(character.CharId, out var info);
            SklandEquip? defaultEquip = null;
            SklandEquipmentInfo? defaultEquipInfo = null;
            if (!string.IsNullOrWhiteSpace(character.DefaultEquipId))
            {
                defaultEquip = character.Equipments.FirstOrDefault(x => string.Equals(x.Id, character.DefaultEquipId, StringComparison.OrdinalIgnoreCase));
                playerInfo.EquipmentInfoMap.TryGetValue(character.DefaultEquipId!, out defaultEquipInfo);
            }
            list.Add(new SklandCharacterView(character, info, defaultEquip, defaultEquipInfo));
        }
        return list.OrderByDescending(x => x.EvolvePhase)
                   .ThenByDescending(x => x.Level)
                   .ThenByDescending(x => x.Rarity)
                   .ThenByDescending(x => x.SpecializeTotal)
                   .ThenByDescending(x => x.MainSkillLevel)
                   .ThenByDescending(x => x.PotentialRank)
                   .ThenByDescending(x => x.FavorPercent)
                   .ThenBy(x => x.Name, StringComparer.CurrentCulture)
                   .ToList();
    }


    private static List<SklandCharacterView> CreateEndfieldCharacters(SklandEndfieldCard card)
    {
        return [.. card.Characters
            .Where(x => !string.IsNullOrWhiteSpace(x.Id) || !string.IsNullOrWhiteSpace(x.CharData.Id))
            .Select(x => new SklandCharacterView(x))
            .OrderByDescending(x => x.EvolvePhase)
            .ThenByDescending(x => x.Level)
            .ThenByDescending(x => x.Rarity)
            .ThenByDescending(x => x.PotentialRank)
            .ThenBy(x => x.Name, StringComparer.CurrentCulture)];
    }


    private static bool IsEndfield(GameBiz gameBiz)
    {
        return gameBiz.Value is GameBiz.endfield_cn or GameBiz.endfield_bilibili;
    }


    private static string RequireText(string? value, string message)
    {
        return string.IsNullOrWhiteSpace(value) ? throw new InvalidOperationException(message) : value;
    }


    private sealed record EndfieldBindingSelection(SklandBindingCharacter Binding, SklandBindingRole Role, string RoleId, string ServerId);
}


internal sealed record SklandLoginResult(
    GameBiz GameBiz,
    SklandCredential Credential,
    string Uid,
    SklandBindingCharacter Binding,
    SklandBindingRole? EndfieldRole,
    SklandPlayerInfo? PlayerInfo,
    SklandCardsData? Cards,
    SklandEndfieldCard? EndfieldCard,
    SklandOverview Overview,
    List<SklandCharacterView> Characters)
{
    public bool IsEndfield => EndfieldCard is not null;

    public string CollectionSectionTitle => IsEndfield ? "[账号收藏]" : "▪ 我的收藏进度";

    public string RealtimeSectionTitle => IsEndfield ? "[实时数据]" : "▪ 实时数据";

    public string BuildingSectionTitle => IsEndfield ? "[地区建设]" : "▪ 基建数据";

    public string GameDataSectionTitle => IsEndfield ? "[终末地森空岛]" : "▪ 游戏数据";

    public string CharacterSectionTitle => IsEndfield ? "[干员]" : "▪ 我的干员";

    public string SearchPlaceholder => IsEndfield ? "搜索干员" : "搜索干员";

    public string RegisterDateLabel => IsEndfield ? "创建时间" : "入职日";

    public string RegisterDateText => IsEndfield ? FormatEndfieldTime(EndfieldCard?.Base.CreateTime) : PlayerInfo?.Status?.RegisterTimestamp > 0 ? DateTimeOffset.FromUnixTimeSeconds(PlayerInfo.Status.RegisterTimestamp).LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture) : "-";

    public List<string> OverviewItems => IsEndfield ? CreateEndfieldOverviewItems() : CreateArknightsOverviewItems();

    public List<SklandStatItem> CollectionStats => IsEndfield ? CreateEndfieldCollectionStats() : CreateArknightsCollectionStats();

    public List<SklandStatItem> RealtimeStats => IsEndfield ? CreateEndfieldRealtimeStats() : CreateArknightsRealtimeStats();

    public List<SklandStatItem> BuildingStats => IsEndfield ? CreateEndfieldBuildingStats() : CreateArknightsBuildingStats();

    public List<SklandGameDataRecord> EndfieldBuildingRecords => IsEndfield ? CreateEndfieldBuildingRecords() : [];

    public List<SklandGameDataSection> GameDataSections => IsEndfield ? CreateEndfieldGameDataSections() : CreateArknightsGameDataSections();

    private List<string> CreateArknightsOverviewItems()
    {
        return
        [
            $"持有干员 {Overview.CharacterCount}",
            $"精二 {Overview.E2Count}",
            $"专三 {Overview.M3SkillCount}",
            $"模组 {Overview.ModuleCount}",
            $"满信赖 {Overview.MaxFavorCount}",
        ];
    }

    private List<string> CreateEndfieldOverviewItems()
    {
        var card = EndfieldCard!;
        return
        [
            $"协议者 {Overview.CharacterCount}",
            $"武器 {card.Base.WeaponCount}",
            $"档案 {card.Base.DocumentCount}",
            $"光荣之路 {card.Achieve.Count}",
            $"世界等级 {card.Base.WorldLevel}",
        ];
    }

    private List<SklandStatItem> CreateArknightsCollectionStats()
    {
        var playerInfo = PlayerInfo!;
        var status = playerInfo.Status;
        var card = Cards!.Arknights;
        return
        [
            new("作战进度", string.IsNullOrWhiteSpace(status?.MainStageProgress) ? "-" : status!.MainStageProgress!, "#4CC9F0"),
            new("雇佣干员", GetCardCount(card?.CharacterCount, status?.CharacterCount, Characters.Count).ToString(CultureInfo.CurrentCulture), "#BDB2FF"),
            new("时装数量", GetCardCount(card?.SkinCount, status?.SkinCount, 0).ToString(CultureInfo.CurrentCulture), "#F72585"),
            new("家具保有", GetCardCount(card?.FurnitureCount, status?.FurnitureCount, 0).ToString(CultureInfo.CurrentCulture), "#FFD166"),
            new("蚀刻章", (playerInfo.Medal?.Total ?? 0).ToString(CultureInfo.CurrentCulture), "#9BF6FF"),
        ];
    }

    private List<SklandStatItem> CreateEndfieldCollectionStats()
    {
        var card = EndfieldCard!;
        return
        [
            new("协议者", GetPositive(card.Base.CharacterCount, Characters.Count).ToString(CultureInfo.CurrentCulture), "#BDB2FF"),
            new("武器", card.Base.WeaponCount.ToString(CultureInfo.CurrentCulture), "#F72585"),
            new("档案", card.Base.DocumentCount.ToString(CultureInfo.CurrentCulture), "#FFD166"),
            new("光荣之路", card.Achieve.Count.ToString(CultureInfo.CurrentCulture), "#9BF6FF"),
            new("主线任务", string.IsNullOrWhiteSpace(card.Base.MainMission.Description) ? "-" : card.Base.MainMission.Description!, "#4CC9F0"),
        ];
    }

    private List<SklandStatItem> CreateArknightsRealtimeStats()
    {
        var playerInfo = PlayerInfo!;
        var ap = playerInfo.Status?.Ap;
        string apText = ap is null ? "-" : $"{CalculateAp(ap)}/{ap.Max}";
        string recruitText = FormatRecruitProgress(playerInfo.Recruit);
        return
        [
            new("理智", apText, "#FFFFFF", ap?.CompleteRecoveryTime > 0 && CalculateAp(ap) < ap.Max ? $"{DateTimeOffset.FromUnixTimeSeconds(ap.CompleteRecoveryTime).LocalDateTime:HH:mm} 恢复" : "理智已全部恢复"),
            new("日常", FormatCount(playerInfo.Routine?.Daily), "#67E8A5"),
            new("周常", FormatCount(playerInfo.Routine?.Weekly), "#67C8FF"),
            new("剿灭", FormatCount(playerInfo.Campaign?.Reward), "#FFDD66"),
            new("公开招募", recruitText, "#FFFFFF"),
            new("保全派驻", FormatCount(playerInfo.Tower?.Reward?.HigherItem), "#FFFFFF"),
        ];
    }

    private List<SklandStatItem> CreateEndfieldRealtimeStats()
    {
        var card = EndfieldCard!;
        string stamina = string.IsNullOrWhiteSpace(card.Dungeon.CurrentStamina) && string.IsNullOrWhiteSpace(card.Dungeon.MaxStamina)
            ? "-"
            : $"{EmptyAsDash(card.Dungeon.CurrentStamina)}/{EmptyAsDash(card.Dungeon.MaxStamina)}";
        return
        [
            new("体力", stamina, "#FFFFFF", FormatEndfieldRecovery(card.Dungeon.MaxTimestamp)),
            new("每日活跃", FormatRatio(card.DailyMission.DailyActivation, card.DailyMission.MaxDailyActivation), "#67E8A5"),
            new("每周进度", FormatRatio(card.WeeklyMission.Score, card.WeeklyMission.Total), "#67C8FF"),
            new("协议凭证", FormatRatio(card.BpSystem.CurrentLevel, card.BpSystem.MaxLevel), "#FFDD66"),
            new("蚀像寻遗", FormatEndfieldCollectionProgress(card, static x => x.BlackboxCount, static x => x.BlackboxCount), "#C084FC"),
            new("世界等级", card.Base.WorldLevel.ToString(CultureInfo.CurrentCulture), "#BDB2FF"),
        ];
    }

    private List<SklandStatItem> CreateArknightsBuildingStats()
    {
        var playerInfo = PlayerInfo!;
        var building = playerInfo.Building;
        var labor = building?.Labor;
        int laborNow = labor is null ? 0 : CalculateLabor(labor);
        int dormCurrent = building?.Dormitories.Sum(x => x.Characters.Count) ?? 0;
        int dormTotal = building?.Dormitories.Count * 5 ?? 0;
        int tradingCurrent = building?.Tradings.Sum(x => x.Stock.Count) ?? 0;
        int tradingTotal = building?.Tradings.Sum(x => x.StockLimit) ?? 0;
        var manufacture = CalculateManufactureStock(playerInfo);
        string clueText = FormatClueProgress(building?.Meeting?.Clue);
        return
        [
            new("无人机", labor is null ? "-" : $"{laborNow}/{labor.MaxValue}", "#C084FC"),
            new("休息进度", dormTotal == 0 ? "-" : $"{dormCurrent}/{dormTotal}", "#67E8A5"),
            new("订单进度", tradingTotal == 0 ? "-" : $"{tradingCurrent}/{tradingTotal}", "#67C8FF"),
            new("制造进度", manufacture.Total == 0 ? "-" : $"{manufacture.Current}/{manufacture.Total}", "#FFDD66"),
            new("干员疲劳", (building?.TiredCharacters.Count ?? 0).ToString(CultureInfo.CurrentCulture), "#FF6B6B"),
            new("线索收集", clueText, "#FF9F68"),
        ];
    }

    private List<SklandStatItem> CreateEndfieldBuildingStats()
    {
        var card = EndfieldCard!;
        int settlementCount = card.Domain.Sum(x => x.Settlements.Count);
        int controlLevel = card.SpaceShip.Rooms.FirstOrDefault(x => x.Type == 0)?.Level ?? 0;
        return
        [
            new("地区数量", card.Domain.Count.ToString(CultureInfo.CurrentCulture), "#C084FC"),
            new("建设节点", settlementCount.ToString(CultureInfo.CurrentCulture), "#67E8A5"),
            new("总控中枢", controlLevel > 0 ? $"Lv.{controlLevel}" : "-", "#67C8FF"),
            new("地区等级", card.Domain.Count == 0 ? "-" : string.Join(" / ", card.Domain.Select(x => $"Lv.{x.Level}")), "#FFDD66"),
            new("地区资金", FormatEndfieldDomainMoney(card), "#FF6B6B"),
            new("建设进度", FormatEndfieldSettlementLevels(card), "#FF9F68"),
        ];
    }

    private List<SklandGameDataRecord> CreateEndfieldBuildingRecords()
    {
        var card = EndfieldCard!;
        if (card.Domain.Count == 0)
        {
            return [new("暂无记录", "card detail 未返回地区建设数据")];
        }

        return [.. card.Domain.Select((domain, index) => CreateEndfieldDomainBuildRecord(domain, index))];
    }

    private static SklandGameDataRecord CreateEndfieldDomainBuildRecord(SklandEndfieldDomain domain, int index)
    {
        var money = domain.MoneyManager;
        double moneyCount = ParseLong(money?.Count);
        double moneyTotal = ParseLong(money?.Total);
        string accent = index % 2 == 0 ? "#C8F04A" : "#31C7C2";
        string moneyText = money is null ? "-" : $"{FormatCompactNumber(moneyCount)}/{FormatCompactNumber(moneyTotal)}";
        var children = domain.Settlements.Count == 0
            ? [new SklandGameDataRecord("暂无建设节点", "等待森空岛返回节点数据", accent: accent)]
            : domain.Settlements.Select(settlement => CreateEndfieldSettlementRecord(settlement, accent)).ToList();
        return new(
            GetEndfieldDomainName(domain),
            $"Lv.{domain.Level}",
            subtitle: moneyText,
            accent: accent,
            value: FormatCompactNumber(moneyCount),
            secondaryValue: FormatCompactNumber(moneyTotal),
            progressValue: moneyCount,
            progressMaximum: moneyTotal,
            children: children);
    }

    private static SklandGameDataRecord CreateEndfieldSettlementRecord(SklandEndfieldSettlement settlement, string accent)
    {
        long exp = ParseLong(settlement.Exp);
        long expToLevelUp = ParseLong(settlement.ExpToLevelUp);
        long progressMaximum = expToLevelUp <= 0 ? Math.Max(exp, 1) : exp + expToLevelUp;
        string expText = expToLevelUp <= 0 ? exp.ToString("N0", CultureInfo.CurrentCulture) : $"{exp.ToString("N0", CultureInfo.CurrentCulture)}/{progressMaximum.ToString("N0", CultureInfo.CurrentCulture)}";
        string income = string.IsNullOrWhiteSpace(settlement.RemainMoney) ? "-" : FormatCompactNumber(ParseLong(settlement.RemainMoney));
        return new(
            string.IsNullOrWhiteSpace(settlement.Name) ? settlement.Id ?? "未知节点" : settlement.Name!,
            $"Lv.{settlement.Level}",
            subtitle: expText,
            iconUrl: settlement.OfficerCharAvatar,
            accent: accent,
            value: income,
            secondaryValue: string.IsNullOrWhiteSpace(settlement.MoneyMax) ? "" : FormatCompactNumber(ParseLong(settlement.MoneyMax)),
            progressValue: exp,
            progressMaximum: progressMaximum);
    }

    private List<SklandGameDataSection> CreateArknightsGameDataSections()
    {
        return
        [
            new("SideStory", "活动关卡记录", CreateActivityRecords()),
            new("集成战略", "肉鸽主题记录", CreateRogueRecords()),
            new("生息演算", "驻留玩法记录", CreateSandboxRecords()),
            new("保全派驻", "保全作战记录", CreateTowerRecords()),
            new("剿灭作战", "剿灭作战记录", CreateCampaignRecords()),
            new("引航者试炼", "限时试炼记录", CreateBossRushRecords()),
        ];
    }

    private List<SklandGameDataSection> CreateEndfieldGameDataSections()
    {
        return
        [
            new("光荣之路", "森空岛成就与展示奖章", CreateEndfieldGloryRoadRecords()),
            new("地区探索", "按森空岛地区层级展示探索收集", CreateEndfieldRegionalExplorationRecords()),
            new("影拓丰碑", "高难挑战奖章记录", CreateEndfieldMonumentRecords()),
            new("帝江号", "房间等级、派驻与产出报告", CreateEndfieldDijiangRecords()),
        ];
    }

    private List<SklandGameDataRecord> CreateActivityRecords()
    {
        var playerInfo = PlayerInfo!;
        var activities = playerInfo.Activities
            .Where(x => IsSideStoryActivity(x.ActId))
            .OrderByDescending(x => GetActivitySortNumber(x.ActId))
            .ThenBy(x => x.ActId, StringComparer.CurrentCulture)
            .ToList();
        if (activities.Count == 0)
        {
            return [new("暂无记录", "player_info 未返回 SideStory 记录")];
        }
        return [.. activities.Select(x =>
        {
            int cleared = x.Zones.Sum(z => z.ClearedStage);
            int total = x.Zones.Sum(z => z.TotalStage);
            string name = playerInfo.ActivityInfoMap.GetValueOrDefault(x.ActId)?.Name ?? x.ActId;
            return new SklandGameDataRecord(name, total > 0 ? $"已完成 {cleared}/{total}" : "无关卡进度");
        })];
    }

    private static bool IsSideStoryActivity(string activityId)
    {
        return activityId.Contains("side", StringComparison.OrdinalIgnoreCase);
    }

    private static int GetActivitySortNumber(string activityId)
    {
        string digits = new(activityId.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out int value) ? value : 0;
    }

    private List<SklandGameDataRecord> CreateRogueRecords()
    {
        var playerInfo = PlayerInfo!;
        var records = playerInfo.Rogue?.Records ?? [];
        if (records.Count == 0)
        {
            return [new("暂无记录", "player_info 未返回集成战略记录")];
        }
        return [.. records
            .Select(x => new { Record = x, Info = playerInfo.RogueInfoMap.GetValueOrDefault(x.RogueId) })
            .OrderBy(x => x.Info?.Sort ?? int.MaxValue)
            .ThenBy(x => x.Record.RogueId, StringComparer.CurrentCulture)
            .Select(x => new SklandGameDataRecord(
                string.IsNullOrWhiteSpace(x.Info?.Name) ? x.Record.RogueId : x.Info!.Name!,
                $"通关 {x.Record.ClearTime} · 奖励等级 {x.Record.BattlePassLevel} · 藏品 {x.Record.RelicCount} · 蚀刻章 {FormatCount(x.Record.Medal)}"))];
    }

    private List<SklandGameDataRecord> CreateSandboxRecords()
    {
        var playerInfo = PlayerInfo!;
        if (playerInfo.Sandbox.Count == 0)
        {
            return [new("暂无记录", "player_info 未返回生息演算记录")];
        }
        return [.. playerInfo.Sandbox.Select(x =>
        {
            int doneSubQuest = x.SubQuest.Count(q => q.Done);
            string name = string.IsNullOrWhiteSpace(x.Name) ? x.Id : x.Name!;
            return new SklandGameDataRecord(name, $"最高天数 {x.MaxDay} · 挑战 {x.MaxDayChallenge} · 支线 {doneSubQuest}/{x.SubQuest.Count} · 基地 Lv.{x.BaseLevel}");
        })];
    }

    private List<SklandGameDataRecord> CreateTowerRecords()
    {
        var playerInfo = PlayerInfo!;
        var records = playerInfo.Tower?.Records ?? [];
        if (records.Count == 0)
        {
            return [new("奖励进度", $"高级 {FormatCount(playerInfo.Tower?.Reward?.HigherItem)} · 常规 {FormatCount(playerInfo.Tower?.Reward?.LowerItem)}")];
        }
        return [.. records
            .OrderBy(x => x.TowerId, StringComparer.CurrentCulture)
            .Select(x =>
            {
                var info = playerInfo.TowerInfoMap.GetValueOrDefault(x.TowerId);
                string name = info is null ? x.TowerId : string.IsNullOrWhiteSpace(info.SubName) ? info.Name ?? x.TowerId : $"{info.Name} · {info.SubName}";
                return new SklandGameDataRecord(name, $"最高进度 {x.Best}");
            })];
    }

    private List<SklandGameDataRecord> CreateCampaignRecords()
    {
        var playerInfo = PlayerInfo!;
        var records = playerInfo.Campaign?.Records ?? [];
        if (records.Count == 0)
        {
            return [new("奖励进度", FormatCount(playerInfo.Campaign?.Reward))];
        }
        return [.. records
            .OrderBy(x => x.CampaignId, StringComparer.CurrentCulture)
            .Select(x =>
            {
                var info = playerInfo.CampaignInfoMap.GetValueOrDefault(x.CampaignId);
                string name = info?.Name ?? x.CampaignId;
                string zoneName = string.IsNullOrWhiteSpace(info?.CampaignZoneId) ? "" : playerInfo.CampaignZoneInfoMap.GetValueOrDefault(info!.CampaignZoneId!)?.Name ?? "";
                string title = string.IsNullOrWhiteSpace(zoneName) ? name : $"{zoneName} · {name}";
                return new SklandGameDataRecord(title, $"最高击杀 {x.MaxKills}");
            })];
    }

    private List<SklandGameDataRecord> CreateBossRushRecords()
    {
        var playerInfo = PlayerInfo!;
        if (playerInfo.BossRush.Count == 0)
        {
            return [new("暂无记录", "player_info 未返回引航者试炼记录")];
        }
        return [.. playerInfo.BossRush.Select(x =>
        {
            string stageName = "未游玩";
            if (!string.IsNullOrWhiteSpace(x.Record?.StageId))
            {
                var stage = playerInfo.StageInfoMap.GetValueOrDefault(x.Record!.StageId!);
                stageName = stage is null ? x.Record.StageId! : string.IsNullOrWhiteSpace(stage.Code) ? stage.Name ?? x.Record.StageId! : $"{stage.Code} {stage.Name}";
            }
            string played = x.Record?.Played is true ? "已游玩" : "未游玩";
            string difficulty = string.IsNullOrWhiteSpace(x.Record?.Difficulty) ? "-" : x.Record!.Difficulty!;
            return new SklandGameDataRecord(x.Id, $"{played} · {stageName} · 难度 {difficulty}");
        })];
    }

    private List<SklandGameDataRecord> CreateEndfieldGloryRoadRecords()
    {
        var card = EndfieldCard!;
        var medals = CreateEndfieldDisplayedMedals(card).ToList();
        if (medals.Count == 0)
        {
            return [new("已获得奖章", card.Achieve.Count.ToString(CultureInfo.CurrentCulture), accent: "#67C8FF")];
        }
        return [.. medals.Select(x => CreateEndfieldMedalRecord(x))];
    }

    private List<SklandGameDataRecord> CreateEndfieldRegionalExplorationRecords()
    {
        var card = EndfieldCard!;
        var levelRecords = card.Domain
            .SelectMany(domain => domain.Levels.Select(level => CreateEndfieldDomainLevelRecord(domain, level)))
            .ToList();
        if (levelRecords.Count > 0)
        {
            return levelRecords;
        }
        var collectionRecords = card.Domain
            .SelectMany(domain => domain.Collections.Select(collection => CreateEndfieldDomainCollectionRecord(domain, collection)))
            .ToList();
        return collectionRecords.Count == 0 ? [new("暂无记录", "card detail 未返回地区探索数据")] : collectionRecords;
    }

    private List<SklandGameDataRecord> CreateEndfieldMonumentRecords()
    {
        var monumentMedals = CreateEndfieldAchievementMedals(EndfieldCard!)
            .Where(IsEndfieldMonumentMedal)
            .OrderByDescending(x => x.IsPlated)
            .ThenByDescending(x => x.Level)
            .ThenBy(x => x.AchievementData.Name, StringComparer.CurrentCulture)
            .ToList();
        if (monumentMedals.Count == 0)
        {
            return [new("暂无记录", "card detail 未返回影拓丰碑奖章", subtitle: "浊流具现", accent: "#FF4B4B")];
        }
        return [.. monumentMedals.Select(CreateEndfieldMedalRecord)];
    }

    private List<SklandGameDataRecord> CreateEndfieldDijiangRecords()
    {
        var card = EndfieldCard!;
        var rooms = card.SpaceShip.Rooms;
        if (rooms.Count == 0)
        {
            return [new("暂无记录", "card detail 未返回帝江号房间")];
        }
        var typeIndexes = new Dictionary<int, int>();
        return [.. rooms.Select((room, index) =>
        {
            typeIndexes[room.Type] = typeIndexes.GetValueOrDefault(room.Type) + 1;
            return CreateEndfieldRoomRecord(card, room, typeIndexes[room.Type], index);
        })];
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind is JsonValueKind.String ? property.GetString() : null;
    }

    private static int ReadInt(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) ? ReadIntValue(property) : 0;
    }

    private static int ReadIntValue(JsonElement element)
    {
        if (element.ValueKind is JsonValueKind.Number && element.TryGetInt32(out int number))
        {
            return number;
        }
        if (element.ValueKind is JsonValueKind.String && int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            return number;
        }
        return 0;
    }

    private static bool ReadBool(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return false;
        }
        return property.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => bool.TryParse(property.GetString(), out bool value) && value,
            _ => false,
        };
    }

    private static IEnumerable<SklandEndfieldAchieveMedal> CreateEndfieldDisplayedMedals(SklandEndfieldCard card)
    {
        var medals = CreateEndfieldAchievementMedals(card);
        var displayIds = ReadEndfieldDisplayMedalIds(card.Achieve.Display);
        if (displayIds.Count == 0)
        {
            return medals.Take(12);
        }
        var displayed = displayIds
            .Select(id => medals.FirstOrDefault(x => string.Equals(x.AchievementData.Id, id, StringComparison.OrdinalIgnoreCase)))
            .Where(x => x is not null)
            .Cast<SklandEndfieldAchieveMedal>()
            .Take(12)
            .ToList();
        return displayed.Count == 0 ? medals.Take(12) : displayed;
    }

    private static List<SklandEndfieldAchieveMedal> CreateEndfieldAchievementMedals(SklandEndfieldCard card)
    {
        var medals = new List<SklandEndfieldAchieveMedal>();
        foreach (JsonElement element in card.Achieve.AchieveMedals)
        {
            SklandEndfieldAchieveMedal? medal = CreateEndfieldAchievementMedal(element);
            if (medal is not null)
            {
                medals.Add(medal);
            }
        }
        return medals;
    }

    private static SklandEndfieldAchieveMedal? CreateEndfieldAchievementMedal(JsonElement element)
    {
        if (element.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }
        var medal = new SklandEndfieldAchieveMedal
        {
            Level = ReadInt(element, "level"),
            IsPlated = ReadBool(element, "isPlated"),
            ObtainTimestamp = ReadString(element, "obtainTs"),
        };
        if (element.TryGetProperty("achievementData", out var achievementData) && achievementData.ValueKind is JsonValueKind.Object)
        {
            medal.AchievementData = new()
            {
                Id = ReadString(achievementData, "id"),
                Name = ReadString(achievementData, "name"),
                InitialIcon = ReadString(achievementData, "initIcon"),
                Reforge2Icon = ReadString(achievementData, "reforge2Icon"),
                Reforge3Icon = ReadString(achievementData, "reforge3Icon"),
                PlatedIcon = ReadString(achievementData, "platedIcon"),
                CategoryName = ReadString(achievementData, "cateName"),
                Category = ReadString(achievementData, "cate"),
                CanCertify = ReadBool(achievementData, "canCertify"),
                InitialLevel = ReadInt(achievementData, "initLevel"),
            };
        }
        else
        {
            medal.AchievementData = new()
            {
                Id = ReadString(element, "id"),
                Name = ReadString(element, "name"),
                CategoryName = ReadString(element, "cateName"),
                Category = ReadString(element, "cate"),
            };
        }
        return string.IsNullOrWhiteSpace(medal.AchievementData.Id)
            && string.IsNullOrWhiteSpace(medal.AchievementData.Name)
            && medal.Level <= 0
            ? null
            : medal;
    }

    private static List<string> ReadEndfieldDisplayMedalIds(JsonElement? element)
    {
        if (element is not { } value)
        {
            return [];
        }
        var ids = new List<string>();
        CollectEndfieldDisplayMedalIds(value, ids);
        return [.. ids.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static void CollectEndfieldDisplayMedalIds(JsonElement element, List<string> ids)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                ids.Add(element.GetString()!);
                break;
            case JsonValueKind.Object:
                foreach (string propertyName in new[] { "achieveMedalId", "id", "medalId" })
                {
                    if (element.TryGetProperty(propertyName, out var property) && property.ValueKind is JsonValueKind.String)
                    {
                        ids.Add(property.GetString()!);
                    }
                }
                foreach (var property in element.EnumerateObject())
                {
                    if (property.Value.ValueKind is JsonValueKind.String or JsonValueKind.Object or JsonValueKind.Array)
                    {
                        CollectEndfieldDisplayMedalIds(property.Value, ids);
                    }
                }
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    CollectEndfieldDisplayMedalIds(item, ids);
                }
                break;
        }
    }

    private static SklandGameDataRecord CreateEndfieldMedalRecord(SklandEndfieldAchieveMedal medal)
    {
        string name = string.IsNullOrWhiteSpace(medal.AchievementData.Name) ? medal.AchievementData.Id ?? "未知奖章" : medal.AchievementData.Name!;
        string category = string.IsNullOrWhiteSpace(medal.AchievementData.CategoryName) ? "奖章" : medal.AchievementData.CategoryName!;
        string plated = medal.IsPlated ? "已镀层" : "未镀层";
        string iconUrl = PickEndfieldMedalIcon(medal);
        string accent = medal.IsPlated ? "#FFDD66" : medal.Level >= 3 ? "#67C8FF" : "#C8F04A";
        return new(name, $"Lv.{medal.Level} · {plated}", subtitle: category, iconUrl: iconUrl, accent: accent, value: medal.Level.ToString(CultureInfo.CurrentCulture), progressValue: Math.Clamp(medal.Level, 0, 6), progressMaximum: 6);
    }

    private static string PickEndfieldMedalIcon(SklandEndfieldAchieveMedal medal)
    {
        if (medal.IsPlated && !string.IsNullOrWhiteSpace(medal.AchievementData.PlatedIcon))
        {
            return medal.AchievementData.PlatedIcon!;
        }
        if (medal.Level >= 3 && !string.IsNullOrWhiteSpace(medal.AchievementData.Reforge3Icon))
        {
            return medal.AchievementData.Reforge3Icon!;
        }
        if (medal.Level >= 2 && !string.IsNullOrWhiteSpace(medal.AchievementData.Reforge2Icon))
        {
            return medal.AchievementData.Reforge2Icon!;
        }
        return medal.AchievementData.InitialIcon ?? "";
    }

    private static bool IsEndfieldMonumentMedal(SklandEndfieldAchieveMedal medal)
    {
        return ContainsEndfieldMonumentText(medal.AchievementData.Name)
            || ContainsEndfieldMonumentText(medal.AchievementData.CategoryName)
            || ContainsEndfieldMonumentText(medal.AchievementData.Category);
    }

    private static bool ContainsEndfieldMonumentText(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && value.Contains("丰碑", StringComparison.CurrentCulture);
    }

    private static SklandGameDataRecord CreateEndfieldDomainLevelRecord(SklandEndfieldDomain domain, SklandEndfieldDomainLevel level)
    {
        string domainName = GetEndfieldDomainName(domain);
        string levelName = string.IsNullOrWhiteSpace(level.Name) ? level.LevelId ?? "未知区域" : level.Name!;
        var children = new List<SklandGameDataRecord>
        {
            CreateEndfieldExploreCountRecord("谜题", level.PuzzleCount),
            CreateEndfieldExploreCountRecord("宝箱", level.TreasureChestCount),
            CreateEndfieldExploreCountRecord("装备箱", level.EquipmentTreasureChestCount),
            CreateEndfieldExploreCountRecord("碎片", level.PieceCount),
            CreateEndfieldExploreCountRecord("蚀像寻遗", level.BlackboxCount),
        };
        string detail = string.Join(" · ", children.Select(x => $"{x.Title} {FormatRatio((int)x.ProgressValue, (int)x.ProgressMaximum)}"));
        return new(levelName, detail, subtitle: domainName, accent: "#8E8E8E", children: children);
    }

    private static SklandGameDataRecord CreateEndfieldDomainCollectionRecord(SklandEndfieldDomain domain, SklandEndfieldCollection collection)
    {
        string domainName = GetEndfieldDomainName(domain);
        string title = string.IsNullOrWhiteSpace(collection.LevelId) ? "未知区域" : collection.LevelId!;
        var children = new List<SklandGameDataRecord>
        {
            CreateEndfieldExploreCountRecord("谜题", collection.PuzzleCount, 0),
            CreateEndfieldExploreCountRecord("宝箱", collection.TreasureChestCount, 0),
            CreateEndfieldExploreCountRecord("装备箱", collection.EquipmentTreasureChestCount, 0),
            CreateEndfieldExploreCountRecord("碎片", collection.PieceCount, 0),
            CreateEndfieldExploreCountRecord("蚀像寻遗", collection.BlackboxCount, 0),
        };
        string detail = string.Join(" · ", children.Select(x => $"{x.Title} {x.Value}"));
        return new(title, detail, subtitle: domainName, accent: "#8E8E8E", children: children);
    }

    private static SklandGameDataRecord CreateEndfieldExploreCountRecord(string title, JsonElement? element)
    {
        EndfieldLevelCount count = ReadEndfieldLevelCount(element);
        return CreateEndfieldExploreCountRecord(title, count.Count, count.Total);
    }

    private static SklandGameDataRecord CreateEndfieldExploreCountRecord(string title, int count, int total)
    {
        string value = total > 0 ? count.ToString(CultureInfo.CurrentCulture) : (count > 0 ? count.ToString(CultureInfo.CurrentCulture) : "-");
        string totalText = total > 0 ? total.ToString(CultureInfo.CurrentCulture) : "";
        return new(title, total > 0 ? $"{count}/{total}" : value, value: value, secondaryValue: totalText, progressValue: count, progressMaximum: total > 0 ? total : Math.Max(count, 1));
    }

    private static string GetEndfieldDomainName(SklandEndfieldDomain domain)
    {
        return string.IsNullOrWhiteSpace(domain.Name) ? domain.DomainId ?? "" : domain.Name!;
    }

    private static SklandGameDataRecord CreateEndfieldRoomRecord(SklandEndfieldCard card, SklandEndfieldRoom room, int typeIndex, int index)
    {
        var avatars = room.Characters
            .Select(character => ReadEndfieldRoomCharacterAvatar(card, character))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Take(3)
            .ToList();
        while (avatars.Count < 3)
        {
            avatars.Add("");
        }
        string accent = room.Type switch
        {
            0 => "#55BFF2",
            1 => "#8C6CFF",
            2 => "#FFDD55",
            3 => "#C8F04A",
            _ => "#67C8FF",
        };
        double width = index == 0 ? 560 : 274;
        return new(
            GetEndfieldRoomName(room, typeIndex),
            CreateEndfieldRoomDetail(room),
            accent: accent,
            value: $"LV. {room.Level}",
            progressValue: room.Level,
            progressMaximum: 5,
            iconUrls: avatars,
            cardWidth: width);
    }

    private static string GetEndfieldRoomName(SklandEndfieldRoom room, int typeIndex)
    {
        return room.Type switch
        {
            0 => "总控中枢",
            1 => "会客室",
            2 => $"制造舱 {ToRoman(typeIndex)}",
            3 => $"培养仓 {ToRoman(typeIndex)}",
            _ => string.IsNullOrWhiteSpace(room.Id) ? $"房间 {room.Type}" : room.Id!,
        };
    }

    private static string ToRoman(int value)
    {
        return value switch
        {
            1 => "I",
            2 => "II",
            3 => "III",
            4 => "IV",
            _ => value.ToString(CultureInfo.CurrentCulture),
        };
    }

    private static string ReadEndfieldRoomCharacterAvatar(SklandEndfieldCard card, JsonElement element)
    {
        string? directAvatar = ReadFirstString(element, "avatar", "avatarUrl", "avatarSqUrl", "avatarSquareUrl", "avatarRtUrl", "icon", "iconUrl");
        if (!string.IsNullOrWhiteSpace(directAvatar) && directAvatar.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return directAvatar;
        }
        string? charId = directAvatar;
        if (string.IsNullOrWhiteSpace(charId))
        {
            charId = ReadFirstString(element, "charId", "id", "instId", "tmplId");
        }
        if (string.IsNullOrWhiteSpace(charId) && element.ValueKind is JsonValueKind.String)
        {
            charId = element.GetString();
        }
        var character = card.Characters.FirstOrDefault(x => string.Equals(x.Id, charId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(x.CharData.Id, charId, StringComparison.OrdinalIgnoreCase));
        return character?.CharData.AvatarSquareUrl ?? character?.CharData.AvatarRectangleUrl ?? "";
    }

    private static string? ReadFirstString(JsonElement element, params string[] propertyNames)
    {
        if (element.ValueKind is not JsonValueKind.Object)
        {
            return null;
        }
        foreach (string propertyName in propertyNames)
        {
            if (element.TryGetProperty(propertyName, out var property) && property.ValueKind is JsonValueKind.String)
            {
                return property.GetString();
            }
        }
        return null;
    }

    private static string CreateEndfieldRoomDetail(SklandEndfieldRoom room)
    {
        int reportCount = room.Reports?.Count ?? 0;
        return $"派驻 {room.Characters.Count} · 报告 {reportCount}";
    }

    private static string FormatCount(SklandBaseCount? count)
    {
        return count is null ? "-" : $"{count.Current}/{count.Total}";
    }

    private static int GetCardCount(int? cardValue, int? statusValue, int fallback)
    {
        if (cardValue is > 0)
        {
            return cardValue.Value;
        }
        if (statusValue is > 0)
        {
            return statusValue.Value;
        }
        return fallback;
    }

    private static int GetPositive(int value, int fallback)
    {
        return value > 0 ? value : fallback;
    }

    private static string FormatRecruitProgress(List<SklandRecruit> recruit)
    {
        if (recruit.Count == 0)
        {
            return "-";
        }
        long now = DateTimeOffset.Now.ToUnixTimeSeconds();
        int total = recruit.Count(x => x.State != 0);
        int finished = recruit.Count(x => x.State == 2 && ToUnixSeconds(x.FinishTimestamp) <= now && x.FinishTimestamp > 0);
        return total == 0 ? "0/0" : $"{finished}/{total}";
    }

    private static string FormatClueProgress(SklandClue? clue)
    {
        if (clue is null)
        {
            return "未建造";
        }
        return clue.Sharing ? "交流中" : $"{clue.Board.Count}/7";
    }

    private static string FormatRatio(int current, int total)
    {
        return total <= 0 ? current.ToString(CultureInfo.CurrentCulture) : $"{current}/{total}";
    }

    private static string EmptyAsDash(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? "-" : value!;
    }

    private static string FormatEndfieldDomainMoney(SklandEndfieldCard card)
    {
        var money = card.Domain.Where(x => x.MoneyManager is not null).Select(x => x.MoneyManager!).ToList();
        if (money.Count == 0)
        {
            return "-";
        }
        long current = money.Sum(x => ParseLong(x.Count));
        long total = money.Sum(x => ParseLong(x.Total));
        return total > 0 ? $"{current.ToString("N0", CultureInfo.CurrentCulture)}/{total.ToString("N0", CultureInfo.CurrentCulture)}" : current.ToString("N0", CultureInfo.CurrentCulture);
    }

    private static string FormatEndfieldSettlementLevels(SklandEndfieldCard card)
    {
        var settlements = card.Domain.SelectMany(x => x.Settlements).ToList();
        if (settlements.Count == 0)
        {
            return "-";
        }
        int maxLevel = settlements.Max(x => x.Level);
        int completed = settlements.Count(x => string.Equals(x.ExpToLevelUp, "0", StringComparison.OrdinalIgnoreCase));
        return completed > 0 ? $"Lv.{maxLevel} · 满级 {completed}/{settlements.Count}" : $"Lv.{maxLevel}";
    }

    private static string FormatEndfieldCollectionProgress(SklandEndfieldCard card, Func<SklandEndfieldCollection, int> currentSelector, Func<SklandEndfieldDomainLevel, JsonElement?> totalSelector)
    {
        int current = card.Domain.Sum(domain => domain.Collections.Sum(currentSelector));
        int total = card.Domain.Sum(domain => domain.Levels.Sum(level => ReadEndfieldLevelCount(totalSelector(level)).Total));
        return total > 0 ? $"{current}/{total}" : current.ToString(CultureInfo.CurrentCulture);
    }

    private static string FormatLevelCount(JsonElement? element)
    {
        EndfieldLevelCount count = ReadEndfieldLevelCount(element);
        return count.Total > 0 ? $"{count.Count}/{count.Total}" : count.Count.ToString(CultureInfo.CurrentCulture);
    }

    private static EndfieldLevelCount ReadEndfieldLevelCount(JsonElement? element)
    {
        if (element is not { } value)
        {
            return new(0, 0);
        }
        return value.ValueKind switch
        {
            JsonValueKind.Number or JsonValueKind.String => new(ReadIntValue(value), 0),
            JsonValueKind.Object => new(ReadJsonObjectInt(value, "count"), ReadJsonObjectInt(value, "total")),
            _ => new(0, 0),
        };
    }

    private static int ReadJsonObjectInt(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) ? ReadIntValue(property) : 0;
    }

    private readonly record struct EndfieldLevelCount(int Count, int Total);

    private static string FormatCompactNumber(double value)
    {
        if (value <= 0)
        {
            return "0";
        }
        if (value >= 10000)
        {
            double wan = value / 10000;
            return wan >= 100 ? $"{wan:0}w" : $"{wan:0.##}w";
        }
        return value.ToString("0.##", CultureInfo.CurrentCulture);
    }

    private static long ParseLong(string? value)
    {
        return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long result) ? result : 0;
    }

    private static string FormatEndfieldTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "-";
        }
        if (long.TryParse(value, out long timestamp))
        {
            long seconds = ToUnixSeconds(timestamp);
            return seconds > 0 ? DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture) : "-";
        }
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dateTime))
        {
            return dateTime.LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture);
        }
        return value;
    }

    private static string FormatEndfieldRecovery(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "-";
        }
        if (!long.TryParse(value, out long timestamp))
        {
            return value;
        }
        long seconds = ToUnixSeconds(timestamp);
        if (seconds <= 0)
        {
            return "-";
        }
        DateTime dateTime = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
        return dateTime > DateTime.Now ? $"{dateTime:HH:mm} 恢复" : "已全部恢复";
    }

    private static SklandBaseCount CalculateManufactureStock(SklandPlayerInfo playerInfo)
    {
        int total = 0;
        int current = 0;
        long now = DateTimeOffset.Now.ToUnixTimeSeconds();
        foreach (var manufacture in playerInfo.Building?.Manufactures ?? [])
        {
            if (string.IsNullOrWhiteSpace(manufacture.FormulaId) || !playerInfo.ManufactureFormulaInfoMap.TryGetValue(manufacture.FormulaId, out var formula) || formula.Weight <= 0)
            {
                continue;
            }
            int max = manufacture.Capacity / formula.Weight;
            total += max;
            if (max <= 0)
            {
                continue;
            }
            if (now >= manufacture.CompleteWorkTime || formula.CostPoint <= 0 || manufacture.Speed <= 0)
            {
                current += max;
                continue;
            }
            double elapsed = Math.Max(0, now - manufacture.LastUpdateTime);
            double costTime = formula.CostPoint / manufacture.Speed;
            double processed = (manufacture.CompleteWorkTime - manufacture.LastUpdateTime) / (costTime / manufacture.Speed);
            double fractionalProcessed = processed - Math.Truncate(processed);
            int additional = (int)Math.Max(0, (elapsed - fractionalProcessed * costTime) / costTime);
            current += Math.Clamp(manufacture.Complete + additional + 1, 0, max);
        }
        return new() { Current = current, Total = total };
    }

    private static long ToUnixSeconds(long timestamp)
    {
        return timestamp > 10_000_000_000 ? timestamp / 1000 : timestamp;
    }

    private static int CalculateAp(SklandAp ap)
    {
        if (ap.Max <= 0)
        {
            return ap.Current;
        }
        if (ap.CompleteRecoveryTime <= 0)
        {
            return Math.Min(ap.Current, ap.Max);
        }
        double secondsToFull = ap.CompleteRecoveryTime - DateTimeOffset.Now.ToUnixTimeSeconds();
        int value = ap.Max - (int)Math.Ceiling(secondsToFull / 360D);
        return Math.Clamp(value, ap.Current, ap.Max);
    }

    private static int CalculateLabor(SklandLabor labor)
    {
        if (labor.Value >= labor.MaxValue || labor.RemainSeconds <= 0 || labor.MaxValue <= labor.Value)
        {
            return Math.Min(labor.Value, labor.MaxValue);
        }
        double elapsed = DateTimeOffset.Now.ToUnixTimeSeconds() - labor.LastUpdateTime;
        double increment = elapsed / (labor.RemainSeconds / (double)(labor.MaxValue - labor.Value));
        return Math.Clamp((int)(labor.Value + increment), labor.Value, labor.MaxValue);
    }
};


public sealed class SklandStatItem : ObservableObject
{
    public SklandStatItem(string title, string value, string accent, string? subtitle = null)
    {
        Title = title;
        Value = value;
        Accent = accent;
        Subtitle = subtitle;
        (ProgressValue, ProgressMaximum) = ParseProgress(value);
    }

    public string Title { get; set; }

    public string Value { get; set; }

    public string Accent { get; set; }

    public string? Subtitle { get; set; }

    public double ProgressValue { get; set; }

    public double ProgressMaximum { get; set; } = 1;

    public double ProgressRatio => ProgressMaximum <= 0 ? 0 : Math.Clamp(ProgressValue / ProgressMaximum, 0, 1);

    public string ProgressMeterText => HasProgress ? CreateProgressMeterText(ProgressRatio) : "[□□□□□□□□□□] --";

    public string ProgressCaptionText => HasProgress ? $"{Value} · {ProgressRatio * 100:0}%" : Value;

    private bool HasProgress => Value.Contains('/', StringComparison.Ordinal);

    private static string CreateProgressMeterText(double ratio)
    {
        ratio = Math.Clamp(ratio, 0, 1);
        int filled = Math.Clamp((int)Math.Round(ratio * 10, MidpointRounding.AwayFromZero), 0, 10);
        return $"[{new string('■', filled)}{new string('□', 10 - filled)}] {ratio * 100:0}%";
    }

    private static (double Value, double Maximum) ParseProgress(string value)
    {
        string[] parts = value.Split('/', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
        {
            return (0, 1);
        }
        double current = ParseNumber(parts[0]);
        double maximum = ParseNumber(parts[1]);
        if (maximum <= 0)
        {
            return (0, 1);
        }
        return (Math.Clamp(current, 0, maximum), maximum);
    }

    private static double ParseNumber(string value)
    {
        string number = new(value.Where(x => char.IsDigit(x) || x == '.').ToArray());
        return double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) ? result : 0;
    }
}


public sealed class SklandGameDataSection(string title, string subtitle, List<SklandGameDataRecord> records) : ObservableObject
{
    public string Title { get; set; } = title;

    public string Subtitle { get; set; } = subtitle;

    public List<SklandGameDataRecord> Records { get; set; } = records;
}


public sealed class SklandGameDataRecord : ObservableObject
{
    public SklandGameDataRecord(
        string title,
        string detail,
        string? subtitle = null,
        string? iconUrl = null,
        string? accent = null,
        string? value = null,
        string? secondaryValue = null,
        double progressValue = 0,
        double progressMaximum = 1,
        List<string>? iconUrls = null,
        List<SklandGameDataRecord>? children = null,
        double cardWidth = 0)
    {
        Title = title;
        Detail = detail;
        Subtitle = subtitle ?? "";
        IconUrl = iconUrl ?? "";
        Accent = accent ?? "#C8F04A";
        Value = value ?? "";
        SecondaryValue = secondaryValue ?? "";
        ProgressValue = progressValue;
        ProgressMaximum = progressMaximum <= 0 ? 1 : progressMaximum;
        IconUrls = iconUrls ?? [];
        Children = children ?? [];
        CardWidth = cardWidth;
    }

    public string Title { get; set; }

    public string Detail { get; set; }

    public string Subtitle { get; set; }

    public string IconUrl { get; set; }

    public string Accent { get; set; }

    public string Value { get; set; }

    public string SecondaryValue { get; set; }

    public double ProgressValue { get; set; }

    public double ProgressMaximum { get; set; } = 1;

    public List<string> IconUrls { get; set; }

    public List<SklandGameDataRecord> Children { get; set; }

    public double CardWidth { get; set; }
}


internal sealed record SklandOverview(
    string Uid,
    string Name,
    int Level,
    DateTimeOffset UpdatedAt,
    int CharacterCount,
    int E2Count,
    int M3SkillCount,
    int ModuleCount,
    int MaxFavorCount)
{
    public static SklandOverview FromArknights(string uid, SklandBindingCharacter binding, SklandPlayerInfo playerInfo, SklandCardsData cards, List<SklandCharacterView> characters)
    {
        string name = playerInfo.Status?.Name ?? binding.NickName ?? "-";
        int level = playerInfo.Status?.Level ?? 0;
        int moduleCount = characters.Count(x => x.DefaultEquip is { Locked: false, Level: > 0 } && !string.IsNullOrWhiteSpace(x.ModuleName));
        int m3Count = characters.Sum(x => x.Skills.Count(skill => skill.SpecializeLevel >= 3));
        int characterCount = cards.Arknights?.CharacterCount > 0 ? cards.Arknights.CharacterCount : characters.Count;
        return new(
            uid,
            name,
            level,
            DateTimeOffset.Now,
            characterCount,
            characters.Count(x => x.EvolvePhase >= 2),
            m3Count,
            moduleCount,
            characters.Count(x => x.FavorPercent >= 200));
    }


    public static SklandOverview FromEndfield(string userId, SklandBindingCharacter binding, SklandBindingRole role, SklandEndfieldCard card, List<SklandCharacterView> characters)
    {
        string roleId = card.Base.RoleId ?? role.RoleId ?? binding.Uid ?? userId;
        string name = card.Base.Name ?? role.Nickname ?? binding.NickName ?? "-";
        return new(
            roleId,
            name,
            card.Base.Level,
            DateTimeOffset.Now,
            GetPositive(card.Base.CharacterCount, characters.Count),
            characters.Count(x => x.EvolvePhase >= 2),
            characters.Sum(x => x.SpecializeTotal),
            characters.Count(x => !string.IsNullOrWhiteSpace(x.ModuleName)),
            0);
    }


    private static int GetPositive(int value, int fallback)
    {
        return value > 0 ? value : fallback;
    }
}


public sealed class SklandCharacterView : ObservableObject
{
    public SklandCharacterView(SklandCharacter character, SklandCharacterInfo? info, SklandEquip? defaultEquip, SklandEquipmentInfo? defaultEquipInfo)
    {
        Character = character;
        Info = info;
        DefaultEquip = defaultEquip;
        DefaultEquipInfo = defaultEquipInfo;
        CharId = character.CharId;
        Name = string.IsNullOrWhiteSpace(info?.Name) ? character.CharId : info!.Name;
        AvatarUrl = string.IsNullOrWhiteSpace(character.SkinId) ? "" : $"https://web.hycdn.cn/arknights/game/assets/char_skin/avatar/{Uri.EscapeDataString(character.SkinId)}.png";
        Rarity = info?.Rarity is > 0 ? info.Rarity : character.Rarity;
        Profession = info?.Profession ?? "UNKNOWN";
        ProfessionText = Profession switch
        {
            "PIONEER" => "先锋",
            "WARRIOR" => "近卫",
            "SNIPER" => "狙击",
            "TANK" => "重装",
            "MEDIC" => "医疗",
            "SUPPORT" => "辅助",
            "CASTER" => "术师",
            "SPECIAL" => "特种",
            _ => Profession,
        };
        Level = character.Level;
        EvolvePhase = character.EvolvePhase;
        LevelText = $"精{EvolvePhase} Lv.{Level}";
        PotentialRank = character.PotentialRank;
        PotentialText = $"潜能 {PotentialRank + 1}";
        MainSkillLevel = character.MainSkillLevel;
        Skills = character.Skills;
        SpecializeTotal = character.Skills.Sum(x => x.SpecializeLevel);
        SkillText = character.Skills.Count == 0
            ? $"技能 Lv.{MainSkillLevel}"
            : string.Join(" / ", character.Skills.Select(x => x.SpecializeLevel > 0 ? $"M{x.SpecializeLevel}" : $"Lv.{MainSkillLevel}"));
        FavorPercent = character.FavorPercent;
        FavorText = $"信赖 {FavorPercent}%";
        ModuleName = defaultEquipInfo?.Name ?? "";
        ModuleText = CreateArknightsModuleText(defaultEquip, defaultEquipInfo);
        DetailText = $"{RarityText}  {ProfessionText}\n{LevelText} · {PotentialText} · {FavorText}\n\n技能\n{CreateArknightsSkillDetail(character)}\n\n模组\n{(string.IsNullOrWhiteSpace(ModuleName) ? ModuleText : $"{ModuleText}\n{ModuleName}")}";
    }


    public SklandCharacterView(SklandEndfieldCharacter character)
    {
        EndfieldCharacter = character;
        CharId = character.CharData.Id ?? character.Id ?? "";
        Name = string.IsNullOrWhiteSpace(character.CharData.Name) ? CharId : character.CharData.Name!;
        AvatarUrl = character.CharData.AvatarSquareUrl ?? character.CharData.AvatarRectangleUrl ?? character.CharData.IllustrationUrl ?? "";
        Rarity = ParseRarity(character.CharData.Rarity.Value ?? character.CharData.Rarity.Key);
        Profession = character.CharData.Profession.Key ?? character.CharData.Profession.Value ?? "UNKNOWN";
        ProfessionText = character.CharData.Profession.Value ?? Profession;
        PropertyText = character.CharData.Property.Value ?? character.CharData.Property.Key ?? "-";
        Level = character.Level;
        EvolvePhase = character.EvolvePhase;
        LevelText = $"晋升 {EvolvePhase} Lv.{Level}";
        PotentialRank = character.PotentialLevel;
        PotentialText = $"潜能 {PotentialRank}";
        MainSkillLevel = character.UserSkills.Count == 0 ? 0 : character.UserSkills.Values.Max(x => x.Level);
        Skills = [];
        SpecializeTotal = character.UserSkills.Values.Sum(x => x.Level);
        SkillText = MainSkillLevel > 0 ? $"技能最高 Lv.{MainSkillLevel}" : "技能 -";
        FavorPercent = 0;
        FavorText = PropertyText;
        string weaponName = character.Weapon.WeaponData.Name ?? "武器 -";
        ModuleName = weaponName;
        ModuleText = $"{weaponName} Lv.{character.Weapon.Level}";
        EquipmentText = CreateEndfieldEquipmentText(character);
        DetailText = $"{RarityText}  {ProfessionText} · {PropertyText}\n{LevelText} · {PotentialText}\n\n武器\n{ModuleText} · 精炼 {character.Weapon.RefineLevel} · 突破 {character.Weapon.BreakthroughLevel}\n\n装备\n{EquipmentText}\n\n技能\n{CreateEndfieldSkillDetail(character)}";
    }


    public SklandCharacter? Character { get; }

    public SklandEndfieldCharacter? EndfieldCharacter { get; }

    public SklandCharacterInfo? Info { get; }

    public SklandEquip? DefaultEquip { get; }

    public SklandEquipmentInfo? DefaultEquipInfo { get; }

    public string CharId { get; }

    public string Name { get; }

    public string AvatarUrl { get; }

    public int Rarity { get; }

    public string RarityText => new('★', Math.Clamp(Rarity + 1, 1, 6));

    public string Profession { get; }

    public string ProfessionText { get; }

    public string PropertyText { get; } = "";

    public int Level { get; }

    public int EvolvePhase { get; }

    public string LevelText { get; }

    public int PotentialRank { get; }

    public string PotentialText { get; }

    public int MainSkillLevel { get; }

    public IReadOnlyList<SklandSkill> Skills { get; }

    public int SpecializeTotal { get; }

    public string SkillText { get; }

    public int FavorPercent { get; }

    public string FavorText { get; }

    public string ModuleName { get; }

    public string ModuleText { get; }

    public string EquipmentText { get; } = "";

    public string DetailText { get; }

    private static string CreateArknightsModuleText(SklandEquip? defaultEquip, SklandEquipmentInfo? defaultEquipInfo)
    {
        string moduleName = defaultEquipInfo?.Name ?? "";
        if (defaultEquip is null || defaultEquip.Locked || string.IsNullOrWhiteSpace(moduleName))
        {
            return "模组 -";
        }
        string type = defaultEquipInfo?.TypeIcon?.ToUpperInvariant() ?? "";
        string prefix = string.IsNullOrWhiteSpace(type) || type == "ORIGINAL" ? "模组" : $"模组 {type}";
        return $"{prefix} Lv.{defaultEquip.Level}";
    }


    private static string CreateArknightsSkillDetail(SklandCharacter character)
    {
        return character.Skills.Count == 0
            ? "无技能数据"
            : string.Join("\n", character.Skills.Select((skill, i) => $"技能 {i + 1}: {(skill.SpecializeLevel > 0 ? $"专精 {skill.SpecializeLevel}" : $"Lv.{character.MainSkillLevel}")}"));
    }


    private static string CreateEndfieldEquipmentText(SklandEndfieldCharacter character)
    {
        var names = new[]
        {
            character.BodyEquip?.EquipData.Name,
            character.ArmEquip?.EquipData.Name,
            character.FirstAccessory?.EquipData.Name,
            character.SecondAccessory?.EquipData.Name,
            character.TacticalItem?.TacticalItemData.Name,
        }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        return names.Count == 0 ? "装备 -" : string.Join(" / ", names);
    }


    private static string CreateEndfieldSkillDetail(SklandEndfieldCharacter character)
    {
        if (character.CharData.Skills.Count == 0)
        {
            return character.UserSkills.Count == 0 ? "无技能数据" : string.Join("\n", character.UserSkills.Select(x => $"{x.Key}: Lv.{x.Value.Level}"));
        }
        return string.Join("\n", character.CharData.Skills.Select(skill =>
        {
            int level = 0;
            if (!string.IsNullOrWhiteSpace(skill.Id) && character.UserSkills.TryGetValue(skill.Id!, out var userSkill))
            {
                level = userSkill.Level;
            }
            string name = string.IsNullOrWhiteSpace(skill.Name) ? skill.Id ?? "技能" : skill.Name!;
            return level > 0 ? $"{name}: Lv.{level}" : name;
        }));
    }


    private static int ParseRarity(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }
        string digits = new(value.Where(char.IsDigit).ToArray());
        if (int.TryParse(digits, out int rarity))
        {
            return Math.Clamp(rarity - 1, 0, 5);
        }
        return value.Count(x => x == '★') is int stars and > 0 ? Math.Clamp(stars - 1, 0, 5) : 0;
    }
}
