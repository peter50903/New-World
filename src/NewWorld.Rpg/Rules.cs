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

    /// <summary>【TEMP】判-3：第 1～4 級的熟練加值。</summary>
    public const int TempProficiencyBonus = 2;

    public static string Name(Ability ability) => AbilityNames[(int)ability];

    public static Ability? ParseAbility(string name)
    {
        var i = Array.IndexOf(AbilityNames, name);
        return i < 0 ? null : (Ability)i;
    }

    public static SkillDef? Skill(string name) => Skills.FirstOrDefault(s => s.Name == name);

    /// <summary>判-3：屬性調整值＝（屬性－10）÷2 無條件捨去。</summary>
    public static int Modifier(int score) => (int)Math.Floor((score - 10) / 2.0);

    /// <summary>判-4：d20＋加值 ≥ 難度 的成功機率（技能檢定不因擲出 20／1 自動成敗）。advantage：1＝優勢、－1＝劣勢。</summary>
    public static double Chance(int bonus, int dc, int advantage = 0)
    {
        var need = dc - bonus;
        var faces = need <= 1 ? 20 : need > 20 ? 0 : 21 - need;
        var p = faces / 20.0;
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
