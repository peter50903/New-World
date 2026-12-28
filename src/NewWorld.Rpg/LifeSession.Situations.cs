using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>
/// New-World 時-22：時局——高影響的大事（戰爭、瘟疫、饑荒、天災、魔物、國政大事、流離）持續期間，
/// 平淡事件變少、時局事件優先；分遠近兩級（輕微、強烈）。
/// </summary>
public sealed partial class LifeSession
{
    /// <summary>時-22：時局的種類（條件「時局類」的值）。</summary>
    public static readonly IReadOnlyList<string> SituationKinds = new[] { "戰爭", "瘟疫", "饑荒", "天災", "魔物", "國政", "流離", "占領" };

    /// <summary>時-22：時局的強弱（條件「時局」的值；0 無、1 輕微、2 強烈）。</summary>
    public static readonly IReadOnlyList<string> SituationLevels = new[] { "無", "輕微", "強烈" };

    /// <summary>
    /// 時-22：世界記號帶出的時局（類、級、會不會拖上一陣子）。大多只在出事的那一段；家鄉被征服、鬧饑荒、成了遺跡會拖上 <see cref="TempLastingDays"/>。
    /// 2026-12-18 試玩（凍結的小地圖、種子 1、600 生）：每個都持續 1 年時，成年後只有 25% 的時段平靜、強烈的佔 32%——世界記號本來就很頻繁。
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, (string Kind, int Level, bool Lasting)> FlagSituations = new Dictionary<string, (string, int, bool)>(StringComparer.Ordinal)
    {
        ["國度開戰"] = ("戰爭", 1, false), ["內戰"] = ("戰爭", 1, false), ["家鄉被征服"] = ("戰爭", 2, true),
        ["家鄉饑荒"] = ("饑荒", 2, true), ["天災"] = ("天災", 2, false),
        ["魔王崛起"] = ("魔物", 1, false), ["魔物來襲"] = ("魔物", 1, false), ["龍患"] = ("魔物", 2, false),
        ["篡位"] = ("國政", 1, false), ["統治者更替"] = ("國政", 1, false),
        ["家鄉成遺跡"] = ("流離", 2, true),
    };

    /// <summary>局-10：同一個世界記號另外帶出的時局（家鄉被征服＝戰爭，也是占領）。</summary>
    internal static readonly IReadOnlyDictionary<string, (string Kind, int Level, bool Lasting)> FlagExtraSituations = new Dictionary<string, (string, int, bool)>(StringComparer.Ordinal)
    {
        ["家鄉被征服"] = ("占領", 2, true),
    };

    /// <summary>
    /// 【TEMP】時-22：會拖上一陣子的時局持續幾天；平淡事件的名額，輕微、強烈時各有幾 % 被拿掉；
    /// 強烈的時局裡，同類世界記號帶出事件後休息幾天（原本 <see cref="TempFlagRestDays"/>）；
    /// 戰火在幾格內算「就在身邊」（強烈；再遠到 <see cref="TempNearbyCells"/> 格內算輕微）。
    /// 2026-12-18 大地圖會動的世界試玩：6 格內都算強烈時，成年後強烈的時段佔 47%；依人口加權，1 格內有攻城、征服、占領的時段約 13%。
    /// </summary>
    public const int TempLastingDays = 365, TempMildDropPercent = 30, TempStrongDropPercent = 70, TempStrongFlagRestDays = 365, TempWarCloseCells = 1;

    /// <summary>
    /// 【TEMP】局-2（2026-12-28 事件檢查：國政動盪的日常一半以上的人生都會遇到）：輕微（遠方、背景）的時局事件，
    /// 一段裡只有這個機率佔優先名額；沒佔到的和平淡事件一起照權重抽。強烈（就在身邊）的時局照舊優先。
    /// </summary>
    public const int TempMildSituationPercent = 35;

    /// <summary>時-22：世界記號帶出、還沒過期的時局（「類:級」→ 到哪一天為止）。</summary>
    private readonly Dictionary<string, int> _situationUntil = new(StringComparer.Ordinal);

    /// <summary>時-22：會動的世界裡，這一段在 <see cref="TempWarCloseCells"/> 格內有攻城、征服、占領（戰火逼近，強烈）。</summary>
    private bool _warNear;

    /// <summary>時-22：這一段在 <see cref="TempNearbyCells"/> 格內（但不到戰火逼近）有攻城、征服、占領（附近在打仗，輕微）。</summary>
    private bool _warAround;

    /// <summary>時-22：排事件的這一段先算好的時局（排完就清掉；其他時候現算）。</summary>
    private IReadOnlyDictionary<string, int>? _situationNow;

    /// <summary>時-22：這一段的世界記號帶出的時局，記下到期日（每段推進後、排事件前呼叫）。</summary>
    private void NoteSituations()
    {
        NoteNaturalUnrest(); // 怨-7
        // 只在出事的那一段＝到這一段結束為止。
        foreach (var flag in _worldFlags)
            foreach (var table in new[] { FlagSituations, FlagExtraSituations })
                if (table.TryGetValue(flag, out var s))
                {
                    var key = $"{s.Kind}:{s.Level}";
                    _situationUntil[key] = Math.Max(_situationUntil.GetValueOrDefault(key), _days + (s.Lasting ? TempLastingDays * Race.HalfYearsPerPeriod : PeriodLength));
                }
        if (_warNear)
            _situationUntil["戰爭:2"] = Math.Max(_situationUntil.GetValueOrDefault("戰爭:2"), _days + PeriodLength);
        else if (_warAround)
            _situationUntil["戰爭:1"] = Math.Max(_situationUntil.GetValueOrDefault("戰爭:1"), _days + PeriodLength);
        foreach (var expired in _situationUntil.Where(kv => kv.Value <= _days).Select(kv => kv.Key).ToList())
            _situationUntil.Remove(expired);
    }

    /// <summary>時-22：目前的時局（類 → 1 輕微、2 強烈；沒有的類不列）。</summary>
    internal IReadOnlyDictionary<string, int> Situations()
    {
        if (_situationNow is not null)
            return _situationNow;
        var now = new Dictionary<string, int>(StringComparer.Ordinal);
        void Raise(string kind, int level)
        {
            if (level > now.GetValueOrDefault(kind))
                now[kind] = level;
        }
        foreach (var (key, until) in _situationUntil)
        {
            if (until <= _days)
                continue;
            var at = key.IndexOf(':', StringComparison.Ordinal);
            Raise(key[..at], key[(at + 1)..] == "2" ? 2 : 1);
        }
        if (PlagueHere)
            Raise("瘟疫", 2);
        else if (PlagueNear())
            Raise("瘟疫", 1);
        // 凍結的世界不會停戰，只看世界記號。
        if (!FrozenWorld && HomeAtWar())
            Raise("戰爭", 1);
        return now;
    }

    /// <summary>介-30：場景圖要疊上的時局（戰爭、瘟疫、饑荒裡最強的一個；沒有＝空字串）。每次放上事件時算好，介面直接讀。</summary>
    public string SceneTrouble { get; private set; } = "";

    private void NoteSceneTrouble()
    {
        var now = Situations();
        SceneTrouble = new[] { "戰爭", "瘟疫", "饑荒" }.Where(now.ContainsKey).OrderByDescending(k => now[k]).FirstOrDefault() ?? "";
    }

    /// <summary>時-22：最強的一級（0 無、1 輕微、2 強烈）。</summary>
    internal int SituationLevel => Situations().Values.DefaultIfEmpty(0).Max();

    /// <summary>局-2：這個時局事件現在算輕微還是強烈——看它條件裡的時局類現在是哪一級（寫了 `時局=強烈` 就是強烈；沒寫類就看整體）。</summary>
    private int SituationLevelOf(LifeEvent e)
    {
        if (e.Conditions.Any(c => c is { Key: "時局", Op: "=", Value: "強烈" }))
            return 2;
        var kinds = e.Conditions.Where(c => c is { Key: "時局類", Op: "=" }).SelectMany(c => c.Value.Split('|')).ToList();
        if (kinds.Count == 0)
            return SituationLevel;
        var now = Situations();
        return kinds.Select(k => now.GetValueOrDefault(k)).Max();
    }

    /// <summary>時-22：所在地的國度正在打仗。</summary>
    private bool HomeAtWar()
    {
        var top = Places.RealmOf(World, Here);
        return World.Realms().Wars.Values.Any(w => w.AttackerId == top || w.DefenderId == top);
    }

    /// <summary>時-22：會動的世界裡，算戰火逼近的事件（攻城、征服、占領）。</summary>
    private static bool IsWarNearKind(DemoSettlementEventKind kind)
        => DemoRealms.IsBattle(kind) || kind is DemoSettlementEventKind.Conquered or DemoSettlementEventKind.Occupied;

    /// <summary>時-22：條件「時局類=戰爭|瘟疫」＝目前有其中任一類。</summary>
    private bool HoldsSituationKind(LifeCondition condition)
    {
        var any = condition.Value.Split('|').Any(Situations().ContainsKey);
        return condition.Op == "=" ? any : !any;
    }

    /// <summary>
    /// 時-22：時局事件——條件看世界局勢、要有事才出現的事件（世界記號、此地或附近鬧瘟疫、交戰中、時局、時局類）；其餘是平淡事件。
    /// `時局!=強烈`、`時局=無` 這種「不合時宜就暫停」的條件不算。
    /// </summary>
    private static bool SituationDriven(LifeEvent e)
        => e.Conditions.Any(c => c.Op == "=" && (c.Key == "瘟疫" && c.Value != "無" || c.Key == "交戰" && c.Value == "是"
            || c.Key == "時局" && c.Value != "無" || c.Key == "時局類" || c.Key == "民怨" && c.Value != "無")); // 怨-2：民怨也是一種局勢

    /// <summary>局-2：只因時局才出現的事件（沒有世界記號、不是瘟疫）——世界事件的優先名額排在世界大事、瘟疫之後。</summary>
    private static bool SituationOnly(LifeEvent e)
        => SituationDriven(e) && !e.Conditions.Any(c => c.Key == "世界") && !PlagueDriven(e);

    /// <summary>時-22：平淡事件的名額，照時局拿掉一些（路線事件不算在內）。</summary>
    private int ThinOut(int count)
    {
        var level = SituationLevel;
        if (level == 0 || count <= 0)
            return count;
        var drop = level >= 2 ? TempStrongDropPercent : TempMildDropPercent;
        var kept = 0;
        for (var i = 0; i < count; i++)
            if (Next(100) >= drop)
                kept++;
        return kept;
    }

    /// <summary>時-15、時-22：這個世界記號帶出事件後要休息幾天（強烈的同類時局裡只休息 1 年）。</summary>
    internal int FlagRestDays(string flag)
        => (FlagSituations.TryGetValue(flag, out var s) && Situations().GetValueOrDefault(s.Kind) >= 2 ? TempStrongFlagRestDays : TempFlagRestDays)
            * Race.HalfYearsPerPeriod;

    /// <summary>介-、參-11：時局的文字（角色窗、試玩報告）。</summary>
    internal string SituationText(IReadOnlyDictionary<string, int> now)
        => now.Count == 0 ? "無" : string.Join("、", SituationKinds.Where(now.ContainsKey).Select(k => $"{k}（{SituationLevels[now[k]]}）"));

    /// <summary>
    /// 局-3：民怨——所在聚落的領主一段時間忠誠下降（寫回世界，夠低時可能起兵叛離）；
    /// 所在地就是王都（沒有上級）時落到國內最不忠的臣屬；自己獨立又沒有臣屬時只記在這一生裡。
    /// </summary>
    /// <summary>
    /// 局-6（使用者 2026-12-28：幾件大的寫回世界）：守夜隊、帶頭重建——寫回世界：所在聚落下一週起一年內，
    /// 守夜隊讓魔物不容易得手（守方戰力加成），重建讓施工的工時加倍（毀損的建築修得快）；局-9 開倉賑糧讓人手效率加成。凍結的世界只記在這一生裡。
    /// </summary>
    private void ApplyCommunity(string what, List<string> result)
    {
        var c = Character;
        if (!Places.Living(World, Here))
            return;
        var place = LifeText.Mark("地點", HereName);
        var (text, line, kind, cause) = what switch
        {
            "守夜" => ($"{place}的守夜隊巡了起來。這一年，魔物不容易在這裡得手。", $"{Age} 歲：在{HereName}組起了守夜隊。",
                DemoDecreeKind.Watch, $"{c.Name}在{HereName}組起了守夜隊"),
            "賑糧" => ($"{place}的人分到了糧食，有力氣下田了。這一年，這裡餓死的人會少一些。", $"{Age} 歲：在{HereName}開倉賑糧。",
                DemoDecreeKind.Relief, $"{c.Name}在{HereName}開倉賑糧"), // 局-9
            _ => ($"{place}的人跟著你一起動手。這一年，倒下的房子會修得比別處快。", $"{Age} 歲：帶著{HereName}的人重建家園。",
                DemoDecreeKind.Rebuild, $"{c.Name}帶著{HereName}的人重建家園"),
        };
        result.Add(text);
        c.Biography.Add(line);
        if (!FrozenWorld)
            World.IssueDecree(kind, Here, cause, c.Name, c.Sex);
    }

    private void ApplyUnrest(List<string> result)
    {
        var c = Character;
        c.Biography.Add($"{Age} 歲：{HereName}民怨沸騰。");
        var liege = World.Realms().Liege;
        var target = liege.TryGetValue(Here, out var up) && up != Here ? Here
            : World.VassalLoyalties(Places.RealmOf(World, Here)).FirstOrDefault() is { Id: not 0 } worst ? worst.Id : 0;
        if (target == 0)
        {
            NoteUnrest(0); // 怨-2：沒有人能趁機作亂，民怨照樣在
            result.Add($"{LifeText.Mark("地點", HereName)}的人心浮動，好在沒有人能趁機作亂。");
            return;
        }
        var place = Places.NameOf(World, target);
        result.Add(target == Here
            ? $"{LifeText.Mark("地點", HereName)}民怨沸騰，領主對上頭的命令開始陽奉陰違。"
            : $"王都的亂子傳了出去，{LifeText.Mark("地點", place)}的領主看出了機會。");
        NoteUnrest(target); // 怨-2
        if (!FrozenWorld)
            World.IssueDecree(DemoDecreeKind.Unrest, target, $"{place}民怨沸騰", c.Name, c.Sex);
    }

    /// <summary>測試用：這一段出現了這些世界記號（照樣記下時局）。</summary>
    /// <summary>測試用：這一段帶著這些世界記號排事件。</summary>
    internal IReadOnlyList<LifeEvent> QueueWithFlagsForTest(int count, params string[] flags)
    {
        _worldFlags.UnionWith(flags);
        NoteSituations();
        return QueueForTest(count);
    }

    internal void NoteFlagsForTest(params string[] flags)
    {
        _worldFlags.UnionWith(flags);
        NoteSituations();
        _worldFlags.Clear();
    }

    /// <summary>參-11：自動試玩記錄成年後每段的時局（最強的一級、各類）。</summary>
    public Action<int, IReadOnlyCollection<string>>? OnSituation { get; set; }
}
