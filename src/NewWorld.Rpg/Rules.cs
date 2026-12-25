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

/// <summary>企劃書 判-1、判-3～判-5、判-10、判-12：判定規則（2026-12-25 起屬性 1～20、d20 檢定）。</summary>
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

    /// <summary>【TEMP】判-6：熟練 +3（專精兩倍）。2026-12-25 試玩：+2 時戰死從 3.3% 升到 8.4%、騎士從 11% 掉到 8.3%。</summary>
    public const int TempProficiencyBonus = 3;

    /// <summary>判-4：d20。</summary>
    public const int Die = 20;

    /// <summary>判-8：屬性位階上限：凡人 20、英雄 24、傳說 30、半神 無上限。</summary>
    public static int ScoreCap(int tier) => tier switch
    {
        <= 0 => 20,
        1 => 24,
        2 => 30,
        _ => 999,
    };

    /// <summary>判-8：位階名稱。</summary>
    public static string TierName(int tier) => tier switch
    {
        <= 0 => "凡人",
        1 => "英雄",
        2 => "傳說",
        _ => "半神",
    };

    /// <summary>【TEMP】判-3：天賦＝4d6 去掉最低一顆的和（3～18）。</summary>
    public static int Talent(int threeBestOfFourD6) => threeBestOfFourD6;

    /// <summary>【TEMP】判-12：屬性加值＝（屬性－10）÷2，無條件捨去。</summary>
    public static int Modifier(int score) => (int)Math.Floor((score - 10) / 2.0);

    public static string Name(Ability ability) => AbilityNames[(int)ability];

    public static Ability? ParseAbility(string name)
    {
        var i = Array.IndexOf(AbilityNames, name);
        return i < 0 ? null : (Ability)i;
    }

    public static SkillDef? Skill(string name) => Skills.FirstOrDefault(s => s.Name == name);

    /// <summary>判-4、判-10：d20＋加值 ≥ 難度就成功；crits（戰鬥、製作）時擲出 20 一定成功、擲出 1 一定失敗。</summary>
    public static bool Succeeds(int roll, int bonus, int dc, bool crits)
        => crits && roll == Die || !(crits && roll == 1) && roll + bonus >= dc;

    /// <summary>判-10：大成功（＋1）、大失敗（－1）、都不是（0）。</summary>
    public static int Critical(int roll, bool crits) => !crits ? 0 : roll == Die ? 1 : roll == 1 ? -1 : 0;

    /// <summary>判-4：成功機率（一般事件 0～100%；戰鬥與製作 5%～95%，判-10）。</summary>
    public static double Chance(int bonus, int dc, bool crits = false)
    {
        var faces = Math.Clamp(Die + 1 - (dc - bonus), 0, Die);
        return (crits ? Math.Clamp(faces, 1, Die - 1) : faces) / (double)Die;
    }

    /// <summary>判-2：「＋5」「－1」「＋0」。</summary>
    public static string Signed(int value) => value < 0 ? $"－{-value}" : $"＋{value}";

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
