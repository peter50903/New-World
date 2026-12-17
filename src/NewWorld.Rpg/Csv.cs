using System.Text;

namespace NewWorld.Rpg;

/// <summary>RPG 設定表（config/rpg/*.csv，內嵌在組件裡）的最小 CSV 讀取器（RFC 4180：雙引號、逗號、換行）。</summary>
internal static class Csv
{
    public static IReadOnlyList<Dictionary<string, string>> ReadEmbedded(string fileName)
    {
        var assembly = typeof(Csv).Assembly;
        using var stream = assembly.GetManifestResourceStream($"rpg.{fileName}")
            ?? throw new InvalidOperationException($"找不到設定表 config/rpg/{fileName}。");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Read(reader.ReadToEnd(), fileName);
    }

    /// <summary>
    /// 參-21：讀一個資料夾裡的表並依路徑順序合併——<c>ReadTree("events", "events.csv")</c> 讀 config/rpg/events/*/events.csv，
    /// <c>ReadTree("glossary")</c> 讀 config/rpg/glossary/*.csv。
    /// </summary>
    public static IReadOnlyList<Dictionary<string, string>> ReadTree(string folder, string? fileName = null)
    {
        var assembly = typeof(Csv).Assembly;
        var prefix = $"rpg.{folder}/";
        var names = assembly.GetManifestResourceNames()
            .Select(n => (Resource: n, Path: n.Replace('\\', '/')))
            .Where(n => n.Path.StartsWith(prefix, StringComparison.Ordinal)
                && (fileName is null || n.Path.EndsWith("/" + fileName, StringComparison.Ordinal)))
            .OrderBy(n => n.Path, StringComparer.Ordinal)
            .ToList();
        if (names.Count == 0)
            throw new InvalidOperationException($"找不到設定表 config/rpg/{folder}/{(fileName is null ? "" : "*/" + fileName)}。");
        var rows = new List<Dictionary<string, string>>();
        foreach (var (resource, path) in names)
        {
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            rows.AddRange(Read(reader.ReadToEnd(), "config/rpg/" + path["rpg.".Length..]));
        }
        return rows;
    }

    public static IReadOnlyList<Dictionary<string, string>> Read(string text, string name)
    {
        var rows = Parse(text);
        if (rows.Count == 0)
            throw new InvalidDataException($"設定表 {name} 是空的。");
        var header = rows[0];
        var result = new List<Dictionary<string, string>>();
        for (var i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.Count == 1 && row[0].Length == 0)
                continue;
            if (row.Count != header.Count)
                throw new InvalidDataException($"設定表 {name} 第 {i + 1} 行有 {row.Count} 欄，表頭有 {header.Count} 欄。");
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var c = 0; c < header.Count; c++)
                dict[header[c]] = row[c].Trim();
            result.Add(dict);
        }
        return result;
    }

    private static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (ch == '"')
                    quoted = false;
                else
                    field.Append(ch);
                continue;
            }
            switch (ch)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    row.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    row.Add(field.ToString());
                    field.Clear();
                    rows.Add(row);
                    row = new List<string>();
                    break;
                default:
                    field.Append(ch);
                    break;
            }
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }
}
