using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 承-20：尋找伴侶——邂逅更常出現、保底說親。</summary>
public sealed partial class LifeSession
{
    /// <summary>承-20：會尋找伴侶的人生重心。</summary>
    public const string FamilyFocus = "經營人脈與家庭";

    /// <summary>【TEMP】承-20：邂逅事件的權重加幾倍；找了幾年還沒遇到就保底說親。</summary>
    public const int TempCourtBoost = 4, TempMatchYears = 3;

    /// <summary>承-20：開始找伴侶、或上一次遇到邂逅與說親事件的日子（還沒有＝-1）。</summary>
    private int _lastCourtDay = -1;

    /// <summary>承-20：成年、單身、人生重心是經營人脈與家庭——正在找伴侶。</summary>
    internal bool Searching => _focus == FamilyFocus && Age >= AdultYears && !Character.Flags.Contains("已婚");

    private bool HasLover => Character.People.Any(p => p.Alive && p.Relation == "戀人");

    /// <summary>承-20：這個事件會不會帶來戀人、婚約或婚姻（已經有戀人時只算會成婚的）。</summary>
    internal bool Courts(LifeEvent e)
    {
        var lover = HasLover;
        // 承-21：已經有戀人時，只算「和這位戀人成婚」的事件。
        if (lover)
            return e.Conditions.Any(c => c.Key == "關係" && c.Value == "戀人") && e.Options.SelectMany(o => o.Success).Any(x => x.Key == "成婚");
        return e.Options.SelectMany(o => o.Success).Any(x => x.Key is "成婚" or "配偶"
            || x.Key == "標記" && (x.Target == "已婚" || !lover && x.Target == "有婚約")
            || !lover && x.Key == "結識" && x.Target.StartsWith("戀人", StringComparison.Ordinal));
    }

    /// <summary>承-20：找了 3 年還沒遇到邂逅，這一段保底排一個（先找重心是經營人脈與家庭的）。</summary>
    private LifeEvent? MatchDue(IReadOnlyList<LifeEvent> possible)
    {
        if (!Searching)
            return null;
        var since = _lastCourtDay >= 0 ? _lastCourtDay : _focusSinceDay;
        if (_days - since < TempMatchYears * DemoSettlementHistory.DaysPerYear * Race.HalfYearsPerPeriod)
            return null;
        var pool = possible.Where(e => Courts(e) && !_pending.Contains(e)).ToList();
        var family = pool.Where(e => e.Focus == FamilyFocus).ToList();
        return family.Count > 0 ? Weighted(family) : pool.Count > 0 ? Weighted(pool) : null;
    }

    /// <summary>承-20：記下遇到邂逅的日子。</summary>
    private void NoteCourtship(LifeEvent e)
    {
        if (Searching && Courts(e))
            _lastCourtDay = _days;
    }
}
