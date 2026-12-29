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

    /// <summary>組-7、組-8：住在組織裡、由組織供吃住的組織（匠人的作坊在家鄉，不算）。</summary>
    public static readonly IReadOnlySet<string> Residential = new HashSet<string>(new[] { "騎士團", "軍隊", "傭兵團", "神殿", "商會", "宮廷" }, StringComparer.Ordinal);

    /// <summary>【TEMP】組-7：寫著這些字的事件發生在家鄉、村子、家裡（住在組織裡的人只在探親時遇到）。</summary>
    public static readonly IReadOnlyList<string> HomeWords = new[] { "村裡", "村子", "村口", "村民", "全村", "鄰居", "鄰村", "隔壁", "媒人", "田裡", "田埂", "麥田", "家門口", "院子", "你家門", "家門檻", "你家附近", "你家柴房", "你家的田", "你家田邊", "你家的地", "你家的狗", "你家的犁" };

    /// <summary>【TEMP】組-7：每幾年告假回家一次。</summary>
    public const int TempLeaveYears = 2;

    /// <summary>【TEMP】組-9：對方受過你的恩——好感多少以上（或摯友）才能兼學。</summary>
    public const int TempMentorOpinion = 60;

    /// <summary>組-9：入行的效果 → 入的是哪個組織或行當、只學皮毛時得到哪項技能的熟練。</summary>
    public static (string Career, string Skill)? Entry(LifeEffect effect) => effect.Key switch
    {
        "標記" => effect.Target switch
        {
            "醫者" => ("醫者", "醫藥"),
            "從軍" => ("軍隊", "運動"),
            "傭兵" => ("傭兵團", "運動"),
            "祭司" => ("神殿", "宗教"),
            _ => null,
        },
        "學藝" => ("匠人", effect.Target == "煉金術士" ? "奧秘" : "巧手"),
        "加入商會" or "創立商會" => ("商會", "說服"),
        "加入騎士團" => ("騎士團", "運動"),
        "進宮" => ("宮廷", "洞察"),
        _ => null,
    };

    /// <summary>組-9：存檔裡記選項序號時，只學皮毛、先離開再入行的選項另外加上這兩個數。</summary>
    public const int ShallowNo = 1000, LeaveNo = 2000;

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
public sealed record OrgInfo(string Name, string Focus, IReadOnlyList<string> Focuses, string FormalLeave, string Desertion)
{
    /// <summary>文字裡的說法（「匠人」寫成「作坊」：圍繞著作坊打轉、在作坊待了幾年）。</summary>
    public string Place => Name == "匠人" ? "作坊" : Name;
}

/// <summary>組-5、組-6：一次叛逃——哪個組織、哪個國度、哪一天（人生的第幾天）、化解了沒。</summary>
public sealed record DesertionRecord(string Org, int Realm, int Day)
{
    public bool Atoned { get; set; }
}
