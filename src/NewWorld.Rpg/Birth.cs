using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>企劃書 生-4：出身。</summary>
public enum BirthStatus
{
    Peasant,
    Artisan,
    Soldier,
    Clergy,
    Merchant,
    Noble,
    Royal,
    Slave,
    SlaveTrader,
    /// <summary>生-4：流民（使用者 2026-12-12 加；放最後，存檔與介面清單的順序不變）。</summary>
    Vagrant,
}

public static class BirthStatuses
{
    public static string Name(BirthStatus status) => status switch
    {
        BirthStatus.Peasant => "農民",
        BirthStatus.Artisan => "工匠",
        BirthStatus.Soldier => "士兵",
        BirthStatus.Clergy => "神職",
        BirthStatus.Merchant => "商人",
        BirthStatus.Noble => "貴族",
        BirthStatus.Royal => "王族",
        BirthStatus.Slave => "奴隸",
        BirthStatus.SlaveTrader => "奴隸商人",
        BirthStatus.Vagrant => "流民",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    /// <summary>接受中文名稱（農民…王族）或英文識別名稱。</summary>
    public static bool TryParse(string text, out BirthStatus status)
    {
        foreach (var s in Enum.GetValues<BirthStatus>())
        {
            if (text == Name(s) || string.Equals(text, s.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                status = s;
                return true;
            }
        }
        status = default;
        return false;
    }

    /// <summary>【TEMP】全隨機開局時各出身的權重（只在至少有一個可出生的聚落時參與抽選）。</summary>
    public static int RandomWeight(BirthStatus status) => status switch
    {
        BirthStatus.Peasant => 50,
        BirthStatus.Artisan => 12,
        BirthStatus.Soldier => 12,
        BirthStatus.Clergy => 6,
        BirthStatus.Merchant => 8,
        BirthStatus.Noble => 8,
        BirthStatus.Royal => 4,
        BirthStatus.Slave => 5,
        BirthStatus.SlaveTrader => 2,
        BirthStatus.Vagrant => 5,
        _ => 0,
    };

    /// <summary>企劃書 生-4：這種出身至少要出生在哪一級聚落。</summary>
    public static DemoSettlementTier MinimumTier(BirthStatus status) => status switch
    {
        BirthStatus.Peasant => DemoSettlementTier.Camp,
        BirthStatus.Merchant or BirthStatus.SlaveTrader => DemoSettlementTier.Town,
        BirthStatus.Noble or BirthStatus.Royal => DemoSettlementTier.Camp,
        _ => DemoSettlementTier.Village,
    };

    public static string TierName(DemoSettlementTier tier) => tier switch
    {
        DemoSettlementTier.Camp => "營地",
        DemoSettlementTier.Village => "村莊",
        DemoSettlementTier.Town => "城鎮",
        DemoSettlementTier.City => "城市",
        DemoSettlementTier.Capital => "首都",
        _ => "聚落",
    };
}

/// <summary>
/// 開局設定（企劃書 生-2、世-4、世-6）。<see cref="Status"/>、<see cref="Sex"/>、<see cref="SettlementId"/>、<see cref="GivenName"/>
/// 都不指定＝全部隨機；指定的項目照玩家選的，沒指定的仍然隨機。
/// </summary>
public sealed record NewLifeOptions
{
    public ulong Seed { get; init; } = 1;

    /// <summary>世-6：預設選單上的「大」地圖（程式名稱 Vast）。</summary>
    public DemoMapSize MapSize { get; init; } = DemoMapSize.Vast;

    /// <summary>【TEMP】世-4：預設前史 150 年。</summary>
    public int PrehistoryYears { get; init; } = 150;

    public BirthStatus? Status { get; init; }

    public DemoTempSex? Sex { get; init; }

    public int? SettlementId { get; init; }

    /// <summary>族-10：自選的種族（中文名稱）；null＝依出生地決定。</summary>
    public string? Race { get; init; }

    /// <summary>自選的名（不含姓；姓依 生-6 決定）。</summary>
    public string? GivenName { get; init; }

    /// <summary>企劃書 世-11、生-7：開局序號。同一個世界每局用不同序號，出生抽選就不同；0＝與世界種子同一組抽選。</summary>
    public ulong StartNumber { get; init; }
}

/// <summary>父或母。<see cref="PersonId"/>＝0 表示不是歷史引擎登記的人物（一般人）。</summary>
public sealed record BirthParent(string Name, DemoTempSex Sex, int Age, long PersonId, string Description);

/// <summary>玩家角色（第 02 步：只有出生資料）。</summary>
public sealed record PlayerCharacter(
    string Name,
    DemoTempSex Sex,
    string Race,
    BirthStatus Status,
    int BirthYear,
    int BirthMonth,
    int BirthDayOfMonth,
    int SettlementId,
    string SettlementName,
    BirthParent Father,
    BirthParent Mother)
{
    /// <summary>態-14：出生聚落的等級（貴族出身依此決定爵位）。</summary>
    public DemoSettlementTier SettlementTier { get; init; }

    /// <summary>企劃書 生-10：繼承的位子（例如「席恩原的王位」）；一般人出身為 null。</summary>
    public string? Claim { get; init; }

    /// <summary>企劃書 生-10、生-11：出生時的繼承順位（1＝第一順位）；一般人出身、或依繼承法沒有繼承權時為 null。</summary>
    public int? SuccessionRank { get; init; }

    /// <summary>企劃書 權-3：這個位子的繼承法名稱（例如「男性優先長嗣繼承」）；一般人出身為 null。</summary>
    public string? SuccessionLaw { get; init; }
}

/// <summary>可以出生的聚落（有人、不是遺跡）。</summary>
public sealed record BirthPlace(
    int SettlementId,
    string Name,
    DemoSettlementTier Tier,
    long Population,
    DemoRepresentative? Leader,
    int LeaderAge,
    bool RealmHead)
{
    /// <summary>態-15：當地的奴隸制（合法、受限、禁止）。</summary>
    public string Slavery { get; init; } = "受限";

    /// <summary>族-6：聚落的主要種族（中文名稱）。</summary>
    public string Race { get; init; } = "人類";

    /// <summary>族-10：可以出生的各種族與機率（千分比；城鎮以上才有外族少數文化）。</summary>
    public IReadOnlyDictionary<string, int> RaceOdds { get; init; } = new Dictionary<string, int> { ["人類"] = 1000 };
}
