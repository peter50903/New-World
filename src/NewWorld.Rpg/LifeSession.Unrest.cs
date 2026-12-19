using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 怨-2～怨-4：民怨之後——條件「民怨」、效果「安撫」「鎮壓」「起義:換主|獨立」。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】怨-2：這一生記下的民怨持續幾天（怨-7：平了之後世界自己的民怨也這麼久不再算）；怨-7：苛徵滿幾週，國內聚落才有民怨。</summary>
    public const int TempUnrestDays = 365, TempHarshTaxWeeks = 26;

    /// <summary>怨-7：安撫、鎮壓、起義過的聚落，到哪一天以前不再算世界自己產生的民怨。</summary>
    private readonly Dictionary<int, int> _calmedUntil = new();

    private (int Day, int Week, int Version)? _unrestCacheKey;
    private List<UnrestMark>? _unrestCache;
    private int _unrestVersion;

    /// <summary>怨-4：起義寫回世界時，詔令記的「是誰做的」。</summary>
    public const string UprisingPeople = "起義的百姓";

    /// <summary>怨-2：這一生記下的民怨（起事的地方、寫回世界時扣忠誠的聚落、到哪一天為止）。</summary>
    private readonly List<UnrestMark> _unrest = new();

    internal sealed record UnrestMark(int Place, int Target, int Until);

    /// <summary>局-3 之後：記下這一生的民怨（凍結的世界也記）。</summary>
    private void NoteUnrest(int target)
    {
        _unrest.Add(new UnrestMark(Here, target == 0 ? Here : target, _days + TempUnrestDays * Race.HalfYearsPerPeriod));
        _unrestVersion++;
    }

    /// <summary>怨-7：這一段的世界記號裡有家鄉饑荒、家鄉被征服——此地有了民怨（只當局勢，不寫回世界）。</summary>
    private void NoteNaturalUnrest()
    {
        if (!_worldFlags.Contains("家鄉饑荒") && !_worldFlags.Contains("家鄉被征服") || Calmed(Here))
            return;
        _unrest.RemoveAll(m => m.Place == Here && m.Target == Here);
        _unrest.Add(new UnrestMark(Here, Here, _days + TempUnrestDays * Race.HalfYearsPerPeriod));
        _unrestVersion++;
    }

    private bool Calmed(int place) => _calmedUntil.TryGetValue(place, out var until) && until > _days;

    private void Calm(int place)
    {
        _calmedUntil[place] = _days + TempUnrestDays * Race.HalfYearsPerPeriod;
        _unrestVersion++;
    }

    /// <summary>怨-7：國度的國策「賦稅＝苛徵」已經施行幾週（不是苛徵＝null）。</summary>
    private int? HarshTaxWeeks(int top)
    {
        var realms = World.Realms();
        var seat = realms.Seat(top);
        var log = World.Decrees;
        for (var i = log.Count - 1; i >= 0; i--)
        {
            var d = log[i];
            if (d.Kind == DemoDecreeKind.Policy && (d.SettlementId == seat || d.SettlementId == top) && DemoPolicies.Parse(d.Policy) is { } p && p.Key == DemoPolicies.Tax)
                return p.Value == "苛徵" ? World.CommittedWeeks - d.Week : null;
        }
        return null;
    }

    /// <summary>
    /// 怨-2：還沒平息的民怨——這一生記下的，加上會動的世界裡一年內的詔令「民怨」（之後沒有被安撫、鎮壓、廢黜）。
    /// 世界詔令沒有起事地點，起事的地方就當作扣忠誠的那個聚落。
    /// </summary>
    private List<UnrestMark> ActiveUnrest()
    {
        var key = (_days, World.CommittedWeeks, _unrestVersion);
        if (_unrestCache is not null && _unrestCacheKey == key)
            return _unrestCache;
        _unrestCache = ComputeUnrest();
        _unrestCacheKey = key;
        return _unrestCache;
    }

    private List<UnrestMark> ComputeUnrest()
    {
        var active = _unrest.Where(m => m.Until > _days).ToList();
        void Natural(int place)
        {
            if (!Calmed(place) && !active.Any(m => m.Place == place))
                active.Add(new UnrestMark(place, place, _days + 1));
        }
        // 怨-7：世界自己產生的民怨——此地鬧瘟疫、國度苛徵（只當局勢，不扣忠誠）。
        var realm = Places.RealmOf(World, Here);
        if (PlagueHere)
            Natural(Here);
        if (HarshTaxWeeks(realm) >= TempHarshTaxWeeks)
            Natural(Here);
        if (FrozenWorld)
            return active;
        // 怨-7：會動的世界裡，國內鄰近（TempNearbyCells 格內）的聚落一年內鬧饑荒、被征服或占領，或正在鬧瘟疫。
        var since = World.CommittedWeeks - DemoDecree.TempLongWeeks;
        var sites = World.Sites;
        var home = sites.SettlementById(Here);
        bool Near(DemoSettlement s) => home is not null && Math.Max(Math.Abs(s.Column - home.Column), Math.Abs(s.Row - home.Row)) <= TempNearbyCells;
        foreach (var report in World.WeekReports())
        {
            if (report.Week <= since)
                continue;
            foreach (var e in report.Events)
                if (e.Kind is DemoSettlementEventKind.Hunger or DemoSettlementEventKind.Conquered or DemoSettlementEventKind.Occupied
                    && sites.SettlementById(e.SettlementId) is { IsRuin: false } place && Near(place) && Places.RealmOf(World, e.SettlementId) == realm)
                    Natural(e.SettlementId);
        }
        foreach (var s in sites.Settlements)
            if (!s.IsRuin && Near(s) && World.PlagueSince(s.Id) is { } began && World.CommittedWeeks - began < Plague.TempRecentWeeks && Places.RealmOf(World, s.Id) == realm)
                Natural(s.Id);
        var log = World.Decrees;
        var week = World.CommittedWeeks;
        for (var i = 0; i < log.Count; i++)
        {
            var d = log[i];
            if (d.Kind != DemoDecreeKind.Unrest || week - d.Week >= DemoDecree.TempLongWeeks || active.Any(m => m.Target == d.SettlementId) || Calmed(d.SettlementId))
                continue;
            var calmed = false;
            for (var j = i + 1; j < log.Count && !calmed; j++)
                calmed = log[j].SettlementId == d.SettlementId && DemoDecree.Calms(log[j].Kind);
            if (!calmed)
                active.Add(new UnrestMark(d.SettlementId, d.SettlementId, _days + 1));
        }
        return active;
    }

    /// <summary>怨-2：民怨的範圍——「此地」「國內」（此地以外）或「無」。</summary>
    private string UnrestScope()
    {
        var active = ActiveUnrest();
        if (active.Any(m => m.Place == Here || m.Target == Here))
            return "此地";
        var realm = Places.RealmOf(World, Here);
        return active.Any(m => Places.RealmOf(World, m.Place) == realm || Places.RealmOf(World, m.Target) == realm) ? "國內" : "無";
    }

    /// <summary>怨-2：民怨=此地｜國內｜無；國內包含此地。可用 | 列多個、可用 !=。</summary>
    private bool HoldsUnrest(LifeCondition condition)
    {
        var scope = UnrestScope();
        var any = condition.Value.Split('|').Any(v => v == scope || v == "國內" && scope == "此地");
        return condition.Op == "=" ? any : !any;
    }

    /// <summary>怨-3：安撫、鎮壓——此地有民怨就是此地，否則國內最近的一樁民怨。</summary>
    private void ApplyCalm(string how, List<string> result)
    {
        var c = Character;
        var active = ActiveUnrest();
        var realm = Places.RealmOf(World, Here);
        var mark = active.LastOrDefault(m => m.Place == Here || m.Target == Here)
            ?? active.LastOrDefault(m => Places.RealmOf(World, m.Place) == realm || Places.RealmOf(World, m.Target) == realm);
        if (mark is null)
        {
            result.Add(how == "安撫" ? "百姓本來就沒什麼怨言。" : "沒有什麼亂子需要鎮壓。");
            return;
        }
        _unrest.RemoveAll(m => m.Place == mark.Place || m.Target == mark.Target);
        Calm(mark.Place); // 怨-7
        Calm(mark.Target);
        var place = Places.NameOf(World, mark.Place);
        c.Biography.Add(how == "安撫" ? $"{Age} 歲：安撫了{place}的民怨。" : $"{Age} 歲：鎮壓了{place}的民怨。");
        result.Add(how == "安撫"
            ? $"{LifeText.Mark("地點", place)}的民怨平息了。"
            : $"{LifeText.Mark("地點", place)}的騷動被壓了下去，沒有人再敢公開抱怨。");
        if (!FrozenWorld)
            World.IssueDecree(how == "安撫" ? DemoDecreeKind.Appease : DemoDecreeKind.Suppress, mark.Target,
                how == "安撫" ? $"{place}的民怨平息" : $"{place}的民怨遭到鎮壓", c.Name, c.Sex);
    }

    /// <summary>怨-4：起義成功寫回世界——換主（照繼承法另立）或獨立（沒有上級就換主）。</summary>
    private void ApplyUprising(string how, List<string> result)
    {
        var c = Character;
        var liege = World.Realms().Liege;
        var independence = how == "獨立" && liege.TryGetValue(Here, out var up) && up != Here;
        var lord = independence ? Places.NameOf(World, liege[Here]) : "";
        _unrest.RemoveAll(m => m.Place == Here || m.Target == Here);
        Calm(Here); // 怨-7
        c.Biography.Add(independence ? $"{Age} 歲：{HereName}的百姓起義，脫離了{lord}。" : $"{Age} 歲：{HereName}的百姓起義，趕走了領主。");
        result.Add(independence
            ? $"{LifeText.Mark("地點", HereName)}的百姓趕走了{LifeText.Mark("地點", lord)}派來的人，從此不再聽命於它。"
            : $"{LifeText.Mark("地點", HereName)}的領主被百姓趕下台，城裡另立了新的主人。");
        if (FrozenWorld)
            return;
        if (independence)
            World.IssueDecree(DemoDecreeKind.Independence, Here, $"{HereName}的百姓起義，脫離了{lord}", UprisingPeople);
        else
            World.IssueDecree(DemoDecreeKind.Depose, Here, $"{HereName}的百姓起義，趕走了領主", UprisingPeople);
    }

    /// <summary>怨-6：自動試玩記錄成年後每段的民怨範圍（此地、國內、無）。</summary>
    public Action<string>? OnUnrest { get; set; }

    /// <summary>測試用：目前的民怨範圍。</summary>
    internal string UnrestScopeForTest() => UnrestScope();
}
