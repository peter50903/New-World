using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 疫-1～疫-6：瘟疫（寫回世界）、染疫、醫者。</summary>
public sealed partial class LifeSession
{
    /// <summary>疫-2：所在聚落半年內鬧過瘟疫、還沒被遏止（世界裡的瘟疫，或這一生記下的瘟疫）。</summary>
    public bool PlagueHere => World.PlagueSince(Here) is { } since && World.CommittedWeeks - since < Plague.TempRecentWeeks
        || Character.PlagueSettlement == Here && Character.PlagueDay > 0 && WorldDay - Character.PlagueDay < Plague.TempLocalDays;

    /// <summary>疫-2：附近（<see cref="DemoPlagues.TempReach"/> 格內）有別的聚落在鬧瘟疫。</summary>
    private bool PlagueNear()
    {
        if (World.Sites.Settlements.FirstOrDefault(s => s.Id == Here) is not { } from)
            return false;
        return World.Sites.Settlements.Any(s => s.Id != Here && !s.IsRuin && DemoKnowledge.Distance(World.Map, from, s) <= DemoPlagues.TempReach
            && World.PlagueSince(s.Id) is { } since && World.CommittedWeeks - since < Plague.TempRecentWeeks);
    }

    /// <summary>疫-2：條件「瘟疫」的值。</summary>
    private string PlagueText => PlagueHere ? "此地" : PlagueNear() ? "附近" : "無";

    /// <summary>疫-1、疫-3：瘟疫爆發、散播、遏止，染疫與治好。</summary>
    private void ApplyPlague(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "瘟疫爆發":
                if (PlagueHere)
                    break;
                c.PlagueSettlement = Here;
                c.PlagueDay = WorldDay;
                c.Biography.Add($"{Age} 歲：{HereName}爆發了瘟疫。");
                result.Add($"{LifeText.Mark("地點", HereName)}爆發了瘟疫。");
                if (!FrozenWorld)
                    World.IssueDecree(DemoDecreeKind.Outbreak, Here, $"{HereName}爆發了瘟疫");
                break;
            case "散播瘟疫":
            {
                // 疫-5：人為散播——最近的另一個聚落（別國的優先）爆發瘟疫。
                var realm = Places.RealmOf(World, Here);
                var from = World.Sites.Settlements.FirstOrDefault(s => s.Id == Here);
                var target = World.Sites.Settlements.Where(s => s.Id != Here && Places.Living(World, s.Id))
                    .OrderBy(s => Places.RealmOf(World, s.Id) == realm ? 1 : 0)
                    .ThenBy(s => from is null ? 0 : DemoKnowledge.Distance(World.Map, from, s)).ThenBy(s => s.Id).FirstOrDefault();
                if (target is null)
                {
                    result.Add("附近沒有可以下手的地方。");
                    break;
                }
                Tally("散播瘟疫");
                c.Biography.Add($"{Age} 歲：在{target.Name}散播了瘟疫。");
                result.Add($"不久，{LifeText.Mark("地點", target.Name)}傳出了瘟疫的消息。");
                if (!FrozenWorld && !World.PlagueAt(target.Id))
                    World.IssueDecree(DemoDecreeKind.Outbreak, target.Id, $"{target.Name}爆發了瘟疫");
                break;
            }
            case "遏止瘟疫":
                if (!PlagueHere)
                {
                    result.Add("這裡沒有瘟疫。");
                    break;
                }
                Tally("遏止瘟疫");
                c.PlagueDay = 0;
                c.Biography.Add($"{Age} 歲：遏止了{HereName}的瘟疫。");
                result.Add($"{LifeText.Mark("地點", HereName)}的瘟疫到此為止了。");
                if (!FrozenWorld && World.PlagueAt(Here))
                    World.IssueDecree(DemoDecreeKind.PlagueEnd, Here, $"{c.Name}遏止了{HereName}的瘟疫");
                break;
            case "染疫":
                if (!c.Flags.Add("染疫"))
                    break;
                c.Biography.Add($"{Age} 歲：染上了瘟疫。");
                result.Add("你染上了瘟疫。");
                break;
            case "治好瘟疫":
                if (!c.Flags.Remove("染疫"))
                    break;
                Tally("撐過瘟疫");
                c.Biography.Add($"{Age} 歲：治好了瘟疫。");
                result.Add("你的瘟疫治好了。");
                break;
        }
    }

    /// <summary>疫-3：染疫的人每段耗健康、有機會撐過去（可能留下病根），同住的家人可能被傳染；疫-4：醫者每段有機會治好一個病人。</summary>
    private void PlagueTick(List<string> result)
    {
        var c = Character;
        if (!c.Alive)
            return;
        if (c.Flags.Contains("染疫"))
        {
            foreach (var spouse in c.People.Where(p => p.Alive && p.Kin == "配偶").ToList())
                if (Next(100) < Plague.TempFamilyPercent)
                    PersonDies(spouse, "死於瘟疫", result);
            if (LivingChildren.Any(k => AgeOf(k) < AdultYears) && Next(100) < Plague.TempFamilyPercent && LoseChild() is { } lost)
                result.Add($"{lost.Name}也染上了瘟疫，沒能熬過去。");
            Hurt(Plague.TempSickHealth, "死於瘟疫", result);
            if (!c.Alive)
            {
                result.Add("你的燒一直沒有退。瘟疫一天比一天重，你再也沒能下床。"); // 疫-3：病死要交代
                return;
            }
            if (Next(100) < Plague.TempRecoverPercent)
            {
                c.Flags.Remove("染疫");
                Tally("撐過瘟疫");
                c.Biography.Add($"{Age} 歲：撐過了瘟疫。");
                result.Add("你撐過了瘟疫。");
                if (Next(100) < Plague.TempScarPercent)
                    Apply(new LifeEffect("殘疾", Plague.Scar, 0), result);
            }
        }
        if (c.Flags.Contains("醫者") && Next(100) < Plague.TempHealPercent)
        {
            Tally("救治");
            SideIncome(Plague.TempHealGold);
        }
    }

    /// <summary>疫-3、疫-4：角色窗【瘟疫與醫者】（沒染疫、不是醫者＝空）。</summary>
    public IEnumerable<string> PlagueLines()
    {
        var c = Character;
        if (c.Flags.Contains("染疫"))
            yield return $"染上了瘟疫（每半年健康 −{Plague.TempSickHealth}）";
        var cured = c.Counters.GetValueOrDefault("救治");
        if (c.Flags.Contains("醫者") || cured > 0)
            yield return $"醫者・{(c.Titles.Contains("神醫") ? "神醫" : Plague.RankOf(cured))}（救治 {cured}）";
    }
}
