namespace WorldSimulation.Core.World.Demo;

/// <summary>
/// New-World 商-4～商-6【TEMP 規則】商會的作為寫回世界（使用者 2026-12-17：放貸給國王影響戰爭、囤糧哄抬引發饑荒、開商路讓聚落繁榮）。
/// <list type="bullet">
/// <item>軍費（<see cref="DemoDecreeKind.WarChest"/>）：玩家借錢給國王——那個國度 <see cref="TempWarChestWeeks"/> 週內打仗，
///   對敵人造成的死傷 ×<see cref="TempWarChestPercent"/>%（軍費充足）；史書記下一筆。</item>
/// <item>囤糧（<see cref="DemoDecreeKind.Hoard"/>）：那個聚落下一週鬧饑荒，死 <see cref="TempHoardDeathPercent"/>% 的人（至少 1 人；與天災同一欄週帳）。</item>
/// <item>商路（<see cref="DemoDecreeKind.TradePost"/>）：那個聚落從此算市集（第 08-23 章：附近村莊的餘糧賣到那裡）；史書記下。</item>
/// </list>
/// 由詔令推得、不另存（讀檔照詔令重算）。
/// </summary>
public static class DemoTrade
{
    /// <summary>【TEMP】商-4：軍費撐幾週、打仗時造成的死傷（%）；商-5：囤糧那週死多少人（%）。</summary>
    public const int TempWarChestWeeks = 52, TempWarChestPercent = 125, TempHoardDeathPercent = 3;

    /// <summary>商-4：第 <paramref name="week"/> 週這個國度（頂層聚落）有玩家借的軍費。</summary>
    public static bool Funded(IEnumerable<DemoDecree> decrees, int realmTop, int week, Func<int, int> topOf)
    {
        ArgumentNullException.ThrowIfNull(decrees);
        ArgumentNullException.ThrowIfNull(topOf);
        return decrees.Any(d => d.Kind == DemoDecreeKind.WarChest && d.Week <= week && week - d.Week < TempWarChestWeeks && topOf(d.SettlementId) == realmTop);
    }

    /// <summary>【TEMP】New-World 線-4：一道戰功詔令撐幾週、讓那一方交戰的殺傷變成幾 %（好幾道各自算，疊加）。</summary>
    public const int TempWarAidWeeks = 26, TempWarAidPercent = 110;

    /// <summary>線-4：第 <paramref name="week"/> 週這一方（聚落）交戰的殺傷（%）：沒有戰功詔令＝100。</summary>
    public static int AidPercent(IEnumerable<DemoDecree> decrees, int settlementId, int week)
    {
        ArgumentNullException.ThrowIfNull(decrees);
        var percent = 100;
        foreach (var d in decrees.Where(d => d.Kind == DemoDecreeKind.WarAid && d.SettlementId == settlementId && d.Week <= week && week - d.Week < TempWarAidWeeks))
            percent = percent * TempWarAidPercent / 100;
        return percent;
    }

    /// <summary>商-6：第 <paramref name="week"/> 週已經開了商路（分號）的聚落。</summary>
    public static IReadOnlySet<int> TradePosts(IEnumerable<DemoDecree> decrees, int week)
    {
        ArgumentNullException.ThrowIfNull(decrees);
        return decrees.Where(d => d.Kind == DemoDecreeKind.TradePost && d.Week <= week).Select(d => d.SettlementId).ToHashSet();
    }

    /// <summary>商-5：本週玩家囤糧的聚落鬧饑荒（天災、怪物、龍患、海盜、瘟疫優先；與天災同一欄週帳）。</summary>
    public static IReadOnlyDictionary<int, DemoDisasterStrike> Hoarding(int week, IEnumerable<DemoDecree> decrees, Func<int, long> residents, IReadOnlySet<int> taken)
    {
        ArgumentNullException.ThrowIfNull(decrees);
        ArgumentNullException.ThrowIfNull(residents);
        ArgumentNullException.ThrowIfNull(taken);
        return decrees.Where(d => d.Week == week && d.Kind == DemoDecreeKind.Hoard && !taken.Contains(d.SettlementId) && residents(d.SettlementId) > 0)
            .GroupBy(d => d.SettlementId).Select(g => g.First())
            .ToDictionary(d => d.SettlementId, d => new DemoDisasterStrike(d.SettlementId, DemoSettlementEventKind.Hoarding,
                Math.Max(1L, residents(d.SettlementId) * TempHoardDeathPercent / 100), d.Cause));
    }

    /// <summary>商-5：這個聚落最近一次被囤糧的週（沒有＝null）。</summary>
    public static int? HoardedSince(IEnumerable<DemoDecree> decrees, int settlementId)
    {
        ArgumentNullException.ThrowIfNull(decrees);
        return decrees.Where(d => d.Kind == DemoDecreeKind.Hoard && d.SettlementId == settlementId).Select(d => (int?)d.Week).Max();
    }
}
