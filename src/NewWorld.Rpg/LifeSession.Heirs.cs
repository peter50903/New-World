using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 承-3～承-6：子女、繼承人與接續。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】承-6：家族仇敵——父母惡名多少以上。</summary>
    public const int TempFeudFame = 5;

    /// <summary>【TEMP】承-22：孩子幾歲（人類年，其他種族換算）算「懂事」——會吵著要東西、會帶玩伴回家、該請老師、該學手藝。</summary>
    public const int TempSensibleChildYears = 6;

    /// <summary>玩家現在的世界日。</summary>
    public int WorldDay => checked(_birthWorldDay + _days);

    /// <summary>承-3：活著的子女（年長的在前）。</summary>
    public IReadOnlyList<ChildInfo> LivingChildren => Character.Children.Where(k => k.Alive).OrderBy(k => k.BirthWorldDay).ThenBy(k => k.Name, StringComparer.Ordinal).ToArray();

    public int AgeOf(ChildInfo child)
    {
        ArgumentNullException.ThrowIfNull(child);
        return child.AgeAt(WorldDay);
    }

    /// <summary>承-5：照所在地的繼承法，活著的子女裡誰是繼承人（沒有子女＝null）。</summary>
    public ChildInfo? LawHeir
    {
        get
        {
            var law = World.SuccessionLawOf(Here);
            IEnumerable<ChildInfo> pool = LivingChildren;
            // 權-5：限男／限女只看該性別（沒有合法性別的子女時，任何子女都可以）；優先的性別先排，再照長嗣／幼嗣。
            if (pool.Any(k => law.Allows(k.Sex)))
                pool = pool.Where(k => law.Allows(k.Sex));
            // 承-13：正室所生在前，其他配偶所生其次，後宮所生最後；同一類裡照繼承法。
            var bySex = pool.OrderBy(k => k.Standing).ThenBy(k => law.SexRank(k.Sex));
            var ordered = law.Order == DemoSuccessionOrder.Youngest ? bySex.ThenByDescending(k => k.BirthWorldDay) : bySex.ThenBy(k => k.BirthWorldDay);
            return ordered.FirstOrDefault();
        }
    }

    /// <summary>承-3、承-12：生下一個孩子（隨機性別；名字照文化，姓跟玩家）。找上門的人是異性的伴侶就是和他生的，否則是和正室生的。</summary>
    private ChildInfo Bear(Person? partner = null)
    {
        var c = Character;
        if (partner is not null && (partner.Sex == c.Sex || !(partner.Kin == "配偶" || partner.Relation is "後宮" or "戀人")))
            partner = null;
        var married = c.Spouse is not null && c.Flags.Contains("已婚");
        var other = partner?.Name ?? (married ? c.Spouse! : "");
        var standing = partner is null || partner.Name == c.Spouse ? Harem.Primary : partner.Kin == "配偶" ? Harem.OtherSpouse : Harem.Baseborn;
        var sex = Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male;
        var settings = DemoNameTempSettings.Current;
        var given = sex == DemoTempSex.Female ? settings.FemaleGiven : settings.MaleGiven;
        var family = DemoNames.FamilyOf(c.Name);
        var name = $"{given[Next(given.Count)]}·{family}";
        for (var attempt = 0; attempt < 16 && (name == c.Name || c.Children.Any(k => k.Name == name) || c.People.Any(p => p.Name == name) || attempt < 12 && GivenTaken(name)); attempt++)
            name = $"{given[Next(given.Count)]}·{family}";
        // 血-6：有血脈的人生下的孩子，有機會天生帶著（吸血鬼的孩子是純血吸血鬼，狼人的孩子是天生狼人）。
        var blood = Bloodlines.KindOf(c.Bloodline) is { } kind && Next(100) < Bloodlines.TempInheritPercent ? kind.Born : "";
        var child = new ChildInfo { Name = name, Sex = sex, BirthWorldDay = WorldDay, OtherParent = other, Standing = standing, Bloodline = blood };
        c.Children.Add(child);
        c.Flags.Add("有子女");
        c.Biography.Add($"{Age} 歲：{(sex == DemoTempSex.Female ? "女兒" : "兒子")}{name}出生{(partner is not null && partner.Name != c.Spouse ? $"（{(c.Sex == DemoTempSex.Male ? "母親" : "父親")}是{partner.Name}）" : "")}。");
        if (partner is not null)
            Remember(partner, $"{Age} 歲：為你生下了{name}"); // 人-4
        return child;
    }

    /// <summary>承-3（2026-12-28）：收養一個孩子（<paramref name="years"/> 歲；隨機性別、姓跟玩家，沒有另一位生父母、不帶血脈）。</summary>
    private ChildInfo Adopt(int years)
    {
        var c = Character;
        var sex = Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male;
        var settings = DemoNameTempSettings.Current;
        var given = sex == DemoTempSex.Female ? settings.FemaleGiven : settings.MaleGiven;
        var family = DemoNames.FamilyOf(c.Name);
        var name = $"{given[Next(given.Count)]}·{family}";
        for (var attempt = 0; attempt < 16 && (name == c.Name || c.Children.Any(k => k.Name == name) || c.People.Any(p => p.Name == name) || attempt < 12 && GivenTaken(name)); attempt++)
            name = $"{given[Next(given.Count)]}·{family}";
        var child = new ChildInfo { Name = name, Sex = sex, BirthWorldDay = WorldDay - years * DemoSettlementHistory.DaysPerYear, OtherParent = "", Standing = Harem.Primary };
        c.Children.Add(child);
        c.Flags.Add("有子女");
        c.Biography.Add($"{Age} 歲：收養了{(sex == DemoTempSex.Female ? "女兒" : "兒子")}{name}。");
        return child;
    }

    /// <summary>承-9、承-14：成婚。已經有配偶時，信仰允許就多一位配偶（正室不變）；不允許就不成婚，回傳 false。</summary>
    private bool Marry(string name, List<string>? result = null)
    {
        var c = Character;
        if (c.Spouse == name && c.Flags.Contains("已婚") || c.People.Any(p => p.Name == name && p.Alive && p.Kin == "配偶"))
            return true;
        if (c.People.FirstOrDefault(p => p.Name == name && p.Alive) is { Kin: "手足" } && MarriageNorm != "婚姻自由")
        {
            result?.Add("這裡的信仰不容許手足成婚。"); // 承-17
            return false;
        }
        var married = c.Spouse is not null && c.Flags.Contains("已婚");
        if (married && MarriageNorm == "一夫一妻")
        {
            result?.Add("這裡的信仰只容許一位配偶，你沒辦法再成婚。");
            return false;
        }
        Jilt(name, result); // 承-21：戀人不是這個人，就會離開你
        if (!married)
            c.Spouse = name;
        c.Biography.Add(married ? $"{Age} 歲：又與{name}成婚。" : $"{Age} 歲：與{name}成婚。");
        // 人-1：配偶是具名人物；原本就認識的人（例：旅伴莉恩、後宮裡的人）直接成為配偶。
        if (c.People.FirstOrDefault(p => p.Name == name && p.Alive) is { } known)
        {
            known.Kin = "配偶";
            known.Intimate = true;
            if (known.Relation is "戀人" or "朋友" or "摯友" or "後宮")
                known.Relation = "";
            known.Opinion = Math.Max(known.Opinion, 70);
            if (known.Rank == "奴隸")
                known.Rank = "平民"; // 承-15：成婚就不再是奴隸
        }
        else
        {
            var sex = c.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male;
            var age = Math.Max(Race.Years(16), Age + Race.Years(PNext(11) - 5));
            c.People.Add(new Person
            {
                Name = name, Sex = sex, Race = c.Birth.Race, Kin = "配偶", Opinion = 70, Rank = c.Rank, Intimate = true,
                BirthWorldDay = WorldDay - age * DemoSettlementHistory.DaysPerYear - PNext(DemoSettlementHistory.DaysPerYear),
            });
        }
        return true;
    }

    /// <summary>【TEMP】承-21：戀人聽說你和別人成婚——好感降到多少、幾成會成為你的對手。</summary>
    public const int TempJiltedOpinion = -20, TempJiltRivalPercent = 30;

    /// <summary>承-21：有戀人卻和別人成婚，戀人聽說後離開你（有時成為對手）。</summary>
    private void Jilt(string spouse, List<string>? result)
    {
        foreach (var lover in Character.People.Where(p => p.Alive && p.Relation == "戀人" && p.Name != spouse).ToList())
        {
            var who = LifeText.Mark("人物", lover.Name);
            Remember(lover, $"{Age} 歲：聽說你和{spouse}成婚");
            Character.Biography.Add($"{Age} 歲：{lover.Name}聽說你和{spouse}成婚，離開了你。");
            if (Next(100) < TempJiltRivalPercent)
            {
                lover.Relation = Enmity(lover, "對手");
                lover.Opinion = Relations.BaseOpinion(lover.Relation);
                lover.Reason = $"你拋下了{(lover.Sex == WorldSimulation.Core.World.Demo.DemoTempSex.Female ? "她" : "他")}，和{spouse}成婚";
                Arm(lover);
                result?.Add($"{who}聽說你和{spouse}成婚，從此成了你的{Relations.Label(lover.Relation)}。");
            }
            else
            {
                lover.Relation = "";
                lover.Opinion = Math.Min(lover.Opinion, TempJiltedOpinion);
                result?.Add($"{who}聽說你和{spouse}成婚，傷心地離開了你。");
            }
        }
    }

    /// <summary>承-14：所在地主要信仰的婚姻教義（沒有信仰＝一夫一妻）。</summary>
    internal string MarriageNorm => MarriageNormForTest ?? NormAt(World, Here);

    internal string? MarriageNormForTest { get; set; }

    internal static string NormAt(DemoObserverWorld world, int settlementId)
    {
        var faith = world.Culture.Faith;
        if (faith.MainFaithOf(settlementId) is not { } id || faith.Faith(id) is not { } f)
            return "一夫一妻";
        if (f.Doctrines.Contains("RDM_PLURAL_MARRIAGE"))
            return "複數婚姻";
        if (f.Doctrines.Contains("RDM_MARRIAGE_FLEXIBLE"))
            return "婚姻自由";
        return "一夫一妻";
    }

    /// <summary>承-9：隨機一個異性的名字（姓氏隨機）。</summary>
    private string SpouseName()
    {
        var settings = DemoNameTempSettings.Current;
        var given = Character.Sex == DemoTempSex.Male ? settings.FemaleGiven : settings.MaleGiven;
        var name = "";
        for (var attempt = 0; attempt < 12 && (name.Length == 0 || GivenTaken(name)); attempt++) // 人-1（2026-12-31）：配偶不和父親、手足同名
            name = $"{given[Next(given.Count)]}·{settings.Family[Next(settings.Family.Count)]}";
        return name;
    }

    /// <summary>承-3：最小的未成年孩子夭折（沒有就什麼都不發生）。</summary>
    private ChildInfo? LoseChild()
    {
        var child = LivingChildren.Where(k => AgeOf(k) < AdultYears).OrderByDescending(k => k.BirthWorldDay).FirstOrDefault();
        if (child is null)
            return null;
        child.Alive = false;
        Character.Biography.Add($"{Age} 歲：{child.Name}夭折了。");
        return child;
    }

    /// <summary>權-8：死時還統治的聚落（接續的繼承人要在這些地方即位）。</summary>
    private IReadOnlyList<int> _ruledAtDeath = Array.Empty<int>();

    /// <summary>
    /// 承-4～承-6：玩家死後，選一個活著的子女接續——從他現在的年紀接著玩；繼承人拿全部家產與身分、在父母統治的地方即位，
    /// 其他子女分一份金幣；名聲各繼承一半，父母惡名高就有家族仇敵。
    /// </summary>
    public static LifeSession ContinueAs(LifeSession parent, ChildInfo child)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(child);
        if (!parent.Ended)
            throw new InvalidOperationException("這一生還沒結束。");
        var living = parent.LivingChildren;
        if (!living.Contains(child))
            throw new ArgumentException("只能接續活著的子女。", nameof(child));
        var p = parent.Character;
        var heir = parent.LawHeir == child;
        var worldDay = parent.WorldDay;
        var age = child.AgeAt(worldDay);
        var (year, month, day) = NewLifeStarter.DateOf(child.BirthWorldDay);
        var rank = heir ? p.Rank : p.Rank == "王族" ? "王族" : p.Rank == "騎士" || SocialRank.Peerage.Contains(p.Rank) ? "騎士" : p.Rank;
        var status = rank switch
        {
            "王族" => BirthStatus.Royal,
            "騎士" or "男爵" or "子爵" or "伯爵" or "侯爵" or "公爵" => BirthStatus.Noble,
            _ => p.Birth.Status,
        };
        var dead = new BirthParent(p.Name, p.Sex, parent.Age, 0, "已故");
        var otherName = child.OtherParent.Length > 0 ? child.OtherParent : p.Spouse ?? "（不詳）"; // 承-12
        var other = new BirthParent(otherName, p.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male, 0, 0, "");
        var player = new PlayerCharacter(child.Name, child.Sex, p.Birth.Race, status, year, month, day, parent.Here, parent.HereName,
            p.Sex == DemoTempSex.Male ? dead : other, p.Sex == DemoTempSex.Male ? other : dead);
        var opening = new List<string>
        {
            $"你是{p.Name}的{(child.Sex == DemoTempSex.Female ? "女兒" : "兒子")}{child.Name}，今年 {age} 歲。",
            $"{p.Name}去世了（{p.CauseOfDeath}）。",
            heir ? $"照{parent.World.SuccessionLawOf(parent.Here).Name}，你是繼承人。" : $"照{parent.World.SuccessionLawOf(parent.Here).Name}，繼承人是{parent.LawHeir?.Name ?? "（沒有）"}，不是你。",
        };
        var options = new NewLifeOptions { Seed = parent._seed, StartNumber = unchecked(parent._startNumber * 31 + (ulong)p.Children.IndexOf(child) + 1) };
        var s = new LifeSession(new NewLife(parent.World, player, opening), options, parent._catalog, new Heritage(child.BirthWorldDay, worldDay - child.BirthWorldDay));
        var c = s.Character;
        c.Residence = parent.Here;
        c.Rank = rank;
        c.Gold = heir ? p.Gold : p.Gold / Math.Max(1, living.Count);
        c.GoodFame = p.GoodFame / 2;
        c.BadFame = p.BadFame / 2;
        c.Flags.Add("繼承者");
        c.Bloodline = child.Bloodline; // 血-6
        // 承-10：上一位的生平記進先祖。
        c.Ancestors.AddRange(p.Ancestors);
        c.Ancestors.Add(new AncestorInfo(p.Name, p.Sex, p.Birth.Race, p.Rank, parent.Age, p.CauseOfDeath ?? "", p.Deeds.ToArray()));
        if (p.BadFame >= TempFeudFame)
            c.Flags.Add("家族仇敵");
        if (heir)
        {
            var ignored = new List<string>();
            foreach (var item in p.Items.Where(i => !(s._catalog.Glossary.TryGetValue(("道具", i), out var g) && g.World.Length > 0)))
            {
                c.Items.Add(item);
                s.Wear(item, ignored);
            }
            s.InheritRelics(p); // 匠-5
            foreach (var id in parent._ruledAtDeath.Where(id => Places.Living(s.World, id)))
                s.Crown(id);
        }
        c.Biography.Add($"{s.Age} 歲：{p.Name}去世，你{(heir ? "繼承了家業" : "分到了一份家產")}。");
        s.InheritFamily(parent, child); // 人-1
        s.AgeAbilities(); // 判-7：已經上了年紀的子女，補上這些年的衰老
        return s;
    }

    /// <summary>承-7、世-2：上一位角色死後，在同一個世界隨機出生一個新角色（世界從這裡接著走）。</summary>
    public static LifeSession NewLifeInSameWorld(LifeSession previous, ulong startNumber, LifeCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (!previous.Ended)
            throw new InvalidOperationException("這一生還沒結束。");
        var options = new NewLifeOptions { Seed = previous._seed, StartNumber = startNumber };
        return Start(NewLifeStarter.Born(previous.World, options), options, catalog ?? previous._catalog);
    }
}
