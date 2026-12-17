using System.Globalization;

namespace NewWorld.Rpg;

/// <summary>
/// 職-6：各職業的名號與門檻（config/rpg/professions.csv）。有門檻的名號照計數升；沒有門檻的是頂端的特別名號
/// （團長、會長、神匠…），由事件或程式給，表裡只記下來、說明怎麼取得。
/// </summary>
public static class Professions
{
    /// <summary>職-6：一個名號——職業、第幾階、名號、門檻（空＝特別名號）、看哪個計數、怎麼取得。</summary>
    public sealed record Rank(string Profession, int Level, string Name, int? Threshold, string Counter, string Source);

    private static readonly Lazy<IReadOnlyList<Rank>> Loaded = new(() => Load(Csv.ReadEmbedded("professions.csv")));

    public static IReadOnlyList<Rank> All => Loaded.Value;

    /// <summary>職業的名稱（照表的順序）。</summary>
    public static IReadOnlyList<string> Names => All.Select(r => r.Profession).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>職-6：照門檻升的名號，由低到高。</summary>
    public static IReadOnlyList<(string Name, int Threshold)> Ladder(string profession)
    {
        var ladder = All.Where(r => r.Profession == profession && r.Threshold is not null).OrderBy(r => r.Level)
            .Select(r => (Name: r.Name, Threshold: r.Threshold!.Value)).ToArray();
        return ladder.Length > 0 ? ladder : throw new InvalidOperationException($"professions.csv 沒有職業「{profession}」。");
    }

    /// <summary>職-6：計數到了哪一階的名號（負數當 0）。</summary>
    public static string RankOf(string profession, int value)
        => Ladder(profession).Last(r => Math.Max(0, value) >= r.Threshold).Name;

    /// <summary>職-6：職業的特別名號（沒有門檻的，照階排）。</summary>
    public static IReadOnlyList<string> Specials(string profession)
        => All.Where(r => r.Profession == profession && r.Threshold is null).OrderBy(r => r.Level).Select(r => r.Name).ToList();

    /// <summary>讀表並驗證：每個職業的階從 0 連號、第一階門檻 0、門檻往上遞增、同一個計數、特別名號排在最後、都有「大師」一階。</summary>
    internal static IReadOnlyList<Rank> Load(IReadOnlyList<Dictionary<string, string>> rows)
    {
        var list = new List<Rank>();
        foreach (var r in rows)
        {
            var where = $"professions.csv {r["職業"]}:{r["名號"]}";
            if (!int.TryParse(r["階"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var level))
                throw new InvalidDataException($"{where}：階要是整數。");
            int? threshold = null;
            if (r["門檻"].Length > 0)
                threshold = int.TryParse(r["門檻"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var t) ? t : throw new InvalidDataException($"{where}：門檻要是整數或空白。");
            if (threshold is not null && r["計數"].Length == 0)
                throw new InvalidDataException($"{where}：有門檻就要寫看哪個計數。");
            list.Add(new Rank(r["職業"], level, r["名號"], threshold, r["計數"], r["取得"]));
        }
        foreach (var g in list.GroupBy(x => x.Profession, StringComparer.Ordinal))
        {
            var ranks = g.OrderBy(x => x.Level).ToList();
            if (!ranks.Select(x => x.Level).SequenceEqual(Enumerable.Range(0, ranks.Count)))
                throw new InvalidDataException($"professions.csv {g.Key}：階要從 0 連號。");
            var ladder = ranks.Where(x => x.Threshold is not null).ToList();
            if (ladder.Count == 0 || ladder[0].Threshold != 0 || ranks.Take(ladder.Count).Any(x => x.Threshold is null))
                throw new InvalidDataException($"professions.csv {g.Key}：有門檻的名號排在前面，第一階的門檻是 0。");
            if (ladder.Zip(ladder.Skip(1)).Any(p => p.Second.Threshold <= p.First.Threshold))
                throw new InvalidDataException($"professions.csv {g.Key}：門檻要往上遞增。");
            if (ladder.Select(x => x.Counter).Distinct(StringComparer.Ordinal).Count() != 1)
                throw new InvalidDataException($"professions.csv {g.Key}：同一個職業看同一個計數。");
            if (ladder.All(x => x.Name != "大師"))
                throw new InvalidDataException($"professions.csv {g.Key}：每個職業都要有「大師」一階（使用者 2026-12-17）。");
        }
        return list;
    }
}
