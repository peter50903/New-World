namespace NewWorld.Rpg;

/// <summary>
/// 參-7：事件風格檢查。世界是中世紀魔法奇幻，事件文字不可出現 config/rpg/style_banned.csv 的中式、武俠用詞。
/// </summary>
public static class EventStyle
{
    private static readonly Lazy<IReadOnlyList<(string Word, string Use)>> Banned = new(() =>
        Csv.ReadEmbedded("style_banned.csv").Select(r => (r["詞"], r["改用"])).ToList());

    public static IReadOnlyList<(string Word, string Use)> BannedWords => Banned.Value;

    /// <summary>內建事件庫的風格問題，格式「事件編號：詞」。</summary>
    public static IReadOnlyList<string> BuiltInProblems()
    {
        var rows = Csv.ReadTree("events", "events.csv").Select(r => (Id: r["編號"], Row: r))
            .Concat(Csv.ReadTree("events", "event_options.csv").Select(r => (Id: r["事件"], Row: r)));
        return rows.SelectMany(x => Banned.Value
                .Where(b => string.Join("，", x.Row.Values).Contains(b.Word, StringComparison.Ordinal))
                .Select(b => $"{x.Id}：{b.Word}"))
            .Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>逐檔逐行掃描所有欄位；回傳中文說明（空清單＝通過）。</summary>
    public static IReadOnlyList<string> Problems(IEnumerable<(string Name, string Text)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var problems = new List<string>();
        foreach (var (name, text) in files)
        {
            var rows = Csv.Read(text, name);
            for (var i = 0; i < rows.Count; i++)
            {
                var line = string.Join("，", rows[i].Values);
                foreach (var (word, use) in Banned.Value)
                {
                    if (line.Contains(word, StringComparison.Ordinal))
                        problems.Add($"{name} 第 {i + 2} 行：「{word}」太中式或太武俠，請改用 {use}");
                }
            }
        }
        return problems;
    }
}
