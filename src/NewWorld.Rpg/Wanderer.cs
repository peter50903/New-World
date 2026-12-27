namespace NewWorld.Rpg;

/// <summary>市-9：流浪商人的一件貨（名字、價錢、是不是贗品）。</summary>
public sealed record WandererGood(string Name, int Price, bool Fake);

/// <summary>市-9：一次流浪商人的來訪（貨色、殺過價沒、驗過貨沒）。</summary>
public sealed class WandererVisit
{
    public required int Day { get; init; }

    public required List<WandererGood> Goods { get; init; }

    public bool Haggled { get; set; }

    public bool Verified { get; set; }
}

/// <summary>
/// 市-9（2026-12-27 遊玩反饋第 26 條：「幫我增加流浪商人事件，有機率出現，出現時有機率可以買到超級昂貴但是強力的東西」）：
/// 偶爾出現的流浪商人，賣市集買不到的稀有、極稀有，有時還有傳說的東西（神器不賣，使用者回答）；價錢很高、可以殺價、驗貨，也可能是贗品或詛咒。
/// 貨色清單在 <c>config/rpg/wanderer.csv</c>。
/// </summary>
public static class Wanderer
{
    /// <summary>流浪商人的事件（第一件：見到篷車；第二件：掀開帆布看貨）。</summary>
    public const string MeetEvent = "WM01", GoodsEvent = "WM02";

    /// <summary>看貨時正在看的記號（看完拿掉）。</summary>
    public const string HereMark = "流浪商人在此";

    /// <summary>買貨選項的序號起點（存檔讀回時照序號重建）。</summary>
    public const int OptionNo = 5000;

    public static readonly IReadOnlyList<string> Actions = new[] { "看貨", "驗貨", "殺價", "偷" };

    /// <summary>【TEMP】市-9：這一次帶著傳說貨的機率、極稀有與傳說的貨是贗品的機率、殺價成功打幾折（%）。</summary>
    public const int TempLegendPercent = 35, TempFakePercent = 25, TempHagglePercent = 80;

    private static readonly Lazy<IReadOnlyList<(string Name, int Price)>> Loaded = new(() =>
        Csv.ReadEmbedded("wanderer.csv").Select(r => (r["道具"], int.Parse(r["價錢"], System.Globalization.CultureInfo.InvariantCulture))).ToArray());

    public static IReadOnlyList<(string Name, int Price)> Pool => Loaded.Value;

    /// <summary>這一次帶來的貨：稀有一件、極稀有一件，再看機率多一件傳說（否則多一件稀有或極稀有）。照日子與名字算，存檔讀檔一樣。</summary>
    public static List<WandererGood> Stock(LifeCatalog catalog, string seed)
    {
        var hash = 2166136261u;
        foreach (var ch in seed)
            hash = (hash ^ ch) * 16777619u;
        int Roll(int n) { hash = hash * 1103515245u + 12345u; return (int)((hash >> 8) % (uint)Math.Max(1, n)); }
        string Rarity(string name) => catalog.Glossary.TryGetValue(("道具", name), out var g) ? g.Rarity : "";
        var byRarity = Pool.GroupBy(p => Rarity(p.Name)).ToDictionary(g => g.Key, g => g.ToList());
        var picks = new List<(string Name, int Price)>();
        void Take(string rarity)
        {
            if (!byRarity.TryGetValue(rarity, out var list))
                return;
            var left = list.Where(x => picks.All(p => p.Name != x.Name)).ToList();
            if (left.Count > 0)
                picks.Add(left[Roll(left.Count)]);
        }
        Take("稀有");
        Take("極稀有");
        Take(Roll(100) < TempLegendPercent ? "傳說" : Roll(2) == 0 ? "稀有" : "極稀有");
        return picks.Select(p => new WandererGood(p.Name, p.Price,
            Rarity(p.Name) is "極稀有" or "傳說" && !(catalog.Glossary.TryGetValue(("道具", p.Name), out var g) && g.Cursed) && Roll(100) < TempFakePercent)).ToList();
    }
}
