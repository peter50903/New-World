using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 團-1～團-4：騎士團、誓言、聖戰（寫回世界）、國王的清算。</summary>
public sealed partial class LifeSession
{
    /// <summary>團-1：所屬騎士團的信仰（不在騎士團裡＝null）。</summary>
    private DemoFaith? OrderFaith => Character.KnightOrder == 0 ? null : World.Culture.Faith.Faith(Character.KnightOrder);

    /// <summary>團-1：文字裡的 {騎士團}——你的騎士團；不在騎士團裡＝所在地信仰的騎士團。</summary>
    private string OrderText
    {
        get
        {
            var faith = World.Culture.Faith;
            var f = OrderFaith ?? (faith.MainFaithOf(Here) is { } id ? faith.Faith(id) : null);
            return f is null ? "騎士團" : Knights.OrderName(f.Name);
        }
    }

    private int Merit => Character.Counters.GetValueOrDefault("團功");

    private bool OrderMaster => Character.Flags.Contains(Knights.MasterFlag);

    /// <summary>團-1：條件「騎士團階級」的值（不在騎士團裡＝−1）。</summary>
    private int OrderLevel => Character.KnightOrder == 0 ? -1 : Knights.Level(Merit, OrderMaster);

    /// <summary>行-5（2026-12-28，使用者選「身分跟經歷對上」）：地位看身分，也看名望——傭兵團長、聲名遠播、騎士團騎士以上至少算騎士那一級。</summary>
    internal int StandingNow => Math.Max(SocialRank.Standing(Character.Rank),
        Character.Titles.Contains("傭兵團長") || Character.Flags.Contains("聲名遠播") || OrderLevel >= 2 ? SocialRank.TempRenownStanding : 0);

    /// <summary>團-1（2026-12-29）：在騎士團裡受封了（身分成為騎士以上），騎士團也承認你是騎士團騎士。</summary>
    private void KnightedInOrder(List<string> result)
    {
        if (Character.KnightOrder == 0 || !SocialRank.Expand("上流").Contains(Character.Rank) || Merit >= Knights.TempKnightedMerit)
            return;
        Character.Counters["團功"] = Knights.TempKnightedMerit;
        result.Add($"你受封之後，{OrderText}也承認了你是騎士團的騎士，不用再替人擦盔甲了。");
    }

    /// <summary>團-2：你的騎士團要立的誓言（不在騎士團裡＝沒有）。</summary>
    private IReadOnlyList<string> MyVows => Character.KnightOrder == 0 ? Array.Empty<string>() : Knights.VowsOf(OrderFaith);

    /// <summary>團-2：成了婚、或有親密的人（守貞的人不能有）。</summary>
    private bool Unchaste => Character.Flags.Contains("已婚") || Character.People.Any(p => p.Alive && (p.Intimate || p.Kin == "配偶"));

    /// <summary>團-4：所在國度國君的性格（照歷史引擎的領袖性格；沒有國君＝沒有性格）。</summary>
    private DemoTrait RulerTraits()
    {
        var seat = World.Realms().Seat(Places.RealmOf(World, Here));
        return World.RepresentativesOf(seat).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id)
            .Select(r => r.Traits).FirstOrDefault();
    }

    /// <summary>團-4：條件「國君」的值——虔誠、多疑（信仰度低下）、一般。</summary>
    private string KingText
    {
        get
        {
            var traits = RulerTraits();
            return DemoTraits.Has(traits, DemoTrait.Zealous) ? "虔誠" : DemoTraits.Has(traits, DemoTrait.Cynical) ? "多疑" : "一般";
        }
    }

    /// <summary>團-3：有發起聖戰的權柄——邪教的教主、教宗、得到神諭的人。</summary>
    private bool HolyAuthority => CultText("邪教身分") == "教主" || Character.Titles.Contains("教宗") || Character.Flags.Contains("神諭");

    /// <summary>團-1～團-3：加入、離開騎士團，違誓，發起聖戰。</summary>
    private void ApplyKnights(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "加入騎士團":
            {
                if (c.KnightOrder != 0)
                    break;
                if (c.Flags.Contains("被逐出騎士團"))
                {
                    result.Add("騎士團不再收被逐出過的人。");
                    break;
                }
                var faith = World.Culture.Faith;
                if (faith.MainFaithOf(Here) is not { } id || faith.Faith(id) is not { } f)
                {
                    result.Add("這裡沒有騎士團。");
                    break;
                }
                if (Knights.VowsOf(f).Contains("守貞") && Unchaste)
                {
                    result.Add($"{Knights.OrderName(f.Name)}要守貞，不收已有伴侶的人。");
                    break;
                }
                c.KnightOrder = id;
                // 團-1：已經受封的人直接是騎士團騎士；上流出身（後來落魄了）的人直接當見習騎士；其他人從侍從做起。
                var start = SocialRank.Expand("上流").Contains(c.Rank) ? Knights.TempKnightedMerit
                    : SocialRank.Expand("貴族|王族").Contains(BirthStatuses.Name(c.Birth.Status)) ? Knights.TempNobleMerit : 0;
                if (Merit < start)
                    c.Counters["團功"] = start;
                c.Biography.Add($"{Age} 歲：加入了{Knights.OrderName(f.Name)}。");
                result.Add($"你加入了{Knights.OrderName(f.Name)}，立下了{string.Join("、", Knights.VowsOf(f))}的誓言。");
                JoinOrg("騎士團", result); // 態-21
                break;
            }
            case "離開騎士團":
                if (OrderFaith is not { } left)
                    break;
                c.KnightOrder = 0;
                c.Flags.Remove(Knights.MasterFlag);
                c.Biography.Add($"{Age} 歲：離開了{Knights.OrderName(left.Name)}。");
                result.Add($"你離開了{Knights.OrderName(left.Name)}。");
                LeaveOrg("騎士團", result); // 態-21
                break;
            case "違誓":
                Expel("違背了誓言", result);
                break;
            case "發起聖戰":
                HolyWar(result);
                break;
        }
    }

    /// <summary>團-2：違誓，被逐出騎士團。</summary>
    private void Expel(string why, List<string> result)
    {
        var c = Character;
        if (OrderFaith is not { } f)
            return;
        c.KnightOrder = 0;
        c.Flags.Remove(Knights.MasterFlag);
        c.Flags.Add("被逐出騎士團");
        c.Biography.Add($"{Age} 歲：{why}，被逐出{Knights.OrderName(f.Name)}。");
        result.Add($"你{why}，被逐出了{Knights.OrderName(f.Name)}。");
        LeaveOrg("騎士團", result); // 態-21
    }

    /// <summary>團-3：發起聖戰——所在國度向最近、信仰不同的鄰國宣戰（國君多疑就不理會）。</summary>
    private void HolyWar(List<string> result)
    {
        var c = Character;
        if (!HolyAuthority)
        {
            result.Add("你沒有發起聖戰的權柄，沒有人響應。");
            return;
        }
        if (DemoTraits.Has(RulerTraits(), DemoTrait.Cynical))
        {
            result.Add("國君不為信仰開戰，你的號召沒有下文。");
            return;
        }
        Tally("發起聖戰");
        c.Biography.Add($"{Age} 歲：在{HereName}發起了聖戰。");
        result.Add("你以信仰之名發起了聖戰，各地的信徒響應了號召。");
        if (!FrozenWorld)
            World.IssueDecree(DemoDecreeKind.War, Here, $"{c.Name}號召聖戰", c.Name, c.Sex, policy: DemoDecree.HolyWar);
    }

    /// <summary>團-1：出任務；團-2：守貞、清貧；團-4：國君多疑時起疑心。</summary>
    private void KnightTick(List<string> result)
    {
        var c = Character;
        if (!c.Alive || c.KnightOrder == 0)
            return;
        var vows = MyVows;
        if (vows.Contains("守貞") && Unchaste)
        {
            Expel("違背了守貞的誓言", result);
            return;
        }
        if (Next(100) < Knights.TempMissionPercent)
            Tally("團功");
        if (vows.Contains("清貧") && c.Gold > Knights.TempPovertyGold)
        {
            result.Add($"你照清貧的誓言，把 {c.Gold - Knights.TempPovertyGold} 枚金幣捐給了騎士團。");
            c.Gold = Knights.TempPovertyGold;
        }
        if ((OrderMaster || Merit >= Knights.TempPowerMerit) && !c.Flags.Contains("騎士團遭清算")
            && DemoTraits.Has(RulerTraits(), DemoTrait.Cynical) && Next(100) < Knights.TempPurgePercent)
        {
            c.Flags.Add("騎士團遭清算");
            c.Biography.Add($"{Age} 歲：國君忌憚騎士團坐大，下令清算。");
            result.Add("國君忌憚騎士團的勢力，暗中下令清算。");
        }
    }

    internal void KnightTickForTest() => KnightTick(new List<string>());

    /// <summary>團-1、團-2：角色窗【騎士團】（不在騎士團裡、也沒被逐出過＝空）。</summary>
    public IEnumerable<string> KnightLines()
    {
        var c = Character;
        if (OrderFaith is { } f)
        {
            yield return $"{Knights.OrderName(f.Name)}・{Knights.RankOf(Merit, OrderMaster)}（團功 {Merit}）";
            yield return $"誓言：{string.Join("、", MyVows)}";
        }
        else if (c.Flags.Contains("被逐出騎士團"))
            yield return "被逐出了騎士團";
        if (c.Flags.Contains("騎士團遭清算"))
            yield return "國君下令清算你的騎士團";
    }
}
