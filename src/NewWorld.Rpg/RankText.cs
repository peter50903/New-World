using System.Text.RegularExpressions;

namespace NewWorld.Rpg;

/// <summary>
/// 態-14：依目前身分替換的文字（config/rpg/rank_text.csv：身分,鍵,文字）。
/// 事件文字寫 {爵:鍵}；先找完全相同的身分，再找它所屬的群組（貴族、上流、平民），最後找「任何」。
/// </summary>
public static partial class RankText
{
    private static readonly Lazy<Dictionary<(string Rank, string Key), string>> Table = new(() =>
        Csv.ReadEmbedded("rank_text.csv").ToDictionary(r => (r["身分"], r["鍵"]), r => r["文字"]));

    [GeneratedRegex(@"\{爵:([^}]+)\}")]
    private static partial Regex Token();

    /// <summary>表裡有的鍵。</summary>
    public static IReadOnlySet<string> Keys { get; } = new HashSet<string>(Table.Value.Keys.Select(k => k.Key), StringComparer.Ordinal);

    /// <summary>文字裡用到的鍵。</summary>
    public static IEnumerable<string> KeysIn(string text) => Token().Matches(text).Select(m => m.Groups[1].Value);

    public static string Lookup(string rank, string key)
    {
        var table = Table.Value;
        if (table.TryGetValue((rank, key), out var exact))
            return exact;
        foreach (var group in new[] { "貴族", "上流", "平民" })
        {
            if (SocialRank.Groups[group].Contains(rank, StringComparer.Ordinal) && table.TryGetValue((group, key), out var g))
                return g;
        }
        return table.TryGetValue(("任何", key), out var any) ? any : "";
    }

    public static string Fill(string text, string rank) => Token().Replace(text, m => Lookup(rank, m.Groups[1].Value));
}
