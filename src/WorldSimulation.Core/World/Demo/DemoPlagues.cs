using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;

namespace WorldSimulation.Core.World.Demo;

/// <summary>
/// New-World 疫-1【TEMP 規則】瘟疫（使用者 2026-12-17：大瘟疫寫回世界——一個聚落死一批人，傳到鄰近的聚落，史書記下；隔離、燒城、治好都會改變它）。
/// <list type="bullet">
/// <item>瘟疫只從玩家的「瘟疫爆發」詔令開始（世界自己不會憑空起瘟疫，不改動既有的歷史）。</item>
/// <item>瘟疫到了一個聚落：那一週死 <see cref="TempDeathPercent"/>% 的人（至少 1 人；與天災同一欄週帳）。</item>
/// <item>之後 <see cref="TempWeeks"/> 週內，每週有 <see cref="TempSpreadPercent"/>% 傳到 <see cref="TempReach"/> 格內最近、沒有在鬧、也沒有免疫的聚落；
///   鬧過的聚落 <see cref="TempImmuneWeeks"/> 週內不會再染上。</item>
/// <item>玩家的「遏止瘟疫」詔令（隔離、治好、燒城）：那個聚落的瘟疫到此為止，不再往外傳。</item>
/// </list>
/// 由事件推得、不另存（讀檔照事件重算）。
/// </summary>
public static class DemoPlagues
{
    private const string Namespace = "TEMP-PLAGUE-v1";

    /// <summary>【TEMP】疫-1：染上那週死多少人（%）；鬧幾週；每週傳出去的機會（%）；傳多遠（格）；鬧過之後幾週內不會再染上（10 年）。</summary>
    public const int TempDeathPercent = 12, TempWeeks = 12, TempSpreadPercent = 5, TempReach = 8, TempImmuneWeeks = 520;

    /// <summary>這兩種事件和瘟疫有關（推得狀態時要餵入）。</summary>
    public static bool IsPlagueEvent(DemoSettlementEventKind kind) => kind is DemoSettlementEventKind.Plague or DemoSettlementEventKind.PlagueEnded;

    /// <summary>由事件推得的瘟疫：每個聚落最近一次染上的週、最近一次被遏止的週。</summary>
    public sealed class Fold
    {
        private readonly Dictionary<int, int> _struck = new(), _stopped = new();

        /// <summary>餵入一筆事件（依序，由舊到新）。</summary>
        public void Apply(DemoSettlementEvent e)
        {
            ArgumentNullException.ThrowIfNull(e);
            if (e.Kind == DemoSettlementEventKind.Plague)
                _struck[e.SettlementId] = e.Week;
            else if (e.Kind == DemoSettlementEventKind.PlagueEnded)
                _stopped[e.SettlementId] = e.Week;
        }

        /// <summary>這個聚落在第 <paramref name="week"/> 週還在鬧瘟疫（會往外傳）。</summary>
        public bool Active(int settlementId, int week)
            => _struck.TryGetValue(settlementId, out var since) && week >= since && week - since < TempWeeks
                && !(_stopped.TryGetValue(settlementId, out var stop) && stop >= since);

        /// <summary>這個聚落在第 <paramref name="week"/> 週還不會再染上（鬧過不久）。</summary>
        public bool Immune(int settlementId, int week)
            => _struck.TryGetValue(settlementId, out var since) && week - since < TempImmuneWeeks;

        /// <summary>這個聚落最近一次染上的週（之後被遏止、或從沒染過＝null）。</summary>
        public int? Since(int settlementId)
            => _struck.TryGetValue(settlementId, out var since) && !(_stopped.TryGetValue(settlementId, out var stop) && stop >= since) ? since : null;

        /// <summary>第 <paramref name="week"/> 週還在鬧瘟疫的聚落（依編號）。</summary>
        public IReadOnlyList<int> ActiveAt(int week) => _struck.Keys.Where(id => Active(id, week)).Order().ToList();
    }

    /// <summary>本週的瘟疫：玩家的「瘟疫爆發」詔令，以及上週還在鬧的聚落傳出去的（打在聚落上，與天災同一欄週帳）。</summary>
    public static IReadOnlyDictionary<int, DemoDisasterStrike> Strikes(int week, DemoWorldSites sites, Func<int, long> residents, Fold fold,
        IEnumerable<DemoDecree> decrees, IReadOnlySet<int> taken, RngRegistry rng)
    {
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(residents);
        ArgumentNullException.ThrowIfNull(fold);
        ArgumentNullException.ThrowIfNull(decrees);
        ArgumentNullException.ThrowIfNull(taken);
        var strikes = new Dictionary<int, DemoDisasterStrike>();
        var outbreaks = decrees.Where(d => d.Week == week && d.Kind == DemoDecreeKind.Outbreak).ToList();
        var active = fold.ActiveAt(week - 1);
        if (outbreaks.Count == 0 && active.Count == 0)
            return strikes;
        var living = sites.Settlements.Where(s => !s.IsRuin && residents(s.Id) > 0).OrderBy(s => s.Id).ToList();
        bool Open(DemoSettlement s) => !taken.Contains(s.Id) && !strikes.ContainsKey(s.Id) && !fold.Immune(s.Id, week);
        DemoDisasterStrike Hit(DemoSettlement s, string cause)
            => new(s.Id, DemoSettlementEventKind.Plague, Math.Max(1L, residents(s.Id) * TempDeathPercent / 100), cause);
        foreach (var d in outbreaks)
            if (living.FirstOrDefault(s => s.Id == d.SettlementId) is { } at && Open(at))
                strikes[at.Id] = Hit(at, d.Cause);
        foreach (var id in active)
        {
            if (living.FirstOrDefault(s => s.Id == id) is not { } from || (int)(Draw(rng, week, id) % 100UL) >= TempSpreadPercent)
                continue;
            var here = new DemoCellRef(from.Column, from.Row);
            var to = living.Where(s => s.Id != id && Open(s) && !fold.Active(s.Id, week - 1))
                .Select(s => (Site: s, Distance: DemoHexWorld.Distance(here, new DemoCellRef(s.Column, s.Row))))
                .Where(x => x.Distance <= TempReach).OrderBy(x => x.Distance).ThenBy(x => x.Site.Id).Select(x => x.Site).FirstOrDefault();
            if (to is not null)
                strikes[to.Id] = Hit(to, $"瘟疫從{from.Name}傳到了{to.Name}");
        }
        return strikes;
    }

    private static ulong Draw(RngRegistry rng, int week, int settlementId)
        => EntityLocalRandom.Create(rng, EntityId.From(checked((ulong)settlementId + 1UL)), RngStreams.Event, Namespace).GetUInt64(checked((ulong)week));
}
