using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 怨-2～怨-4：民怨之後——條件「民怨」、效果「安撫」「鎮壓」「起義:換主|獨立」。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】怨-2：這一生記下的民怨持續幾天。</summary>
    public const int TempUnrestDays = 365;

    /// <summary>怨-4：起義寫回世界時，詔令記的「是誰做的」。</summary>
    public const string UprisingPeople = "起義的百姓";

    /// <summary>怨-2：這一生記下的民怨（起事的地方、寫回世界時扣忠誠的聚落、到哪一天為止）。</summary>
    private readonly List<UnrestMark> _unrest = new();

    internal sealed record UnrestMark(int Place, int Target, int Until);

    /// <summary>局-3 之後：記下這一生的民怨（凍結的世界也記）。</summary>
    private void NoteUnrest(int target)
        => _unrest.Add(new UnrestMark(Here, target == 0 ? Here : target, _days + TempUnrestDays * Race.HalfYearsPerPeriod));

    /// <summary>
    /// 怨-2：還沒平息的民怨——這一生記下的，加上會動的世界裡一年內的詔令「民怨」（之後沒有被安撫、鎮壓、廢黜）。
    /// 世界詔令沒有起事地點，起事的地方就當作扣忠誠的那個聚落。
    /// </summary>
    private List<UnrestMark> ActiveUnrest()
    {
        var active = _unrest.Where(m => m.Until > _days).ToList();
        if (FrozenWorld)
            return active;
        var log = World.Decrees;
        var week = World.CommittedWeeks;
        for (var i = 0; i < log.Count; i++)
        {
            var d = log[i];
            if (d.Kind != DemoDecreeKind.Unrest || week - d.Week >= DemoDecree.TempLongWeeks || active.Any(m => m.Target == d.SettlementId))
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

    /// <summary>測試用：目前的民怨範圍。</summary>
    internal string UnrestScopeForTest() => UnrestScope();
}
