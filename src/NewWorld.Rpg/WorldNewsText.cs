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
    public static string For(DemoSettlementEvent e) => e.Kind switch
    {
        DemoSettlementEventKind.KnowledgeLearned => KnowledgeName(e.Cause),
        DemoSettlementEventKind.BuildingCompleted => Clean(e.Cause).Replace("建成", "", StringComparison.Ordinal),
        DemoSettlementEventKind.Hunger => "糧食不夠吃，家家戶戶都在挨餓",
        DemoSettlementEventKind.DungeonAppeared => DungeonName(e.Cause) is { Length: > 0 } name ? name : Clean(e.Cause),
        _ => Clean(e.Cause),
    };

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
        text = Coordinates().Replace(text, "");
        text = MonsterLevel().Replace(text, "怪物");
        text = NoKills().Replace(text, "");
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

    [GeneratedRegex(@"（[^（）]*\d[^（）]*）")]
    private static partial Regex DigitParens();

    [GeneratedRegex(@"\s*(出現在\s*)?\(\s*-?\d+\s*,\s*-?\d+\s*\)")]
    private static partial Regex Coordinates();

    [GeneratedRegex(@"\s*\d+\s*級怪物")]
    private static partial Regex MonsterLevel();

    [GeneratedRegex(@"擊殺 0 隻，?")]
    private static partial Regex NoKills();
}
