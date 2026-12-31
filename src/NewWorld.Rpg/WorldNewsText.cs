using System.Text.RegularExpressions;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>
/// 時-15（2026-12-25 遊玩反饋第 8、12 條）：世界事件帶進人生的文字，要像說給玩家聽的話——
/// 歷史引擎史書的原文有計算說明（兵力、戰爭分數、需求、座標…）與待裁決數值的標記，不能直接給玩家看。
/// </summary>
public static partial class WorldNewsText
{
    /// <summary>{世界事件}：給玩家看的一句話（不含地名開頭，地名用 {事件地點}）。</summary>
    public static string For(DemoSettlementEvent e)
    {
        var text = e.Kind switch
        {
            DemoSettlementEventKind.KnowledgeLearned => KnowledgeSaying(KnowledgeName(e.Cause)),
            DemoSettlementEventKind.BuildingCompleted => Clean(e.Cause).Replace("建成", "", StringComparison.Ordinal),
            DemoSettlementEventKind.Hunger => "糧食不夠吃，家家戶戶都在挨餓",
            DemoSettlementEventKind.DungeonAppeared => DungeonName(e.Cause) is { Length: > 0 } name ? name : Clean(e.Cause),
            _ => Clean(e.Cause),
        };
        return text.Length > 0 ? text : Fallback(e.Kind); // 2026-12-27 遊玩反饋第 25 條：〈守城〉出現「魔物來了：。」
    }

    /// <summary>史書原文清掉計算說明後什麼都不剩時，照事件種類給一句。</summary>
    private static string Fallback(DemoSettlementEventKind kind) => kind switch
    {
        DemoSettlementEventKind.MonsterRaid or DemoSettlementEventKind.MonsterSwarm => "一大群魔物從荒野裡湧了出來",
        DemoSettlementEventKind.DemonOccupied => "魔族的軍隊占了附近的城",
        DemoSettlementEventKind.DragonRaid or DemoSettlementEventKind.DragonOccupied => "龍在附近的山頭落了腳",
        _ => "出了大事",
    };

    /// <summary>找不到這個世界記號的消息時（例：讀檔後），照記號給一句。</summary>
    public static string FlagFallback(string flag) => flag switch
    {
        "魔物來襲" => "一大群魔物從荒野裡湧了出來",
        "龍患" => "龍在附近的山頭落了腳",
        "國度開戰" => "國度和鄰國打起仗來了",
        "內戰" => "國內打起了內戰",
        "家鄉饑荒" => "糧食不夠吃，家家戶戶都在挨餓",
        "天災" => "一場大災難",
        _ => "出了大事",
    };

    /// <summary>
    /// 時-15（2026-12-27 遊玩反饋第 27 條）：新知識的類別——工藝、農牧、醫藥、軍事、學問、魔法、社會、信仰。
    /// 事件條件 <c>知識類=</c> 看它，社會與信仰類的 {世界事件} 換成 <c>knowledge_text.csv</c> 的說法。
    /// </summary>
    public static readonly IReadOnlyList<string> KnowledgeKinds = new[] { "工藝", "農牧", "醫藥", "軍事", "學問", "魔法", "社會", "信仰" };

    /// <summary>找不到消息時（凍結的世界），每一類新知識拿一個例子當 {世界事件}。</summary>
    public static string KnowledgeSample(string kind) => kind switch
    {
        "農牧" => "輪作",
        "醫藥" => "外科照護",
        "軍事" => "防禦工事",
        "學問" => "正式教育",
        "魔法" => "符文刻寫",
        "社會" => KnowledgeSaying("稅制"),
        "信仰" => KnowledgeSaying("組織宗教"),
        _ => "武器鍛造",
    };

    /// <summary>新知識事件的類別；不是新知識或查不到＝null。</summary>
    public static string? KnowledgeKind(DemoSettlementEvent? e)
    {
        if (e is not { Kind: DemoSettlementEventKind.KnowledgeLearned } || e.Count < 0 || e.Count >= DemoTechCatalog.All.Length)
            return null;
        return DemoTechCatalog.All[(int)e.Count].Domain switch
        {
            "10B" or "10G" or "HUNT" => "農牧",
            "10H" => "醫藥",
            "10I" => "軍事",
            "10J" => "學問",
            "10K" => "魔法",
            "SOCIETY" => "社會",
            "FAITH" => "信仰",
            _ => "工藝",
        };
    }

    private static readonly Lazy<IReadOnlyDictionary<string, string>> Sayings = new(() =>
        Csv.ReadEmbedded("knowledge_text.csv").ToDictionary(r => r["知識"], r => r["說法"]));

    /// <summary>社會、信仰類的新知識改成一句說法（接在 {事件地點} 後面）；其他照知識名稱。</summary>
    private static string KnowledgeSaying(string name) => Sayings.Value.TryGetValue(name, out var saying) ? saying : name;

    /// <summary>{天災}：天災的種類（地震、洪水…）；不是天災＝「災難」。</summary>
    public static string Disaster(DemoSettlementEvent? e) => e?.Kind switch
    {
        DemoSettlementEventKind.Earthquake => "地震",
        DemoSettlementEventKind.Flood => "洪水",
        DemoSettlementEventKind.Tornado => "龍捲風",
        DemoSettlementEventKind.Meteorite => "隕石墜落",
        DemoSettlementEventKind.Wildfire => "野火",
        _ => "災難",
    };

    /// <summary>拿掉給開發看的部分：待裁決數值的標記、含數字的括號（兵力、戰爭分數、層數…）、座標、怪物等級、「擊殺 0 隻」。</summary>
    public static string Clean(string text)
    {
        text = text.Replace(PendingMark, "", StringComparison.Ordinal);
        text = DigitParens().Replace(text, "");
        text = CoordinatesOf().Replace(text, "附近的"); // 時-15（2026-12-31）：「在 (3,4) 的礦脈」→「在附近的礦脈」
        text = CoordinatesAfterAt().Replace(text, "城外"); // 「在 (3,4) 迎擊」「行至 (3,4)」→「在城外迎擊」「行至城外」
        text = Coordinates().Replace(text, "");
        text = MonsterLevel().Replace(text, "怪物");
        text = NoKills().Replace(text, "");
        text = text.Replace('佔', '占'); // 15-1 用詞一致：占領、占據
        text = SameNameTwice().Replace(text, "$1"); // 國度和城同名時：「占領了澤恩丘的澤恩丘」→「占領了澤恩丘」
        return text.Trim().TrimEnd('，', '、', '；').Trim();
    }

    private static string KnowledgeName(string cause)
    {
        var text = Clean(cause);
        var colon = text.IndexOf('：', StringComparison.Ordinal);
        var head = colon >= 0 ? text[..colon] : text;
        return head.StartsWith("學會", StringComparison.Ordinal) ? head[2..] : head;
    }

    private static string DungeonName(string cause)
    {
        var text = Clean(cause);
        var colon = text.IndexOf('：', StringComparison.Ordinal);
        return colon >= 0 ? text[(colon + 1)..].Replace("出現在", "", StringComparison.Ordinal).Trim() : "";
    }

    /// <summary>史書裡待裁決數值的標記（拆開寫，免得被當成這個檔案自己的待裁決數值）。</summary>
    private const string PendingMark = "【" + "TE" + "MP】";

    [GeneratedRegex(@"(\p{IsCJKUnifiedIdeographs}{2,6})的\1")]
    private static partial Regex SameNameTwice();

    [GeneratedRegex(@"（[^（）]*\d[^（）]*）")]
    private static partial Regex DigitParens();

    [GeneratedRegex(@"\s*(出現在\s*)?\(\s*-?\d+\s*,\s*-?\d+\s*\)")]
    private static partial Regex Coordinates();

    [GeneratedRegex(@"\s*\(\s*-?\d+\s*,\s*-?\d+\s*\)\s*的")]
    private static partial Regex CoordinatesOf();

    [GeneratedRegex(@"(?<=(?<!出現)在|行至)\s*\(\s*-?\d+\s*,\s*-?\d+\s*\)\s*")]
    private static partial Regex CoordinatesAfterAt();

    [GeneratedRegex(@"\s*\d+\s*級怪物")]
    private static partial Regex MonsterLevel();

    [GeneratedRegex(@"擊殺 0 隻，?")]
    private static partial Regex NoKills();
}
