using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>態-17 通緝的紀錄：被哪個國度（頂層聚落）通緝、當時的統治者是誰（統治者換人＝作廢）、
/// 告示發出（或又犯案而重發）的世界年——太久沒再犯就沒人記得（0＝舊存檔，下次檢查時從當年算起）。</summary>
public sealed record WantedRecord(int Realm, long Ruler, int Year = 0);

/// <summary>態-17、態-18：所在地、國度與遷居。</summary>
public static class Places
{
    /// <summary>態-18：遷居的目的地。</summary>
    public static readonly IReadOnlyList<string> Destinations = new[] { "鄰近", "城市", "他國", "同族", "家鄉", "遠方", "海路" }.Concat(RaceProfile.Names).ToArray();

    /// <summary>【TEMP】態-18：「鄰近」在幾格內、「遠方」至少幾格外。</summary>
    public const int TempNearCells = 6;
    public const int TempFarCells = 12;

    /// <summary>國度＝往上追隸屬到頂的聚落（不屬於任何國度＝自己）。</summary>
    public static int RealmOf(DemoObserverWorld world, int settlementId)
    {
        ArgumentNullException.ThrowIfNull(world);
        var liege = world.Realms().Liege;
        var id = settlementId;
        for (var guard = 0; guard < 64 && liege.TryGetValue(id, out var up); guard++)
            id = up;
        return id;
    }

    /// <summary>國度目前的統治者（頂層聚落的領袖；沒有＝0）。</summary>
    public static long RulerOf(DemoObserverWorld world, int realm)
        => world.RepresentativesOf(realm).Where(r => r.Role == DemoRepresentativeRole.Leader).Select(r => r.Id).DefaultIfEmpty(0).Min();

    public static bool Living(DemoObserverWorld world, int settlementId)
        => world.Sites.Settlements.FirstOrDefault(s => s.Id == settlementId) is { IsRuin: false } && world.SettlementPopulation(settlementId) > 0;

    /// <summary>海-1：聚落靠海（周圍一格內有海）。</summary>
    public static bool Coastal(DemoObserverWorld world, int settlementId)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.Sites.Settlements.FirstOrDefault(s => s.Id == settlementId) is { IsRuin: false } site && DemoMonsters.Coastal(world.Map, site);
    }

    public static string NameOf(DemoObserverWorld world, int settlementId)
        => world.Sites.Settlements.FirstOrDefault(s => s.Id == settlementId)?.Name ?? "";

    /// <summary>
    /// 態-18：找遷居的目的地（找不到＝null）。距離用歷史引擎的格距；同距離取編號小的。
    /// <paramref name="next"/>(n)＝0～n−1 的抽選（只有「遠方」會用到）。
    /// </summary>
    public static int? Destination(DemoObserverWorld world, int here, int birthplace, string race, string destination, Func<int, int> next)
    {
        ArgumentNullException.ThrowIfNull(world);
        var sites = world.Sites.Settlements.ToDictionary(s => s.Id);
        if (!sites.TryGetValue(here, out var from))
            from = sites.GetValueOrDefault(birthplace);
        var candidates = world.Sites.Settlements.Where(s => s.Id != here && Living(world, s.Id)).ToList();
        int Distance(DemoSettlement s) => from is null ? 0 : DemoKnowledge.Distance(world.Map, from, s);
        int? Nearest(IEnumerable<DemoSettlement> xs) => xs.OrderBy(Distance).ThenBy(s => s.Id).Select(s => (int?)s.Id).FirstOrDefault();
        var realm = RealmOf(world, here);
        return destination switch
        {
            "鄰近" => candidates.Where(s => Distance(s) <= TempNearCells).OrderBy(s => RealmOf(world, s.Id) == realm ? 0 : 1)
                .ThenBy(Distance).ThenBy(s => s.Id).Select(s => (int?)s.Id).FirstOrDefault(),
            "城市" => Nearest(candidates.Where(s => world.ChronicleOf(s.Id).Tier >= DemoSettlementTier.City)),
            "他國" => Nearest(candidates.Where(s => RealmOf(world, s.Id) != realm)),
            "同族" => Nearest(candidates.Where(s => DemoRaces.Name(world.RaceOf(s.Id)) == race)),
            "家鄉" => birthplace != here && Living(world, birthplace) ? birthplace : null,
            "遠方" => candidates.Where(s => Distance(s) >= TempFarCells).OrderBy(s => s.Id).ToList() is { Count: > 0 } far ? far[next(far.Count)].Id : null,
            // 海-1：沿暢通的航線到另一個港口（抽一個）；還沒有航線時，沿著海岸到另一個靠海的聚落。
            "海路" => world.SeaLanes().Where(l => !l.Blocked && (l.From == here || l.To == here)).Select(l => l.From == here ? l.To : l.From)
                .Where(id => Living(world, id)).Distinct().Order().ToList() is { Count: > 0 } ports ? ports[next(ports.Count)]
                : Coastal(world, here) && candidates.Where(s => Coastal(world, s.Id)).Select(s => s.Id).Order().ToList() is { Count: > 0 } shore ? shore[next(shore.Count)] : null,
            // 物-4：遷居:矮人＝最近的矮人聚落；已經在矮人的地方就不搬。
            _ when RaceProfile.Names.Contains(destination) => DemoRaces.Name(world.RaceOf(here)) == destination ? null
                : Nearest(candidates.Where(s => DemoRaces.Name(world.RaceOf(s.Id)) == destination)),
            _ => throw new ArgumentException($"沒有遷居目的地「{destination}」。", nameof(destination)),
        };
    }
}
