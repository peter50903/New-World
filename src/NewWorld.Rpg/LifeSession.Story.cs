namespace NewWorld.Rpg;

/// <summary>
/// 時-15、時-25、時-26（2026-12-27 遊玩反饋第 24、25 條：「部分事件幾乎每次都會遇到」「事件的敘述還是很突兀」）：
/// 世界事件只挑跟你有關的、進行中的故事線先排、現在的人生重心先排。
/// </summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】時-25：每段先排一件進行中故事線的機率（%）；記號拿到幾年內算「進行中」（人類年，其他種族換算）。</summary>
    public const int TempThreadPercent = 70, TempThreadYears = 10;

    /// <summary>【TEMP】權-10（2027-01-02）：在位時，每半年有幾 % 的機會先排一件國事（大約每年一件；一段比半年長的種族照比例加）。</summary>
    public const int TempCourtPercent = 50;

    /// <summary>權-10：寫給在位的人的事件（朝會、國事）。</summary>
    internal static bool StateAffair(LifeEvent e) => e.Conditions.Any(c => c is { Key: "在位", Op: "=", Value: "是" });

    /// <summary>時-25：每個記號是哪一天拿到的（判斷故事線是不是剛開始）。</summary>
    private readonly Dictionary<string, int> _markDays = new(StringComparer.Ordinal);

    /// <summary>時-15：就發生在你家門口、或是你自己引起的世界局勢（跟誰都有關）。</summary>
    private static readonly HashSet<string> NearFlags = new(StringComparer.Ordinal)
    {
        "家鄉被征服", "家鄉饑荒", "家鄉成遺跡", "魔物來襲", "天災", "龍患", "附近有龍巢", "家鄉加入叛黨", "家鄉獨立", "叛亂失敗",
        "親友出事", "追兵", "建城成功", "建城失敗", "出兵未成", "附近出現地城",
    };

    /// <summary>時-15：這件世界或時局事件跟你有關——合你的重心、職業、家庭、天賦、種族、組織，或就發生在你家門口（只合身分不算：平民誰都合）。</summary>
    private bool WorldRelevant(LifeEvent e)
        => OnFocus(e) || AboutCareer(e) || AboutFamily(e) || AboutTalent(e) || ArcEvent(e) || PlagueDriven(e) // 疫-2：此地在鬧瘟疫
            || e.Conditions.Any(c => c.Op == "=" && c.Key is "種族" or "組織" or "出身" or "大事線" || c.Key == "世界" && NearFlags.Contains(c.Value));

    /// <summary>時-25：進行中的故事線——條件看的是你最近才拿到的記號，或一個具名的人（不算路線事件與世界事件）。</summary>
    private bool Thread(LifeEvent e)
    {
        if (e.Weight >= RouteWeight || WorldDriven(e))
            return false;
        var recent = Race.Years(TempThreadYears) * DemoSettlementHistoryDays;
        return e.Conditions.Any(c => c.Key == "標記" && c.Value.Split('|').Any(v => _markDays.TryGetValue(v, out var day) && _days - day <= recent)
            || c.Key == "近事" && c.Value != "剛遷居" // 時-27b：才發生不久的事（條件本身就只在頭幾年成立）；搬家是程式給的，不另外先排（不然七成的人生都會遇到〈異鄉的第一個冬天〉）
            || c.Key == "人物"
            || c.Key == "通緝" && c.Value == "此地" && FreshWarrantHere); // 時-25：在這裡被通緝，追捕、懸賞的事會找上門
    }

    /// <summary>
    /// 時-25（2026-12-31 試玩：龍人騎士被通緝了幾十年，一生遇到二十次〈盜賊捕手〉）：在這裡的通緝令貼出來不到 10 年（照種族換算）才算進行中的故事線；
    /// 之後追捕、懸賞的事照樣會來，只是不再每段先排。
    /// </summary>
    private bool FreshWarrantHere
        => WantedHere && Character.Wanted.Any(w => w.Realm == Places.RealmOf(World, Here) && Year - w.Year <= Race.Years(TempThreadYears));

    private const int DemoSettlementHistoryDays = WorldSimulation.Core.World.Demo.DemoSettlementHistory.DaysPerYear;

    /// <summary>【TEMP】時-27：往事要隔幾年（人類年，其他種族換算）才會回來。</summary>
    public const int TempEchoYears = 3;

    /// <summary>時-27：這個記號拿到夠久了（舊存檔不知道哪天拿到的＝算夠久）。</summary>
    private bool OldEnough(string mark, int years = TempEchoYears)
        => !_markDays.TryGetValue(mark, out var day) || _days - day >= Race.Years(years) * DemoSettlementHistoryDays;

    /// <summary>【TEMP】時-27a：「多年往事」要隔幾年（人類年，其他種族換算）——當年的孩子長大了、當年的人老了。</summary>
    public const int TempLongEchoYears = 10;

    /// <summary>【TEMP】時-27：往事最多隔幾年還會回來（真的年數，不換算種族——找上門的人多半是人類，四十年後多半已經老了、死了）。</summary>
    public const int TempEchoMaxYears = 40;

    /// <summary>時-27：這個記號拿到太久了，當年的人不會再找上門（舊存檔不知道哪天拿到的＝不算太久）。</summary>
    private bool TooOld(string mark)
        => _markDays.TryGetValue(mark, out var day) && _days - day > TempEchoMaxYears * DemoSettlementHistoryDays;

    /// <summary>時-25：記下拿到記號的日子。</summary>
    private void NoteMark(string mark) => _markDays[mark] = _days;

    /// <summary>存檔用：記號拿到的日子。</summary>
    internal IReadOnlyDictionary<string, int> MarkDays => _markDays;

    internal void RestoreMarkDays(IReadOnlyDictionary<string, int>? days)
    {
        _markDays.Clear();
        foreach (var (k, v) in days ?? new Dictionary<string, int>())
            _markDays[k] = v;
    }

    /// <summary>時-24：寫給某種人的版本——條件寫著種族、身分、組織、出身、職業記號或天賦（能排進來就表示合你）。</summary>
    internal static bool ForWho(LifeEvent e)
        => e.Conditions.Any(c => c.Op == "=" && c.Key is "種族" or "身分" or "組織" or "出身" || c.Key is "天賦" or "特質" || c.Key == "標記" && CareerFlagNames.Contains(c.Value));

    private static readonly HashSet<string> CareerFlagNames = new(StringComparer.Ordinal) { "從軍", "傭兵", "角鬥士", "醫者", "祭司", "海盜", "冒險者" };

    /// <summary>測試用：故事線、跟你有關的世界事件。</summary>
    internal bool ThreadForTest(LifeEvent e) => Thread(e);

    internal bool WorldRelevantForTest(LifeEvent e) => WorldRelevant(e);
}
