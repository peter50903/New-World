using System.Globalization;

namespace NewWorld.Rpg;

/// <summary>賦-8：一種題材（事件的內容講什麼：礦、酒館、魔法…），照關鍵字自動標在事件上。</summary>
public sealed record Theme(string Name, string Saying, IReadOnlyList<string> Keywords);

/// <summary>
/// 賦-7、賦-8（2026-12-27 遊玩反饋第 28 條：「角色的構成應該分為三種，數值型…天賦型…第三種則是上述兩種的綜合型」）：
/// 特質、專長、種族特長分成數值型、天賦型、綜合型；天賦型與綜合型帶「特性」——更容易遇到某類事（多遇）、某類事拿手（專長於）、
/// 成長加快（成長）、改變規則（規則）。清單在 <c>config/rpg/trait_kinds.csv</c>，題材在 <c>config/rpg/themes.csv</c>。沒列的都是數值型。
/// </summary>
public static class TraitKinds
{
    public static readonly IReadOnlyList<string> Kinds = new[] { "數值", "天賦", "綜合" };

    public static readonly IReadOnlyList<string> FeatureKeys = new[] { "多遇", "專長於", "成長", "規則" };

    public static readonly IReadOnlyList<string> Rules = new[] { "重擲", "不倒", "傷減半", "好得快", "先機", "學得快" };

    /// <summary>【TEMP】賦-8：多遇的事件權重幾倍；專長於的事件檢定加多少；成長加快幾成（%）。</summary>
    public const int TempThemeWeight = 2, TempThemeBonus = 3, TempGrowthPercent = 50;

    private static readonly Lazy<IReadOnlyList<Theme>> LoadedThemes = new(() => Csv.ReadEmbedded("themes.csv")
        .Select(r => new Theme(r["題材"], r["說法"], r["關鍵字"].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))).ToArray());

    private static readonly Lazy<IReadOnlyDictionary<(string Category, string Name), (string Kind, IReadOnlyList<(string Key, string Value)> Features)>> Loaded = new(() =>
        Csv.ReadEmbedded("trait_kinds.csv").ToDictionary(r => (r["類別"], r["名稱"]), r => (r["類型"],
            (IReadOnlyList<(string, string)>)r["特性"].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(f => f.Split(':', 2)).Select(p => (p[0], p.Length > 1 ? p[1] : "")).ToArray())));

    public static IReadOnlyList<Theme> Themes => LoadedThemes.Value;

    public static IEnumerable<(string Category, string Name)> Listed => Loaded.Value.Keys;

    /// <summary>這個特質或專長是哪一型（沒列＝數值）。</summary>
    public static string KindOf(string category, string name) => Loaded.Value.TryGetValue((category, name), out var k) ? k.Kind : "數值";

    public static IReadOnlyList<(string Key, string Value)> FeaturesOf(string category, string name)
        => Loaded.Value.TryGetValue((category, name), out var k) ? k.Features : Array.Empty<(string, string)>();

    /// <summary>事件的題材：標題與內容裡出現題材的關鍵字。</summary>
    public static IReadOnlyList<string> ThemesOf(string title, string text)
        => Themes.Where(t => t.Keywords.Any(w => title.Contains(w, StringComparison.Ordinal) || text.Contains(w, StringComparison.Ordinal))).Select(t => t.Name).ToArray();

    public static string SayingOf(string theme) => Themes.FirstOrDefault(t => t.Name == theme)?.Saying ?? theme;

    /// <summary>特性給玩家看的說法。</summary>
    public static string Describe(string key, string value) => key switch
    {
        "多遇" => $"比較常遇到{SayingOf(value)}的事",
        "專長於" => $"和{SayingOf(value)}有關的事，檢定 +{TempThemeBonus}",
        "成長" => $"「{value}」累積得快一半",
        "規則" => value switch
        {
            "重擲" => "一年一次，失敗的檢定自動重擲",
            "不倒" => "一年一次，致命的傷只讓你倒下、不會死",
            "傷減半" => "受的傷減半",
            "好得快" => "傷好得快一倍",
            "先機" => "每一仗都能閃開對手的第一記",
            "學得快" => "找老師學技能只要半價",
            _ => value,
        },
        _ => $"{key}:{value}",
    };

    /// <summary>名詞說明與特質選項用：「天賦型：比較常遇到動物的事；和動物有關的事，檢定 +3」。</summary>
    public static string Summary(string category, string name)
    {
        var kind = KindOf(category, name);
        var features = FeaturesOf(category, name);
        return features.Count == 0 ? $"{kind}型" : $"{kind}型：{string.Join("；", features.Select(f => Describe(f.Key, f.Value)))}";
    }

    /// <summary>讀檔檢查：類型、特性、題材、規則都要認得。</summary>
    public static void Validate(LifeCatalog catalog)
    {
        foreach (var ((category, name), (kind, features)) in Loaded.Value)
        {
            if (!catalog.Glossary.ContainsKey((category, name)))
                throw new InvalidDataException($"trait_kinds.csv：{category}「{name}」不在名詞表。");
            if (!Kinds.Contains(kind))
                throw new InvalidDataException($"trait_kinds.csv：{name} 的類型「{kind}」要寫 {string.Join("、", Kinds)}。");
            if (kind != "數值" && features.Count == 0)
                throw new InvalidDataException($"trait_kinds.csv：{name} 是{kind}型，要寫特性。");
            foreach (var (key, value) in features)
            {
                var ok = key switch
                {
                    "多遇" or "專長於" => Themes.Any(t => t.Name == value),
                    "成長" => value.Length > 0,
                    "規則" => Rules.Contains(value),
                    _ => false,
                };
                if (!ok)
                    throw new InvalidDataException($"trait_kinds.csv：{name} 的特性「{key}:{value}」不認得。");
            }
        }
    }
}
