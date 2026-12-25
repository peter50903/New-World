using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>人-1：具名人物（家人、結識的人、世上的大人物）。</summary>
public sealed class Person
{
    public required string Name { get; init; }
    public required DemoTempSex Sex { get; init; }
    public required string Race { get; init; }

    /// <summary>出生那天的世界日（比現在晚＝還沒出生的弟妹）。</summary>
    public required int BirthWorldDay { get; init; }

    /// <summary>人-1：家人的身分——父親、母親、手足、配偶（空＝不是家人）。</summary>
    public string Kin { get; set; } = "";

    /// <summary>人-2：和你的關係（空＝沒有特別的關係）。</summary>
    public string Relation { get; set; } = "";

    /// <summary>人-2：這段關係的起因。</summary>
    public string Reason { get; set; } = "";

    /// <summary>人-3：看不見的好感（－100～100）。</summary>
    public int Opinion { get; set; }

    public string Rank { get; set; } = "";
    public bool Alive { get; set; } = true;
    public string Death { get; set; } = "";

    /// <summary>人-5：他自己的配偶（空＝未婚）。</summary>
    public string Spouse { get; set; } = "";

    /// <summary>人-1：歷史引擎裡的真實人物（0＝不是）與他所在的聚落。</summary>
    public long EngineId { get; init; }

    public int EngineSettlement { get; init; }

    /// <summary>人-4：和你之間的共同記憶（最新的在前）。</summary>
    public List<string> Memories { get; } = new();

    /// <summary>人-9：威勢（0＝無名小卒～4＝名震天下）。</summary>
    public int Power { get; set; }

    /// <summary>人-12：強項、弱點（空＝還沒結仇過）；弱點打探到了沒有。</summary>
    public string Strength { get; set; } = "";

    public string Weakness { get; set; } = "";
    public bool WeaknessKnown { get; set; }

    /// <summary>人-11：傷疤（先留下的在前）。</summary>
    public List<string> Scars { get; } = new();

    /// <summary>人-10：交手紀錄（勝、敗、逃、饒、辱、殺、弒＝他殺了你；繼承來的：弒父、弒母、仇父、仇母）。</summary>
    public List<string> Bouts { get; } = new();

    /// <summary>人-11：死裡逃生——你以為他死了（Alive＝false），到 ReturnDay 那天回來。</summary>
    public bool Hidden { get; set; }

    /// <summary>人-19：這個人正在遭遇的大事（落魄、生病、受傷、入獄、被通緝、被欺負、過世；沒有＝空字串），以及問過玩家的種類。</summary>
    public string Trouble { get; set; } = "";
    public HashSet<string> TroublesAsked { get; } = new(StringComparer.Ordinal);

    /// <summary>人-19：落魄前的身分（接回家奉養時恢復）。</summary>
    public string RankBeforeFall { get; set; } = "";

    public int ReturnDay { get; set; }

    /// <summary>人-11、人-13：剛死裡逃生回來、剛背叛你（事件條件 宿敵:歸來、宿敵:背叛 用掉就清除）。</summary>
    public bool Returned { get; set; }

    public bool Betrayed { get; set; }

    /// <summary>人-17：他就是你這一生唯一的宿敵（之後死了、和好、被收服都還是他）。</summary>
    public bool IsNemesis { get; set; }

    /// <summary>承-11：曾是你的伴侶（進過後宮或成了配偶；偉業「後宮之主」數這個）。</summary>
    public bool Intimate { get; set; }

    public int AgeAt(int worldDay) => (worldDay - BirthWorldDay) / DemoSettlementHistory.DaysPerYear;

    public bool BornBy(int worldDay) => BirthWorldDay <= worldDay;

    internal PersonSave ToSave() => new(Name, Sex, Race, BirthWorldDay, Kin, Relation, Reason, Opinion, Rank, Alive, Death, Spouse, EngineId, EngineSettlement, Memories.ToArray())
    {
        Power = Power, Strength = Strength, Weakness = Weakness, WeaknessKnown = WeaknessKnown, Scars = Scars.ToArray(), Bouts = Bouts.ToArray(),
        Hidden = Hidden, ReturnDay = ReturnDay, Returned = Returned, Betrayed = Betrayed, IsNemesis = IsNemesis, Intimate = Intimate,
        Trouble = Trouble, TroublesAsked = TroublesAsked.ToArray(), RankBeforeFall = RankBeforeFall,
    };

    internal static Person FromSave(PersonSave s)
    {
        var p = new Person
        {
            Name = s.Name, Sex = s.Sex, Race = s.Race, BirthWorldDay = s.BirthWorldDay, Kin = s.Kin, Relation = s.Relation, Reason = s.Reason,
            Opinion = s.Opinion, Rank = s.Rank, Alive = s.Alive, Death = s.Death, Spouse = s.Spouse, EngineId = s.EngineId, EngineSettlement = s.EngineSettlement,
        };
        p.Memories.AddRange(s.Memories);
        p.Power = s.Power;
        p.Strength = s.Strength ?? "";
        p.Weakness = s.Weakness ?? "";
        p.WeaknessKnown = s.WeaknessKnown;
        p.Scars.AddRange(s.Scars ?? Array.Empty<string>());
        p.Bouts.AddRange(s.Bouts ?? Array.Empty<string>());
        p.Hidden = s.Hidden;
        p.Trouble = s.Trouble ?? ""; // 人-19
        p.TroublesAsked.UnionWith(s.TroublesAsked ?? Array.Empty<string>());
        p.RankBeforeFall = s.RankBeforeFall ?? "";
        p.ReturnDay = s.ReturnDay;
        p.Returned = s.Returned;
        p.Betrayed = s.Betrayed;
        p.IsNemesis = s.IsNemesis || s.Relation == "宿敵"; // 舊存檔：當時的宿敵就是那一個
        p.Intimate = s.Intimate;
        return p;
    }
}

/// <summary>人-1：存檔用的人物。</summary>
public sealed record PersonSave(string Name, DemoTempSex Sex, string Race, int BirthWorldDay, string Kin, string Relation, string Reason, int Opinion,
    string Rank, bool Alive, string Death, string Spouse, long EngineId, int EngineSettlement, string[] Memories)
{
    // 人-9～人-15：宿敵（舊存檔沒有這些欄位＝預設值）。
    public int Power { get; init; }

    /// <summary>人-19：正在遭遇的大事、問過的種類、落魄前的身分（舊存檔沒有＝沒有）。</summary>
    public string? Trouble { get; init; }
    public string[]? TroublesAsked { get; init; }
    public string? RankBeforeFall { get; init; }
    public string? Strength { get; init; }
    public string? Weakness { get; init; }
    public bool WeaknessKnown { get; init; }
    public string[]? Scars { get; init; }
    public string[]? Bouts { get; init; }
    public bool Hidden { get; init; }
    public int ReturnDay { get; init; }
    public bool Returned { get; init; }

    /// <summary>承-11：曾是伴侶（舊存檔＝否）。</summary>
    public bool Intimate { get; init; }
    public bool Betrayed { get; init; }
    public bool IsNemesis { get; init; }
}

/// <summary>人-2、人-3：關係類型與態度的文字。</summary>
public static class Relations
{
    /// <summary>人-2：關係類型（照 CK3）。</summary>
    public static readonly IReadOnlyList<string> All = new[] { "朋友", "摯友", "對手", "宿敵", "戀人", "導師", "學生", "恩人", "欠你人情", "效忠", "後宮" };

    /// <summary>【TEMP】人-3：剛建立關係時的好感，也是一般好感慢慢淡回去的地方。</summary>
    public static int BaseOpinion(string relation) => relation switch
    {
        "摯友" => 90,
        "朋友" => 40,
        "對手" => -40,
        "宿敵" => -90,
        "戀人" => 70,
        "導師" or "學生" => 50,
        "恩人" => 40,
        "欠你人情" => 60,
        "效忠" => 30,
        "後宮" => 50, // 承-11
        _ => 0,
    };

    /// <summary>人-3：摯友、宿敵這種強烈的關係，好感不會淡掉。</summary>
    public static bool Strong(string relation) => relation is "摯友" or "宿敵";

    /// <summary>人-3：好感只用文字描述。</summary>
    public static string Attitude(int opinion) => opinion switch
    {
        >= 80 => "對你推心置腹",
        >= 50 => "很信任你",
        >= 20 => "對你有好感",
        > -20 => "對你不冷不熱",
        > -50 => "不太喜歡你",
        > -80 => "對你懷恨在心",
        _ => "恨你入骨",
    };

    /// <summary>關係在畫面上的說法。</summary>
    public static string Label(string relation) => relation switch { "欠你人情" => "欠你人情的人", "效忠" => "效忠你的人", _ => relation };

    /// <summary>人-9：對手、宿敵是專屬的敵人。</summary>
    public static bool Hostile(string relation) => relation is "對手" or "宿敵";
}

/// <summary>New-World 承-11～承-16：後宮。</summary>
public static class Harem
{
    /// <summary>承-16：條件 後宮:狀態。</summary>
    public static readonly IReadOnlyList<string> States = new[] { "任何", "怨恨", "奴隸", "無子女", "有子女" };

    /// <summary>承-16：效果 對方身分:X（自由民＝還他自由，身分變成平民）。</summary>
    public static readonly IReadOnlyList<string> Roles = new[] { "奴隸", "僕人", "護衛", "自由民" };

    /// <summary>承-17：條件 手足:成年|後宮；承-18：條件 偷情:進行中。</summary>
    public static readonly IReadOnlyList<string> SiblingStates = new[] { "成年", "後宮" };

    public static readonly IReadOnlyList<string> AffairStates = new[] { "進行中" };

    /// <summary>【TEMP】承-18：姦情敗露時的震懾——難度、地位每差一階的加減、不敢聲張的人剩下的好感。</summary>
    public const int TempCuckoldDc = 13, TempCuckoldStandingStep = 2, TempCuckoldOpinion = -40;

    /// <summary>承-14：婚姻教義的三種說法（條件 婚姻=X）。</summary>
    public static readonly IReadOnlyList<string> Norms = new[] { "一夫一妻", "複數婚姻", "婚姻自由" };

    /// <summary>【TEMP】承-15：好感這麼低以下算「怨恨」；後宮裡的奴隸好感淡回這裡（還他自由才回到 50）。</summary>
    public const int TempResentOpinion = -50, TempSlaveOpinion = -20;

    /// <summary>承-11：後宮裡的人至少這個年紀（相當人類）；路線事件也寫 年齡>=18。</summary>
    public const int AdultHumanYears = 18;

    /// <summary>承-12：子女的出身——正室所生（含舊存檔、不詳）、其他配偶所生、後宮所生。</summary>
    public const int Primary = 0, OtherSpouse = 1, Baseborn = 2;
}

/// <summary>人-9～人-15：宿敵系統（參照《中土世界：戰爭之影》）。</summary>
public static class Nemesis
{
    /// <summary>【TEMP】人-9：威勢的說法（0～4）。</summary>
    public static readonly IReadOnlyList<string> Powers = new[] { "無名小卒", "小有名氣", "一方之霸", "威震一國", "名震天下" };

    public const int MaxPower = 4;

    /// <summary>人-12：強項（和他較量時這個技能比較難）。</summary>
    public static readonly IReadOnlyList<(string Name, string Skill)> Strengths = new[]
    {
        ("身經百戰", "運動"), ("疑心病重", "欺瞞"), ("天不怕地不怕", "威嚇"), ("耳目眾多", "隱匿"), ("鐵石心腸", "說服"), ("城府極深", "洞察"), ("通曉巫術", "奧秘"),
    };

    /// <summary>人-12：弱點（打探到之後，和他較量時這個技能比較容易）。</summary>
    public static readonly IReadOnlyList<(string Name, string Skill)> Weaknesses = new[]
    {
        ("貪財", "說服"), ("好酒", "隱匿"), ("脾氣暴躁", "欺瞞"), ("迷信", "宗教"), ("膽小", "威嚇"), ("舊傷未癒", "運動"), ("粗心大意", "巧手"), ("愛聽奉承", "表演"),
    };

    /// <summary>人-11：死裡逃生留下的傷疤（接在「他」後面）。</summary>
    public static readonly IReadOnlyList<string> Scars = new[]
    {
        "半邊臉被燒得面目全非", "少了一隻眼睛", "左手換成了一隻鐵鉤", "脖子上多了一道從耳下劃到鎖骨的刀疤", "走起路來一跛一跛", "胸口留著一個沒癒合好的箭傷",
    };

    /// <summary>人-10：效果 交手:結果。</summary>
    public static readonly IReadOnlyList<string> Bouts = new[] { "勝", "敗", "逃", "饒", "辱", "殺" };

    /// <summary>人-11～人-14：條件 宿敵:狀態。</summary>
    public static readonly IReadOnlyList<string> States = new[] { "歸來", "背叛", "得勢", "弱點不明", "弱點已知" };

    /// <summary>【TEMP】人-12、人-13：和他較量時，每級威勢加多少難度；強項加多少；已知弱點減多少；效忠的人給的加成。</summary>
    public const int TempDcPerPower = 1, TempStrengthDc = 2, TempWeaknessDc = 3, TempSwornBonus = 1;

    public static string SkillOf(string trait)
        => Strengths.Concat(Weaknesses).FirstOrDefault(t => t.Name == trait).Skill ?? "";

    public static string PowerName(int power) => Powers[Math.Clamp(power, 0, MaxPower)];

    /// <summary>人-10：{上次交手}——上一次交手的結果（he＝他／她）。</summary>
    public static string LastBout(Person p, string he) => p.Bouts.LastOrDefault() switch
    {
        "勝" => $"你上次打敗了{he}",
        "敗" => $"{he}上次打敗了你",
        "逃" => $"你上次從{he}手裡逃走",
        "饒" => $"你上次饒了{he}一命",
        "辱" => $"你上次當眾羞辱了{he}",
        "殺" => $"你以為已經殺了{he}",
        "弒" => $"{he}殺了你",
        "弒父" => $"{he}害死了你的父親",
        "弒母" => $"{he}害死了你的母親",
        "仇父" => $"{he}是你父親的宿敵",
        "仇母" => $"{he}是你母親的宿敵",
        _ => "你們還沒真正交過手",
    };
}
