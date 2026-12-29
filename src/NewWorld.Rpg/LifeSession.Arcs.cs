using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 線-2～線-9：大事線——投身、線上的事件、戰功寫回世界、照世界的結果收尾、抽身而退。</summary>
public sealed partial class LifeSession
{
    private ArcState? _arc;

    /// <summary>線-2：每種大事上一條線結束的日子（同一種大事隔一段時間才能再投身）。</summary>
    private readonly Dictionary<string, int> _arcEnded = new(StringComparer.Ordinal);

    /// <summary>線-6：正在問怎麼抽身。</summary>
    private bool _arcLeaving;

    /// <summary>線-2：正在走的大事線（沒有＝null）。</summary>
    public ArcState? Arc => _arc;

    private int TopOf(int id) => DemoRealms.Top(id, World.Realms().Liege);

    private string PlaceName(int id) => id == 0 ? "" : Places.NameOf(World, id);

    /// <summary>線-2：投身一件大事（已經在線上、還沒成年＝沒有作用）。</summary>
    private void JoinArc(string target, List<string> result)
    {
        var parts = target.Split(':');
        if (_arc is not null || Age < AdultYears || parts.Length != 2 || Arcs.Of(parts[0]) is not { } info || !info.Sides.Contains(parts[1]))
            return;
        if (_arcEnded.TryGetValue(info.Kind, out var ended) && _days - ended < Arcs.TempArcAgainYears * DemoSettlementHistory.DaysPerYear)
            return; // 線-2：同一種大事隔 15 年才再投身一條線（免得一生一直重複同一條線）
        var realm = Places.RealmOf(World, Here);
        var arc = new ArcState { Kind = info.Kind, Side = parts[1], StartDay = _days, Realm = realm, Home = Here, PreviousFocus = _focus ?? "" };
        var fold = World.Realms();
        switch (info.Kind)
        {
            case "戰爭" when fold.Wars.Values.Where(w => w.AttackerId == realm || w.DefenderId == realm || TopOf(w.TargetId) == realm)
                    .OrderBy(w => w.StartWeek).FirstOrDefault() is { } war:
                arc.Attacker = war.AttackerId;
                arc.Defender = war.DefenderId;
                arc.Target = war.TargetId;
                arc.LastScore = World.WarOf(realm)?.Score ?? 0;
                break;
            case "內戰" when fold.Struggles.Values.Where(s => s.Armed && TopOf(s.LiegeId) == realm).OrderBy(s => s.StartWeek).FirstOrDefault() is { } struggle:
                arc.Leader = struggle.VassalId;
                arc.Liege = struggle.LiegeId;
                break;
            case "占領":
                // 線-8：占領軍是誰——家鄉最近一次被攻陷、征服的攻方（人數欄＝攻方）；找不到才用目前的國度。
                var week = WorldDay / 7;
                arc.Occupier = World.SettlementEvents().LastOrDefault(e => e.SettlementId == Here && e.Week <= week && e.Count > 0 && e.Count != Here
                    && e.Kind is DemoSettlementEventKind.Occupied or DemoSettlementEventKind.Conquered) is { } taken ? TopOf((int)taken.Count) : realm;
                break;
            case "篡位":
                arc.Seat = fold.Seat(realm);
                break;
        }
        _arc = arc;
        arc.MeritAtStart = Character.Counters.GetValueOrDefault("戰功"); // 線-4：戰功是一生的計數，這條線只算投身之後的
        _focus = Arcs.Focus;
        _focusSinceDay = _days;
        _wantFocusChange = false;
        result.Add($"從此你的日子圍繞著這場{info.Kind}打轉（人生重心換成「{ArcLabel}」；想退出可以在重心選單選「{Arcs.LeaveFocus}」）。");
        Character.Biography.Add($"{Age} 歲：{info.Kind}中，{SideText(arc.Side)}。");
    }

    private static string SideText(string side) => side switch
    {
        "中立" => "兩邊都不站",
        "上前線" => "上了前線",
        "守城" => "守城",
        "後方" => "在後方出力",
        "抵抗" => "暗中抵抗",
        "順從" => "順從了新主人",
        "新王的人" => "投向新王",
        _ => $"站在{side}這一邊",
    };

    /// <summary>線-4：這條線裡立的戰功（投身之後加的「戰功」；不在線上＝0）。</summary>
    internal int ArcMeritNow => _arc is { } a ? Math.Max(0, Character.Counters.GetValueOrDefault("戰功") - a.MeritAtStart) : 0;

    /// <summary>線-2：重心的名字（投身大事時寫成「投身內戰（站叛軍）」）。</summary>
    internal string ArcLabel => _arc is { } a ? $"投身{a.Kind}（{a.Side}）" : Arcs.Focus;

    /// <summary>線-2：重心的說明（每段總結的「你＿＿」）。</summary>
    internal string? ArcDescription => _arc is { } a ? Arcs.Description(a.Kind, a.Side) : null;

    /// <summary>線-3：寫了「大事線」（不是「無」）或「大事結局」的事件。</summary>
    internal static bool ArcEvent(LifeEvent e)
        => e.Conditions.Any(c => c.Key == "大事線" && c.Value != "無" && c.Op != "!=" || c.Key == "大事結局");

    /// <summary>線-7：結局事件。</summary>
    internal static bool ArcEnding(LifeEvent e) => e.Conditions.Any(c => c.Key == "大事結局");

    /// <summary>條件「大事線」「大事結局」。</summary>
    private bool HoldsArc(LifeCondition condition)
    {
        var values = condition.Value.Split('|');
        var holds = condition.Key == "大事結局"
            ? _arc is { Result.Length: > 0 } ended && values.Contains(ended.Result)
            : values.Any(v => v switch
            {
                "無" => _arc is null,
                "任何" => _arc is not null,
                _ => _arc is { } a && (v == a.Kind || v == $"{a.Kind}:{a.Side}"),
            });
        return condition.Op == "!=" ? !holds : holds;
    }

    /// <summary>線-5：每段檢查世界裡那一場結束了沒有；有結果就準備結局（沒有對得上的結局事件就照預設收尾）。</summary>
    private void CheckArc(List<string> result)
    {
        if (_arc is not { } a)
            return;
        if (a.Result.Length > 0)
        {
            // 線-7：結局事件已經出現過（打完了才收尾的情形），收尾。
            if (a.Seen.Any(id => _catalog.Events.FirstOrDefault(e => e.Id == id) is { } seen && ArcEnding(seen)))
                CloseArc(result);
            return;
        }
        var years = (_days - a.StartDay) / DemoSettlementHistory.DaysPerYear;
        var (ours, outcome) = FrozenWorld ? (null, "") : WorldOutcome(a, years);
        if (ours is null && years >= Arcs.TempArcMaxYears && a.Kind is "戰爭" or "內戰")
        {
            // 線-5：世界沒有動、或打了太久都沒有結果——照戰功擲。
            var chance = Math.Min(Arcs.TempFallbackMax, Arcs.TempFallbackBase + Arcs.TempFallbackPerMerit * ArcMeritNow);
            ours = Roll(chance);
            outcome = ours.Value ? "對面那一邊撐不下去了" : "你們這一邊撐不下去了";
        }
        if (FrozenWorld && ours is null && years >= (a.Kind == "占領" ? Arcs.TempOccupyYears : Arcs.TempUsurpYears) && a.Kind is "占領" or "篡位")
        {
            ours = a.Side is "順從" or "新王的人";
            outcome = a.Kind == "占領" ? "新主人在家鄉坐穩了" : "新王坐穩了王位";
        }
        if (ours is null)
            return;
        a.Result = a.Side is "中立" ? "和" : ours.Value ? "勝" : "敗";
        if (outcome.EndsWith("議和", StringComparison.Ordinal) && a.Kind == "戰爭")
            a.Result = "和";
        a.Outcome = outcome;
        Character.Biography.Add($"{Age} 歲：{a.Kind}結束了——{outcome}。");
        if (!_catalog.Events.Any(e => ArcEnding(e) && e.Conditions.All(Holds)))
            CloseArc(result, fallback: true);
    }

    /// <summary>
    /// 線-5：世界裡那一場的結果（還沒結束＝null）：回傳「你這一邊贏了沒有」與給玩家看的一句話。
    /// 中立看「忠臣贏了沒有」（之後一律算和）。
    /// </summary>
    private (bool? Ours, string Outcome) WorldOutcome(ArcState a, int years)
    {
        var fold = World.Realms();
        switch (a.Kind)
        {
            case "戰爭" when a.Attacker != 0:
            {
                if (fold.Wars.TryGetValue(a.Attacker, out var war) && war.DefenderId == a.Defender)
                {
                    a.LastScore = World.WarOf(a.Realm)?.Score ?? a.LastScore;
                    return (null, "");
                }
                var weAttack = a.Realm == a.Attacker;
                if (Places.Living(World, a.Target) && TopOf(a.Target) == a.Attacker)
                    return (weAttack, $"{PlaceName(a.Target)}落入了{PlaceName(a.Attacker)}手裡");
                if (TopOf(a.Home) != a.Realm && Places.Living(World, a.Home))
                    return (false, $"{PlaceName(a.Home)}被{PlaceName(TopOf(a.Home))}併了過去");
                if (a.LastScore >= Arcs.TempRepelScore)
                    return (true, weAttack ? $"{PlaceName(a.Defender)}割地求和" : $"{PlaceName(a.Attacker)}的大軍退兵了");
                if (a.LastScore <= -Arcs.TempRepelScore)
                    return (false, weAttack ? "大軍打不下來，只好退兵" : "你們的國度割地求和");
                return (true, "兩國議和");
            }
            case "內戰" when a.Leader != 0:
            {
                if (fold.Struggles.Values.Any(s => s.VassalId == a.Leader && s.Armed))
                    return (null, "");
                var usurped = fold.Seat(a.Realm) == a.Leader;
                var seceded = Places.Living(World, a.Leader) && TopOf(a.Leader) != a.Realm;
                var rebelsWon = usurped || seceded;
                var text = usurped ? $"{PlaceName(a.Leader)}的領主奪下了王位" : seceded ? $"{PlaceName(a.Leader)}脫離了{PlaceName(a.Realm)}" : "叛軍被打散了";
                return (a.Side == "叛軍" ? rebelsWon : !rebelsWon, text);
            }
            case "占領":
                if (Places.Living(World, a.Home) && TopOf(a.Home) != a.Occupier)
                    return (a.Side == "抵抗", $"{PlaceName(a.Home)}換了主人，{(a.Occupier != 0 && a.Occupier != a.Home ? $"{PlaceName(a.Occupier)}的人" : "占領軍")}走了");
                if (years >= Arcs.TempOccupyYears)
                    return (a.Side == "順從", $"{PlaceName(a.Occupier)}在{PlaceName(a.Home)}坐穩了");
                return (null, "");
            case "篡位":
                if (a.Seat != 0 && fold.Seat(a.Realm) != a.Seat)
                    return (a.Side == "舊主黨", "王座又換了人");
                if (years >= Arcs.TempUsurpYears)
                    return (a.Side == "新王的人", "新王坐穩了王位");
                return (null, "");
        }
        return (null, "");
    }

    /// <summary>線-7：大事線結束——換回原本的重心（選不到就打開重心選單）；<paramref name="fallback"/>＝沒有結局事件，照預設收尾。</summary>
    private void CloseArc(List<string> result, bool fallback = false)
    {
        if (_arc is not { } a)
            return;
        var merit = ArcMeritNow;
        if (fallback)
        {
            result.Add($"{a.Kind}結束了：{a.Outcome}。");
            switch (a.Result)
            {
                case "勝":
                    Apply(new LifeEffect("金幣", "", merit * Arcs.TempWinGoldPerMerit), result);
                    Apply(new LifeEffect("善名", "", 1), result);
                    break;
                case "敗" when Arcs.Rebel(a.Side) && merit < Arcs.TempEscapeMerit:
                    Apply(new LifeEffect("通緝", "", 0), result);
                    break;
            }
        }
        _arc = null;
        _arcEnded[a.Kind] = _days;
        var back = a.PreviousFocus;
        if (back.Length > 0 && AvailableFocuses().Any(f => f.Name == back))
        {
            _focus = back;
            _focusSinceDay = _days;
            result.Add($"你的日子回到了原來的樣子（人生重心：{back}）。");
        }
        else
        {
            _focus = AvailableFocuses().FirstOrDefault()?.Name ?? _focus;
            _wantFocusChange = true; // 時-5：下一段先問人生重心
        }
    }

    /// <summary>線-4：戰功每滿一個門檻，替你那一邊寫回世界（一條線最多幾次）。</summary>
    private void ArcMerit(List<string> result)
    {
        if (_arc is not { } a || a.Result.Length > 0 || !Arcs.Writes(a.Side) || FrozenWorld)
            return;
        var due = Math.Min(Arcs.TempAidMax, ArcMeritNow / Arcs.TempAidMerit);
        for (; a.Aids < due; a.Aids++)
        {
            if (a.Side == "抵抗")
            {
                Apply(new LifeEffect("民怨", "", 0), result); // 局-3：被占領的家鄉人心浮動
                continue;
            }
            var side = a.Kind == "戰爭" ? a.Realm : a.Side == "叛軍" ? a.Leader : a.Liege;
            if (side != 0)
                World.IssueDecree(DemoDecreeKind.WarAid, side, $"{Character.Name}在{a.Kind}裡立了功", Character.Name);
        }
    }

    // ── 線-6：抽身而退 ──

    private LifePrompt ArcLeavePrompt()
    {
        var a = _arc!;
        var lines = new List<string> { $"這場{a.Kind}還沒結束。你要抽身嗎？" };
        var choices = ArcExits().Select(x => new LifeChoice(x switch
        {
            "逃走" => Arcs.Soldier(a.Side) ? "逃走（離開這個國度，會被當成逃兵通緝）" : "逃走（離開這個國度）",
            "投降" => $"投降（交出兵器，罰 {Arcs.TempSurrenderGold} 金幣，不再追究）",
            _ => Arcs.Opposite(a.Side) is { } other ? $"倒戈（改投{other}，戰功減半）" : "投敵（被自己的國度通緝）",
        }, null, null)).Append(new LifeChoice("再想想", null, null)).ToArray();
        return new LifePrompt(Arcs.LeaveFocus, lines, choices);
    }

    /// <summary>線-6：這條線可以怎麼抽身（照順序）。</summary>
    private IReadOnlyList<string> ArcExits()
        => _arc is not { } a ? Array.Empty<string>()
            : Arcs.Exits.Where(x => x != "投降" || Arcs.Rebel(a.Side)).Where(x => x != "倒戈" || a.Side is not ("中立" or "後方") && !a.Defected) // 線-6：倒戈只能一次
                .Where(x => x != "逃走" || EscapeTo() is not null).ToList(); // 線-6：沒有別的國度可逃，就沒有「逃走」

    /// <summary>測試用：線-6 現在可以怎麼抽身。</summary>
    internal IReadOnlyList<string> ArcExitsForTest() => ArcExits();

    /// <summary>線-6：逃走要去的別國聚落（最近的一個；沒有＝null）。</summary>
    private int? EscapeTo() => Places.Destination(World, Here, Character.Birth.SettlementId, Character.Birth.Race, "他國", _ => 0);

    private void ChooseArcLeave(int index, List<string> result)
    {
        _arcLeaving = false;
        var exits = ArcExits();
        if (index < exits.Count)
            LeaveArc(exits[index], result);
        Split(result);
        _choosingFocus = true;
        Prompt = FocusPrompt();
    }

    /// <summary>線-6：抽身——逃走、投降、倒戈（事件效果 抽身:… 也走這裡）。</summary>
    private void LeaveArc(string how, List<string> result)
    {
        if (_arc is not { } a)
            return;
        switch (how)
        {
            case "逃走" when EscapeTo() is null:
                result.Add("你想逃，可是四面八方都找不到別的國度可去，只好留了下來。"); // 線-6：不會「趁夜離開了」又留下來
                break;
            case "逃走":
                result.Add(Arcs.Soldier(a.Side) ? "你丟下兵器，趁夜離開了。" : "你收拾了家當，離開這片亂局。");
                if (Arcs.Soldier(a.Side))
                {
                    Apply(new LifeEffect("通緝", "", 0), result);
                    Apply(new LifeEffect("標記", "逃兵", 0), result); // 時-27：逃兵的往事
                }
                Apply(new LifeEffect("遷居", "他國", 0), result);
                Character.Biography.Add($"{Age} 歲：從{a.Kind}裡逃走了。");
                CloseArc(result);
                break;
            case "投降" when Arcs.Rebel(a.Side):
                result.Add("你交出了兵器。對方收下罰金，沒有再追究。");
                Character.Gold = Math.Max(0, Character.Gold - Arcs.TempSurrenderGold);
                Apply(new LifeEffect("赦免", "", 0), result);
                a.MeritAtStart = Character.Counters.GetValueOrDefault("戰功");
                Character.Biography.Add($"{Age} 歲：在{a.Kind}裡投降了。");
                CloseArc(result);
                break;
            case "倒戈" when a.Defected:
                result.Add("你已經倒戈過一次了。兩邊都不會再相信你。"); // 線-6：倒戈只能一次
                break;
            case "倒戈" when Arcs.Opposite(a.Side) is { } other:
                result.Add($"你改投{other}。舊日的同伴從此把你當成叛徒。");
                a.Side = other;
                a.Defected = true;
                a.MeritAtStart += ArcMeritNow - ArcMeritNow / 2;
                a.Aids = Math.Min(a.Aids, ArcMeritNow / Arcs.TempAidMerit);
                Character.Flags.Add("倒戈");
                Apply(new LifeEffect("標記", "叛徒", 0), result); // 時-27：舊日的同伴記得
                Character.Biography.Add($"{Age} 歲：在{a.Kind}裡倒戈，改投{other}。");
                break;
            case "倒戈" when a.Kind == "戰爭" && a.Side is not "後方":
                result.Add("你帶著打探到的消息，投向了敵軍。");
                Apply(new LifeEffect("通緝", "", 0), result);
                Apply(new LifeEffect("標記", "叛徒", 0), result); // 時-27：記下拿到的日子
                Character.Biography.Add($"{Age} 歲：在戰爭裡投敵。");
                CloseArc(result);
                break;
        }
    }

    // ── 線-8：文字 ──

    /// <summary>線-8：{對手}——對面那一邊的地名。</summary>
    private string ArcRival => _arc is not { } a ? "" : a.Kind switch
    {
        "戰爭" => PlaceName(a.Realm == a.Attacker ? a.Defender : a.Attacker),
        "內戰" => PlaceName(a.Side == "叛軍" ? World.Realms().Seat(a.Realm) : a.Leader),
        "占領" => PlaceName(a.Occupier),
        _ => PlaceName(a.Side == "新王的人" ? a.Realm : a.Seat),
    } is { Length: > 0 } name ? LifeText.Mark("地點", name) : "對面";

    private string FillArcText(string text)
    {
        if (!text.Contains('{'))
            return text;
        return text.Replace("{大事}", _arc?.Kind ?? "大事").Replace("{陣營}", _arc?.Side ?? "")
            .Replace("{對手}", text.Contains("{對手}", StringComparison.Ordinal) ? ArcRival : "")
            .Replace("{大事結果}", _arc?.Outcome ?? "");
    }

    // ── 存檔、測試 ──

    internal void SetArcForTest(ArcState? arc) => _arc = arc;

    internal IReadOnlyDictionary<string, int> ArcEndedDays => _arcEnded;

    private void RestoreArcEnded(IReadOnlyDictionary<string, int>? days)
    {
        _arcEnded.Clear();
        foreach (var (kind, day) in days ?? new Dictionary<string, int>())
            _arcEnded[kind] = day;
    }

    internal void CheckArcForTest(List<string> result) => CheckArc(result);

    internal void ArcMeritForTest(List<string> result) => ArcMerit(result);
}
