using System.Text.RegularExpressions;

namespace NewWorld.Rpg;

/// <summary>一段文字：一般文字，或帶類別的重要詞（企劃書 介-8）。</summary>
public sealed record LifeTextSegment(string Text, string? Category);

/// <summary>
/// 企劃書 介-8：事件文字裡的重要詞以 <c>[[類別:名稱]]</c> 標註（道具、技能、屬性、人物、地點）。
/// 介面依類別上色並顯示說明；命令列只顯示「名稱」。
/// </summary>
public static partial class LifeText
{
    public static readonly string[] Categories = { "道具", "專長", "技能", "屬性", "人物", "地點", "部屬", "稱號", "殘疾", "傷勢", "特質", "邪神", "血脈", "船" };

    [GeneratedRegex(@"\[\[(道具|專長|技能|屬性|人物|地點|部屬|稱號|殘疾|傷勢|特質|邪神|血脈|船):([^\[\]]+?)\]\]")]
    private static partial Regex Marked();

    public static string Mark(string category, string name) => $"[[{category}:{name}]]";

    public static IReadOnlyList<LifeTextSegment> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new List<LifeTextSegment>();
        var at = 0;
        foreach (Match m in Marked().Matches(text))
        {
            if (m.Index > at)
                result.Add(new LifeTextSegment(text[at..m.Index], null));
            result.Add(new LifeTextSegment(m.Groups[2].Value, m.Groups[1].Value));
            at = m.Index + m.Length;
        }
        if (at < text.Length)
            result.Add(new LifeTextSegment(text[at..], null));
        return result;
    }

    /// <summary>去掉標註，只留文字（命令列、傳記）。</summary>
    public static string Plain(string text) => Marked().Replace(text, "$2");

    /// <summary>文字裡標註的（類別, 名稱）。</summary>
    public static IEnumerable<(string Category, string Name)> Terms(string text)
        => Marked().Matches(text).Select(m => (m.Groups[1].Value, m.Groups[2].Value));
}
