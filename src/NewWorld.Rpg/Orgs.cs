namespace NewWorld.Rpg;

/// <summary>New-World 組-1～組-6：組織、效忠的重心、正規與非正規脫離。</summary>
public static class Orgs
{
    /// <summary>組-1：組織（照這個順序列；「效忠」的重心名稱；帶進來的重心；正規脫離的說法；非正規脫離的說法）。</summary>
    public static readonly IReadOnlyList<OrgInfo> All = new OrgInfo[]
    {
        new("騎士團", "效忠騎士團", new[] { "磨練戰技", "虔信修行" }, "請求離團，交還馬匹與裝備", "背誓出走"),
        new("軍隊", "效忠軍隊", new[] { "磨練戰技" }, "退役", "逃兵"),
        new("傭兵團", "效忠傭兵團", new[] { "磨練戰技", "外出冒險" }, "領了工錢離開", "帶著預付的錢跑了"),
        new("神殿", "侍奉神殿", new[] { "虔信修行", "鑽研學問" }, "還俗", "不告而別"),
        new("商會", "效力商會", new[] { "營生工作" }, "付清贖身金", "捲款潛逃"),
        new("匠人", "經營作坊", new[] { "營生工作" }, "收起作坊", "半夜帶著工具跑了"),
        new("宮廷", "效力宮廷", new[] { "權謀算計" }, "辭官", "逃出宮廷"),
    };

    /// <summary>組-2：在組織裡也能選的重心。</summary>
    public static readonly IReadOnlyList<string> CompatibleFocuses = new[] { "經營人脈與家庭", "爭取晉升" };

    /// <summary>組-4：重心選單上的「脫離組織」。</summary>
    public const string LeaveFocus = "脫離組織";

    /// <summary>【TEMP】組-4：軍隊要服滿幾年才能退役；騎士團交還裝備、商會贖身要付多少金幣。</summary>
    public const int TempArmyYears = 4, TempOrderReturnGold = 20, TempHouseRansomGold = 30;

    /// <summary>【TEMP】組-5：帶著預付的錢跑了、捲款潛逃拿走多少金幣。</summary>
    public const int TempMercenaryRunGold = 15, TempHouseEmbezzleGold = 40;

    /// <summary>【TEMP】組-6：叛逃後每段遇到追兵的機會（%）；幾年後淡掉；離叛逃的國度幾格以上算很遠（不再有追兵）。</summary>
    public const int TempPursuitPercent = 20, TempPursuitYears = 15, TempFarCells = 15;

    public static OrgInfo? Of(string name) => All.FirstOrDefault(o => o.Name == name);

    public static OrgInfo? OfFocus(string? focus) => All.FirstOrDefault(o => o.Focus == focus);

    /// <summary>條件「組織」「叛逃」可用的值。</summary>
    public static IEnumerable<string> ConditionValues => All.Select(o => o.Name).Append("任何").Append("無");
}

/// <summary>組-1：一個組織。</summary>
public sealed record OrgInfo(string Name, string Focus, IReadOnlyList<string> Focuses, string FormalLeave, string Desertion);

/// <summary>組-5、組-6：一次叛逃——哪個組織、哪個國度、哪一天（人生的第幾天）、化解了沒。</summary>
public sealed record DesertionRecord(string Org, int Realm, int Day)
{
    public bool Atoned { get; set; }
}
