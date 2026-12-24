namespace NewWorld.Rpg;

/// <summary>New-World 態-19 陣營（善惡×秩序的九宮格）與 態-20 性格傾向（勇敢、謙遜、清廉）。數值隱藏，只顯示文字。</summary>
public static class Temperament
{
    /// <summary>五條刻度：鍵、正的那一邊、負的那一邊。</summary>
    public static readonly IReadOnlyList<(string Key, string Plus, string Minus)> Axes = new[]
    {
        ("善惡", "善良", "邪惡"), ("秩序", "守序", "混亂"), ("勇敢", "勇敢", "膽怯"), ("謙遜", "謙遜", "傲慢"), ("清廉", "清廉", "貪婪"),
    };

    /// <summary>性格的三條刻度（陣營以外）。</summary>
    public static readonly IReadOnlyList<string> TraitKeys = new[] { "勇敢", "謙遜", "清廉" };

    public static readonly IReadOnlyList<string> Sides = Axes.SelectMany(a => new[] { a.Plus, a.Minus }).ToArray();

    public static readonly IReadOnlyList<string> Alignments = new[]
    {
        "守序善良", "中立善良", "混亂善良", "守序中立", "絕對中立", "混亂中立", "守序邪惡", "中立邪惡", "混亂邪惡",
    };

    /// <summary>【TEMP】態-19、態-20：偏過幾點才算有這個傾向（陣營的界線與性格「有點」的門檻）。</summary>
    public const int TempLeanThreshold = 20;

    /// <summary>【TEMP】行-4：違背本性時，偏過門檻的部分每幾點讓檢定加值少 1（判-4 d20）。</summary>
    public const int TempPenaltyDivisor = 10;

    private static readonly IReadOnlyDictionary<string, string> Strong = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["勇敢"] = "無畏", ["膽怯"] = "懦弱", ["謙遜"] = "謙卑", ["傲慢"] = "狂傲", ["清廉"] = "廉潔", ["貪婪"] = "貪得無厭",
    };

    public static bool IsKey(string key) => Axes.Any(a => a.Key == key && key != "善惡");

    public static int Value(Character c, string key) => key switch
    {
        "善惡" => c.Morality,
        "秩序" => c.Order,
        "勇敢" => c.Courage,
        "謙遜" => c.Humility,
        "清廉" => c.Integrity,
        _ => throw new ArgumentException($"沒有刻度「{key}」。", nameof(key)),
    };

    public static void Add(Character c, string key, int amount)
    {
        int Clamp(int v) => Math.Clamp(v + amount, -100, 100);
        switch (key)
        {
            case "秩序": c.Order = Clamp(c.Order); break;
            case "勇敢": c.Courage = Clamp(c.Courage); break;
            case "謙遜": c.Humility = Clamp(c.Humility); break;
            case "清廉": c.Integrity = Clamp(c.Integrity); break;
            default: throw new ArgumentException($"沒有刻度「{key}」。", nameof(key));
        }
    }

    /// <summary>往某一邊（例：膽怯）偏了多少；偏向另一邊是負數。</summary>
    public static int Lean(Character c, string side)
    {
        var axis = Axes.First(a => a.Plus == side || a.Minus == side);
        var v = Value(c, axis.Key);
        return axis.Plus == side ? v : -v;
    }

    public static bool Has(Character c, string side) => Lean(c, side) >= TempLeanThreshold;

    public static string Alignment(int morality, int order)
    {
        var good = morality >= TempLeanThreshold ? "善良" : morality <= -TempLeanThreshold ? "邪惡" : "中立";
        var law = order >= TempLeanThreshold ? "守序" : order <= -TempLeanThreshold ? "混亂" : "中立";
        return (law, good) is ("中立", "中立") ? "絕對中立" : law + good;
    }

    public static string Alignment(Character c) => Alignment(c.Morality, c.Order);

    /// <summary>態-20：顯示的性格詞（偏 20 以上，偏得多的排前面）。</summary>
    public static IReadOnlyList<string> Traits(Character c) => TraitKeys
        .Select(k => (Side: Value(c, k) >= 0 ? Axes.First(a => a.Key == k).Plus : Axes.First(a => a.Key == k).Minus, Lean: Math.Abs(Value(c, k))))
        .Where(x => x.Lean >= TempLeanThreshold).OrderByDescending(x => x.Lean).ThenBy(x => x.Side, StringComparer.Ordinal)
        .Select(x => x.Lean >= 80 ? Strong[x.Side] : x.Lean >= 50 ? x.Side : "有點" + x.Side).ToArray();

    /// <summary>角色卡上的「為人」：陣營・性格。</summary>
    public static string Describe(Character c) => string.Join("・", new[] { Alignment(c) }.Concat(Traits(c)));

    /// <summary>行-4：違背本性時目標值要扣多少。</summary>
    public static int Penalty(Character c, IEnumerable<string> against)
        => against.Sum(side => Math.Max(0, Lean(c, side) - TempLeanThreshold) / TempPenaltyDivisor);
}
