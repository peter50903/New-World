namespace NewWorld.Rpg;

/// <summary>企劃書 判-1：六屬性（SRD 5.2.1）。</summary>
public enum Ability
{
    Strength,
    Dexterity,
    Constitution,
    Intelligence,
    Wisdom,
    Charisma,
}

/// <summary>SRD 5.2.1 的技能與對應屬性。</summary>
public sealed record SkillDef(string Name, Ability Ability);

/// <summary>企劃書 判-1、判-3～判-5：判定規則。</summary>
public static class Rules
{
    private static readonly string[] AbilityNames = { "力量", "敏捷", "體質", "智力", "感知", "魅力" };

    public static readonly IReadOnlyList<SkillDef> Skills = new SkillDef[]
    {
        new("運動", Ability.Strength),
        new("特技", Ability.Dexterity), new("巧手", Ability.Dexterity), new("隱匿", Ability.Dexterity),
        new("奧秘", Ability.Intelligence), new("歷史", Ability.Intelligence), new("調查", Ability.Intelligence),
        new("自然", Ability.Intelligence), new("宗教", Ability.Intelligence),
        new("馴獸", Ability.Wisdom), new("洞察", Ability.Wisdom), new("醫藥", Ability.Wisdom),
        new("察覺", Ability.Wisdom), new("求生", Ability.Wisdom),
        new("欺瞞", Ability.Charisma), new("威嚇", Ability.Charisma), new("表演", Ability.Charisma), new("說服", Ability.Charisma),
    };

    /// <summary>【TEMP】判-6：熟練 +10（專精兩倍）。</summary>
    public const int TempProficiencyBonus = 10;

    /// <summary>判-8：屬性位階上限：凡人 99、英雄 119、傳說 149、半神 無上限。</summary>
    public static int ScoreCap(int tier) => tier switch
    {
        <= 0 => 99,
        1 => 119,
        2 => 149,
        _ => 9999,
    };

    /// <summary>判-8：位階名稱。</summary>
    public static string TierName(int tier) => tier switch
    {
        <= 0 => "凡人",
        1 => "英雄",
        2 => "傳說",
        _ => "半神",
    };

    /// <summary>【TEMP】判-3：天賦＝4d6 去掉最低一顆的和，換算成 20～80。</summary>
    public static int Talent(int threeBestOfFourD6) => (threeBestOfFourD6 - 3) * 4 + 20;

    /// <summary>【TEMP】判-5：難度（1～30）換算成目標值修正＝5×（11－難度）。</summary>
    public static int DifficultyModifier(int dc) => 5 * (11 - dc);

    public static string Name(Ability ability) => AbilityNames[(int)ability];

    public static Ability? ParseAbility(string name)
    {
        var i = Array.IndexOf(AbilityNames, name);
        return i < 0 ? null : (Ability)i;
    }

    public static SkillDef? Skill(string name) => Skills.FirstOrDefault(s => s.Name == name);

    /// <summary>判-4：百分骰擲出 ≤ 目標值就成功；擲 1 必成、擲 100 必敗。</summary>
    public static int SuccessThreshold(int target, int dc) => Math.Clamp(target + DifficultyModifier(dc), 1, 99);

    /// <summary>判-4：成功機率。advantage：1＝優勢（擲兩次取低）、－1＝劣勢（取高）。</summary>
    public static double Chance(int target, int dc, int advantage = 0)
    {
        var p = SuccessThreshold(target, dc) / 100.0;
        return advantage > 0 ? 1 - (1 - p) * (1 - p) : advantage < 0 ? p * p : p;
    }

    /// <summary>【TEMP】態-7：本心的區間名稱。</summary>
    public static string MoralityName(int morality) => morality switch
    {
        >= 60 => "聖潔",
        >= 20 => "善良",
        > -20 => "中庸",
        > -60 => "邪惡",
        _ => "墮落",
    };
}
