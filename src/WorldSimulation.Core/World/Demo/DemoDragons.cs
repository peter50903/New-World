using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;

namespace WorldSimulation.Core.World.Demo;

/// <summary>New-World 怪-15：世界上的一個龍巢（由龍巢出現、佔領王城、屠龍事件推得，不另存）。</summary>
public sealed record DemoDragonLair(DemoCellRef Cell, long CellId, bool Ancient, string Name, int FoundedWeek, int NearSettlementId);

/// <summary>
/// New-World 怪-14～怪-19【TEMP 規則】歷史引擎裡的龍（使用者 2026-12-11：引擎裡有龍；棲息地——人煙稀少、礦藏豐富、魔力豐富，或摧毀生物據點後佔領王城）。
/// <list type="number">
/// <item>龍巢出現：開拓時代起每年第 <see cref="TempYearWeek"/> 週，少於目標數時以 <see cref="TempChancePercent"/>% 出現一個，挑分數最高的格。</item>
/// <item>龍患：每週每個龍巢以一定機率燒掠範圍內最近的有人聚落（與天災同一欄週帳）。</item>
/// <item>佔領王城：古龍燒掠的目標是一國之都時，有機率全城覆滅、龍巢搬過去。</item>
/// <item>屠龍：每年檢查週，範圍內最大的城鎮以上聚落以一定機率殺死那條龍；玩家的屠龍詔令在下一週生效。</item>
/// </list>
/// 龍巢清單由事件依時間推得（存讀檔結果相同）。亂數用事件流的實體局部亂數（索引＝年份或週次），不推進計數器。
/// </summary>
public static class DemoDragons
{
    /// <summary>【TEMP】怪-15：每年在第幾週檢查龍巢出現與屠龍；出現機率（%）；每幾格多一個目標名額；古龍佔幾 %。</summary>
    public const int TempYearWeek = 43, TempChancePercent = 20, TempCellsPerLair = 768, TempAncientPercent = 25;

    /// <summary>【TEMP】怪-15：離有人聚落、離其他龍巢最少幾格；幾格內沒有有人聚落算人煙稀少；幾格內有地下城算魔力豐富。</summary>
    public const int TempMinSettlementDistance = 4, TempMinLairDistance = 8, TempLonelyRange = 6, TempMagicRange = 3;

    /// <summary>【TEMP】怪-16：每週出擊的機率（萬分比；試玩：原 1.5%／2% 一年燒將近一次，太頻繁）、燒掠範圍（格）、殺死居民的 %：真龍、古龍。</summary>
    public const int TempRaidPermyriad = 40, TempAncientRaidPermyriad = 60, TempRange = 10, TempAncientRange = 14,
        TempKillPercent = 8, TempAncientKillPercent = 15;

    /// <summary>【TEMP】怪-17：古龍燒掠都城時摧毀它、佔為新巢的機率（%）。</summary>
    public const int TempOccupyPercent = 25;

    /// <summary>【TEMP】怪-18：每年屠龍成功的機率（%）：真龍、古龍；玩家屠龍找幾格內的龍巢。</summary>
    public const int TempSlayPercent = 10, TempAncientSlayPercent = 4, TempPlayerSlayRange = 12;

    private const string Namespace = "TEMP-DRAGON-v1";

    /// <summary>【TEMP】怪-19：龍名的音節（依格編號決定，同一個巢永遠同名）。</summary>
    private static readonly string[] TempHead = { "艾", "索", "伊", "瓦", "葛", "拉", "賽", "莫", "提", "歐", "凡", "克" };
    private static readonly string[] TempTail = { "格蘭", "瑟斯", "瑞克", "莫斯", "拉斯", "蒂亞", "羅斯", "芬", "爾", "薇" };

    /// <summary>目標數＝1＋格數÷<see cref="TempCellsPerLair"/>。</summary>
    public static int TargetCount(DemoHexWorld map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return 1 + map.Columns * map.Rows / TempCellsPerLair;
    }

    /// <summary>怪-19：龍的種類（真龍：赤龍、金龍、黑龍；古龍：遠古赤龍、遠古金龍）。</summary>
    public static string Kind(long cellId, bool ancient)
    {
        var h = (int)(Math.Abs(cellId) % 6);
        return ancient ? (h % 2 == 0 ? "遠古赤龍" : "遠古金龍") : (h % 3) switch { 0 => "赤龍", 1 => "金龍", _ => "黑龍" };
    }

    /// <summary>怪-19：龍的稱呼（種類＋名字）。</summary>
    public static string NameOf(long cellId, bool ancient)
    {
        var h = (ulong)Math.Max(0L, cellId);
        return $"{Kind(cellId, ancient)}「{TempHead[(int)(h / 7 % (ulong)TempHead.Length)]}{TempTail[(int)(h / 89 % (ulong)TempTail.Length)]}」";
    }

    /// <summary>龍巢出現事件的人數欄：格編號×10＋（1＝真龍、2＝古龍）。</summary>
    public static long Encode(long cellId, bool ancient) => checked(cellId * 10 + (ancient ? 2 : 1));

    public static (long CellId, bool Ancient) Decode(long count) => (count / 10, count % 10 == 2);

    /// <summary>佔領王城事件的人數欄：舊巢格編號×10⁷＋新巢格編號。</summary>
    public static long EncodeMove(long from, long to) => checked(from * 10_000_000L + to);

    public static (long From, long To) DecodeMove(long count) => (count / 10_000_000L, count % 10_000_000L);

    public static bool IsDragonEvent(DemoSettlementEventKind kind) => kind is DemoSettlementEventKind.DragonLairFounded
        or DemoSettlementEventKind.DragonRaid or DemoSettlementEventKind.DragonSlain or DemoSettlementEventKind.DragonOccupied;

    private static ulong Draw(RngRegistry rng, string space, ulong key)
        => EntityLocalRandom.Create(rng, EntityId.From(1UL), RngStreams.Event, Namespace + space).GetUInt64(key);

    /// <summary>從事件（由舊到新）更新龍巢清單。</summary>
    public static void Collect(IEnumerable<DemoSettlementEvent> events, DemoHexWorld map, List<DemoDragonLair> lairs)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(lairs);
        foreach (var e in events)
            switch (e.Kind)
            {
                case DemoSettlementEventKind.DragonLairFounded:
                    var (cellId, ancient) = Decode(e.Count);
                    lairs.Add(new DemoDragonLair(DemoLandClearing.CellOf(map, cellId), cellId, ancient, NameOf(cellId, ancient), e.Week, e.SettlementId));
                    break;
                case DemoSettlementEventKind.DragonOccupied:
                    var (from, to) = DecodeMove(e.Count);
                    var i = lairs.FindIndex(l => l.CellId == from);
                    if (i >= 0)
                        lairs[i] = lairs[i] with { Cell = DemoLandClearing.CellOf(map, to), CellId = to, NearSettlementId = e.SettlementId };
                    break;
                case DemoSettlementEventKind.DragonSlain:
                    lairs.RemoveAll(l => l.CellId == e.Count);
                    break;
            }
    }

    /// <summary>怪-15：某格的分數（人煙稀少＋1、礦脈＋2、魔力豐富＋2、丘陵＋1）。</summary>
    public static int Score(DemoHexWorld map, DemoHexCell cell, IReadOnlyList<DemoSettlement> living, IReadOnlyList<DemoDungeon> dungeons)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(cell);
        var score = 0;
        if (!living.Any(s => DemoWorldSites.HexDistance(map.GetCell(s.Column, s.Row), cell) <= TempLonelyRange))
            score++;
        if (cell.Ore)
            score += 2;
        if (dungeons.Any(d => DemoHexWorld.Distance(new DemoCellRef(cell.Column, cell.Row), d.Cell) <= TempMagicRange))
            score += 2;
        if (cell.Terrain == DemoTerrain.Hills)
            score++;
        return score;
    }

    /// <summary>怪-15：本週出現的龍巢（不是檢查週、希望時代、已達目標數、機率不過、沒有合格格＝空）。事件掛在最近的有人聚落，根因。</summary>
    public static IReadOnlyList<DemoSettlementEvent> Found(int week, TimeSpan worldTime, DemoEra era, DemoHexWorld map, DemoWorldSites sites,
        IEnumerable<int> livingIds, IReadOnlyList<DemoDungeon> dungeons, IReadOnlyList<DemoDragonLair> lairs, RngRegistry rng, long nextEventId)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(lairs);
        if (era == DemoEra.Hope || week % DemoWildlife.TempYearWeeks != TempYearWeek || lairs.Count >= TargetCount(map))
            return Array.Empty<DemoSettlementEvent>();
        var year = (ulong)(week / DemoWildlife.TempYearWeeks);
        if ((int)(Draw(rng, "", year * 16) % 100UL) >= TempChancePercent)
            return Array.Empty<DemoSettlementEvent>();
        var living = livingIds.OrderBy(i => i).Select(i => (sites.SettlementById(i) ?? throw new InvalidOperationException($"找不到聚落 #{i}。"))).ToList();
        if (living.Count == 0)
            return Array.Empty<DemoSettlementEvent>();
        var spots = map.Cells.Where(c => c.Terrain != DemoTerrain.Water && sites.SettlementAt(c.Column, c.Row) is null
                && !living.Any(s => DemoWorldSites.HexDistance(map.GetCell(s.Column, s.Row), c) < TempMinSettlementDistance)
                && !lairs.Any(l => DemoHexWorld.Distance(new DemoCellRef(c.Column, c.Row), l.Cell) < TempMinLairDistance))
            .OrderBy(c => c.Row).ThenBy(c => c.Column).ToList();
        if (spots.Count == 0)
            return Array.Empty<DemoSettlementEvent>();
        var scored = spots.Select(c => (Cell: c, Score: Score(map, c, living, dungeons))).ToList();
        var best = scored.Max(x => x.Score);
        var top = scored.Where(x => x.Score == best).Select(x => x.Cell).ToList();
        var spot = top[(int)(Draw(rng, "", year * 16 + 1) % (ulong)top.Count)];
        var ancient = (int)(Draw(rng, "", year * 16 + 2) % 100UL) < TempAncientPercent;
        var cellId = DemoLandClearing.CellId(map, new DemoCellRef(spot.Column, spot.Row));
        var near = living.OrderBy(s => DemoWorldSites.HexDistance(map.GetCell(s.Column, s.Row), spot)).ThenBy(s => s.Id).First();
        var why = new List<string>();
        if (spot.Ore)
            why.Add("礦脈");
        if (dungeons.Any(d => DemoHexWorld.Distance(new DemoCellRef(spot.Column, spot.Row), d.Cell) <= TempMagicRange))
            why.Add("地下城湧出的魔力");
        var place = spot.Terrain switch { DemoTerrain.Hills => "丘陵", DemoTerrain.Forest => "森林", _ => "荒野" };
        return new[]
        {
            new DemoSettlementEvent(week, worldTime, near.Id, near.Name, DemoSettlementEventKind.DragonLairFounded, Encode(cellId, ancient),
                $"{NameOf(cellId, ancient)}在 ({spot.Column},{spot.Row}) 的{place}築巢{(why.Count == 0 ? "" : $"，守著那裡的{string.Join("與", why)}")}【TEMP】",
                EventId: nextEventId)
        };
    }

    /// <summary>怪-16、怪-17：本週的龍患——打在聚落的事件（與天災同一欄週帳），以及本週被古龍佔領的都城。</summary>
    public static (IReadOnlyDictionary<int, DemoDisasterStrike> Strikes, IReadOnlyList<(int SettlementId, string SettlementName, DemoDragonLair Lair, long ToCellId)> Moves) Raid(
        int week, DemoHexWorld map, DemoWorldSites sites, Func<int, long> residents, IReadOnlyList<DemoDragonLair> lairs, IReadOnlySet<int> taken,
        Func<int, bool> capital, RngRegistry rng)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(lairs);
        ArgumentNullException.ThrowIfNull(taken);
        var strikes = new Dictionary<int, DemoDisasterStrike>();
        var moves = new List<(int, string, DemoDragonLair, long)>();
        for (var i = 0; i < lairs.Count; i++)
        {
            var lair = lairs[i];
            var key = checked((ulong)week * 1024UL + (ulong)i * 4UL);
            var permyriad = lair.Ancient ? TempAncientRaidPermyriad : TempRaidPermyriad;
            if ((int)(Draw(rng, "-RAID", key) % 10000UL) >= permyriad)
                continue;
            var range = lair.Ancient ? TempAncientRange : TempRange;
            var prey = sites.Settlements.Where(s => !s.IsRuin && residents(s.Id) > 0 && !taken.Contains(s.Id) && !strikes.ContainsKey(s.Id))
                .Select(s => (s, Dist: DemoHexWorld.Distance(new DemoCellRef(s.Column, s.Row), lair.Cell)))
                .Where(x => x.Dist <= range).OrderBy(x => x.Dist).ThenBy(x => x.s.Id).Select(x => x.s).FirstOrDefault();
            if (prey is null)
                continue;
            var people = residents(prey.Id);
            if (lair.Ancient && capital(prey.Id) && (int)(Draw(rng, "-RAID", key + 1) % 100UL) < TempOccupyPercent)
            {
                strikes[prey.Id] = new DemoDisasterStrike(prey.Id, DemoSettlementEventKind.DragonRaid, people,
                    $"{lair.Name}降臨都城{prey.Name}，整座城陷入火海，全城覆滅") { Annihilate = true };
                moves.Add((prey.Id, prey.Name, lair, DemoLandClearing.CellId(map, new DemoCellRef(prey.Column, prey.Row))));
                continue;
            }
            var deaths = Math.Max(1L, people * (lair.Ancient ? TempAncientKillPercent : TempKillPercent) / 100);
            strikes[prey.Id] = new DemoDisasterStrike(prey.Id, DemoSettlementEventKind.DragonRaid, deaths, $"{lair.Name}從天而降，燒掠了{prey.Name}");
        }
        return (strikes, moves);
    }

    /// <summary>
    /// 怪-17、怪-18：本週的佔領王城、屠龍事件（接在最後）。屠龍：玩家上週的屠龍詔令，以及每年檢查週範圍內最大的城鎮以上聚落。
    /// </summary>
    public static IReadOnlyList<DemoSettlementEvent> Events(int week, TimeSpan worldTime, DemoHexWorld map, DemoWorldSites sites, Func<int, long> residents,
        Func<int, DemoSettlementTier> tier, IReadOnlyList<DemoDragonLair> lairs,
        IReadOnlyList<(int SettlementId, string SettlementName, DemoDragonLair Lair, long ToCellId)> moves,
        IEnumerable<DemoDecree> slayDecrees, RngRegistry rng, long nextEventId)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(lairs);
        ArgumentNullException.ThrowIfNull(moves);
        ArgumentNullException.ThrowIfNull(slayDecrees);
        var events = new List<DemoSettlementEvent>();
        void Add(int settlementId, string name, DemoSettlementEventKind kind, long count, string text)
            => events.Add(new DemoSettlementEvent(week, worldTime, settlementId, name, kind, count, text + "【TEMP】", EventId: checked(nextEventId + events.Count)));
        foreach (var (id, name, lair, to) in moves)
            Add(id, name, DemoSettlementEventKind.DragonOccupied, EncodeMove(lair.CellId, to), $"{lair.Name}佔據了{name}的廢墟，在那裡築起新巢");
        var moved = moves.Select(m => m.Lair.CellId).ToHashSet();
        var slain = new HashSet<long>();
        var living = sites.Settlements.Where(s => !s.IsRuin && residents(s.Id) > 0).OrderBy(s => s.Id).ToList();
        DemoSettlement? Near(DemoCellRef cell) => living.OrderBy(s => DemoHexWorld.Distance(new DemoCellRef(s.Column, s.Row), cell)).ThenBy(s => s.Id).FirstOrDefault();
        // 怪-18：玩家的屠龍詔令（聚落欄＝龍巢的格編號）。
        foreach (var d in slayDecrees.Where(d => d.Kind == DemoDecreeKind.SlayDragon))
        {
            var lair = lairs.FirstOrDefault(l => l.CellId == d.SettlementId);
            if (lair is null || moved.Contains(lair.CellId) || !slain.Add(lair.CellId) || Near(lair.Cell) is not { } at)
                continue;
            Add(at.Id, at.Name, DemoSettlementEventKind.DragonSlain, lair.CellId, $"{d.Person}殺死了{lair.Name}，{d.Cause}");
        }
        if (week % DemoWildlife.TempYearWeeks == TempYearWeek)
            for (var i = 0; i < lairs.Count; i++)
            {
                var lair = lairs[i];
                if (moved.Contains(lair.CellId) || slain.Contains(lair.CellId))
                    continue;
                var range = lair.Ancient ? TempAncientRange : TempRange;
                var hunters = living.Where(s => tier(s.Id) >= DemoSettlementTier.Village && DemoHexWorld.Distance(new DemoCellRef(s.Column, s.Row), lair.Cell) <= range)
                    .OrderByDescending(s => residents(s.Id)).ThenBy(s => s.Id).FirstOrDefault();
                if (hunters is null)
                    continue;
                var key = checked((ulong)(week / DemoWildlife.TempYearWeeks) * 256UL + (ulong)i);
                if ((int)(Draw(rng, "-SLAY", key) % 100UL) >= (lair.Ancient ? TempAncientSlayPercent : TempSlayPercent))
                    continue;
                slain.Add(lair.CellId);
                Add(hunters.Id, hunters.Name, DemoSettlementEventKind.DragonSlain, lair.CellId, $"{hunters.Name}的屠龍隊殺死了{lair.Name}");
            }
        return events;
    }

    /// <summary>怪-18：玩家屠龍——離 <paramref name="cell"/> 最近、<see cref="TempPlayerSlayRange"/> 格內的龍巢（沒有＝null）。</summary>
    public static DemoDragonLair? NearestLair(IReadOnlyList<DemoDragonLair> lairs, DemoCellRef cell, int range = TempPlayerSlayRange)
    {
        ArgumentNullException.ThrowIfNull(lairs);
        return lairs.Select(l => (l, Dist: DemoHexWorld.Distance(l.Cell, cell))).Where(x => x.Dist <= range)
            .OrderBy(x => x.Dist).ThenBy(x => x.l.CellId).Select(x => x.l).FirstOrDefault();
    }
}
