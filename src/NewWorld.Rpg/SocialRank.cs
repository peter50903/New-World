namespace NewWorld.Rpg;

/// <summary>
/// 態-12、態-13：目前身分。出生時等於出身，之後隨人生改變（受封、祝聖、被逐、破產）。
/// 事件用 `身分=…` 標明適用的階層；可以寫單一身分，也可以寫群組（平民、上流）。
/// </summary>
public static class SocialRank
{
    /// <summary>所有身分，由低到高。</summary>
    public static readonly string[] All = { "流民", "農民", "工匠", "士兵", "商人", "神職", "騎士", "貴族", "王族" };

    /// <summary>條件可用的群組名稱。</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Groups = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["平民"] = new[] { "流民", "農民", "工匠", "士兵", "商人" },
        ["上流"] = new[] { "騎士", "貴族", "王族" },
    };

    /// <summary>身分高低（All 的位置）。</summary>
    public static int Level(string name) => Array.IndexOf(All, name);

    public static bool IsRank(string name) => All.Contains(name, StringComparer.Ordinal);

    public static bool IsRankOrGroup(string name) => IsRank(name) || Groups.ContainsKey(name);

    /// <summary>把「平民|神職」展開成實際身分。</summary>
    public static IEnumerable<string> Expand(string value)
        => value.Split('|').SelectMany(v => Groups.TryGetValue(v, out var g) ? g : new[] { v });

    /// <summary>【TEMP】時-13：每半年的生活開銷。</summary>
    public static int LivingCost(string rank) => rank switch
    {
        "流民" => 1,
        "農民" or "神職" => 2,
        "工匠" or "士兵" => 3,
        "商人" => 5,
        "騎士" => 6,
        "貴族" => 10,
        "王族" => 15,
        _ => 3,
    };

    /// <summary>【TEMP】時-13：騎士、貴族、王族每半年的封地或俸祿收入。</summary>
    public static int Stipend(string rank) => rank switch
    {
        "騎士" => 5,
        "貴族" => 10,
        "王族" => 20,
        _ => 0,
    };
}
