using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 謀-1～謀-4：宮廷、有進度的陰謀（毒殺、挑撥、扶植傀儡寫回世界）、被下毒。</summary>
public sealed partial class LifeSession
{
    /// <summary>謀-2：所在國度的王座所在。</summary>
    private int ThroneHere => World.Realms().Seat(Places.RealmOf(World, Here));

    /// <summary>某個聚落現在的領袖（沒有＝null）。</summary>
    private DemoRepresentative? LeaderOf(int settlementId)
        => World.RepresentativesOf(settlementId).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id).FirstOrDefault();

    /// <summary>謀-2：毒殺配偶、繼承人的對象（活著的配偶；最年長的成年子女）。</summary>
    private Person? SpouseToPoison => Character.People.Where(p => p.Alive && p.Kin == "配偶").OrderBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault();

    private ChildInfo? HeirToPoison => LivingChildren.FirstOrDefault(k => AgeOf(k) >= AdultYears);

    /// <summary>謀-1～謀-3：進宮、離開宮廷、密謀、拉攏同謀、放棄陰謀、動手、陰謀敗露、中毒。</summary>
    private void ApplyCourt(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "進宮":
            {
                var place = Places.NameOf(World, ThroneHere);
                c.Court = effect.Target;
                c.Biography.Add($"{Age} 歲：進了{place}的宮廷，當{effect.Target}。");
                result.Add($"你進了{LifeText.Mark("地點", place)}的宮廷，當{effect.Target}。");
                break;
            }
            case "離開宮廷":
                if (c.Court.Length == 0)
                    break;
                c.Court = "";
                result.Add("你離開了宮廷。");
                break;
            case "密謀":
                Plot(effect.Target, result);
                break;
            case "拉攏同謀":
                if (c.Scheme.Length == 0)
                    break;
                Tally("同謀");
                result.Add("又多了一個人知道你的計畫。");
                break;
            case "放棄陰謀":
                if (c.Scheme.Length > 0)
                {
                    result.Add("你把計畫燒了，當作什麼都沒發生過。");
                    EndScheme();
                }
                break;
            case "動手":
                Strike(result);
                break;
            case "陰謀敗露":
                if (c.Scheme.Length == 0)
                    break;
                c.Biography.Add($"{Age} 歲：{c.Scheme}的陰謀敗露了。");
                result.Add("你的陰謀敗露了。");
                EndScheme();
                c.Flags.Add("陰謀敗露");
                break;
            case "中毒":
                result.Add("你喝下的東西裡有毒。");
                Hurt(Court.TempPoisonHealth, "中毒身亡", result);
                break;
        }
    }

    private void EndScheme()
    {
        var c = Character;
        c.Scheme = "";
        c.SchemeSeat = 0;
        c.SchemeVictim = "";
        c.Counters.Remove("陰謀進度");
        c.Counters.Remove("同謀");
        c.Flags.Remove("陰謀就緒");
    }

    /// <summary>謀-2：開始一樁陰謀（記下目標所在與對象）。</summary>
    private void Plot(string target, List<string> result)
    {
        var c = Character;
        if (c.Scheme.Length > 0)
        {
            result.Add("你手上已經有一樁陰謀了。");
            return;
        }
        var seat = target == "毒殺領主" ? Here : ThroneHere;
        var victim = target switch
        {
            "毒殺國君" or "毒殺領主" or "扶植傀儡" => LeaderOf(seat)?.Name,
            "毒殺王后" => "王后",
            "毒殺王儲" => "王儲",
            "挑撥叛變" => World.VassalLoyalties(Places.RealmOf(World, Here)).FirstOrDefault() is var worst && worst.Id != 0 ? Places.NameOf(World, worst.Id) : null,
            "毒殺配偶" => SpouseToPoison?.Name,
            "毒殺繼承人" => HeirToPoison?.Name,
            _ => null,
        };
        if (victim is null || victim == c.Name || target is "毒殺國君" or "毒殺王后" or "毒殺王儲" or "扶植傀儡" && RealmTop is not null)
        {
            result.Add("你找不到可以下手的對象。");
            return;
        }
        c.Scheme = target;
        c.SchemeSeat = seat;
        c.SchemeVictim = victim;
        c.Counters["陰謀進度"] = 0;
        c.Counters["同謀"] = 0;
        c.Biography.Add($"{Age} 歲：開始密謀{target}。");
        result.Add(target.EndsWith(victim) ? $"你開始暗中籌劃——{target}。" : $"你開始暗中籌劃——{target}（{victim}）。");
    }

    /// <summary>謀-3：照陰謀的目標下手（寫回世界的六種，以及只在這一生的毒殺配偶、繼承人）。</summary>
    private void Strike(List<string> result)
    {
        var c = Character;
        var target = c.Scheme;
        if (target.Length == 0)
            return;
        var seat = c.SchemeSeat;
        var place = Places.NameOf(World, seat);
        var victim = c.SchemeVictim;
        var live = !FrozenWorld && Places.Living(World, seat);
        EndScheme();
        switch (target)
        {
            case "毒殺國君" or "毒殺領主":
            {
                if (LeaderOf(seat) is not { } leader || leader.Name != victim)
                {
                    result.Add($"{victim}已經不在那個位子上了。");
                    return;
                }
                if (target == "毒殺國君")
                    Tally("弒君");
                result.Add($"{LifeText.Mark("地點", place)}的{(target == "毒殺國君" ? "國君" : "領主")}{LifeText.Mark("人物", victim)}中毒身亡。");
                if (live)
                    World.IssueDecree(DemoDecreeKind.Poison, seat, $"{place}的{victim}中毒身亡", c.Name, c.Sex);
                break;
            }
            case "毒殺王后" or "毒殺王儲":
                result.Add($"{LifeText.Mark("地點", place)}的{victim}中毒身亡。");
                if (live)
                    World.IssueDecree(target == "毒殺王后" ? DemoDecreeKind.PoisonConsort : DemoDecreeKind.PoisonHeir, seat, $"{place}的{victim}中毒身亡", c.Name, c.Sex);
                break;
            case "挑撥叛變":
            {
                var vassal = World.Sites.Settlements.FirstOrDefault(s => s.Name == victim && Places.RealmOf(World, s.Id) == Places.RealmOf(World, seat));
                if (vassal is null)
                {
                    result.Add($"{victim}已經不屬於這個國度了。");
                    return;
                }
                result.Add($"{LifeText.Mark("地點", victim)}的領主開始相信，國王容不下他了。");
                if (live)
                    World.IssueDecree(DemoDecreeKind.Incite, vassal.Id, $"有人在{victim}的領主耳邊挑撥離間", c.Name, c.Sex);
                break;
            }
            case "扶植傀儡":
            {
                if (LeaderOf(seat) is not { } king)
                {
                    result.Add("那裡沒有可以逼退的國君。");
                    return;
                }
                var sex = Next(2) == 0 ? DemoTempSex.Male : DemoTempSex.Female;
                var puppet = RandomName(sex);
                Tally("扶植傀儡");
                c.Flags.Add("幕後掌權");
                result.Add($"{LifeText.Mark("人物", king.Name)}被迫讓位。新登基的{LifeText.Mark("人物", puppet)}，凡事都要先問過你。");
                if (live)
                    World.IssueDecree(DemoDecreeKind.Puppet, seat, $"{place}的{king.Name}被迫讓位給{puppet}", puppet, sex,
                        DemoCohortDemography.YearOfDay(Math.Max(0, WorldDay - 25 * DemoSettlementHistory.DaysPerYear)));
                break;
            }
            case "毒殺配偶":
                if (c.People.FirstOrDefault(p => p.Alive && p.Name == victim) is not { } spouse)
                {
                    result.Add($"{victim}已經不在了。");
                    return;
                }
                PersonDies(spouse, "中毒身亡", result);
                break;
            case "毒殺繼承人":
                if (LivingChildren.FirstOrDefault(k => k.Name == victim) is not { } child)
                {
                    result.Add($"{victim}已經不在了。");
                    return;
                }
                child.Alive = false;
                c.Biography.Add($"{Age} 歲：{child.Name}中毒身亡。");
                result.Add($"{LifeText.Mark("人物", child.Name)}中毒身亡。");
                break;
        }
        if (Court.IsPoison(target))
            Tally("毒殺");
        c.Biography.Add($"{Age} 歲：{target}得手（{victim}）。");
    }

    /// <summary>謀-2：陰謀每段的進度與走漏；謀-4：有權有勢的人被盯上。</summary>
    private void CourtTick(List<string> result)
    {
        var c = Character;
        if (!c.Alive)
            return;
        if (c.Scheme.Length > 0)
        {
            var accomplices = c.Counters.GetValueOrDefault("同謀");
            if (Next(100) < Court.TempLeakPercent + Court.TempLeakPerAccomplice * accomplices)
            {
                c.Biography.Add($"{Age} 歲：{c.Scheme}的陰謀走漏了風聲。");
                result.Add("你的陰謀走漏了風聲。");
                EndScheme();
                c.Flags.Add("陰謀敗露");
            }
            else
            {
                Tally("陰謀進度", 1 + accomplices / 2);
                if (c.Counters.GetValueOrDefault("陰謀進度") >= Court.TempReady && c.Flags.Add("陰謀就緒"))
                    result.Add("一切都準備好了，只等你一聲令下。");
            }
        }
        var mighty = RealmTop is not null || SocialRank.Peerage.Contains(c.Rank) || c.Rank == "王族";
        if (mighty && !c.Flags.Contains("有人要毒你"))
        {
            var chance = c.Followers.Contains(Court.Taster) ? Court.TempTargetedPercent / 2 : Court.TempTargetedPercent;
            if (Next(100) < chance)
            {
                c.Flags.Add("有人要毒你");
                result.Add("你隱約覺得，有人想要你的命。");
            }
        }
    }

    /// <summary>謀-1、謀-2：角色窗【宮廷】（不在宮廷、沒有陰謀＝空）。</summary>
    public IEnumerable<string> CourtLines()
    {
        var c = Character;
        if (c.Court.Length > 0)
            yield return $"{Places.NameOf(World, ThroneHere)}的宮廷・{c.Court}";
        if (c.Scheme.Length > 0)
            yield return $"陰謀：{c.Scheme}（{c.SchemeVictim}）進度 {c.Counters.GetValueOrDefault("陰謀進度")}／{Court.TempReady}、同謀 {c.Counters.GetValueOrDefault("同謀")}";
        if (c.Flags.Contains("幕後掌權"))
            yield return "你在幕後掌權";
    }

    internal void CourtTickForTest() => CourtTick(new List<string>());
}
