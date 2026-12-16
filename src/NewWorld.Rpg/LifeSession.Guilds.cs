using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 會-1～會-7：盜賊公會與刺客公會——刺殺、落網、首領的收入。</summary>
public sealed partial class LifeSession
{
    /// <summary>會-4、會-5：刺殺與落網的效果。</summary>
    private void ApplyGuild(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "刺殺":
            {
                // 會-4：刺殺所在聚落的領主，或所在國度王座的國君；世界裡那位統治者真的死了（寫回世界，照當地繼承法換人）。
                var king = effect.Target == "國君";
                var seat = king ? Places.RealmOf(World, Here) : Here;
                if (World.RepresentativesOf(seat).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id).FirstOrDefault() is not { } leader
                    || leader.Name == c.Name)
                {
                    result.Add("那裡沒有你可以下手的人。");
                    break;
                }
                Tally("刺殺");
                if (king)
                    Tally("弒君");
                var place = Places.NameOf(World, seat);
                c.Biography.Add($"{Age} 歲：刺殺了{place}的{(king ? "國君" : "領主")}{leader.Name}。");
                result.Add($"{LifeText.Mark("地點", place)}的{(king ? "國君" : "領主")}{LifeText.Mark("人物", leader.Name)}死了。");
                if (!FrozenWorld && Places.Living(World, seat))
                    World.IssueDecree(DemoDecreeKind.Assassinate, seat, $"{place}的{leader.Name}遇刺", c.Name, c.Sex);
                break;
            }
            case "落網":
            {
                // 會-5：照中世紀的刑罰——竊盜初犯罰金（付不出就坐牢），再犯砍手；刺殺是死罪。都會在這個國度被通緝。
                var prior = c.Counters.GetValueOrDefault("前科");
                Tally("前科");
                Apply(new LifeEffect("通緝", "", 0), result);
                if (effect.Target is "刺殺" or "海盜") // 海-4：海盜也是死罪
                {
                    c.Flags.Add("死囚");
                    c.Biography.Add($"{Age} 歲：因{effect.Target}被捕，判了死罪。");
                    result.Add("你被押進了死牢，等著上絞架。");
                }
                else if (prior == 0 && c.Gold >= Guilds.TempFine)
                {
                    c.Gold -= Guilds.TempFine;
                    result.Add($"你被抓了。初犯，罰了 {Guilds.TempFine} 金幣。");
                }
                else if (prior == 0 || c.Disabilities.Contains("斷手"))
                {
                    c.Health = Math.Max(1, c.Health - Guilds.TempJailHealth);
                    c.Biography.Add($"{Age} 歲：因竊盜坐了牢。");
                    result.Add("你在牢裡蹲了半年，出來時瘦了一大圈。");
                }
                else
                {
                    c.Biography.Add($"{Age} 歲：竊盜再犯，被砍了一隻手。");
                    result.Add("再犯竊盜，照律砍手。");
                    Apply(new LifeEffect("殘疾", "斷手", 0), result);
                }
                break;
            }
        }
    }

    /// <summary>會-3：公會首領每段的收入（盜賊收保護費、刺客收委託抽成）；會-2：還不是首領的成員，每段有機會替公會跑腿、聲望 +1。</summary>
    private void GuildIncome(List<string> result)
    {
        foreach (var g in Guilds.All)
        {
            if (Character.Flags.Contains(g.LeaderFlag))
                Character.Gold += g.Income;
            else if (Character.Flags.Contains(g.Flag) && Next(100) < Guilds.TempErrandPercent)
                Tally(g.Fame);
        }
    }

    /// <summary>會-2：角色窗的公會（沒加入＝空）。</summary>
    public IEnumerable<string> GuildLines()
    {
        var c = Character;
        foreach (var g in Guilds.All.Where(g => c.Flags.Contains(g.Flag) || c.Flags.Contains(g.LeaderFlag)))
        {
            var fame = c.Counters.GetValueOrDefault(g.Fame);
            yield return $"{g.Name}・{(c.Flags.Contains(g.LeaderFlag) ? $"首領（{g.LeaderTitle}）" : Guilds.RankOf(g, fame))}（聲望 {fame}）";
        }
    }
}
