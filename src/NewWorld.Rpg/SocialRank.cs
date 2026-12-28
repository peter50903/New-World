using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>
/// 態-12、態-13、態-14：目前身分與爵位。出生時等於出身（貴族依家族統治的聚落大小決定爵位），之後隨人生改變。
/// 事件用 `身分=…` 標明適用的階層；可以寫單一身分，也可以寫群組（平民、貴族、上流）。
/// </summary>
public static class SocialRank
{
    /// <summary>所有身分，由低到高。</summary>
    public static readonly string[] All = { "奴隸", "流民", "農民", "工匠", "士兵", "商人", "奴隸商人", "神職", "騎士", "男爵", "子爵", "伯爵", "侯爵", "公爵", "王族" };

    /// <summary>態-14：五等爵（男、子、伯、侯、公）。</summary>
    public static readonly string[] Peerage = { "男爵", "子爵", "伯爵", "侯爵", "公爵" };

    /// <summary>條件可用的群組名稱。</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Groups = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["平民"] = new[] { "流民", "農民", "工匠", "士兵", "商人", "奴隸商人" },
        ["貴族"] = Peerage,
        ["上流"] = new[] { "騎士", "男爵", "子爵", "伯爵", "侯爵", "公爵", "王族" },
    };

    /// <summary>身分高低（All 的位置）。</summary>
    public static int Level(string name) => Array.IndexOf(All, name);

    /// <summary>【TEMP】行-5（2026-12-28）：有名望的人（傭兵團長、聲名遠播、騎士團騎士以上）的地位至少算多少（和騎士一樣）。</summary>
    public const int TempRenownStanding = 3;

    /// <summary>【TEMP】行-5：地位（命令、使用特權比的是這個）。</summary>
    public static int Standing(string name) => name switch
    {
        "奴隸" => 0,
        "流民" or "農民" or "工匠" => 1,
        "士兵" or "商人" or "奴隸商人" or "神職" => 2,
        "騎士" => 3,
        "男爵" or "子爵" => 4,
        "伯爵" or "侯爵" or "公爵" => 5,
        "王族" => 6,
        _ => 1,
    };

    public static bool IsRank(string name) => All.Contains(name, StringComparer.Ordinal);

    public static bool IsRankOrGroup(string name) => IsRank(name) || Groups.ContainsKey(name);

    /// <summary>把「平民|神職」展開成實際身分。</summary>
    public static IEnumerable<string> Expand(string value)
        => value.Split('|').SelectMany(v => Groups.TryGetValue(v, out var g) ? g : new[] { v });

    /// <summary>【TEMP】態-14：貴族出身的爵位依家族統治的聚落：營地 男爵、村莊 子爵、城鎮 伯爵、城市 侯爵、首都 公爵。</summary>
    public static string BirthTitle(DemoSettlementTier tier) => tier switch
    {
        DemoSettlementTier.Camp => "男爵",
        DemoSettlementTier.Village => "子爵",
        DemoSettlementTier.Town => "伯爵",
        DemoSettlementTier.City => "侯爵",
        _ => "公爵",
    };

    /// <summary>態-12、態-14：出生時的身分。</summary>
    /// <summary>態-15：奴隸不是自由人——人生重心受限，一般的成年事件不會找上奴隸。</summary>
    public const string Slave = "奴隸";

    public static string AtBirth(PlayerCharacter player)
    {
        ArgumentNullException.ThrowIfNull(player);
        return player.Status == BirthStatus.Noble ? BirthTitle(player.SettlementTier) : BirthStatuses.Name(player.Status);
    }

    /// <summary>態-14：晉爵 N 級——騎士、男爵…公爵往上走（最高公爵）；平民晉爵 1 級成為騎士；王族不變。</summary>
    public static string Promote(string rank, int steps)
    {
        if (rank == "王族" || steps <= 0)
            return rank;
        var ladder = new[] { "騎士" }.Concat(Peerage).ToArray();
        var i = Array.IndexOf(ladder, rank);
        return ladder[Math.Clamp(i + steps, 0, ladder.Length - 1)];
    }

    /// <summary>【TEMP】時-13：每半年的生活開銷。</summary>
    public static int LivingCost(string rank) => rank switch
    {
        "奴隸" => 0,
        "流民" => 1,
        "農民" or "神職" => 2,
        "工匠" or "士兵" => 3,
        "商人" => 5,
        "奴隸商人" => 6,
        "騎士" => 6,
        "男爵" => 8,
        "子爵" => 9,
        "伯爵" => 11,
        "侯爵" => 13,
        "公爵" => 15,
        "王族" => 20,
        _ => 3,
    };

    /// <summary>【TEMP】時-13：騎士與貴族每半年的封地或俸祿收入。</summary>
    public static int Stipend(string rank) => rank switch
    {
        "奴隸商人" => 8,
        "騎士" => 5,
        "男爵" => 8,
        "子爵" => 10,
        "伯爵" => 14,
        "侯爵" => 18,
        "公爵" => 22,
        "王族" => 30,
        _ => 0,
    };
}
