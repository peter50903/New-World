namespace WorldSimulation.Core.World.Demo;

/// <summary>
/// New-World 匠-5：傳說武具（使用者 2026-12-17：史書記下名匠與傳說武具；傳說武具留在世界上傳承）。
/// 由詔令推得、不另存：打造（<see cref="DemoDecreeKind.Relic"/>）、有人拿走（<see cref="DemoDecreeKind.RelicClaimed"/>）、
/// 持有的人死了、留在世上（<see cref="DemoDecreeKind.RelicReleased"/>）。詔令的 <see cref="DemoDecree.Policy"/>＝「道具名|武具名」。
/// </summary>
public static class DemoRelics
{
    /// <summary>一件傳說武具：道具名、武具名、打造的人、打造的週。</summary>
    public sealed record Relic(string Item, string Name, string Smith, int Week);

    /// <summary>詔令的「道具名|武具名」。</summary>
    public static string Key(string item, string name) => $"{item}|{name}";

    /// <summary>現在留在世上、沒有人拿著的傳說武具（最後一筆是「留在世上」；照打造的先後）。</summary>
    public static IReadOnlyList<Relic> Free(IEnumerable<DemoDecree> decrees)
    {
        ArgumentNullException.ThrowIfNull(decrees);
        var forged = new Dictionary<string, Relic>(StringComparer.Ordinal);
        var free = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in decrees)
        {
            if (d.Kind is not (DemoDecreeKind.Relic or DemoDecreeKind.RelicClaimed or DemoDecreeKind.RelicReleased) || d.Policy.Split('|') is not [var item, var name])
                continue;
            if (d.Kind == DemoDecreeKind.Relic && !forged.ContainsKey(d.Policy))
                forged[d.Policy] = new Relic(item, name, d.Person, d.Week);
            if (d.Kind == DemoDecreeKind.RelicReleased)
                free.Add(d.Policy);
            else
                free.Remove(d.Policy);
        }
        return forged.Where(kv => free.Contains(kv.Key)).Select(kv => kv.Value).OrderBy(r => r.Week).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();
    }
}
