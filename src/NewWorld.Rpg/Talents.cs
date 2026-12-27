namespace NewWorld.Rpg;

/// <summary>New-World 賦-3：一種天賦的行為（config/rpg/talent_actions.csv 一行）。</summary>
public sealed record TalentAction(string Name, string Tag, IReadOnlyList<string> Talents, string Text, string? Check, int Dc,
    IReadOnlyList<LifeEffect> Success, string SuccessText, IReadOnlyList<LifeEffect> Failure, string FailureText);

/// <summary>New-World 賦-1～賦-6：天賦——特質、熟練與專精、專長，能多出選項、改變遇到的事。</summary>
public static class Talents
{
    /// <summary>賦-3：事件標籤（event_tags.csv 的「標籤」欄）。</summary>
    public static readonly IReadOnlyList<string> Tags = new[] { "動物", "怪物", "邪物", "傷者", "騙局", "迷路", "埋伏", "苦撐", "毒", "爭執", "盤問" };

    /// <summary>【TEMP】賦-3：一個事件最多多出幾個自動的天賦行為（手寫的天賦選項不算）。</summary>
    public const int TempMaxActions = 2;

    /// <summary>賦-3：自動的天賦行為的選項序號從這裡起算（存檔讀回時照序號重建）。</summary>
    public const int ActionNo = 3000;

    /// <summary>【TEMP】賦-4：和你的天賦有關的事件，權重加幾倍。</summary>
    public const int TempTalentWeight = 2;

    /// <summary>賦-3：遭遇或掛了對象的事件自動帶的標籤（野獸＝動物，其他怪物＝怪物，不死與魔族另外是邪物，人沒有）。</summary>
    public static IReadOnlyList<string> TagsOf(Being being) => being.Kind switch
    {
        "" => Array.Empty<string>(),
        "野獸" => new[] { "動物" },
        "不死" or "魔族" => new[] { "怪物", "邪物" },
        _ => new[] { "怪物" },
    };

    /// <summary>賦-1：天賦的名字合不合法（特質、專長的名字，或技能名）。</summary>
    internal static bool Known(string name, IReadOnlyDictionary<(string Category, string Name), GlossaryEntry> terms)
        => terms.ContainsKey(("特質", name)) || terms.ContainsKey(("專長", name)) || Rules.Skill(name) is not null;
}
