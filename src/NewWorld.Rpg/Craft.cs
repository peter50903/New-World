namespace NewWorld.Rpg;

/// <summary>New-World 匠-1～匠-6：行當、名號、材料、打造的品質與成品、附魔、傳說武具的名字。</summary>
public static class Craft
{
    /// <summary>匠-1：行當與能做的東西。</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Trades = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["鐵匠"] = new[] { "武器", "護甲" }, ["金匠"] = new[] { "飾品" }, ["煉金術士"] = new[] { "藥水" },
    };

    public static IReadOnlyList<string> TradeNames { get; } = new[] { "鐵匠", "金匠", "煉金術士" };

    public static IReadOnlyList<string> Kinds { get; } = new[] { "武器", "護甲", "飾品", "藥水" };

    /// <summary>
    /// 匠-2、職-6：名號與作品門檻（學徒、工匠、名匠、大師；神匠＝打出神器的大師；數值在 professions.csv）。
    /// 2026-12-17 試玩（凍結小地圖、前史 150 年，1849 生；門檻 3／8／15、每段委託 25%）：當過匠人的人死時 280／337 是大師、神匠 2.2%——升得太快。
    /// </summary>
    public static readonly IReadOnlyList<(string Name, int Works)> Ranks = Professions.Ladder("匠人").Select(r => (Name: r.Name, Works: r.Threshold)).ToArray();

    public const string Divine = "神匠";

    /// <summary>【TEMP】匠-4：各名號做得出的最高品質（神匠同大師）。</summary>
    public static readonly IReadOnlyList<string> RankCaps = new[] { "普通", "非凡", "極稀有", "神器" };

    /// <summary>匠-3：材料與它撐得起的品質（由低到高；沒有材料最多非凡）。</summary>
    public static readonly IReadOnlyList<(string Item, string Rarity)> Materials = new[] { ("上等材料", "稀有"), ("秘銀", "極稀有"), ("龍之素材", "傳說"), ("星辰碎片", "神器") };

    public const string NoMaterialCap = "非凡";

    /// <summary>匠-4：每種東西、每個品質的成品（照 <see cref="Gear.Rarities"/> 的順序）。</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Products = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["武器"] = new[] { "精鋼長劍", "＋1 長劍", "名匠長劍", "秘銀長劍", "龍骨大劍", "星辰之劍" },
        ["護甲"] = new[] { "鎖子甲", "精工板甲", "秘銀鎖甲", "名匠板甲", "龍鱗甲", "星辰之鎧" },
        ["飾品"] = new[] { "銀戒指", "金項鍊", "名匠寶石戒", "秘銀護符", "龍心項鍊", "星辰王冠" },
        ["藥水"] = new[] { "治療藥水", "強效治療藥水", "上等治療藥水", "復甦藥劑", "不死鳥之淚", "生命之水" },
    };

    /// <summary>
    /// 【TEMP】匠-2：匠人每段接到委託的機會（%）、每階多拿的錢；匠-4：附魔的機會（%，名匠、大師、神匠）、附魔加的技能點。
    /// </summary>
    public const int TempCommissionPercent = 10, TempCommissionGold = 5, TempEnchantBonus = 1;

    public static readonly IReadOnlyList<int> EnchantPercents = new[] { 0, 0, 15, 25, 40 };

    /// <summary>匠-4：附魔可能加的技能。</summary>
    public static readonly IReadOnlyList<string> EnchantSkills = new[] { "運動", "特技", "隱匿", "察覺", "威嚇", "說服", "洞察", "奧秘", "求生", "宗教" };

    /// <summary>匠-5：傳說武具的名字。</summary>
    public static readonly IReadOnlyList<string> RelicNames = new[] { "晨曦", "暮光", "寒霜", "烈焰", "雷鳴", "不屈", "斷罪", "星落", "王誓", "長夜", "守望", "白鴉", "灰燼", "破曉" };

    /// <summary>匠-6：「傳說之作」的門檻（傳說以上）。</summary>
    public const string LegendRarity = "傳說";

    /// <summary>匠-2：照作品的名號（0 學徒～3 大師；神匠＝4）。</summary>
    public static int Level(int works, bool divine)
        => divine ? Ranks.Count : Ranks.Select((r, i) => (r, i)).Last(x => Math.Max(0, works) >= x.r.Works).i;

    public static string RankOf(int works, bool divine) => divine ? Divine : Ranks[Level(works, false)].Name;

    /// <summary>品質的高低（0 普通～5 神器）。</summary>
    public static int Tier(string rarity) => Gear.Rarities.ToList().IndexOf(rarity);
}
