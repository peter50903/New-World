namespace NewWorld.Rpg;

/// <summary>New-World 線-1：一種大事（入口的世界記號、陣營）。</summary>
public sealed record ArcInfo(string Kind, string Flag, IReadOnlyList<string> Sides);

/// <summary>New-World 線-1～線-9：大事線——內戰、戰爭、占領、篡位，站了隊就走完。</summary>
public static class Arcs
{
    /// <summary>線-2：投身大事時的人生重心；線-6：抽身而退。</summary>
    public const string Focus = "投身大事", LeaveFocus = "抽身而退";

    /// <summary>線-1：四種大事與陣營（使用者 2026-12-26 拍板）。</summary>
    public static readonly IReadOnlyList<ArcInfo> All = new[]
    {
        new ArcInfo("內戰", "內戰", new[] { "忠臣", "叛軍", "中立" }),
        new ArcInfo("戰爭", "國度開戰", new[] { "上前線", "守城", "後方" }),
        new ArcInfo("占領", "家鄉被征服", new[] { "抵抗", "順從" }),
        new ArcInfo("篡位", "篡位", new[] { "舊主黨", "新王的人" }),
    };

    public static ArcInfo? Of(string kind) => All.FirstOrDefault(a => a.Kind == kind);

    /// <summary>線-3：條件「大事線」可以寫的值。</summary>
    public static IReadOnlyList<string> ConditionValues { get; } =
        new[] { "無", "任何" }.Concat(All.Select(a => a.Kind)).Concat(All.SelectMany(a => a.Sides.Select(s => $"{a.Kind}:{s}"))).ToArray();

    /// <summary>線-7：條件「大事結局」可以寫的值。</summary>
    public static readonly IReadOnlyList<string> Results = new[] { "勝", "敗", "和" };

    /// <summary>線-6：抽身的方式。</summary>
    public static readonly IReadOnlyList<string> Exits = new[] { "逃走", "投降", "倒戈" };

    /// <summary>線-6：倒戈到對立的那一邊（沒有對立的陣營＝null；戰爭裡的倒戈是投敵）。</summary>
    public static string? Opposite(string side) => side switch
    {
        "忠臣" => "叛軍",
        "叛軍" => "忠臣",
        "抵抗" => "順從",
        "順從" => "抵抗",
        "舊主黨" => "新王的人",
        "新王的人" => "舊主黨",
        _ => null,
    };

    /// <summary>線-6：反抗的一方——逃走會被通緝、可以投降。</summary>
    public static bool Rebel(string side) => side is "叛軍" or "抵抗" or "舊主黨";

    /// <summary>線-6：上了戰場的人——逃走算逃兵，被通緝。</summary>
    public static bool Soldier(string side) => side is "叛軍" or "忠臣" or "上前線" or "守城" or "抵抗" or "舊主黨";

    /// <summary>線-4：戰功會寫回世界的陣營。</summary>
    public static bool Writes(string side) => side is "叛軍" or "忠臣" or "上前線" or "守城" or "抵抗";

    /// <summary>線-2：重心選單與每段總結用的說明（「你＿＿」）。</summary>
    public static string Description(string kind, string side) => (kind, side) switch
    {
        ("內戰", "忠臣") => "替國君平定叛亂",
        ("內戰", "叛軍") => "跟著叛軍起兵",
        ("內戰", "中立") => "在內戰裡兩邊都不站，設法保住自己",
        ("戰爭", "上前線") => "在前線打仗",
        ("戰爭", "守城") => "守著城牆",
        ("戰爭", "後方") => "在後方替打仗出力",
        ("占領", "抵抗") => "暗中抵抗占領家鄉的人",
        ("占領", "順從") => "在新主人底下過日子",
        ("篡位", "舊主黨") => "替被趕下台的舊主奔走",
        ("篡位", "新王的人") => "替新王辦事",
        _ => "投身眼前的大事",
    };

    /// <summary>【TEMP】線-2：同一種大事一條線結束後，隔幾年才能再投身。</summary>
    public const int TempArcAgainYears = 15;

    /// <summary>【TEMP】線-3：在線上時，一般事件的名額各留幾成（%）。</summary>
    public const int TempOtherEventPercent = 50;

    /// <summary>【TEMP】線-4：戰功每滿幾點寫回一次世界；一條線最多寫回幾次。</summary>
    public const int TempAidMerit = 3, TempAidMax = 3;

    /// <summary>【TEMP】線-5：戰爭沒有易手時，最後的戰爭分數到多少算贏（負的算輸）；占領、篡位幾年沒變算坐穩；幾年都沒有結果就照戰功擲。</summary>
    public const int TempRepelScore = 30, TempOccupyYears = 8, TempUsurpYears = 6, TempArcMaxYears = 6;

    /// <summary>【TEMP】線-5：照戰功擲的時候，你這一邊贏的機會（%）＝基本＋每點戰功，最多到上限。</summary>
    public const int TempFallbackBase = 40, TempFallbackPerMerit = 5, TempFallbackMax = 80;

    /// <summary>【TEMP】線-6：投降罰的錢；線-7：預設收尾——贏了每點戰功給的錢、輸了戰功多少以上逃得過。</summary>
    public const int TempSurrenderGold = 20, TempWinGoldPerMerit = 5, TempEscapeMerit = 6;
}

/// <summary>New-World 線-2：正在走的大事線（存檔也存這個）。</summary>
public sealed class ArcState
{
    public string Kind { get; set; } = "";
    public string Side { get; set; } = "";
    public int StartDay { get; set; }

    /// <summary>投身時所在的國度（頂層聚落）與家鄉（所在聚落）。</summary>
    public int Realm { get; set; }
    public int Home { get; set; }

    /// <summary>戰爭：攻方、守方（頂層聚落）與戰爭目標；最後看到的戰爭分數（你的國度的角度）。</summary>
    public int Attacker { get; set; }
    public int Defender { get; set; }
    public int Target { get; set; }
    public int LastScore { get; set; }

    /// <summary>內戰：起兵的首領與他反抗的上級。</summary>
    public int Leader { get; set; }
    public int Liege { get; set; }

    /// <summary>占領：占領家鄉的國度；篡位：篡位後的王座所在。</summary>
    public int Occupier { get; set; }
    public int Seat { get; set; }

    /// <summary>投身前的人生重心（線結束時換回去）。</summary>
    public string PreviousFocus { get; set; } = "";

    /// <summary>線-5：結果（勝、敗、和；還沒結束＝空）與世界的結果（給 {大事結果}）。</summary>
    public string Result { get; set; } = "";
    public string Outcome { get; set; } = "";

    /// <summary>線-4：投身時的「戰功」（一生的計數；這條線的戰功＝現在減掉它）。</summary>
    public int MeritAtStart { get; set; }

    /// <summary>線-4：寫回世界幾次了。</summary>
    public int Aids { get; set; }

    /// <summary>線-6：在這條線裡倒戈過了（不能再倒戈回去）。</summary>
    public bool Defected { get; set; }

    /// <summary>線-3：這條線出現過的事件。</summary>
    public List<string> Seen { get; set; } = new();
}
