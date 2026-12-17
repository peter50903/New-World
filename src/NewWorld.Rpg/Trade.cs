namespace NewWorld.Rpg;

/// <summary>商-3：一筆投資（商隊、船隊與入股的金幣）。</summary>
public sealed record TradeStake(string Kind, long Amount);

/// <summary>商-4：一筆放貸——借給誰（國王、貴族）、哪個國度、當時的國君、借了多少、借出的那天（世界的第幾天）。</summary>
public sealed record TradeLoan(string Debtor, int Realm, long Ruler, long Amount, int Day);

/// <summary>New-World 商-1～商-7：商會的階級、貨物與行情、投資、放貸、債務。</summary>
public static class Trade
{
    /// <summary>商-1、職-6：商會的階級與商譽門檻（學徒、書記、代理人、大師；會長由事件奪得或自己開商會；數值在 professions.csv）。</summary>
    public static readonly IReadOnlyList<(string Name, int Fame)> Ranks = Professions.Ladder("商會").Select(r => (Name: r.Name, Fame: r.Threshold)).ToArray();

    /// <summary>商-1：會長（標記「商會會長」，階級 3）。</summary>
    public const string Master = "會長", MasterFlag = "商會會長";

    /// <summary>【TEMP】商-2：貨物與每擔的底價（金幣）。</summary>
    public static readonly IReadOnlyDictionary<string, int> Goods = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["糧食"] = 4, ["兵器"] = 20, ["藥草"] = 10, ["布匹"] = 8, ["香料"] = 30,
    };

    /// <summary>商-2：貨物的名稱（照順序）。</summary>
    public static IReadOnlyList<string> GoodNames { get; } = new[] { "糧食", "兵器", "藥草", "布匹", "香料" };

    /// <summary>
    /// 【TEMP】商-2：一次進幾擔、跑商走多遠（格）、行情好壞的門檻（%）。
    /// 商-3：投資一次多少；商-4：放貸一次多少、幾天後還、還多少（%）；商-5：囤糧花多少、得到幾擔；商-6：開分號花多少；
    /// 商-7：借債拿到多少、欠多少、每段的利息（%）、欠多少還不出來就破產；有錢到多少會被暴虐、狡詐的國君盯上、每段的機會（%）；抄家剩幾成。
    /// </summary>
    public const int TempLoadUnits = 10, TempRouteCells = 12, TempGoodPercent = 150, TempBadPercent = 80,
        TempStake = 100, TempLoan = 300, TempLoanDays = 730, TempRepayPercent = 150,
        TempHoardGold = 100, TempHoardUnits = 25, TempBranchGold = 200,
        TempBorrow = 100, TempOwe = 120, TempInterestPercent = 10, TempBankrupt = 300,
        TempRichGold = 1000, TempConfiscatePercent = 5, TempKeepTenths = 1;

    /// <summary>【TEMP】商-3：每段結算——分紅的機會與成數、血本無歸的機會（%）。</summary>
    public static readonly IReadOnlyDictionary<string, (int Pay, int Dividend, int Lost)> Ventures = new Dictionary<string, (int, int, int)>(StringComparer.Ordinal)
    {
        ["商隊"] = (70, 15, 10), ["船隊"] = (60, 30, 25),
    };

    /// <summary>【TEMP】商-4：每段賴帳的機會（%）——國君狡詐、守信、其他；貴族。</summary>
    public const int TempDeceitfulDefault = 20, TempHonestDefault = 0, TempKingDefault = 5, TempNobleDefault = 8;

    /// <summary>
    /// 【TEMP】商-1：商會的人每段做成一筆生意的機會（%）與分到的錢（商譽 +1）。
    /// 2026-12-17 試玩（凍結小地圖、前史 150 年，1826 生）：商譽只靠跑商與事件，入商會的人死時幾乎都還是學徒、沒有人當上會長。
    /// </summary>
    public const int TempBusinessPercent = 25, TempBusinessGold = 10;

    /// <summary>【TEMP】商-8：「商路開拓者」要開幾間分號。</summary>
    public const int TempBranches = 3;

    /// <summary>商-1：照商譽的階級（0 學徒～3 大師；會長＝4）。</summary>
    public static int Level(int fame, bool master)
        => master ? Ranks.Count : Ranks.Select((r, i) => (r, i)).Last(x => Math.Max(0, fame) >= x.r.Fame).i;

    /// <summary>商-1：階級的名稱。</summary>
    public static string RankOf(int fame, bool master) => master ? Master : Ranks[Level(fame, false)].Name;

    /// <summary>商-2：聚落裡的局勢（算行情用）。</summary>
    public readonly record struct Market(bool Famine, bool City, bool Town, bool War, int Plague, bool Port);

    /// <summary>【TEMP】商-2：某種貨在某個聚落的價錢是底價的幾 %。</summary>
    public static int Percent(string good, Market m) => good switch
    {
        "糧食" => m.Famine ? 300 : m.City ? 130 : m.Town ? 100 : 70,
        "兵器" => m.War ? 250 : 100,
        "藥草" => m.Plague >= 2 ? 300 : m.Plague == 1 ? 200 : 100,
        "布匹" => m.Town ? 140 : 80,
        "香料" => m.Port ? 60 : m.Town ? 200 : 100,
        _ => 100,
    };

    /// <summary>商-2：某種貨在某個聚落每擔的價錢（至少 1）。</summary>
    public static int Price(string good, Market m) => Math.Max(1, Goods[good] * Percent(good, m) / 100);

    /// <summary>商-2：行情（好、平、差）。</summary>
    public static string Mood(int percent) => percent >= TempGoodPercent ? "好" : percent <= TempBadPercent ? "差" : "平";

    /// <summary>商-1：自己開的商號的名字（照姓；沒有姓就用名字）。</summary>
    public static string HouseOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var dot = name.LastIndexOf('·');
        return $"{(dot >= 0 && dot < name.Length - 1 ? name[(dot + 1)..] : name)}家商號";
    }
}
