using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 海-1～海-7：港口、船、劫掠（寫回世界）、私掠許可、討伐海怪（寫回世界）。</summary>
public sealed partial class LifeSession
{
    /// <summary>海-1：所在聚落靠海或出得了海（看得到海的地方就找得到船）。</summary>
    public bool CanSailHere => World.CanSail(Here) || Places.Coastal(World, Here);

    /// <summary>海-6：私掠許可還有效（發許可的統治者沒換人）。</summary>
    private bool MarqueValid => Character.Marque is { } m && Places.RulerOf(World, m.Realm) == m.Ruler;

    /// <summary>海-6：私掠許可是所在國度發的。</summary>
    public bool MarqueHere => MarqueValid && Character.Marque!.Realm == Places.RealmOf(World, Here);

    /// <summary>海-6：條件「私掠」的值。</summary>
    private string MarqueText => MarqueHere ? "本國" : MarqueValid ? "他國" : "無";

    /// <summary>海-7：從所在港口出發、被海怪擋住的最短航線（沒有＝null）。</summary>
    private DemoSeaLane? BlockedLane()
        => World.SeaLanes().Where(l => l.Blocked && (l.From == Here || l.To == Here)).OrderBy(l => l.Length).ThenBy(l => l.BlockedBy).FirstOrDefault();

    /// <summary>海-2、海-5、海-6、海-7：船、劫掠、私掠許可、招安、討伐海怪的效果。</summary>
    private void ApplySea(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "船":
            {
                if (c.Ship == effect.Target)
                    break;
                var old = c.Ship;
                c.Ship = effect.Target;
                c.Biography.Add(old.Length == 0 ? $"{Age} 歲：有了自己的船——{effect.Target}。" : $"{Age} 歲：把{old}換成了{effect.Target}。");
                result.Add(old.Length == 0 ? $"你有了自己的船：{LifeText.Mark("船", effect.Target)}。" : $"你換了一條船：{LifeText.Mark("船", effect.Target)}。");
                break;
            }
            case "沉船":
                Sink(result);
                break;
            case "劫掠" when effect.Target == "商船":
                // 海-5：搶一條商船；有所在國度的私掠許可＝替國王辦事，不通緝、加善名。
                Tally("海盜聲望");
                Tally("劫掠");
                if (MarqueHere)
                {
                    Tally("私掠");
                    Apply(new LifeEffect("善名", "", 1), result);
                    result.Add("你拿著私掠許可，這一趟是替國王辦事。");
                }
                else
                    Apply(new LifeEffect("通緝", "", 0), result);
                break;
            case "劫掠":
                RaidPort(result);
                break;
            case "私掠許可":
                GrantMarque(result);
                break;
            case "招安":
                Apply(new LifeEffect("赦免", "", 0), result);
                GrantMarque(result);
                break;
            case "討伐海怪":
                SlaySeaMonster(result);
                break;
        }
    }

    /// <summary>海-4：海盜每段有機會出海跑一趟（聲望 +1）；船長每段照船級分紅。海-6：拿著所在國度許可的船長，每段有機會替國王搶一趟。</summary>
    private void SeaTick()
    {
        var c = Character;
        if (!c.Alive)
            return;
        if (c.Ship.Length > 0 && MarqueHere && Next(100) < Seafaring.TempVoyagePercent)
            Tally("私掠");
        if (!c.Flags.Contains("海盜"))
            return;
        if (Next(100) < Seafaring.TempVoyagePercent)
            Tally("海盜聲望");
        SideIncome(Seafaring.Tier(c.Ship) * Seafaring.TempShareGold);
    }

    /// <summary>海-2：船沉了（沒有船＝沒事）。</summary>
    private void Sink(List<string>? result)
    {
        var c = Character;
        if (c.Ship.Length == 0)
            return;
        result?.Add($"你的{LifeText.Mark("船", c.Ship)}沉進了海裡。");
        c.Biography.Add($"{Age} 歲：{c.Ship}沉了。");
        c.Ship = "";
    }

    /// <summary>海-6：所在國度的統治者發給你私掠許可。</summary>
    private void GrantMarque(List<string> result)
    {
        var c = Character;
        var realm = Places.RealmOf(World, Here);
        c.Marque = new WantedRecord(realm, Places.RulerOf(World, realm));
        var name = Places.NameOf(World, realm);
        c.Biography.Add($"{Age} 歲：拿到{name}的私掠許可。");
        result.Add($"你拿到了{LifeText.Mark("地點", name)}的私掠許可。");
    }

    /// <summary>
    /// 海-5：劫掠最近的另一個靠海的聚落（有私掠許可時不打發許可的國度）——被那個國度通緝；
    /// 寫回世界：詔令「海盜劫掠」，那個港口當週死 <see cref="DemoDecree.TempPirateRaidPercent"/>% 的人，史書記下一筆。
    /// </summary>
    private void RaidPort(List<string> result)
    {
        var c = Character;
        var spared = MarqueValid ? c.Marque!.Realm : -1;
        var from = World.Sites.Settlements.FirstOrDefault(s => s.Id == Here);
        var target = World.Sites.Settlements.Where(p => p.Id != Here && Places.Living(World, p.Id) && Places.Coastal(World, p.Id) && Places.RealmOf(World, p.Id) != spared)
            .OrderBy(p => from is null ? 0 : DemoKnowledge.Distance(World.Map, from, p)).ThenBy(p => p.Id).FirstOrDefault();
        if (target is null)
        {
            result.Add("附近沒有可以下手的港口。");
            return;
        }
        Tally("海盜聲望", 2);
        Tally("劫掠港口");
        var realm = Places.RealmOf(World, target.Id);
        if (spared >= 0)
            Tally("私掠");
        c.Wanted.RemoveAll(w => w.Realm == realm);
        c.Wanted.Add(new WantedRecord(realm, Places.RulerOf(World, realm), Year));
        c.Biography.Add($"{Age} 歲：劫掠了{target.Name}，被{Places.NameOf(World, realm)}通緝。");
        result.Add($"你的人衝上了{LifeText.Mark("地點", target.Name)}的碼頭。{LifeText.Mark("地點", Places.NameOf(World, realm))}從此懸賞你的腦袋。");
        if (!FrozenWorld && Places.Living(World, target.Id))
            World.IssueDecree(DemoDecreeKind.PirateRaid, target.Id, $"海盜{c.Name}劫掠了{target.Name}", c.Name, c.Sex);
    }

    /// <summary>海-7：討伐擋住航線的海怪——寫回世界：那個海上地下城的怪物全被殺光、沉寂下來，航線重新暢通。</summary>
    private void SlaySeaMonster(List<string> result)
    {
        var c = Character;
        if (BlockedLane() is not { } lane)
        {
            result.Add("海上沒有擋路的海怪。");
            return;
        }
        Tally("討伐海怪");
        Tally("斬殺魔物"); // 業-10：魔物剋星
        c.Biography.Add($"{Age} 歲：斬殺了{lane.BlockedName}的海怪。");
        result.Add($"{LifeText.Mark("地點", lane.BlockedName)}的海怪沉進了深海。航線又通了。");
        if (!FrozenWorld)
            World.IssueDecree(DemoDecreeKind.SlaySeaMonster, checked((int)lane.BlockedBy), $"{c.Name}斬殺了{lane.BlockedName}的海怪，航線重新暢通", c.Name, c.Sex);
    }

    /// <summary>海-2、海-4、海-6：角色窗【海上】（沒有船、不是海盜、沒有許可＝空）。</summary>
    public IEnumerable<string> SeaLines()
    {
        var c = Character;
        var fame = c.Counters.GetValueOrDefault("海盜聲望");
        if (c.Ship.Length > 0)
            yield return $"船：{LifeText.Mark("船", c.Ship)}（{Seafaring.Tier(c.Ship)} 級）";
        if (c.Flags.Contains("海盜") || fame > 0)
            yield return $"海盜・{Seafaring.RankOf(c.Titles.Contains("海盜王"), c.Ship.Length > 0, fame)}（聲望 {fame}）";
        if (c.Marque is { } m)
            yield return $"私掠許可：{Places.NameOf(World, m.Realm)}{(MarqueValid ? "" : "（統治者換人，已作廢）")}";
    }
}
