using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>玩家角色的狀態（企劃書 態-、判-）。只存在於冒險人生層（生-9）。</summary>
public sealed class Character
{
    public Character(PlayerCharacter birth, int[] abilities, long gold)
    {
        ArgumentNullException.ThrowIfNull(birth);
        ArgumentNullException.ThrowIfNull(abilities);
        if (abilities.Length != 6)
            throw new ArgumentException("六屬性必須剛好六個。", nameof(abilities));
        Birth = birth;
        Talent = (int[])abilities.Clone();
        Abilities = abilities;
        Gold = gold;
    }

    /// <summary>判-3：天賦（出生時擲出，成年時的基準）。</summary>
    public int[] Talent { get; }

    /// <summary>判-7：事件給的鍛鍊（一輩子保留）。</summary>
    public int[] Trained { get; } = new int[6];

    /// <summary>判-7：衰老累積的損失。</summary>
    public int[] Aging { get; } = new int[6];

    /// <summary>判-7：成長比例，幼年約 0.4，成年 1.0。</summary>
    public static double Growth(int age, int adultAge) => age >= adultAge ? 1.0 : 0.3 + 0.7 * Math.Max(0, age) / adultAge;

    /// <summary>判-7、判-8：依年齡重算目前屬性＝天賦×成長比例＋鍛鍊－衰老（0～位階上限）。</summary>
    public void Recompute(int age, int adultAge, LifeCatalog? catalog)
    {
        for (var a = 0; a < 6; a++)
            Abilities[a] = Math.Clamp((int)Math.Round(Talent[a] * Growth(age, adultAge)) + Trained[a] - Aging[a], 1, ScoreCap(catalog)); // 判-1：最低 1
    }

    public PlayerCharacter Birth { get; }
    public string Name => Birth.Name;
    public DemoTempSex Sex => Birth.Sex;
    public int[] Abilities { get; }
    public HashSet<string> Proficiencies { get; } = new(StringComparer.Ordinal);

    /// <summary>判-6：專精的技能（必定也在熟練裡），熟練加值算兩倍。</summary>
    public HashSet<string> Expertise { get; } = new(StringComparer.Ordinal);

    /// <summary>判-6：技能等級加成（不熟練 0、熟練 +10、專精 +20）。</summary>
    public int SkillTrainingBonus(string skill)
        => !Proficiencies.Contains(skill) ? 0 : Expertise.Contains(skill) ? 2 * Rules.TempProficiencyBonus : Rules.TempProficiencyBonus;

    /// <summary>判-6：事件給「熟練:技能」時提升一階；回傳提升後的名稱（熟練／專精），已到專精回傳 null。</summary>
    public string? RaiseSkill(string skill)
    {
        if (Proficiencies.Add(skill))
            return "熟練";
        return Expertise.Add(skill) ? "專精" : null;
    }

    /// <summary>判-6：熟練技能的顯示文字，專精的加註「（專精）」。</summary>
    public IEnumerable<string> TrainedSkillLabels(Func<string, string> mark)
        => Proficiencies.OrderBy(x => x, StringComparer.Ordinal).Select(x => mark(x) + (Expertise.Contains(x) ? "（專精）" : ""));
    public HashSet<string> Flags { get; } = new(StringComparer.Ordinal);
    public HashSet<string> SeenEvents { get; } = new(StringComparer.Ordinal);

    /// <summary>態-11：持有的道具。</summary>
    public List<string> Items { get; } = new();

    /// <summary>物-1：穿戴中的裝備（武器、護甲、飾品；名稱都在 <see cref="Items"/> 裡）。</summary>
    public List<string> Equipped { get; } = new();

    /// <summary>
    /// 物-1：算加成的道具——穿戴中的裝備、工具、世界道具；背包裡沒穿的裝備與消耗品不算。
    /// </summary>
    public IEnumerable<string> ActiveItems(LifeCatalog? catalog)
    {
        foreach (var n in Items.Distinct())
        {
            if (catalog is null || !catalog.Glossary.TryGetValue(("道具", n), out var g))
                continue;
            if (g.Wearable ? Equipped.Contains(n) : g.Slot != "消耗")
                yield return n;
        }
    }

    /// <summary>物-4：持有世界道具而真的無限的屬性。</summary>
    public bool Infinite(Ability a, LifeCatalog? catalog)
        => catalog is not null && Items.Any(n => catalog.Glossary.TryGetValue(("道具", n), out var g) && g.World == Rules.Name(a));

    /// <summary>態-16：部屬（收來的奴隸、追隨者），加成和道具一樣常駐。</summary>
    public List<string> Followers { get; } = new();

    /// <summary>市-5：在市集雇來的人與每段的工錢（也在 Followers 裡）。</summary>
    public Dictionary<string, int> Hired { get; } = new(StringComparer.Ordinal);

    /// <summary>職-5：稱號（走完職業路線得到，有好有壞；加成常駐）。</summary>
    public List<string> Titles { get; } = new();

    /// <summary>參-1：專長（常駐加成）。</summary>
    public List<string> Feats { get; } = new();

    /// <summary>生-12：出生時挑的特質（加成和專長一樣常駐）。</summary>
    public List<string> Traits { get; } = new();

    /// <summary>血-1：血脈（吸血鬼、純血吸血鬼、吸血鬼始祖、狼人、天生狼人、狼王；沒有＝空字串）。</summary>
    public string Bloodline { get; set; } = "";

    /// <summary>教-3：現在所在的邪教（沒有＝null）。</summary>
    public CultState? Cult { get; set; }

    /// <summary>教-4：這一生寫回世界的邪教名（一生只寫回一次；沒有＝空字串）。</summary>
    public string CultWritten { get; set; } = "";

    /// <summary>參-2：計數（同伴好感、勢力聲望、任務進度）。</summary>
    /// <summary>業-4：這一生達成的偉業（依達成順序）。</summary>
    public List<string> Deeds { get; } = new();

    /// <summary>戰-10：殘疾（glossary/殘疾.csv；先得到的在前）。</summary>
    public List<string> Disabilities { get; } = new();

    /// <summary>態-22：還沒好的傷勢（glossary/傷勢.csv）。</summary>
    public List<InjuryState> Injuries { get; } = new();

    /// <summary>承-3：具名的子女（照世界的時間長大）。</summary>
    public List<ChildInfo> Children { get; } = new();

    /// <summary>承-9：配偶的名字（還沒成婚＝null）。</summary>
    public string? Spouse { get; set; }

    /// <summary>人-1：具名人物——家人（父母、手足、配偶）與結識的人。子女另記在 <see cref="Children"/>。</summary>
    public List<Person> People { get; } = new();

    /// <summary>承-10：家族的先祖（最早的在前）。</summary>
    public List<AncestorInfo> Ancestors { get; } = new();

    public Dictionary<string, int> Counters { get; } = new(StringComparer.Ordinal);

    /// <summary>態-18：所在地（聚落編號；0＝還在出生地）。</summary>
    public int Residence { get; set; }

    /// <summary>態-17：通緝紀錄（被哪些國度通緝）。</summary>
    public List<WantedRecord> Wanted { get; } = new();

    /// <summary>海-2：自己的船（glossary「船」類；沒有＝空字串）。</summary>
    public string Ship { get; set; } = "";

    /// <summary>海-6：私掠許可（哪個國度、當時的統治者發的；統治者換人＝作廢；沒有＝null）。</summary>
    public WantedRecord? Marque { get; set; }

    /// <summary>疫-1：這一生記下的瘟疫（哪個聚落、從世界的第幾天起；沒有＝0）。凍結的世界靠它記得此地在鬧瘟疫。</summary>
    public int PlagueSettlement { get; set; }
    public int PlagueDay { get; set; }

    /// <summary>團-1：所屬騎士團的信仰編號（不在騎士團裡＝0）。</summary>
    public int KnightOrder { get; set; }

    /// <summary>商-1：所屬的商會（不在商會裡＝空）。</summary>
    public string House { get; set; } = "";

    /// <summary>商-2：身上的貨（哪一種、幾擔、本錢；沒有貨＝空）。</summary>
    public string Cargo { get; set; } = "";
    public int CargoUnits { get; set; }
    public long CargoCost { get; set; }

    /// <summary>商-3：投資；商-4：放貸；商-6：開了分號的聚落。</summary>
    public List<TradeStake> Stakes { get; } = new();
    public List<TradeLoan> Loans { get; } = new();
    public List<int> Branches { get; } = new();

    /// <summary>態-21：加入組織前的身分（組織 → 身分），離開時變回去。</summary>
    public Dictionary<string, string> RankBefore { get; } = new(StringComparer.Ordinal);

    /// <summary>匠-1：行當（不是匠人＝空）；匠-4：附魔（道具 → 加的技能）；匠-5：傳說武具的名字（道具 → 名字）。</summary>
    public string Craft { get; set; } = "";
    public Dictionary<string, string> Enchants { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Relics { get; } = new(StringComparer.Ordinal);

    /// <summary>謀-1：宮廷的職位（不在宮廷＝空）；謀-2：陰謀的目標、對象所在（聚落）、對象（沒有陰謀＝空）。</summary>
    public string Court { get; set; } = "";

    /// <summary>組-1：目前效忠的組織（沒有＝空字串）。</summary>
    public string Loyalty { get; set; } = "";

    /// <summary>組-1、組-4：在哪些組織裡、哪一天（人生的第幾天）加入的。</summary>
    public Dictionary<string, int> OrgJoined { get; } = new(StringComparer.Ordinal);

    /// <summary>組-5、組-6：叛逃的紀錄。</summary>
    public List<DesertionRecord> Desertions { get; } = new();
    public string Scheme { get; set; } = "";
    public int SchemeSeat { get; set; }
    public string SchemeVictim { get; set; } = "";

    /// <summary>商-5：這一生記下的囤糧（哪個聚落、從世界的第幾天起；沒有＝0）。</summary>
    public int HoardSettlement { get; set; }
    public int HoardDay { get; set; }

    /// <summary>態-12：目前身分，出生時等於出身，之後會隨人生改變。</summary>
    public string Rank { get; set; } = "";

    /// <summary>態-2：健康 0～上限。</summary>
    public int Health { get; set; } = NewWorld.Rpg.Injuries.TempBaseMaxHealth;
    public int MaxHealth { get; set; } = NewWorld.Rpg.Injuries.TempBaseMaxHealth;

    /// <summary>態-3：金幣。</summary>
    public long Gold { get; set; }

    /// <summary>態-5：本心（－100～＋100）與名聲。</summary>
    public int Morality { get; set; }

    /// <summary>態-19：秩序（守序＋～混亂－）；態-20：勇敢、謙遜、清廉（負＝膽怯、傲慢、貪婪）。都是 －100～＋100、隱藏。</summary>
    public int Order { get; set; }
    public int Courage { get; set; }
    public int Humility { get; set; }
    public int Integrity { get; set; }
    public int GoodFame { get; set; }
    public int BadFame { get; set; }

    public bool Alive { get; set; } = true;
    public string? CauseOfDeath { get; set; }

    /// <summary>個人傳記（企劃書 業-3）：每一筆是「年齡 歲：發生的事」。</summary>
    public List<string> Biography { get; } = new();

    public int Score(Ability a) => Abilities[(int)a];

    /// <summary>判-8：道具與專長對某個鍵的最高加成（用於「超凡」位階，不累加）。</summary>
    public int GearMax(string key, LifeCatalog? catalog)
    {
        if (catalog is null)
            return 0;
        int Max(string category, IEnumerable<string> names)
            => names.Select(n => catalog.Glossary.TryGetValue((category, n), out var g) ? g.Bonuses.GetValueOrDefault(key) : 0).DefaultIfEmpty(0).Max();
        return new[] { Max("道具", ActiveItems(catalog)), Max("專長", Feats), Max("特質", Traits), Max("部屬", Followers), Max("稱號", Titles), Max("血脈", new[] { Bloodline }), Max("船", new[] { Ship }) }.Max();
    }

    /// <summary>道具與專長對某個鍵（技能、屬性、健康上限、每年回復）的加成總和。</summary>
    public int GearBonus(string key, LifeCatalog? catalog)
    {
        if (catalog is null)
            return 0;
        int Sum(string category, IEnumerable<string> names)
            => names.Distinct().Sum(n => catalog.Glossary.TryGetValue((category, n), out var g) ? g.Bonuses.GetValueOrDefault(key) : 0);
        // 人-13：效忠的人，強項成了你的助力。
        var sworn = People.Count(p => p.Alive && p.Relation == "效忠" && Nemesis.SkillOf(p.Strength) == key) * Nemesis.TempSwornBonus;
        // 匠-4：附魔的武具，穿戴時多一項技能。
        var enchanted = ActiveItems(catalog).Distinct().Count(n => Enchants.TryGetValue(n, out var skill) && skill == key) * NewWorld.Rpg.Craft.TempEnchantBonus;
        return enchanted + Sum("道具", ActiveItems(catalog)) + Sum("專長", Feats) + Sum("特質", Traits) + Sum("部屬", Followers) + Sum("稱號", Titles) + Sum("殘疾", Disabilities) + Sum("血脈", new[] { Bloodline }) + Sum("船", new[] { Ship }) + sworn;
    }

    /// <summary>屬性值（含道具與專長的屬性加成，不超過位階上限）。</summary>
    public int EffectiveScore(Ability a, LifeCatalog? catalog) => Math.Min(ScoreCap(catalog), Score(a) + GearBonus(Rules.Name(a), catalog));

    /// <summary>判-8：屬性上限依位階：凡人 20、英雄 24、傳說 30、半神 無上限（「超凡+N」取最高）。</summary>
    public int ScoreCap(LifeCatalog? catalog) => Rules.ScoreCap(GearMax("超凡", catalog));

    /// <summary>
    /// 判-4、判-9、判-12：檢定的加值（d20 上加的數）＝屬性加值＋熟練加值＋道具與專長的技能加成。檢定可以是技能或直接用屬性。
    /// extraScore：判-7 幼年、少年事件補回還沒長完的那一段屬性（先加在屬性上再換成加值）。
    /// </summary>
    public int Target(string check, LifeCatalog? catalog = null, int extraScore = 0, bool weakness = true)
        => CheckParts(check, catalog, extraScore, weakness).Sum(p => p.Value);

    /// <summary>判-2：加值的組成（擲骰動畫逐項列出）：屬性、熟練或專精、道具與專長。</summary>
    public IReadOnlyList<(string Label, int Value)> CheckParts(string check, LifeCatalog? catalog = null, int extraScore = 0, bool weakness = true)
    {
        var ability = Rules.Skill(check)?.Ability ?? Rules.ParseAbility(check) ?? throw new ArgumentException($"「{check}」不是技能也不是屬性。", nameof(check));
        var parts = new List<(string Label, int Value)> { (Rules.Name(ability), Rules.Modifier(Math.Min(ScoreCap(catalog), EffectiveScore(ability, catalog) + extraScore))) };
        if (Rules.Skill(check) is { } skill)
        {
            if (SkillTrainingBonus(skill.Name) is > 0 and var training)
                parts.Add((Expertise.Contains(skill.Name) ? "專精" : "熟練", training));
            if (GearBonus(skill.Name, catalog) is not 0 and var gear)
                parts.Add(("道具與專長", gear));
            if (InjuryBonus(skill.Name, catalog) is not 0 and var hurt)
                parts.Add(("傷勢", hurt)); // 態-22
        }
        // 態-23：健康低於一半、四分之一時，所有檢定減值（戰鬥中不算：戰-章的傷害已經算過了，不再雪上加霜）。
        if (weakness && catalog is not null && NewWorld.Rpg.Injuries.HealthPenalty(Health, EffectiveMaxHealth(catalog)) is not 0 and var weak)
            parts.Add(("傷病", weak));
        return parts;
    }

    /// <summary>態-2：健康上限（含道具與專長的加成）。</summary>
    public int EffectiveMaxHealth(LifeCatalog? catalog) => Math.Max(3, MaxHealth + GearBonus("健康上限", catalog));

    /// <summary>態-22：傷勢對這項技能的減值。</summary>
    public int InjuryBonus(string key, LifeCatalog? catalog)
        => catalog is null ? 0 : Injuries.Select(i => i.Name).Distinct().Sum(n => catalog.Glossary.TryGetValue(("傷勢", n), out var g) ? g.Bonuses.GetValueOrDefault(key) : 0);
}

/// <summary>承-3：玩家的一個孩子。</summary>
/// <summary>承-10：一位先祖的生平摘要。</summary>
public sealed record AncestorInfo(string Name, DemoTempSex Sex, string Race, string Rank, int Age, string Cause, string[] Deeds);

public sealed class ChildInfo
{
    public required string Name { get; init; }
    public required DemoTempSex Sex { get; init; }

    /// <summary>出生那天的世界日。</summary>
    public required int BirthWorldDay { get; init; }

    public bool Alive { get; set; } = true;

    /// <summary>承-12：另一位父母（舊存檔、不詳＝空字串）。</summary>
    public string OtherParent { get; init; } = "";

    /// <summary>承-12、承-13：正室所生／其他配偶所生／後宮所生（<see cref="Harem"/>）。</summary>
    public int Standing { get; init; }

    /// <summary>血-6：天生帶著的血脈（沒有＝空字串）。</summary>
    public string Bloodline { get; init; } = "";

    public int AgeAt(int worldDay) => (worldDay - BirthWorldDay) / DemoSettlementHistory.DaysPerYear;
}
