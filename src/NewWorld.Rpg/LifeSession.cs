using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>畫面上的一個選項（企劃書 時-8：需要檢定時附上檢定與成功機率）。</summary>
public sealed record LifeChoice(string Text, string? Check, double? Chance);

/// <summary>要玩家選擇的一個畫面。<see cref="Choices"/> 為空表示這一生已結束。</summary>
/// <param name="Lead">介-32：放在事件標題之前的過場（童年時家人的近況）。</param>
public sealed record LifePrompt(string Title, IReadOnlyList<string> Lines, IReadOnlyList<LifeChoice> Choices, IReadOnlyList<string>? Lead = null);

/// <summary>判-2、介-33：一次擲骰——檢定、擲出的點數、加值的組成與總和、難度、成敗、大成功（＋1）或大失敗（－1）。</summary>
public sealed record DiceRoll(string Check, int Roll, IReadOnlyList<(string Label, int Value)> Parts, int Bonus, int Dc, bool Success, int Critical)
{
    public int Total => Roll + Bonus;
}

/// <summary>
/// 第 03 步：一段人生（企劃書 時-、態-、判-）。童年依階段帶過；16 歲成年後每半年選人生重心，世界跟著推進，再觸發事件。
/// 同一個世界存檔＋同樣的開局設定＋同樣的選擇＝同樣的人生（總綱法則 8）。
/// </summary>
public sealed partial class LifeSession
{
    public const string RngNamespace = "NEWWORLD-LIFE-v1";

    /// <summary>【TEMP】時-11：成年年齡、童年事件的年齡與階段（人類年齡；其他種族照 族-4 換算，見 <see cref="AdultYears"/>）。</summary>
    public const int AdultAge = 16;
    private static readonly (int Age, string Stage)[] ChildhoodSlots =
    {
        (3, "幼年"), (5, "幼年"), (7, "幼年"), (8, "少年"), (10, "少年"), (12, "少年"), (14, "少年"),
    };

    /// <summary>【TEMP】時-5、時-11：人類一個時段半年、每段 2 個事件（族-9：長壽的種族一段比較長，見 <see cref="PeriodLength"/>）。</summary>
    public const int PeriodDays = 182;
    public const int EventsPerPeriod = 2;

    /// <summary>時-18：權重達到這個值的事件是路線事件。</summary>
    public const int RouteWeight = 50;

    /// <summary>【TEMP】態-20：安分過日子每段秩序 +1，最多推到這裡。</summary>
    public const int TempSteadyOrderCap = 30;

    /// <summary>【TEMP】時-18：有路線事件可觸發時，這一段先排一個的機率（百分比）。</summary>
    public const int TempRoutePercent = 75;

    /// <summary>【TEMP】時-17：每過半年自然恢復的健康；休養生息那一段再多恢復的量（每半年）。</summary>
    public const int TempHealPerHalfYear = 3;
    public const int TempRestHeal = 6;

    /// <summary>【TEMP】時-17：餓著肚子、在打仗的那一段只恢復這麼多（平常 <see cref="TempHealPerHalfYear"/>）。</summary>
    public const int TempHardHeal = 1;

    /// <summary>【TEMP】時-14：可重複的事件，同一個事件至少隔幾天才會再出現（4 年）。</summary>
    public const int TempRepeatCooldownDays = 4 * 365;

    /// <summary>【TEMP】態-5：暗中惡行曝光成惡名的機率（百分比）。</summary>
    public const int TempExposurePercent = 30;

    private readonly LifeCatalog _catalog;
    private readonly EntityLocalRandom _random;
    private readonly Queue<(int Age, string Stage)> _childhood;
    private readonly Queue<LifeEvent> _pending = new();
    private readonly HashSet<string> _worldFlags = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _lastSeenDay = new(StringComparer.Ordinal);

    /// <summary>時-14：每個事件這一生出現了幾次；時-15：每種世界局勢上一次帶出事件是哪一天。</summary>
    private readonly Dictionary<string, int> _eventTimes = new(StringComparer.Ordinal), _flagLastDay = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DemoSettlementEvent> _worldNews = new(StringComparer.Ordinal);

    /// <summary>時-15：每種世界記號最近一次的消息（排進來的事件晚一段才出現時，{世界事件} 仍有話可說）。</summary>
    private readonly Dictionary<string, DemoSettlementEvent> _recentNews = new(StringComparer.Ordinal);
    private int _lastNewsWeek;
    private ulong _draws;
    private int _days;
    private LifeEvent? _current;
    private IReadOnlyList<LifeEventOption> _currentOptions = Array.Empty<LifeEventOption>();
    private IReadOnlyList<string?> _currentUses = Array.Empty<string?>(); // 物-5：和 _currentOptions 同順序，這個選擇要用掉的消耗品
    private string? _focus;

    /// <summary>時-5：人生重心選了就沿用——上次選（或確認）的日子、玩家按了「換人生重心」。</summary>
    private int _focusSinceDay;
    private bool _wantFocusChange;

    /// <summary>時-21：自動帶過的平靜時光（段數、收入、開銷、要插在結果的哪一行）。</summary>
    private int _quietPeriods, _quietIncome, _quietCost, _quietWages, _quietAt;

    /// <summary>市-8：每段自己進來的錢（作坊委託、公會、商會生意、分紅、行醫、海盜分贓）也算進這一段的收入，總結的數字才對得上。</summary>
    private void SideIncome(int amount)
    {
        Character.Gold += amount;
        if (_quietPeriods > 0)
            _quietIncome += amount;
    }

    /// <summary>事件畫面上的世界消息（存檔用文字存，讀回一字不差）。</summary>
    private string? _currentNewsText, _currentNewsPlace, _currentDisaster;
    private bool _choosingFocus;
    private long _ruler;
    private int _worldAheadDays;
    private readonly int _birthWorldDay;
    private int _agedHumanYears;
    private readonly ulong _seed;
    private readonly ulong _startNumber;

    /// <summary>承-4：接續的子女從幾歲開始（出生那天的世界日、已經活過的天數）。</summary>
    private sealed record Heritage(int BirthWorldDay, int Days);

    private LifeSession(NewLife life, NewLifeOptions options, LifeCatalog catalog, Heritage? heritage = null)
    {
        World = life.World;
        _birthWorldDay = heritage?.BirthWorldDay ?? checked(life.World.CommittedWeeks * 7);
        _days = heritage?.Days ?? 0;
        _worldAheadDays = Math.Max(0, checked(life.World.CommittedWeeks * 7) - _birthWorldDay - _days);
        _catalog = catalog;
        _seed = options.Seed;
        _startNumber = options.StartNumber;
        Race = RaceProfile.Of(life.Player.Race);
        AdultYears = Race.Years(AdultAge, roundUp: true); // 向上取整：成年時相當的人類年齡一定滿 16
        // 族-4：童年事件的年齡照種族換算（換算後同一年的只留一個）。
        _childhood = new Queue<(int Age, string Stage)>(ChildhoodSlots.Select(x => (Age: Race.Years(x.Age), x.Stage)).DistinctBy(x => x.Age)
            .Where(x => x.Age > 0 && x.Age < AdultYears && x.Age > _days / DemoSettlementHistory.DaysPerYear)); // 承-4：接續的子女跳過已經過去的童年
        _random = EntityLocalRandom.Create(RngRegistry.Create(options.Seed), EntityId.From(checked((ulong)Math.Max(1, life.Player.SettlementId))),
            RngStreams.Character, $"{RngNamespace}#{options.StartNumber}");
        // 族-7：天賦加上種族加值（1～20）。
        var abilities = Enum.GetValues<Ability>().Select(a => Math.Clamp(RollAbility() + Race.Bonuses.GetValueOrDefault(Rules.Name(a)), 1, Rules.ScoreCap(0))).ToArray();
        Character = new Character(life.Player, abilities, StartingGold(life.Player.Status))
        {
            Rank = SocialRank.AtBirth(life.Player),
        };
        // 族-14：出生時擲的隱藏計數（龍人的龍血濃度）。
        if (Race.BirthCounter is { } bc)
            Character.Counters[bc.Name] = Next(bc.Sides) + 1;
        BornTemperament(life.Player, options);
        // 族-8：出生就有種族特長。
        if (Race.Feat.Length > 0)
            Character.Feats.Add(Race.Feat);
        Character.Recompute(Age, AdultYears, _catalog);
        Character.Biography.Add($"0 歲：出生於{life.Player.SettlementName}，{life.Player.Race}，{BirthStatuses.Name(life.Player.Status)}出身。");
        _ruler = RulerId();
        _lastNewsWeek = World.CommittedWeeks;
        _openingTitle = heritage is null ? "新的一生" : "接續";
        _opening = life.Opening.Concat(new[]
        {
            "",
            "── 天賦 ──",
            string.Join("　", Enum.GetValues<Ability>().Select(a => $"{LifeText.Mark("屬性", Rules.Name(a))} {Character.Score(a)}（{Rules.Signed(Rules.Modifier(Character.Score(a)))}）")),
            $"{Race.Name}的種族特長：{LifeText.Mark("專長", Race.Feat)}；{AdultYears} 歲成年，一般能活到 {Race.Lifespan} 歲。",
        }).ToArray();
        // 生-12：開場接著挑特質（特質表是空的才直接開始）。
        DrawTraits(life.Player.SettlementId, options);
        Prompt = _traitDraft is not null ? TraitPrompt() : new LifePrompt(_openingTitle, _opening, new[] { new LifeChoice("開始這一生", null, null) });
    }

    public DemoObserverWorld World { get; }

    /// <summary>族-3：玩家的種族。</summary>
    public RaceProfile Race { get; }

    /// <summary>族-4：這個種族的成年年齡（人類 16）。</summary>
    public int AdultYears { get; }

    /// <summary>族-9：成年後一個時段的天數（人類半年）。</summary>
    public int PeriodLength => PeriodDays * Race.HalfYearsPerPeriod;

    /// <summary>族-4：相當於人類幾歲（事件的年齡條件、老化、老死看這個）。</summary>
    public int HumanAge => Race.HumanAge(Age);

    /// <summary>【TEMP】時-12：50 歲後每半年的老死機率＝（年齡－50）²÷這個數。原本 4000：活到 80 只有 0.7%；8000：中位約 70、活到 80 約 9%、90 約 0.3%。</summary>
    public const double TempOldAgeDivisor = 8000;
    public Character Character { get; }
    public LifePrompt Prompt { get; private set; }
    public bool Ended => !Character.Alive;
    public int Age => _days / DemoSettlementHistory.DaysPerYear;

    /// <summary>角色所在的世界年份（依角色的時間算；背景先推進的世界不影響顯示）。</summary>
    public int Year => DemoSettlementHistory.YearOfDay(checked(_birthWorldDay + _days));
    public int ChoicesMade { get; private set; }

    /// <summary>健康上限（含道具與專長的加成，參-1）。</summary>
    public int MaxHealth => Character.EffectiveMaxHealth(_catalog);

    /// <summary>
    /// 企劃書 時-10「背景先算」：玩家看畫面、做選擇的時候，世界可以先推進到下一次要推進到的那一天，這裡是那個天數（0＝現在不能先算）。
    /// 選人生重心時先算下一段（半年）；挑特質時先算到第一件童年事件；一件事是這一格（這一段）的最後一件、畫面上的選項都不會讀或改世界時，
    /// 先算到下一格童年事件（或成年）、下一段。所以先算與當場算的結果完全相同。
    /// </summary>
    /// <remarks>權-9：會下詔令、會看世界的選項（建國、屠龍、遷居、投身大事、做生意……，<see cref="TouchesWorld"/>），要在世界剛好推進到玩家這一刻時才選，那一件事就不先算。</remarks>
    public int PrepareTargetDays
    {
        get
        {
            if (Ended || _proceedPending || _fight is not null || _leaving || _arcLeaving)
                return 0;
            if (Age >= AdultYears)
            {
                if (_choosingFocus)
                    return _childhood.Count == 0 ? PeriodLength : 0;
                // 2026-12-28（使用者選「成年的事件也先算」）：這一段的最後一件事，選項都不碰世界、不在大事線上、不是一方之主、下一段不必重選人生重心。
                return _current is not null && _pending.Count == 0 && _arc is null && RealmTop is null && RuledSettlements.Count == 0
                    && !NeedFocus() && !_currentOptions.Any(TouchesWorld) ? PeriodLength : 0;
            }
            if (_pending.Count > 0 || _traitDraft is null && _current is null || _current is not null && _currentOptions.Any(TouchesWorld))
                return 0;
            var next = _childhood.Count > 0 ? _childhood.Peek().Age : AdultYears;
            return Math.Max(0, next * DemoSettlementHistory.DaysPerYear - _days);
        }
    }

    /// <summary>時-10：會讀或改世界的效果（選了要在世界剛好推進到這一刻時才發生），有這些效果的事件不先算。</summary>
    private static readonly HashSet<string> WorldEffects = new(StringComparer.Ordinal)
    {
        "投身", "遷居", "通緝", "赦免", "身分", "降為", "建國", "登基", "開拓", "宣戰", "求和", "白和平", "投降", "勝利議和", "提拔", "廢黜", "大赦", "屠龍", "國策",
        "起義", "安撫", "鎮壓", "民怨", "瘟疫爆發", "散播瘟疫", "遏止瘟疫", "發起聖戰", "加入騎士團", "離開騎士團", "違誓", "加入商會", "創立商會", "離開商會",
        "進貨", "出貨", "跑商", "失去貨物", "投資", "撤資", "放貸", "囤糧", "開分號", "抄家", "進宮", "密謀", "動手", "刺殺", "落網", "劫掠", "討伐海怪", "私掠許可",
        "招安", "船", "沉船", "學藝", "打造", "尋得傳說武具", "入教", "創教", "奪教", "叛教", "肅清當地邪教", "流浪商人", "交手", "收服", "叛逃", "贖罪", "昇神", "抽身",
        "守夜", "重建", "賑糧",
    };

    /// <summary>時-10：結果文字會看世界的代換字（目前的君主、當地的騎士團與商會、大事線）。</summary>
    private static readonly string[] WorldTexts = { "{君主}", "{統治者}", "{當地邪教}", "{騎士團}", "{商會}", "{大事", "{陣營}", "{對手}" };

    /// <summary>時-10：這個選項會讀或改世界（戰鬥、上面那些效果、會看世界的代換字）。</summary>
    private static bool TouchesWorld(LifeEventOption o)
        => o.Foe is not null || o.Success.Concat(o.Failure).Any(x => WorldEffects.Contains(x.Key))
            || WorldTexts.Any(t => o.SuccessText.Contains(t, StringComparison.Ordinal) || o.FailureText.Contains(t, StringComparison.Ordinal));

    /// <summary>
    /// 時-10（2026-12-28）：介面設成 true 時，<see cref="Choose"/> 只算這個選擇的結果就回來（<see cref="ProceedPending"/>），
    /// 接下來的時光（推進世界、下一件事）留給 <see cref="Continue"/>——介面在播擲骰動畫、玩家讀結果的時候在背景呼叫它。結果和一次算完完全相同。
    /// </summary>
    public bool DeferProceed { get; set; }

    private bool _proceedPending;

    /// <summary>時-10：選擇的結果算好了，接下來的時光還沒算（要呼叫 <see cref="Continue"/>）。</summary>
    public bool ProceedPending => _proceedPending;

    /// <summary>時-10：算接下來的時光，回傳過場的文字（平靜時光的總結、近況…），<see cref="Prompt"/> 換成下一個畫面。</summary>
    public IReadOnlyList<string> Continue()
    {
        if (!_proceedPending)
            return Array.Empty<string>();
        _proceedPending = false;
        var result = new List<string>();
        Proceed(result);
        return result;
    }

    /// <summary>時-10：現在可以在背景先推進世界（還沒推進到 <see cref="PrepareTargetDays"/>）。</summary>
    public bool CanPrepareWorld => PrepareTargetDays > _worldAheadDays;

    /// <summary>
    /// 先把世界推進到 <see cref="PrepareTargetDays"/>（介面在背景執行緒呼叫；呼叫期間不得同時呼叫 <see cref="Choose"/> 或讀取 <see cref="World"/>）。
    /// 只推進世界，不推進角色的年齡與身體。<paramref name="token"/> 取消時做完這一天就停（玩家選好了，剩下的當場算），已經推進的天數照樣算數。
    /// </summary>
    public void PrepareWorld(CancellationToken token = default, int limit = int.MaxValue)
    {
        var target = PrepareTargetDays;
        for (var done = 0; _worldAheadDays < target && done < limit && !token.IsCancellationRequested; done++)
        {
            World.AdvanceOneDay();
            _worldAheadDays++;
        }
    }

    public static LifeSession Start(NewLife life, NewLifeOptions options, LifeCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(life);
        ArgumentNullException.ThrowIfNull(options);
        var s = new LifeSession(life, options, catalog ?? LifeCatalog.Default);
        s.SetUpFamily(); // 人-1
        return s;
    }

    /// <summary>做出選擇；回傳這個選擇的結果文字，<see cref="Prompt"/> 換成下一個畫面。</summary>
    public IReadOnlyList<string> Choose(int index)
    {
        if (Ended)
            throw new InvalidOperationException("這一生已經結束了。");
        if (_proceedPending)
            throw new InvalidOperationException("上一個選擇之後的時光還沒算（先呼叫 Continue）。");
        if (index < 0 || index >= Prompt.Choices.Count)
            throw new ArgumentOutOfRangeException(nameof(index), $"請選 1～{Prompt.Choices.Count}。");
        ChoicesMade++;
        var result = new List<string>();
        var ranPeriod = false; // 選了人生重心：這一段已經過了，不留給 Continue（平靜時光的總結要寫在同一串文字裡）
        _split = false;
        OutcomeLines = 0;
        Rolls.Clear(); // 介-33
        // 生-12：挑特質；還沒挑滿就再挑一個。
        if (_traitDraft is not null)
        {
            PickTrait(index, result);
            if (_traitDraft is not null)
            {
                Prompt = TraitPrompt();
                Split(result);
                return result;
            }
        }
        if (_leaving)
        {
            ChooseLeave(index, result); // 組-4、組-5
            return result;
        }
        if (_arcLeaving)
        {
            ChooseArcLeave(index, result); // 線-6
            return result;
        }
        if (_choosingFocus && FocusChoices()[index].Name == Arcs.LeaveFocus)
        {
            // 線-6：選了「抽身而退」——先問怎麼抽身，再回到重心選單。
            _choosingFocus = false;
            _arcLeaving = true;
            Prompt = ArcLeavePrompt();
            return result;
        }
        if (_choosingFocus && FocusChoices()[index].Name == Orgs.LeaveFocus)
        {
            // 組-4：選了「脫離組織」——先問怎麼離開，再回到重心選單。
            _choosingFocus = false;
            _leaving = true;
            Prompt = LeavePrompt();
            return result;
        }
        if (_choosingFocus)
        {
            _choosingFocus = false;
            var previous = _focus;
            _focus = FocusChoices()[index].Name;
            _focusSinceDay = _days; // 時-5
            if (_focus == FamilyFocus && previous != FamilyFocus)
                _lastCourtDay = _days; // 承-20：開始找伴侶，從這天算起（照舊選同一個重心不重算）
            _wantFocusChange = false;
            Split(result); // 介-32：選了人生重心沒有「結果」，接著的這一段都是過場
            RunPeriod(result);
            ranPeriod = true;
        }
        else if (_fight is not null)
        {
            FightChoose(index, result);
        }
        else if (_current is { } e)
        {
            // 戰-3：遭遇裡的戰鬥另外打。
            if (_currentOptions[index].Foe is not null)
                StartFight(e, _currentOptions[index], _currentUses[index], result);
            else
                Resolve(e, _currentOptions[index], result, _currentUses[index]);
            _current = null;
            ArcMerit(result); // 線-4
            if (_arc is { Result.Length: > 0 } && ArcEnding(e) && _fight is null)
                CloseArc(result); // 線-7：結局事件選完，線就結束
        }
        CheckDeeds(result); // 業-4
        SyncOrgs(result); // 組-1：加入、離開組織
        Character.Counters["最多金幣"] = (int)Math.Min(int.MaxValue, Math.Max(Character.Counters.GetValueOrDefault("最多金幣"), Character.Gold)); // 業-5
        Split(result);
        if (_fight is not null && Character.Alive)
        {
            Prompt = FightPrompt();
            return result;
        }
        _fight = null;
        if (DeferProceed && !ranPeriod)
        {
            _proceedPending = true; // 時-10：接下來的時光留給 Continue
            return result;
        }
        Proceed(result);
        return result;
    }

    /// <summary>介-32：上一次選擇的結果有幾行（之後的是過場：平靜時光的總結、近況…）。</summary>
    public int OutcomeLines { get; private set; }

    /// <summary>判-2、介-33：這次選擇擲了哪些骰（給擲骰動畫；每次選擇前清空）。</summary>
    public List<DiceRoll> Rolls { get; } = new();

    /// <summary>判-10：這次製作的大成功（＋1）、大失敗（－1）。</summary>
    private int _forgeCritical;

    /// <summary>介-32：結果算完、過場還沒開始的那一刻（介面在這裡記下變化，結果與過場的標籤分開列）。</summary>
    public Action? OnResolved { get; set; }

    private bool _split;

    private void Split(List<string> result)
    {
        if (_split)
            return;
        _split = true;
        OutcomeLines = result.Count;
        OnResolved?.Invoke();
    }

    private void Proceed(List<string>? result = null)
    {
        result ??= new List<string>();
        while (true)
        {
            if (!Character.Alive)
            {
                FlushQuiet(result);
                Prompt = DeathPrompt();
                return;
            }
            // 組-7：這一段中途加入了組織、住進去了——排好的家鄉事件就不會遇到了。
            // 態-25（2026-12-30）：這一段中途身分變了（被趕出領地成了流民）——排好的、寫給原本身分的事件就不會遇到了。
            while (_pending.Count > 0 && (AwayFromHome(_pending.Peek()) || RankChangedSince(_pending.Peek()) || FugitiveLord(_pending.Peek()) || AwayLord(_pending.Peek())))
                _pending.Dequeue();
            if (_pending.Count > 0)
            {
                FlushQuiet(result);
                Present(_pending.Dequeue());
                return;
            }
            if (_childhood.Count > 0)
            {
                var (age, stage) = _childhood.Dequeue();
                AdvanceTo(age);
                LivePeople(_news); // 人-5：童年也聽得到家裡的事
                QueueEvents(stage, 1);
                continue;
            }
            if (Age < AdultYears)
            {
                AdvanceTo(AdultYears);
                Character.Biography.Add($"{Age} 歲：成年。");
                ComeOfAge(result); // 組-12
                continue;
            }
            // 時-5：人生重心選了就沿用；第一次、想換、不能選了、或每 5 年提醒一次，才請玩家選。
            if (NeedFocus())
            {
                FlushQuiet(result);
                _choosingFocus = true;
                Prompt = FocusPrompt();
                return;
            }
            RunPeriod(result); // 時-21：沿用的人生重心，這一段自動帶過
        }
    }

    /// <summary>時-5：要不要請玩家選人生重心。</summary>
    private bool NeedFocus()
        => _focus is null || _wantFocusChange || AvailableFocuses().All(f => f.Name != _focus)
            || _days - _focusSinceDay >= TempFocusReminderYears * DemoSettlementHistory.DaysPerYear;

    /// <summary>【TEMP】時-5：每幾年提醒一次要不要換人生重心；時-21：每段一般事件 0、1、2 個的機率（百分比）。</summary>
    public const int TempFocusReminderYears = 5, TempNoEventPercent = 30, TempOneEventPercent = 45;

    /// <summary>介-22：玩家按了「換人生重心」——這一段照常，下一段開始時重選。</summary>
    public void RequestFocusChange()
    {
        if (!Ended && Age >= AdultYears)
            _wantFocusChange = true;
    }

    /// <summary>介-22：已經按了「換人生重心」，還沒到重選的時候。</summary>
    public bool FocusChangeRequested => _wantFocusChange && !_choosingFocus;

    /// <summary>時-21：把自動帶過的平靜時光合成一句（例：「這 2 年你專心營生。收入……」）。</summary>
    private void FlushQuiet(List<string> result)
    {
        if (_quietPeriods == 0)
            return;
        var focus = _catalog.Focuses.FirstOrDefault(f => f.Name == _focus);
        var days = _quietPeriods * PeriodLength;
        var span = _quietPeriods == 1 ? $"這{Race.PeriodName}" : SpanText(days);
        var wages = _quietWages > 0 ? $"（其中雇人的工錢 {_quietWages}）" : "";
        result.Insert(Math.Min(_quietAt, result.Count), $"{span}你{(focus?.Name == Arcs.Focus ? ArcDescription : null) ?? focus?.Description ?? "過日子"}。收入 {_quietIncome} 金幣，開銷 {_quietCost} 金幣{wages}。");
        _quietPeriods = _quietIncome = _quietCost = _quietWages = 0;
    }

    /// <summary>時-21：一段時間的說法（滿一年寫「這一年」，多半年寫「年半」，不寫小數）。</summary>
    internal static string SpanText(int days)
    {
        var halves = (int)Math.Round(days * 2.0 / DemoSettlementHistory.DaysPerYear);
        var (years, half) = (halves / 2, halves % 2 == 1);
        return years == 0 ? "這半年" : (years == 1 ? "這一年" : $"這 {years} 年") + (half ? "半" : "");
    }

    // ── 時間 ──

    private void AdvanceTo(int age) => AdvanceDays(age * DemoSettlementHistory.DaysPerYear - _days);

    /// <summary>【TEMP】時-12：40 歲起每幾年健康上限 −1（態-2：上限改成約 30 之後，照比例三年一次）。</summary>
    public const int TempAgingHealthYears = 3;

    /// <summary>【TEMP】態-17：通緝告示貼了幾年（人類年，照種族換算）沒再犯，就沒人記得了。</summary>
    public const int TempWantedFadeYears = 15;

    /// <summary>
    /// 【TEMP】判-7：人類 50 歲起力量、敏捷、體質每五年 −1；60 歲起智力、感知、魅力每十五年 −1。時-12：40 歲起每三年健康上限 −1。
    /// 族-4：其他種族看相當的人類年齡，每多過一個「人類年」才算一次。
    /// </summary>
    private void AgeAbilities()
    {
        for (var h = _agedHumanYears + 1; h <= HumanAge; h++)
        {
            if (h >= 50 && h % 5 == 0)
            {
                Character.Aging[(int)Ability.Strength]++;
                Character.Aging[(int)Ability.Dexterity]++;
                Character.Aging[(int)Ability.Constitution]++;
            }
            if (h >= 60 && h % 15 == 0)
            {
                Character.Aging[(int)Ability.Intelligence]++;
                Character.Aging[(int)Ability.Wisdom]++;
                Character.Aging[(int)Ability.Charisma]++;
            }
            if (h >= 40 && (h - 40) % TempAgingHealthYears == 0)
            {
                Character.MaxHealth = Math.Max(3, Character.MaxHealth - 1);
                Character.Health = Math.Min(Character.Health, MaxHealth);
            }
        }
        _agedHumanYears = Math.Max(_agedHumanYears, HumanAge);
        Character.Recompute(Age, AdultYears, _catalog);
    }

    private void AdvanceDays(int days)
    {
        for (var d = 0; d < days; d++)
        {
            // 時-10：背景已先推進的天數不再推進世界，只推進角色。
            if (_worldAheadDays > 0)
                _worldAheadDays--;
            else if (!FrozenWorld)
                World.AdvanceOneDay();
            _days++;
            // 判-7、時-12：每滿一年依年齡重算屬性（成長、衰老）與健康上限。
            if (_days % DemoSettlementHistory.DaysPerYear == 0)
                AgeAbilities();
            // 時-17：童年每過半年自然恢復健康（成年後在每段收支之後算，挨餓、打仗時不恢復）。
            if (_days % PeriodDays == 0 && Character.Health > 0 && _days < AdultYears * DemoSettlementHistory.DaysPerYear)
                Character.Health = Math.Min(MaxHealth, Character.Health + TempHealPerHalfYear);
            // 參-9：持有「每年回復」的道具或專長，每滿一年回復健康。
            if (_days % DemoSettlementHistory.DaysPerYear == 0 && Character.Health > 0
                && Character.GearBonus("每年回復", _catalog) is var regen and > 0)
                Character.Health = Math.Min(MaxHealth, Character.Health + regen);
        }
        UpdateWorldFlags();
    }

    /// <summary>態-18：所在地成了遺跡，流落到最近的有人聚落。</summary>
    private void Flee()
    {
        int? Find(string where) => Places.Destination(World, Here, Character.Birth.SettlementId, Character.Birth.Race, where, Next);
        if ((Find("鄰近") ?? Find("城市") ?? Find("遠方")) is { } refuge)
            MoveTo(refuge, "流離失所");
    }

    /// <summary>時-7：世界事件找上玩家（統治者更替、家鄉成廢墟）。</summary>
    /// <summary>態-17：告示貼了太久沒再犯，就沒人記得了（年數照種族壽命換算）。</summary>
    private void ForgetOldWanted()
    {
        for (var i = Character.Wanted.Count - 1; i >= 0; i--)
        {
            var w = Character.Wanted[i];
            if (w.Year == 0)
                Character.Wanted[i] = w with { Year = Year };
            else if (Year - w.Year >= Race.Years(TempWantedFadeYears))
            {
                Character.Wanted.RemoveAt(i);
                Character.Flags.Add("通緝令作廢");
                Character.Biography.Add($"{Age} 歲：多年過去，{Places.NameOf(World, w.Realm)}已經沒有人記得通緝你的告示了。");
            }
        }
    }

    internal void ForgetOldWantedForTest() => ForgetOldWanted();

    private void UpdateWorldFlags()
    {
        RollPursuit(); // 組-6：叛逃後的追兵
        // 參-11：自動試玩凍結世界時，改由試玩器隨機丟世界記號，讓世界事件也跑得到。
        if (FrozenWorld)
        {
            foreach (var flag in ExtraWorldFlags?.Invoke() ?? Array.Empty<string>())
                _worldFlags.Add(flag);
            if (_worldFlags.Contains("家鄉成遺跡")) // 態-18：試玩器丟下的「家鄉成遺跡」也要真的流落到別處
                Flee();
            NoteSituations(); // 時-22
            return;
        }
        CheckFounding();
        CheckWar();
        TrackWar();
        // 態-18：所在地成了遺跡——記下世界記號，流落到最近的有人聚落。
        if (!Places.Living(World, Here))
        {
            _worldFlags.Add("家鄉成遺跡");
            Flee();
        }
        var ruler = RulerId();
        if (_ruler != 0 && ruler != 0 && ruler != _ruler)
            _worldFlags.Add("統治者更替");
        _ruler = ruler;
        // 態-17：改朝換代，舊的通緝令作廢。
        foreach (var w in Character.Wanted.Where(w => Places.RulerOf(World, w.Realm) != w.Ruler).ToList())
        {
            Character.Wanted.Remove(w);
            Character.Flags.Add("通緝令作廢");
            Character.Biography.Add($"{Age} 歲：{Places.NameOf(World, w.Realm)}改朝換代，通緝你的命令作廢了。");
        }
        ForgetOldWanted();
        CollectWorldNews();
        // 怪-20：所在地附近有龍巢。
        if (NearestLair() is not null)
            _worldFlags.Add("附近有龍巢");
        NoteSituations(); // 時-22
    }

    /// <summary>怪-18、怪-20：所在地附近（<see cref="TempNearbyCells"/> 格內）最近的龍巢（沒有＝null）。
    /// 2026-12-13 平衡：原本 12 格，會動的世界裡成年後 84% 的時間都「附近有龍巢」。</summary>
    /// 龍巢照玩家所在的那一週算（世界先算好下一段時，不能看到未來的龍巢——時-10）。
    private DemoDragonLair? NearestLair(int range = TempNearbyCells)
    {
        if (World.Sites.Settlements.FirstOrDefault(s => s.Id == Here) is not { } site)
            return null;
        var week = WorldDay / 7;
        var lairs = new List<DemoDragonLair>();
        DemoDragons.Collect(World.SettlementEvents().Where(e => e.Week <= week && DemoDragons.IsDragonEvent(e.Kind)), World.Map, lairs);
        return DemoDragons.NearestLair(lairs, new DemoCellRef(site.Column, site.Row), range);
    }

    /// <summary>【TEMP】時-15：「附近」＝與家鄉的格距（取橫縱較大者）在幾格內。</summary>
    public const int TempNearbyCells = 6;

    /// <summary>
    /// 時-15：世界事件對應到玩家的世界記號。範圍：家鄉＝出生聚落；國度＝同一個國度；附近＝家鄉 <see cref="TempNearbyCells"/> 格內；天下＝任何地方。
    /// </summary>
    private static readonly (DemoSettlementEventKind Kind, string Scope, string Flag)[] WorldNewsMap =
    {
        (DemoSettlementEventKind.WarDeclared, "國度", "國度開戰"),
        (DemoSettlementEventKind.ConquestBattle, "國度", "國度開戰"),
        (DemoSettlementEventKind.Conquered, "家鄉", "家鄉被征服"),
        (DemoSettlementEventKind.Occupied, "家鄉", "家鄉被征服"),
        (DemoSettlementEventKind.WarEnded, "國度", "戰爭結束"),
        (DemoSettlementEventKind.CivilWar, "國度", "內戰"),
        (DemoSettlementEventKind.SecessionArmed, "國度", "內戰"),
        (DemoSettlementEventKind.Usurped, "國度", "篡位"),
        (DemoSettlementEventKind.FactionJoined, "家鄉", "家鄉加入叛黨"), // 怨-5
        (DemoSettlementEventKind.Independence, "家鄉", "家鄉獨立"),
        (DemoSettlementEventKind.SecessionFailed, "家鄉", "叛亂失敗"),
        (DemoSettlementEventKind.MonsterRaid, "附近", "魔物來襲"),
        (DemoSettlementEventKind.MonsterSwarm, "附近", "魔物來襲"),
        (DemoSettlementEventKind.DemonOccupied, "附近", "魔物來襲"),
        (DemoSettlementEventKind.DungeonAppeared, "附近", "附近出現地城"),
        (DemoSettlementEventKind.DungeonAwakened, "附近", "附近出現地城"),
        (DemoSettlementEventKind.Earthquake, "附近", "天災"),
        (DemoSettlementEventKind.Flood, "附近", "天災"),
        (DemoSettlementEventKind.Tornado, "附近", "天災"),
        (DemoSettlementEventKind.Meteorite, "附近", "天災"),
        (DemoSettlementEventKind.Wildfire, "附近", "天災"),
        (DemoSettlementEventKind.Hunger, "家鄉", "家鄉饑荒"),
        (DemoSettlementEventKind.FaithFounded, "家鄉", "信仰變動"),
        (DemoSettlementEventKind.FaithConverted, "家鄉", "信仰變動"),
        (DemoSettlementEventKind.FaithSchism, "家鄉", "信仰變動"),
        (DemoSettlementEventKind.DemonRealmRose, "天下", "魔王崛起"),
        (DemoSettlementEventKind.EmpireProclaimed, "天下", "帝國建立"),
        (DemoSettlementEventKind.KnowledgeLearned, "家鄉", "新知識"),
        (DemoSettlementEventKind.BuildingCompleted, "家鄉", "新建築"),
        (DemoSettlementEventKind.DragonRaid, "附近", "龍患"), // 怪-20
        (DemoSettlementEventKind.DragonOccupied, "附近", "龍患"), // 2026-12-13：龍患的事件寫的是龍就在附近
        (DemoSettlementEventKind.DragonSlain, "天下", "屠龍"),
    };

    /// <summary>時-15：會變成世界記號的世界事件種類（測試用）。</summary>
    internal static IEnumerable<DemoSettlementEventKind> WorldNewsKinds => WorldNewsMap.Select(m => m.Kind).Distinct();

    /// <summary>時-15：可用的世界記號（給事件撰寫者與驗證器用）。</summary>
    public static IReadOnlyCollection<string> WorldFlags { get; } =
        WorldNewsMap.Select(m => m.Flag).Append("附近有龍巢").Append("統治者更替").Append("家鄉成遺跡").Append("建城成功").Append("建城失敗").Append("出兵未成").Append("親友出事").Append("追兵").Distinct().ToArray(); // 人-19

    private void CollectWorldNews()
    {
        // 時-15（2026-12-27 遊玩反饋第 25、27 條）：還沒排過事件的世界記號會留到下一次排事件，它的消息也要跟著留下
        // （以前每段清空，童年攢下的記號到成年才排時 {世界事件} 是空的：「魔物來了：。」）。
        foreach (var flag in _worldNews.Keys.Where(f => !_worldFlags.Contains(f)).ToList())
            _worldNews.Remove(flag);
        _warNear = false; // 時-22：這一段有沒有戰火逼近、附近有沒有在打仗
        _warAround = false;
        var home = Here; // 態-18：「家鄉」範圍看所在地
        var liege = World.Realms().Liege;
        int Top(int id)
        {
            for (var guard = 0; guard < 64 && liege.TryGetValue(id, out var up); guard++)
                id = up;
            return id;
        }
        var homeTop = Top(home);
        var homeSite = World.Sites.Settlements.FirstOrDefault(s => s.Id == home);
        var sites = World.Sites.Settlements.ToDictionary(s => s.Id);
        foreach (var week in World.WeekReports().Where(w => w.Week > _lastNewsWeek))
        {
            foreach (var e in week.Events)
            {
                if (!_warNear && IsWarNearKind(e.Kind))
                {
                    // 時-22：戰火逼近（強烈）看 TempWarCloseCells 格內，附近在打仗（輕微）看 TempNearbyCells 格內。
                    var away = e.SettlementId == home ? 0
                        : homeSite is not null && sites.TryGetValue(e.SettlementId, out var fought)
                            ? Math.Max(Math.Abs(fought.Column - homeSite.Column), Math.Abs(fought.Row - homeSite.Row)) : int.MaxValue;
                    if (away <= TempWarCloseCells)
                        _warNear = true;
                    else if (away <= TempNearbyCells)
                        _warAround = true;
                }
                foreach (var (kind, scope, flag) in WorldNewsMap)
                {
                    if (e.Kind != kind || _worldNews.ContainsKey(flag))
                        continue;
                    var near = homeSite is not null && sites.TryGetValue(e.SettlementId, out var at)
                        && Math.Max(Math.Abs(at.Column - homeSite.Column), Math.Abs(at.Row - homeSite.Row)) <= TempNearbyCells;
                    var hit = scope switch
                    {
                        "家鄉" => e.SettlementId == home,
                        "國度" => e.SettlementId == home || Top(e.SettlementId) == homeTop,
                        "附近" => e.SettlementId == home || near,
                        _ => true,
                    };
                    if (hit)
                    {
                        _worldNews[flag] = e;
                        _recentNews[flag] = e;
                        _worldFlags.Add(flag);
                    }
                }
            }
            _lastNewsWeek = Math.Max(_lastNewsWeek, week.Week);
        }
    }

    private long RulerId() => Places.RulerOf(World, Places.RealmOf(World, Here));

    /// <summary>所在國度統治者的名字（文字代換 {君主}；沒有統治者＝「領主」）。</summary>
    private string RulerName()
    {
        var realm = Places.RealmOf(World, Here);
        return World.RepresentativesOf(realm).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id).FirstOrDefault() is { } leader
            ? LifeText.Mark("人物", leader.Name)
            : "領主";
    }

    /// <summary>態-18：目前所在的聚落。</summary>
    public int Here => Character.Residence != 0 ? Character.Residence : Character.Birth.SettlementId;

    /// <summary>態-18：目前所在聚落的名字。</summary>
    public string HereName => Places.NameOf(World, Here);

    /// <summary>態-17：在目前所在的國度被通緝。</summary>
    public bool WantedHere
    {
        get
        {
            var realm = Places.RealmOf(World, Here);
            return Character.Wanted.Any(w => w.Realm == realm && Places.RulerOf(World, realm) == w.Ruler);
        }
    }

    private void MoveTo(int settlement, string why)
    {
        Character.Residence = settlement;
        Tally("遷居"); // 業-5
        Character.Flags.Add("剛遷居"); // 時-27b：`近事:剛遷居`＝搬來的頭幾年
        NoteMark("剛遷居");
        _ruler = RulerId(); // 換了國度不算統治者更替
        Character.Biography.Add($"{Age} 歲：{why}，到了{Places.NameOf(World, settlement)}。");
    }

    /// <summary>時-5、時-12、時-13：過完半年——世界推進、收支、壽命，再觸發這一段的事件。</summary>
    private void RunPeriod(List<string> result)
    {
        var focus = _catalog.Focuses.First(f => f.Name == _focus);
        AdvanceDays(PeriodLength);
        var income = focus.IncomeMax > focus.IncomeMin ? focus.IncomeMin + Next(focus.IncomeMax - focus.IncomeMin + 1) : focus.IncomeMin;
        // 態-17【TEMP】：被通緝的人不能安心營生，收入減半。
        if (WantedHere)
            income /= 2;
        income += SocialRank.Stipend(Character.Rank);
        // 態-16【TEMP】：奴隸商人手上的奴隸存貨，每 5 個每半年多賺 1 金幣。
        if (Character.Rank == "奴隸商人")
            income += Math.Max(0, Character.Counters.GetValueOrDefault("奴隸存貨")) / 5;
        var cost = SocialRank.LivingCost(Character.Rank);
        _marketOpen = false; // 市-1：過了一段，市集收攤
        // 族-11：被排斥的外族處處被多收錢（奴隸沒有開銷）。
        if (cost > 0 && Treated == "排斥")
            cost += Treatment.TempShunnedExtraCost;
        // 族-9：一段比半年長時，收支照半年的倍數算。
        // 權-11：在位時，賦稅國策改變收入（【TEMP】苛徵 ×1.5、輕徭 ×0.7）。
        if (RealmTop is { } taxed)
            income = World.PolicyOf(taxed, DemoPolicies.Tax) switch { "苛徵" => income * 3 / 2, "輕徭" => income * 7 / 10, _ => income };
        income *= Race.HalfYearsPerPeriod;
        cost *= Race.HalfYearsPerPeriod;
        Character.Gold += income;
        Tally("收入", income); // 業-5
        var wages = PayHirelings(result); // 市-5：雇來的人的工錢
        // 時-21：收支先記著，到事件或下一個畫面時合成一句。
        if (_quietPeriods == 0)
            _quietAt = result.Count;
        _quietPeriods++;
        _quietIncome += income;
        _quietCost += cost + wages;
        _quietWages += wages;
        var starving = Character.Gold < cost;
        if (starving)
        {
            Character.Gold = 0;
            result.Add("生活拮据，你常常餓著肚子，傷病也好得慢。");
        }
        else
        {
            Character.Gold -= cost;
        }
        Recover(focus.Name == "休養生息", starving, result); // 時-17、態-22
        // 態-20：安分過日子（做本行、侍奉神殿、幹活）慢慢往守序，但只到「守序」的門口附近。
        if ((focus.Name is "營生工作" or "虔信修行" or "做苦工") && Character.Order < TempSteadyOrderCap)
            Temperament.Add(Character, "秩序", 1);
        // 時-13、族-4：老死看相當的人類年齡。
        if (HumanAge >= 50 && Character.Alive && !Ageless)
        {
            var p = (HumanAge - 50) * (HumanAge - 50) / TempOldAgeDivisor;
            if (Character.Bloodline == "吸血鬼")
                p /= Bloodlines.TempTurnedAgingDivisor; // 血-2：被咬的吸血鬼老得慢
            if (Roll(p))
            {
                Die("年老");
                return;
            }
        }
        LivePeople(result); // 人-5
        GrowCult(result); // 教-4：信徒自己拉人入教
        GuildIncome(result); // 會-3：公會首領的收入
        BloodTick(result); // 血-3、血-4
        SeaTick(); // 海-4：海盜跑船
        PlagueTick(result); // 疫-3、疫-4
        KnightTick(result); // 團-1、團-2、團-4
        TradeTick(result); // 商-3、商-4、商-7
        CourtTick(result); // 謀-2、謀-4
        CraftTick(); // 匠-2
        NoteLeave(result); // 組-7：告假回家
        CheckArc(result); // 線-5：大事結束了沒有
        var roll = Next(100); // 時-21：有平靜的時候
        QueueEvents("成年", roll < TempNoEventPercent ? 0 : roll < TempNoEventPercent + TempOneEventPercent ? 1 : EventsPerPeriod);
    }

    // ── 事件 ──

    /// <summary>怪-12：抽怪遭遇展開後的編號「原編號·怪物」屬於哪一池（不是展開的＝自己）。</summary>
    private static string PoolOf(string id) => id.IndexOf('·', StringComparison.Ordinal) is var i and > 0 ? id[..i] : id;

    /// <summary>時-24：同一件事的另一個版本（編號＝原編號·2、·3…）。</summary>
    internal static bool IsVersion(string id)
        => id.IndexOf('·', StringComparison.Ordinal) is var i and > 0 && i + 1 < id.Length && id[(i + 1)..].All(char.IsAsciiDigit);

    /// <summary>
    /// 時-24：同一件事有好幾個版本時，這一段只留一個——最久沒出現的（沒出現過的優先，照這一生的機緣排），讓各版本輪著出現、頻率和只有一個版本時一樣。
    /// </summary>
    private List<LifeEvent> OneVersionEach(List<LifeEvent> events)
    {
        if (!events.Any(e => IsVersion(e.Id)))
            return events;
        var keep = events.Where(e => !_catalog.VersionPools.Contains(PoolOf(e.Id)))
            .Concat(events.Where(e => _catalog.VersionPools.Contains(PoolOf(e.Id))).GroupBy(e => PoolOf(e.Id))
                .Select(g => g.OrderBy(e => ForWho(e) ? 0 : 1) // 時-24（2026-12-27 遊玩反饋第 24 條）：有寫給你這種人的版本就先用它
                    .ThenBy(e => e.Focus is { Length: > 0 } f && f == _focus ? 0 : 1) // 時-24（2026-12-30）：有寫給你現在人生重心的版本也先用它
                    .ThenBy(e => _lastSeenDay.TryGetValue(VersionKey(e.Id), out var day) ? day : int.MinValue)
                    .ThenBy(e => FateRoll("版本順序:" + e.Id)).ThenBy(e => e.Id, StringComparer.Ordinal).First())) // 時-24（2026-12-30）：都還沒出現過時照這一生的機緣排，不照編號（一件事一生最多兩次，照編號的話第三個版本永遠輪不到）
            .ToHashSet();
        return events.Where(keep.Contains).ToList();
    }

    /// <summary>時-24：記每個版本自己上次出現的日子用的鍵（原版的編號同時是整件事的鍵，所以另外記）。</summary>
    private static string VersionKey(string id) => "版本:" + id;

    /// <summary>怪-12：魔物池展開的事件（一種怪物一個，不是同一件事的版本）。</summary>
    internal static bool MonsterPooled(string id) => PoolOf(id) != id && !IsVersion(id);

    private void QueueEvents(string stage, int count)
    {
        if (stage == "成年")
            OnWorldFlags?.Invoke(_worldFlags); // 參-11：會動的世界裡，每段實際出現的世界記號
        // 時-22：這一段的時局先算好（排事件時條件、休息天數、平淡事件的名額都看它）。
        _situationNow = null;
        _situationNow = Situations();
        if (stage == "成年")
        {
            OnSituation?.Invoke(SituationLevel, _situationNow.Keys.ToList());
            OnUnrest?.Invoke(UnrestScope()); // 怨-6
        }
        var possible = _catalog.Events.Where(e => LifeCatalog.StageCovers(e.Stage, stage) && SlaveMaySee(e, stage) && FocusAdmits(e.Focus) // 組-3
            && (ArcEvent(e) ? _arc is not null && !_arc.Seen.Contains(e.Id) // 線-3：同一條線裡只出現一次，下一條線可以再遇到
                : !OnceUsedUp(e)
                    && TimesLeft(e) // 時-14：一生最多幾次（推進路線的不算）
                    && !(_lastSeenDay.TryGetValue(PoolOf(e.Id), out var seen) // 怪-12：同一池的抽怪遭遇共用冷卻
                        && _days - seen < (e.Conditions.Any(c => c.Key == "世界") ? TempWorldCooldownDays : TempRepeatCooldownDays) * Race.HalfYearsPerPeriod)
                    && !TooSoonAgain(e) && !TooLateAgain(e))
            && e.Conditions.All(Holds) && CounterpartFits(e) && !Deterred(e) && !AwayFromHome(e) && !FugitiveLord(e) && !AwayLord(e)).ToList(); // 組-7；人-6a；態-26；態-27
        possible = OneVersionEach(possible); // 時-24
        if (stage == "成年" && _arc is not null && possible.Where(ArcEvent).ToList() is { Count: > 0 } arcEvents)
        {
            // 線-3、線-7：在線上時每段先排一件線上的事件（有結果時先排結局事件）。
            var endings = arcEvents.Where(ArcEnding).ToList();
            var arcPick = Weighted(endings.Count > 0 ? endings : arcEvents);
            _pending.Enqueue(arcPick);
            possible.RemoveAll(ArcEvent);
        }
        else if (_arc is not null)
        {
            possible.RemoveAll(ArcEvent);
        }
        var candidates = possible.Where(e => Fated(e) || Boost(e) > 1).ToList(); // 時-20：人生的機緣；晉-2：重心加權的事件不受影響
        // 世界事件優先（時-7、時-15），每段最多 TempWorldEventsPerPeriod 個；其餘依權重抽，不重複。
        // 怪-12：世界記號帶出的抽怪遭遇（附近有地城、魔物、龍巢）不搶世界事件的優先。
        // 疫-2：此地或附近在鬧瘟疫（寫回世界的局勢）也和世界事件一樣優先。
        var worldEvents = candidates.Where(e => WorldDriven(e) && !MonsterPooled(e.Id) && !Resting(e)).ToList();
        // 時-15（2026-12-27 遊玩反饋第 24 條：「部分事件幾乎每次都會遇到」）：每段最多一件，先挑跟你有關的（身分、職業、重心、
        // 種族、組織、天賦，或就發生在你家門口的事）；誰都一樣的世界消息只有一部分機會佔這個名額。
        var mine = worldEvents.Where(WorldRelevant).ToList();
        if (mine.Count == 0 && Next(100) >= TempGenericWorldPercent)
            worldEvents.Clear();
        else if (mine.Count > 0)
            worldEvents = mine;
        var background = new List<LifeEvent>();
        for (var i = 0; i < TempWorldEventsPerPeriod && worldEvents.Count > 0; i++)
        {
            // 局-2：世界記號、瘟疫帶出的事件先排；時局事件補剩下的名額（不搶走只在這一段才有的世界大事）。
            var news = worldEvents.Where(e => !SituationOnly(e)).ToList();
            // 局-2：輕微（遠方）的時局事件只有一部分機會佔優先名額，沒佔到就和平淡事件一起照權重抽。
            if (news.Count == 0 && worldEvents.Any(e => SituationLevelOf(e) < 2) && Next(100) >= TempMildSituationPercent)
            {
                background.AddRange(worldEvents.Where(e => SituationLevelOf(e) < 2));
                worldEvents.RemoveAll(e => SituationLevelOf(e) < 2);
                if (worldEvents.Count == 0)
                    break;
            }
            var pick = Weighted(news.Count > 0 ? news : worldEvents);
            worldEvents.Remove(pick);
            _pending.Enqueue(pick);
            // 時-15：同一種世界局勢這一段只帶出一個事件（鬧瘟疫也算一種）。
            var flags = pick.Conditions.Where(c => c.Key == "世界").Select(c => c.Value).ToHashSet(StringComparer.Ordinal);
            var plague = PlagueDriven(pick);
            worldEvents.RemoveAll(e => e.Conditions.Any(c => c.Key == "世界" && flags.Contains(c.Value)) || plague && PlagueDriven(e));
        }
        var rest = candidates.Where(e => !WorldDriven(e) || MonsterPooled(e.Id)).ToList();
        rest.AddRange(background);
        // 時-20：排不滿就讓這輩子遇不到的事件補上（節奏不變）。
        if (rest.Count < count)
            rest.AddRange(possible.Where(e => !Fated(e) && (!WorldDriven(e) || MonsterPooled(e.Id))));
        // 時-18：路線事件（權重 50 以上）條件一成立，就高機率先排進這一段。
        var routes = rest.Where(e => e.Weight >= RouteWeight).ToList();
        // 時-21：平靜的一段（0 個一般事件）路線事件照樣排得進來。
        if ((count > 0 || stage == "成年") && routes.Count > 0 && Next(100) < TempRoutePercent)
        {
            var pick = Weighted(routes);
            rest.Remove(pick);
            _pending.Enqueue(pick);
            count = Math.Max(0, count - 1);
        }
        // 時-25（2026-12-27 遊玩反饋第 25 條）：進行中的故事線（最近剛開始的事接下來的發展）先排一件。
        if (stage == "成年" && Next(100) < TempThreadPercent && rest.Where(e => Thread(e) && !_pending.Contains(e)).ToList() is { Count: > 0 } threads)
        {
            var pick = Weighted(threads);
            rest.Remove(pick);
            _pending.Enqueue(pick);
            count = Math.Max(0, count - 1);
        }
        // 權-10（2027-01-02 讀完整人生：在位五十年，只遇到一件國事）：在位時大約每年先排一件國事。
        if (stage == "成年" && RealmTop is not null && Next(100) < Math.Min(100, TempCourtPercent * Race.HalfYearsPerPeriod)
            && rest.Where(e => StateAffair(e) && !_pending.Contains(e)).ToList() is { Count: > 0 } affairs)
        {
            var pick = Weighted(affairs);
            rest.Remove(pick);
            _pending.Enqueue(pick);
            count = Math.Max(0, count - 1);
        }
        // 晉-3、時-26：每段有機會先排一個現在這個人生重心的事件（佔一個名額）。
        if (stage == "成年" && (FocusChance(possible) ?? MatchDue(possible)) is { } chance) // 承-20：保底說親
        {
            rest.Remove(chance);
            _pending.Enqueue(chance);
            count = Math.Max(0, count - 1);
        }
        // 時-22：時局裡平淡事件變少（路線事件已經排過，不受影響）；局-2：輕微的時局沒佔到優先名額的這一段照平常過。
        if (stage == "成年" && !(background.Count > 0 && SituationLevel < 2))
            count = ThinOut(count);
        // 線-3：在線上時，其他事件的名額各留一半。
        if (stage == "成年" && _arc is not null)
            count = Enumerable.Range(0, count).Count(_ => Next(100) < Arcs.TempOtherEventPercent);
        for (var i = 0; i < count && rest.Count > 0; i++)
        {
            var pick = Weighted(rest);
            rest.Remove(pick);
            _pending.Enqueue(pick);
        }
        _worldFlags.Clear();
        _situationNow = null;
    }

    /// <summary>疫-2：此地或附近在鬧瘟疫才有的事件（瘟疫寫回世界，是一種世界局勢）。</summary>
    private static bool PlagueDriven(LifeEvent e) => e.Conditions.Any(c => c.Key == "瘟疫" && c.Value != "無");

    /// <summary>時-15、疫-2：世界局勢帶出的事件（世界記號，或此地、附近在鬧瘟疫），每段優先排進來。</summary>
    private static bool WorldDriven(LifeEvent e) => e.Conditions.Any(c => c.Key == "世界") || PlagueDriven(e) || SituationDriven(e); // 時-22

    /// <summary>【TEMP】時-20：每個人生裡，一個事件「這輩子遇不到」的機率（百分比）。</summary>
    public const int TempFateClosedPercent = 40;

    /// <summary>時-20：人生的機緣——這個事件這輩子有沒有機會遇到（照名字與出生日算，存檔讀檔不變）。故事鏈的後續、具名人物、宿敵的後續、路線事件不受影響。</summary>
    internal bool Fated(LifeEvent e)
    {
        if (ArcEvent(e))
            return true; // 線-3：線上的事件一定遇得到
        if (e.Weight >= RouteWeight && e.Conditions.All(c => c.Key != "世界")
            || e.Conditions.Any(c => c.Key is "標記" or "往事" or "多年往事" or "近事" or "人物" or "特質" || c.Op == "=" && c.Key is "種族" or "出身" || c.Key is "後宮" or "手足" or "偷情" or "邪教身分" or "邪神" or "邪神暗"
                || c.Key is "邪教" or "血脈" or "船" or "私掠" or "瘟疫" or "騎士團" or "商會" or "貨物" or "宮廷" or "陰謀" or "匠人" && c.Value != "無" || c.Key is "血脈名" or "船級" or "誓言" or "騎士團階級" or "商會階級" or "行情" or "匠人階級" || c.Key == "宿敵" && c.Value is "歸來" or "背叛" || c.Key == "通緝" && c.Op == "=" && c.Value != "無" || c is { Key: "在位", Op: "=", Value: "是" }))
            return true; // 時-28：寫給你這個種族、這種出身的事一定有機會遇到；世界事件權重高是為了優先，不是路線；宿敵只有「歸來」「背叛」是緊接著的後續；2027-01-01：被通緝了，追捕與懸賞一定找得上門；權-10：在位的人一定上得了朝會；生-12：挑了的特質一定用得上；承-16：後宮裡的人的後續
        return FateRoll(IsVersion(e.Id) ? PoolOf(e.Id) : e.Id) >= TempFateClosedPercent; // 時-24：各版本同一個機緣
    }

    /// <summary>時-20：這個人生出生就定好的機緣（0～99；照名字、出生年月日與出生地算，存檔讀檔不變）。</summary>
    internal int FateRoll(string what)
    {
        var hash = 2166136261u; // FNV-1a（不用 string.GetHashCode：每次執行都不一樣）
        foreach (var ch in $"{Character.Name}|{Character.Birth.BirthYear}-{Character.Birth.BirthMonth}-{Character.Birth.BirthDayOfMonth}|{Character.Birth.SettlementId}|{what}")
            hash = (hash ^ (uint)ch) * 16777619u;
        return (int)(hash % 100);
    }

    /// <summary>【TEMP】時-14：可重複的事件一生最多出現幾次；時-15：同一種世界局勢帶出事件後，隔幾天才會再帶出事件（5 年）。</summary>
    public const int TempTimesPerLife = 2, TempFlagRestDays = 5 * 365;

    /// <summary>時-15：這個世界事件的局勢還在「休息」（5 年內已經帶出過事件）。</summary>
    internal bool Resting(LifeEvent e)
        => e.Conditions.Where(c => c.Key == "世界").Any(c => _flagLastDay.TryGetValue(c.Value, out var day) && _days - day < FlagRestDays(c.Value)); // 時-22：強烈的時局裡休息短


    /// <summary>時-14：這個事件這一生出現了幾次（魔物池用池的編號＝整個池子）。</summary>
    internal int TimesSeen(string id) => _eventTimes.GetValueOrDefault(id);

    /// <summary>
    /// 態-26（2026-12-30 讀完整人生：在自己的領地上被通緝的王族，還在管葡萄園、算王室的帳、辦冬宴）：
    /// 在這裡被通緝的騎士以上，寫給上流的日子（城堡、佃農、宮廷）不會遇到——你正躲著自己領地上的衛兵。
    /// </summary>
    private bool FugitiveLord(LifeEvent e)
        => WantedHere && Upper.Contains(Character.Rank) && UpperOnly(e) && !AboutWanted(e); // 2026-12-31：〈試毒者〉寫 `地位>=4`，總管替通緝中的王女帶來試毒的老人；寫給通緝中的貴族的事照舊

    private static readonly HashSet<string> Upper = SocialRank.Expand("上流").ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// 態-27（2026-12-31 讀完整人生：矮人男爵二十七歲連夜逃離龍火，之後三十年還在「你的領地今年歉收」「管家把帳本攤在你面前」）：
    /// 生在貴族、王族家、現在還是男爵以上的人離開了家鄉，寫給上流、講城堡、領地、佃農、管家的事件不會遇到——你的領地不在這裡。回到家鄉就照舊。
    /// </summary>
    private bool AwayLord(LifeEvent e)
        => RealmTop is null && Lords.Contains(Character.Rank) && BirthStatuses.Name(Character.Birth.Status) is "貴族" or "王族" && Here != Character.Birth.SettlementId
            && UpperOnly(e) && !e.Conditions.Any(c => c is { Key: "所在地", Value: "異鄉" }) && EstateWords.Any(w => e.Title.Contains(w, StringComparison.Ordinal) || e.Text.Contains(w, StringComparison.Ordinal));

    private static bool UpperOnly(LifeEvent e)
        => e.Conditions.Any(c => c.Key == "身分" && c.Op == "=" && SocialRank.Expand(c.Value).All(Upper.Contains)
            || c.Key == "地位" && c.Op is ">=" or ">" && int.TryParse(c.Value, out var n) && n + (c.Op == ">" ? 1 : 0) >= SocialRank.Standing("男爵"));

    private static readonly HashSet<string> Lords = SocialRank.Expand("貴族|王族").ToHashSet(StringComparer.Ordinal);

    /// <summary>態-27：講你的城堡與領地的字。</summary>
    internal static readonly string[] EstateWords = { "城堡", "領地", "佃農", "領民", "莊園", "管家", "獵場", "城牆", "帳房", "守林人", "花匠", "馴鷹人", "禮拜堂", "大廳", "馬廄", "地窖", "馴犬人", "總管帶來", "王室總管", "你辦的", "你的城", "來到你家", "你家門口", "你家裡", "在家裡", "家裡請", "家裡的家譜", "家裡的老僕人", "牆上取下" };

    internal bool AwayLordForTest(LifeEvent e) => AwayLord(e);

    internal bool FugitiveLordForTest(LifeEvent e) => FugitiveLord(e);

    /// <summary>態-25：排好的事件寫著身分條件，現在的身分已經對不上了。</summary>
    private bool RankChangedSince(LifeEvent e) => e.Conditions.Any(c => RecheckKeys.Contains(c.Key) && !Holds(c));

    /// <summary>態-25（2026-12-31 讀完整人生：同一段裡先被賣進鬥技場，接著還遇到「村口的鐵匠缺個拉風箱的」）：排好的事件輪到時，這幾種條件再看一次（同一段裡先在商隊認識了戀人，接著又遇到「你和一個外族的人越走越近」：人物與關係也算）。</summary>
    internal bool DroppedWhenDueForTest(LifeEvent e) => AwayFromHome(e) || RankChangedSince(e) || FugitiveLord(e) || AwayLord(e);

    /// <summary>時-29（2027-01-02）：條件 `聚落=` 的值——營地、村莊、城鎮、城市、首都，鄉下＝營地、村莊，城裡＝城鎮、城市、首都。</summary>
    public static readonly IReadOnlyList<string> SettlementKinds = new[] { "營地", "村莊", "城鎮", "城市", "首都", "鄉下", "城裡" };

    private static string[] ExpandSettlement(string value)
        => value.Split('|').SelectMany(v => v switch { "鄉下" => new[] { "營地", "村莊" }, "城裡" => new[] { "城鎮", "城市", "首都" }, _ => new[] { v } }).ToArray();

    /// <summary>態-28（2027-01-02）：條件 `做工=` 的值。</summary>
    public static readonly IReadOnlyList<string> SlaveWorks = new[] { "田莊", "礦坑", "碼頭", "宅邸" };

    /// <summary>
    /// 態-28（2027-01-02 讀完整人生：淪為奴隸的人這一年在礦坑最深處敲石頭，隔年「你們田邊的水渠被沖垮了」）：
    /// 奴隸在哪裡做工，看所在聚落附近——2 格內有礦脈＝礦坑；城鎮以上、1 格內有海＝碼頭；城市、首都＝宅邸；其餘＝田莊。同一個地方一直是同一種活，被賣到別處才換。
    /// </summary>
    internal string SlaveWork()
    {
        var site = World.Sites.Settlements.FirstOrDefault(s => s.Id == Here);
        if (site is null)
            return "田莊";
        var near = DemoBuildings.NearbyOf(World.Map, site);
        var tier = World.ChronicleOf(Here).Tier;
        return near.Ore ? "礦坑"
            : near.Coast && tier >= DemoSettlementTier.Town ? "碼頭"
            : tier >= DemoSettlementTier.City ? "宅邸"
            : "田莊";
    }

    private static readonly HashSet<string> RecheckKeys = new(StringComparer.Ordinal) { "身分", "標記", "無標記", "吃住", "所在地", "聚落", "在位", "關係", "無關係", "人物", "配偶", "通緝", "做工" }; // 2027-01-02：同一段裡通緝令撤銷了，排好的〈追捕〉不再出現

    /// <summary>時-24（2026-12-30）：一生一次的事件，任何一個版本出現過，各版本都不再出現（初遇莉恩時各走各的，十五年後不會又「初遇」她一次）。</summary>
    internal bool OnceUsedUp(LifeEvent e)
        => e.Once && (Character.SeenEvents.Contains(e.Id) || _catalog.VersionPools.Contains(PoolOf(e.Id)) && TimesSeen(PoolOf(e.Id)) > 0);

    /// <summary>【TEMP】時-14（2026-12-23）：同一個事件第二次出現至少要隔幾天（15 年）；魔物池一生最多幾次（4）；世界與時局事件一生最多幾次（1）。</summary>
    public const int TempAgainDays = 15 * 365, TempPoolTimesPerLife = 4, TempWorldTimesPerLife = 1;

    /// <summary>【TEMP】時-14（2026-12-24）：累積的日常（各版本合起來）隔幾天才再出現（6 年）；一生最多「2 × 版本數」次。</summary>
    public const int TempChoreAgainDays = 6 * 365;

    /// <summary>
    /// 【TEMP】時-14（2027-01-02 讀完整人生：精靈六十八歲遇到「記了四十年月亮的老修士」，一百七十三歲又遇到同一個老修士）：
    /// 同一件事第二次出現，離第一次最多隔幾天（40 年，真的年數，不換算種族——場面裡的人多半已經老了、死了）。累積的日常、路線的一步、魔物池不算。
    /// </summary>
    public const int TempAgainMaxDays = 40 * 365;

    /// <summary>時-14：這件事上一次是很久以前（超過 40 年），這一生不會再來。</summary>
    private bool TooLateAgain(LifeEvent e)
        => !MonsterPooled(e.Id) && !_catalog.RouteEvents.Contains(e.Id) && !Chore(e)
            && _lastSeenDay.TryGetValue(PoolOf(e.Id), out var last) && _days - last > TempAgainMaxDays;

    /// <summary>時-14（2026-12-24）：會累積計數、卻不是「路線的一步」的日常。</summary>
    private bool Chore(LifeEvent e) => _catalog.ProgressEvents.Contains(e.Id) && !_catalog.RouteEvents.Contains(e.Id);

    /// <summary>時-24：這件事一共有幾段文字（沒有別的版本就是 1）。</summary>
    private int Texts(string pool) => _catalog.Texts.GetValueOrDefault(pool, 1);

    /// <summary>時-14：這個事件這一生還能不能再出現（路線的一步不限；魔物池整池另有上限；累積的日常最多 2 × 版本數）。</summary>
    private bool TimesLeft(LifeEvent e)
    {
        if (_catalog.RouteEvents.Contains(e.Id))
            return true;
        var pool = PoolOf(e.Id);
        if (MonsterPooled(e.Id))
            return TimesSeen(e.Id) < TempTimesPerLife && TimesSeen(pool) < TempPoolTimesPerLife;
        if (Chore(e) && !StateAffair(e)) // 權-10（2027-01-02）：朝會加了版本也是一生最多兩次，只換文字
            return TimesSeen(pool) < TempTimesPerLife * Texts(pool); // 2026-12-24：累積的日常，每個版本平均最多 2 次
        return TimesSeen(pool) < (WorldDriven(e) ? TempWorldTimesPerLife : TempTimesPerLife); // 時-24：各版本合起來算
    }

    /// <summary>時-14（2026-12-23）：同一個事件第二次出現要隔 15 年（推進路線的、魔物池照舊）。</summary>
    private bool TooSoonAgain(LifeEvent e)
        => !MonsterPooled(e.Id) && !_catalog.RouteEvents.Contains(e.Id)
            && _lastSeenDay.TryGetValue(PoolOf(e.Id), out var last)
            && _days - last < (Chore(e) ? TempChoreAgainDays : TempAgainDays) * Race.HalfYearsPerPeriod; // 時-24：各版本共用；2026-12-24：累積的日常隔 6 年

    /// <summary>【TEMP】時-15：同一個世界事件至少隔幾天才再出現（2 年）。</summary>
    public const int TempWorldCooldownDays = 2 * 365;

    /// <summary>【TEMP】時-15：每段最多幾個世界事件。</summary>
    public const int TempWorldEventsPerPeriod = 1;

    /// <summary>【TEMP】時-15：沒有跟你有關的世界事件時，誰都一樣的世界消息佔這一段名額的機率（%）。</summary>
    public const int TempGenericWorldPercent = 30;

    // ── 參-11：自動試玩用的掛勾（只給同一個組件裡的試玩器用）──

    /// <summary>世界不推進（自動試玩：一生只花毫秒；世界事件改用 <see cref="ExtraWorldFlags"/>）。</summary>
    public bool FrozenWorld { get; internal set; }

    internal Func<IEnumerable<string>>? ExtraWorldFlags { get; set; }

    /// <summary>參-11：成年後每一段排事件前，這一段累積的世界記號（試玩統計用）。</summary>
    internal Action<IReadOnlyCollection<string>>? OnWorldFlags { get; set; }

    internal Action<LifeEvent, IReadOnlyList<LifeEventOption>>? OnPresent { get; set; }

    internal Action<LifeEvent, LifeEventOption, bool>? OnResolve { get; set; }

    /// <summary>測試用：直接套用效果（多個用「;」分隔），回傳結果文字。</summary>
    internal IReadOnlyList<string> ApplyForTest(string effects)
    {
        var result = new List<string>();
        foreach (var e in LifeEffect.ParseList(effects, "測試"))
            Apply(e, result);
        CheckDeeds(result); // 業-4：和 Choose 一樣，效果套完就檢查偉業
        return result;
    }

    /// <summary>測試用：直接把一個事件放上畫面。</summary>
    internal void PresentForTest(LifeEvent e)
    {
        _traitDraft = null; // 生-12：測試直接放事件，跳過挑特質
        _choosingFocus = false;
        Present(e);
    }

    /// <summary>測試用：條件成不成立。</summary>
    internal bool HoldsForTest(string condition) => Holds(LifeCondition.Parse(condition, "測試"));

    /// <summary>測試用：照成年後的一段排事件（<paramref name="count"/> 個一般事件），回傳排進來的事件後清空。</summary>
    internal IReadOnlyList<LifeEvent> QueueForTest(int count)
    {
        _pending.Clear();
        QueueEvents("成年", count);
        var queued = _pending.ToList();
        _pending.Clear();
        return queued;
    }

    /// <summary>目前畫面上的事件選項（和 <see cref="Prompt"/> 的選擇同順序）；選人生重心時是空的。</summary>
    /// <summary>參-16：現在畫面上的事件（試玩追蹤偉業、道具的來源用；人生重心、結算＝null）。</summary>
    internal LifeEvent? PresentedEvent => _current;

    internal IReadOnlyList<LifeEventOption> PresentedOptions => _current is null ? Array.Empty<LifeEventOption>() : _currentOptions;

    private void Present(LifeEvent e)
    {
        Character.SeenEvents.Add(e.Id);
        _eventTimes[e.Id] = _eventTimes.GetValueOrDefault(e.Id) + 1; // 時-14
        if (PoolOf(e.Id) is var pool && pool != e.Id)
            _eventTimes[pool] = _eventTimes.GetValueOrDefault(pool) + 1; // 時-14：魔物池整池的次數
        foreach (var flag in e.Conditions.Where(c => c.Key == "世界").Select(c => c.Value))
            _flagLastDay[flag] = _days; // 時-15
        _lastSeenDay[e.Id] = _days;
        _lastSeenDay[PoolOf(e.Id)] = _days; // 怪-12
        if (_catalog.VersionPools.Contains(PoolOf(e.Id)))
            _lastSeenDay[VersionKey(e.Id)] = _days; // 時-24
        NoteCourtship(e); // 承-20
        if (_arc is not null && ArcEvent(e))
            _arc.Seen.Add(e.Id); // 線-3
        _current = e;
        Bind(e); // 人-6
        var flags = e.Conditions.Where(c => c.Key == "世界").Select(c => c.Value).ToList();
        var news = flags.Select(f => _worldNews.GetValueOrDefault(f) ?? _recentNews.GetValueOrDefault(f)).FirstOrDefault(n => n is not null);
        _currentNewsText = news is not null ? NewsText(news)
            : flags.Contains("新知識") && KnowledgeKindNow() is { } kind ? WorldNewsText.KnowledgeSample(kind)
            : flags.Count > 0 ? WorldNewsText.FlagFallback(flags[0]) : null; // 2026-12-27 遊玩反饋第 25 條
        _currentNewsPlace = news?.SettlementName;
        _currentDisaster = WorldNewsText.Disaster(news); // 時-15：{天災}
        NoteSceneTrouble(); // 介-30
        var available = e.Options.Where(o => o.Conditions.All(Holds)).ToArray();
        OnPresent?.Invoke(e, available);
        // 物-5：有檢定的選項，背包裡有幫得上忙的消耗品時，多一個「用掉它」的版本。
        var pairs = new List<(LifeEventOption Option, string? Use)>();
        foreach (var o in available.SelectMany(OrgEntryOptions)) // 組-9：在組織裡遇到入行的機會
        {
            pairs.Add((o, null));
            if (o.Check is { } check && !InfiniteFor(check))
                foreach (var item in Character.Items.Distinct().Where(i => UseBonus(i, check) > 0).OrderBy(i => i, StringComparer.Ordinal))
                    pairs.Add((o, item));
        }
        foreach (var o in WandererOptions(e).Where(o => o.Conditions.All(Holds)))
            pairs.Add((o, null)); // 市-9：流浪商人的貨（買得起的）
        foreach (var o in TalentOptions(e, available))
            pairs.Add((o, null)); // 賦-3：自動的天賦行為
        _currentOptions = pairs.Select(p => p.Option).ToArray();
        _currentUses = pairs.Select(p => p.Use).ToArray();
        var lines = new[] { $"（{Age} 歲）", Format(e.Text) }.Concat(WandererLines(e)).ToArray(); // 市-9：帆布底下的貨
        var lead = _news.ToArray(); // 介-32：童年聽到的近況放在標題之前
        _news.Clear();
        Prompt = new LifePrompt(TitleOf(e), lines,
            pairs.Select(p => p.Option.Check is not { } c
                ? new LifeChoice(TalentLabel(p.Option) + Format(p.Option.Text), null, null) // 賦-2：〔天賦〕
                : new LifeChoice(TalentLabel(p.Option) + Format(p.Option.Text) + (p.Use is null ? "" : $"（用{LifeText.Mark("道具", p.Use)}）"),
                    $"{CheckTerm(c)} 難度 {Versus(p.Option).Dc}{Versus(p.Option).Note}{(Temperament.Penalty(Character, p.Option.Against) > 0 ? "（違背本性）" : "")}{(FameBonus(p.Option.Action) switch { > 0 => "（名聲）", < 0 => "（惡名）", _ => "" })}",
                    InfiniteFor(c) ? 1.0 : Rules.Chance(CheckTarget(e, c) - Bias(p.Option) + (p.Use is null ? 0 : UseBonus(p.Use, c)), Versus(p.Option).Dc, Crits(p.Option)))).ToArray(),
            lead.Length == 0 ? null : lead);
    }

    /// <summary>判-4：檢定的加值。判-7：幼年、少年事件的檢定以同齡人為準，補回還沒長完的那一段屬性再算加值；「少年起」的路線事件照成人標準。</summary>
    private int CheckTarget(LifeEvent e, string check)
        => Character.Target(check, _catalog, ChildExtra(e, check), weakness: _fight is null) + (AdeptAt(e) ? TraitKinds.TempThemeBonus : 0); // 賦-8：專長於

    private int ChildExtra(LifeEvent e, string check)
    {
        if (e.Stage is not ("幼年" or "少年"))
            return 0;
        var ability = Rules.Skill(check)?.Ability ?? Rules.ParseAbility(check)!.Value;
        return (int)Math.Round(Character.Talent[(int)ability] * (1 - Character.Growth(Age, AdultYears)));
    }

    /// <summary>測試用：固定 d20 擲出的點數。</summary>
    internal int? DieForTest { get; set; }

    /// <summary>判-10：戰鬥與製作才有大成功、大失敗。</summary>
    private static bool Crits(LifeEventOption option) => option.Foe is not null || IsForge(option);

    /// <summary>判-10：製作的檢定（成功效果有「打造」）。</summary>
    private static bool IsForge(LifeEventOption option) => option.Success.Any(x => x.Key == "打造");

    /// <summary>
    /// 判-2、判-4、判-10：擲一次 d20，寫進結果與擲骰紀錄（介-33）。extras：加值裡屬性、熟練、道具以外的部分（違背本性、名聲、消耗品……）。
    /// 回傳成功與否和大成功（＋1）、大失敗（－1）。
    /// </summary>
    private (bool Success, int Critical) RollCheck(string check, int bonus, int dc, bool crits, List<string> result,
        IEnumerable<(string Label, int Value)> extras, int extraScore = 0, string lead = "")
    {
        var roll = DieForTest ?? Next(Rules.Die) + 1;
        var success = Rules.Succeeds(roll, bonus, dc, crits);
        if (!success && DieForTest is null && TakeReroll())
        {
            // 賦-8 規則「重擲」：一年一次，失敗的檢定自動重擲。
            result.Add($"{lead}{CheckTerm(check)}檢定：擲出 {roll}{Rules.Signed(bonus)}＝{roll + bonus}，{(roll + bonus >= dc - 3 ? "差一點" : "眼看就要失敗")}……運氣站在你這邊，再擲一次。");
            roll = Next(Rules.Die) + 1;
            success = Rules.Succeeds(roll, bonus, dc, crits);
        }
        var critical = Rules.Critical(roll, crits);
        var parts = Character.CheckParts(check, _catalog, extraScore, weakness: _fight is null).Concat(extras.Where(x => x.Value != 0)).ToList();
        if (AdeptAt(_fight?.Event ?? _current))
            parts.Add(("拿手", TraitKinds.TempThemeBonus)); // 賦-8：專長於
        if (bonus - parts.Sum(p => p.Value) is not 0 and var rest)
            parts.Add(("其他", rest));
        Rolls.Add(new DiceRoll(check, roll, parts, bonus, dc, success, critical));
        var word = critical > 0 ? "大成功" : critical < 0 ? "大失敗" : success ? "成功" : "失敗";
        result.Add($"{lead}{CheckTerm(check)}檢定：擲出 {roll}{Rules.Signed(bonus)}＝{roll + bonus}，難度 {dc}，{word}。");
        return (success, critical);
    }

    /// <summary>行-4、業-6、物-5：選項的加值修正，逐項給擲骰動畫。</summary>
    private IEnumerable<(string Label, int Value)> OptionExtras(LifeEventOption option, string? use, string check)
    {
        yield return ("違背本性", -Temperament.Penalty(Character, option.Against));
        var fame = FameBonus(option.Action);
        yield return (fame >= 0 ? "名聲" : "惡名", fame);
        if (use is not null)
            yield return (use, UseBonus(use, check));
        if (option.Foe is null && Helper(option.Check) is { } helper)
            yield return ($"{helper}幫忙", TempCompanionHelp); // 人-8b
    }

    /// <summary>物-5：這件消耗品對這個檢定的加成（技能或它的屬性；不是消耗品＝0）。</summary>
    private int UseBonus(string item, string check)
    {
        if (!_catalog.Glossary.TryGetValue(("道具", item), out var g) || g.Slot != "消耗")
            return 0;
        var ability = Rules.Name(Rules.Skill(check)?.Ability ?? Rules.ParseAbility(check)!.Value);
        return g.Bonuses.GetValueOrDefault(check) + (check != ability ? g.Bonuses.GetValueOrDefault(ability) : 0);
    }

    /// <summary>物-4：這個檢定用的屬性因世界道具而無限。</summary>
    private bool InfiniteFor(string check) => Character.Infinite(Rules.Skill(check)?.Ability ?? Rules.ParseAbility(check)!.Value, _catalog);

    private void Resolve(LifeEvent e, LifeEventOption option, List<string> result, string? use = null)
    {
        var success = true;
        if (use is not null && Character.Items.Remove(use))
            result.Add($"你用了{LifeText.Mark("道具", use)}。");
        if (option.Check is { } check && InfiniteFor(check))
        {
            result.Add($"{CheckTerm(check)}檢定：你的{Rules.Name(Rules.Skill(check)?.Ability ?? Rules.ParseAbility(check)!.Value)}是無限的，一定成功。");
        }
        else if (option.Check is { } rolled)
        {
            // 行-4：違背本性，成功率降低。判-10：製作有大成功、大失敗。
            var bonus = CheckTarget(e, rolled) - Bias(option) + (use is null ? 0 : UseBonus(use, rolled));
            if (rolled is "奧秘" or "宗教")
                Tally("施法"); // 業-5
            if (rolled == "奧秘")
                Tally("奧術"); // 業-4：大法師只算奧術，不算禱告
            if (option.Foe is null && Helper(rolled) is { } helper)
                result.Add(HelpLine(helper, rolled, e.Id)); // 人-8b
            (success, _forgeCritical) = RollCheck(rolled, bonus, Versus(option).Dc, IsForge(option), result, OptionExtras(option, use, rolled), ChildExtra(e, rolled)); // 人-12
        }
        OnResolve?.Invoke(e, option, success);
        var text = success ? option.SuccessText : option.FailureText;
        if (text.Length > 0)
            result.Add(Format(text));
        // 傳記先記下這件事，再套用效果（效果可能讓角色死亡，死因要記在後面）。
        Character.Biography.Add($"{Age} 歲：{TitleOf(e)}——{LifeText.Plain(Format(option.Text))}{(option.Check is null ? "" : success ? "（成功）" : "（失敗）")}。");
        _resolving = true; // 人-15
        foreach (var effect in success ? option.Success : option.Failure)
            Apply(effect, result);
        if (_forgeCritical < 0 && !option.Failure.Any(x => x.Key == "打壞"))
            Apply(new LifeEffect("打壞", "", 0), result); // 判-10：大失敗，材料全毀
        _forgeCritical = 0;
        _resolving = false;
        CompanionsReact(success ? option.Success : option.Failure, result); // 人-8a
        RememberChoice(e, option); // 人-4
        // 判-8：得到道具或專長可能改變位階上限，效果套完後重算屬性。
        Character.Recompute(Age, AdultYears, _catalog);
    }

    private void Apply(LifeEffect effect, List<string> result)
    {
        var c = Character;
        switch (effect.Key)
        {
            case "金幣":
                c.Gold = Math.Max(0, c.Gold + effect.Amount);
                break;
            case "健康":
                if (effect.Amount < 0)
                    Hurt(-effect.Amount, "傷病", result);
                else
                    c.Health = Math.Min(MaxHealth, c.Health + effect.Amount);
                break;
            case "健康上限":
                c.MaxHealth = Math.Clamp(c.MaxHealth + effect.Amount, 3, Injuries.TempBaseMaxHealth);
                c.Health = Math.Min(c.Health, MaxHealth);
                break;
            case "善惡":
                c.Morality = Math.Clamp(c.Morality + effect.Amount, -100, 100);
                break;
            case "秩序" or "勇敢" or "謙遜" or "清廉":
                Temperament.Add(c, effect.Key, effect.Amount);
                break;
            case "善名":
                c.GoodFame = Math.Max(0, c.GoodFame + effect.Amount);
                break;
            case "惡名":
                c.BadFame = Math.Max(0, c.BadFame + effect.Amount);
                break;
            case "暗中惡行":
                // 態-5：本心照樣沉淪；有機會被人知道，變成惡名。
                c.Morality = Math.Clamp(c.Morality - effect.Amount, -100, 100);
                if (Next(100) < TempExposurePercent)
                {
                    c.BadFame += effect.Amount;
                    result.Add("（這件事還是傳了出去。）");
                }
                break;
            case "熟練":
                if (c.RaiseSkill(effect.Target) is { } level)
                    result.Add($"你的{LifeText.Mark("技能", effect.Target)}提升到{level}。");
                break;
            case "道具":
                c.Items.Add(effect.Target);
                result.Add($"獲得{LifeText.Mark("道具", effect.Target)}。");
                Wear(effect.Target, result);
                if (_catalog.Glossary.TryGetValue(("道具", effect.Target), out var worldItem) && worldItem.World.Length > 0)
                    c.Biography.Add($"{Age} 歲：得到世界道具「{effect.Target}」，{worldItem.World}從此無限。");
                break;
            case "殘疾":
                if (!c.Disabilities.Contains(effect.Target))
                {
                    c.Disabilities.Add(effect.Target);
                    result.Add($"你落下了殘疾：{LifeText.Mark("殘疾", effect.Target)}。");
                    c.Biography.Add($"{Age} 歲：落下殘疾「{effect.Target}」。");
                    c.Health = Math.Min(c.Health, MaxHealth);
                }
                break;
            case "治癒":
                Cure(effect.Target, result);
                break;
            case "解咒":
                if (c.Items.Remove(effect.Target))
                {
                    c.Equipped.Remove(effect.Target);
                    result.Add($"{LifeText.Mark("道具", effect.Target)}的詛咒解開了，它從你身上脫落。");
                    Refill(effect.Target, result);
                }
                break;
            case "專長":
                if (!c.Feats.Contains(effect.Target))
                {
                    c.Feats.Add(effect.Target);
                    result.Add($"你獲得了專長{LifeText.Mark("專長", effect.Target)}。");
                }
                break;
            case "計數":
                c.Counters[effect.Target] = c.Counters.GetValueOrDefault(effect.Target) + Grown(effect.Target, effect.Amount); // 賦-8：成長
                break;
            case "部屬":
                if (!c.Followers.Contains(effect.Target))
                {
                    c.Followers.Add(effect.Target);
                    result.Add($"{LifeText.Mark("部屬", effect.Target)}成了你的部屬。");
                }
                break;
            case "稱號":
                if (!c.Titles.Contains(effect.Target))
                {
                    c.Titles.Add(effect.Target);
                    c.Biography.Add($"{Age} 歲：得到稱號「{effect.Target}」。");
                    result.Add($"你得到了稱號{LifeText.Mark("稱號", effect.Target)}。");
                }
                break;
            case "失去稱號":
                if (c.Titles.Remove(effect.Target))
                    result.Add($"你不再是{LifeText.Mark("稱號", effect.Target)}了。");
                break;
            case "失去部屬":
                if (c.Followers.Remove(effect.Target))
                    result.Add($"{LifeText.Mark("部屬", effect.Target)}離開了你。");
                break;
            case "失去道具":
                // 物-3：穿在身上的詛咒裝備拿不掉。
                if (c.Equipped.Contains(effect.Target) && IsCursed(effect.Target))
                {
                    result.Add($"{LifeText.Mark("道具", effect.Target)}緊緊附在你身上，拿不下來。");
                    break;
                }
                if (c.Items.Remove(effect.Target))
                {
                    result.Add($"失去了{LifeText.Mark("道具", effect.Target)}。");
                    if (!c.Items.Contains(effect.Target) && c.Equipped.Remove(effect.Target))
                        Refill(effect.Target, result);
                }
                break;
            case "標記":
                var freshMark = !c.Flags.Contains(effect.Target);
                if (effect.Target == "已婚" && !c.People.Any(p => p.Alive && p.Kin == "配偶" && p.Name == c.Spouse))
                {
                    c.Flags.Remove("已婚");
                    Marry(SpouseName(), result); // 承-9：沒寫名字就隨機取一個
                }
                if (freshMark)
                    NoteMark(effect.Target); // 時-25（2026-12-31：成婚時 Marry 先加了「已婚」，日子也要記下來，`往事:已婚` 才算得出隔了幾年）
                c.Flags.Add(effect.Target);
                if (OrgOfFlag(effect.Target) is { } joined)
                    JoinOrg(joined, result); // 態-21
                if (effect.Target == "地城剛通關")
                    Tally("地城通關"); // 業-4
                // 承-9：喪偶＝正室去世（還有其他配偶的話，承-14 由年長的接任正室）。
                if (effect.Target == "喪偶" && c.People.FirstOrDefault(p => p.Alive && p.Kin == "配偶" && p.Name == c.Spouse) is { } widowed)
                    PersonDies(widowed, "病逝", result, quiet: true);
                break;
            case "配偶":
                if (Marry(effect.Target, result))
                {
                    if (!c.Flags.Contains("已婚"))
                        NoteMark("已婚"); // 時-25：`往事:已婚` 看成婚的日子
                    c.Flags.Add("已婚");
                }
                break;
            case "轉化" or "解除詛咒" or "吸血" or "失控傷人":
                ApplyBlood(effect, result); // 血-1～血-5
                break;
            case "刺殺" or "落網":
                ApplyGuild(effect, result); // 會-4、會-5
                break;
            case "船" or "沉船" or "劫掠" or "私掠許可" or "招安" or "討伐海怪":
                ApplySea(effect, result); // 海-2～海-7
                break;
            case "瘟疫爆發" or "散播瘟疫" or "遏止瘟疫" or "染疫" or "治好瘟疫":
                ApplyPlague(effect, result); // 疫-1、疫-3
                break;
            case "民怨":
                ApplyUnrest(result); // 局-3
                break;
            case "守夜" or "重建" or "賑糧":
                ApplyCommunity(effect.Key, result); // 局-6、局-9
                break;
            case "安撫" or "鎮壓":
                ApplyCalm(effect.Key, result); // 怨-3
                break;
            case "起義":
                ApplyUprising(effect.Target, result); // 怨-4
                break;
            case "加入騎士團" or "離開騎士團" or "違誓" or "發起聖戰":
                ApplyKnights(effect, result); // 團-1～團-3
                break;
            case "加入商會" or "創立商會" or "離開商會" or "進貨" or "出貨" or "跑商" or "失去貨物" or "投資" or "撤資" or "放貸" or "囤糧" or "開分號"
                or "借債" or "還債" or "免債" or "抄家":
                ApplyTrade(effect, result); // 商-1～商-7
                break;
            case "學藝" or "打造" or "打壞" or "尋得傳說武具" or "收起作坊":
                ApplyCraft(effect, result); // 匠-1～匠-5、組-4
                break;
            case "叛逃":
                DesertByEvent(result); // 組-5
                break;
            case "投身":
                JoinArc(effect.Target, result); // 線-2
                break;
            case "抽身":
                LeaveArc(effect.Target, result); // 線-6
                break;
            case "流浪商人":
                Wander(effect.Target, result); // 市-9
                break;
            case "正規脫離":
                LeaveByEvent(result); // 組-9
                break;
            case "贖罪":
                Atone(result); // 組-6
                break;
            case "進宮" or "離開宮廷" or "密謀" or "拉攏同謀" or "放棄陰謀" or "動手" or "陰謀敗露" or "中毒":
                ApplyCourt(effect, result); // 謀-1～謀-4
                break;
            case "入教" or "創教" or "奪教" or "叛教" or "揭曉" or "邪教覆滅" or "肅清當地邪教" or "邪神恩賜":
                ApplyCult(effect, result); // 教-3、教-8
                break;
            case "化解":
                Resolved(result); // 人-19
                break;
            case "結識" or "關係" or "好感" or "人物死亡" or "成婚" or "交手" or "打探" or "收服" or "對方身分" or "對方已婚" or "姦情敗露":
                ApplyPerson(effect, result); // 人-2～人-6
                break;
            case "移除標記":
                if (c.Flags.Remove(effect.Target) && OrgOfFlag(effect.Target) is { } left)
                    LeaveOrg(left, result); // 態-21
                break;
            case "屬性":
                var a = (int)Rules.ParseAbility(effect.Target)!.Value;
                c.Trained[a] += effect.Amount;
                c.Recompute(Age, AdultYears, _catalog);
                result.Add($"{LifeText.Mark("屬性", effect.Target)} {effect.Amount:+0;-0}（現在 {c.Abilities[a]}）。");
                break;
            case "晉爵":
                var promoted = SocialRank.Promote(c.Rank, effect.Amount);
                if (promoted != c.Rank && UpperBlocked(promoted, result))
                    break;
                if (promoted != c.Rank)
                {
                    c.Rank = promoted;
                    c.Biography.Add($"{Age} 歲：受封為{promoted}。");
                    result.Add($"你受封為{promoted}。");
                    KnightedInOrder(result); // 團-1
                }
                break;
            case "身分" or "降為":
                var rankLevel = SocialRank.Level(effect.Target);
                if (effect.Key == "身分" && rankLevel > SocialRank.Level(c.Rank) && UpperBlocked(effect.Target, result))
                    break;
                if (effect.Key == "身分" ? rankLevel > SocialRank.Level(c.Rank) || SwitchesTrade(c.Rank, effect.Target) : rankLevel < SocialRank.Level(c.Rank))
                {
                    var oldRank = c.Rank;
                    c.Rank = effect.Target;
                    c.Biography.Add($"{Age} 歲：身分成為{effect.Target}。");
                    result.Add($"你的身分成了{effect.Target}。");
                    KnightedInOrder(result); // 團-1
                    // 組-12：當了兵就是進了軍隊（徵兵、應徵、被抓去充軍）；已經在傭兵團、騎士團的不算。
                    if (effect.Target == "士兵" && !c.Flags.Contains("從軍") && !c.Flags.Contains("傭兵") && c.KnightOrder == 0)
                    {
                        NoteMark("從軍");
                        c.Flags.Add("從軍");
                        // 2026-12-31（讀完整人生：流民被徵召當兵，服滿役期退了伍，一百多年後還是「士兵」）：記下當兵前的身分，退伍時變回去。
                        c.RankBefore.TryAdd("軍隊", oldRank == "奴隸" ? "流民" : oldRank);
                    }
                    // 態-24：淪為奴隸，身上的錢都被搜走。
                    if (effect.Target == "奴隸" && c.Gold > 0)
                    {
                        result.Add($"你身上的 {c.Gold} 金幣都被搜走了。");
                        c.Gold = 0;
                    }
                    // 承-25（2026-12-30 讀完整人生：被趕出領地、成了工匠的貴族次子，十年後還「見到和你訂婚的人」）：落魄了，婚約就被退了。
                    if (effect.Target is "流民" or "奴隸" && c.Flags.Remove("有婚約"))
                    {
                        c.Flags.Remove("見過未婚配偶");
                        result.Add("和你訂了親的那一家聽說你落魄了，派人來退了婚約。");
                        c.Biography.Add($"{Age} 歲：婚約被退了。");
                    }
                    // 鬥-4（2026-12-31 讀完整人生：被賣進鬥技場的奴隸跟著鐵匠學藝、自由了，十幾年後當了農民還被「推上沙地」鬥熊）：
                    // 用別的方法得到自由（不是以劍贖身），就離開了鬥技場。
                    if (oldRank == "奴隸" && !c.Flags.Contains("以劍贖身") && c.Flags.Remove("角鬥士"))
                        c.Biography.Add($"{Age} 歲：離開了鬥技場。");
                    // 組-12（2026-12-31）：換了別的本行（解甲回家種田、還俗經商），就離開了原本給你那個身分的組織。
                    if (effect.Key == "身分" && Loyal is { Name: "軍隊" or "傭兵團" or "神殿" or "商會" or "匠人" } tradeOrg && RankOfOrg(tradeOrg.Name) == oldRank && CommonTrades.Contains(effect.Target))
                    {
                        result.Add($"你也不再是{tradeOrg.Place}的人了。");
                        c.Biography.Add($"{Age} 歲：離開了{tradeOrg.Place}。");
                        Quit(tradeOrg, result);
                        SyncOrgs(result);
                        _wantFocusChange = true;
                    }
                    if (effect.Target is "流民" or "奴隸" && Loyal is { } formerOrg) // 組-11：落魄就離開組織
                    {
                        if (formerOrg.Name is not ("宮廷" or "騎士團" or "商會")) // 這三個離開時自己會寫一句
                            result.Add($"你也不再是{formerOrg.Place}的人了。");
                        c.Biography.Add($"{Age} 歲：離開了{formerOrg.Place}。");
                        Quit(formerOrg, result);
                        SyncOrgs(result);
                        _wantFocusChange = true;
                    }
                }
                break;
            case "死亡":
                // 物-4：真神不死，事件的死亡結局對祂無效；血-2：純血與始祖只怕特別的死法。
                if (Undying(effect.Target))
                {
                    Character.Health = Math.Max(1, Character.Health);
                    result.Add(UndyingText);
                    break;
                }
                Die(effect.Target);
                break;
            // 權-7：玩家寫回世界——下一次週結算由歷史引擎套用，記進週報與史書。
            case "建國":
                World.IssueDecree(DemoDecreeKind.Independence, Here, $"{c.Name}在{HereName}起事，自立為一方之主");
                Tally("建國"); // 業-4
                Crown(Here, result);
                c.Biography.Add($"{Age} 歲：在{HereName}自立。");
                break;
            // 承-3：生子、夭折。
            case "生子":
                var born = Bear(_bound); // 承-12：找上門的伴侶就是另一位父母
                result.Add($"{(born.Sex == DemoTempSex.Female ? "女兒" : "兒子")}{born.Name}出生了{(born.OtherParent.Length > 0 && born.OtherParent != c.Spouse ? $"（{(c.Sex == DemoTempSex.Male ? "母親" : "父親")}是{LifeText.Mark("人物", born.OtherParent)}）" : "")}。");
                break;
            case "收養": // 承-3：收養的孩子不是生的，另寫一句
                var adopted = Adopt(effect.Target == "孩子" ? 3 + Next(6) : 0);
                result.Add($"你收養了{(adopted.Sex == DemoTempSex.Female ? "女兒" : "兒子")}{adopted.Name}。");
                break;
            case "夭折":
                if (LoseChild() is { } lost)
                    result.Add($"{lost.Name}沒能熬過去。");
                break;
            case "國策" when RealmTop is { } top:
                // 權-10：國策詔令記在王座所在的聚落。
                World.IssueDecree(DemoDecreeKind.Policy, World.Realms().Seat(top), $"{c.Name}定下國策：{effect.Target}", c.Name, c.Sex, policy: effect.Target);
                break;
            case "國策":
                break; // 不在位就沒有國策可下
            // 權-14：宣戰（向最近的鄰國出兵）、求和（攻方收兵；守方割地）。
            case "宣戰" when RealmTop is { } warTop:
                World.IssueDecree(DemoDecreeKind.War, World.Realms().Seat(warTop), $"{c.Name}下令出兵", c.Name, c.Sex);
                c.Flags.Add("出兵中");
                break;
            case "求和" or "白和平" or "投降" or "勝利議和" when RealmTop is { } peaceTop:
                // 權-14（照 CK3）：依戰況議和。
                var (mode, what) = effect.Key switch
                {
                    "白和平" => (DemoDecree.WhitePeace, "提議白和平"),
                    "投降" => (DemoDecree.Surrender, "遣使投降"),
                    "勝利議和" => (DemoDecree.Victory, "逼對方接受條件"),
                    _ => ("", "遣使求和"),
                };
                World.IssueDecree(DemoDecreeKind.Peace, World.Realms().Seat(peaceTop), $"{c.Name}{what}", c.Name, c.Sex, policy: mode);
                break;
            // 權-16：提拔、廢黜最不忠的直屬臣屬；大赦全國。
            case "提拔" or "廢黜" when RealmTop is { } nobleTop && World.VassalLoyalties(nobleTop).FirstOrDefault() is var worst && worst.Id != 0:
                var seatOfRealm = World.Realms().Seat(nobleTop);
                World.IssueDecree(effect.Key == "提拔" ? DemoDecreeKind.Promote : DemoDecreeKind.Depose, worst.Id,
                    effect.Key == "提拔" ? $"{c.Name}提拔了{Places.NameOf(World, worst.Id)}的領主" : $"{c.Name}廢黜了{Places.NameOf(World, worst.Id)}的領主",
                    c.Name, c.Sex, policy: seatOfRealm.ToString(System.Globalization.CultureInfo.InvariantCulture));
                result.Add(effect.Key == "提拔" ? $"受到提拔的是{Places.NameOf(World, worst.Id)}的領主。" : $"被廢黜的是{Places.NameOf(World, worst.Id)}的領主。");
                break;
            case "大赦" when RealmTop is { } amnestyTop:
                World.IssueDecree(DemoDecreeKind.Amnesty, World.Realms().Seat(amnestyTop), $"{c.Name}大赦全國", c.Name, c.Sex);
                c.Wanted.Clear();
                break;
            case "宣戰" or "求和" or "白和平" or "投降" or "勝利議和" or "提拔" or "廢黜" or "大赦":
                break;
            case "屠龍":
                // 怪-18：寫回歷史引擎——附近的龍巢下一週記「屠龍」（凍結世界裡沒有龍巢＝只留在人生裡）。
                if (!FrozenWorld && NearestLair(DemoDragons.TempPlayerSlayRange) is { } lair) // 來燒掠的龍可能住得比「附近」遠
                {
                    World.IssueDecree(DemoDecreeKind.SlayDragon, (int)lair.CellId, $"在龍巢裡結束了牠的時代", c.Name, c.Sex);
                    result.Add($"{lair.Name}倒下了。這件事會被寫進史書。");
                }
                c.Counters["屠龍"] = c.Counters.GetValueOrDefault("屠龍") + 1;
                c.Biography.Add($"{Age} 歲：屠龍。");
                break;
            case "開拓":
                // 權-7：帶著追隨者到附近的空地建新聚落；抵達後玩家搬過去、成為那裡的主人（見 CheckFounding）。
                World.IssueDecree(DemoDecreeKind.Found, Here, $"{c.Name}帶著追隨者離開{HereName}，去尋找無主之地", c.Name, c.Sex);
                c.Flags.Add("開拓中");
                break;
            case "登基":
                World.IssueDecree(DemoDecreeKind.Usurp, Here, $"{c.Name}奪得了王位");
                var realms = World.Realms();
                Crown(realms.Seat(DemoRealms.Top(Here, realms.Liege)), result);
                c.Biography.Add($"{Age} 歲：奪得王位。");
                break;
            case "昇神":
                // 物-4：真神登上神座，這一生以昇神結束。
                Character.Alive = false;
                Character.CauseOfDeath = "登上神座，成為真神";
                Character.Biography.Add($"{Age} 歲：登上神座，成為真神。");
                _pending.Clear();
                Pass();
                break;
            case "通緝":
                var realm = Places.RealmOf(World, Here);
                if (WantedHere)
                {
                    // 態-17：又犯了案，告示重新貼過，從今年重新算起。
                    var at = c.Wanted.FindIndex(w => w.Realm == realm);
                    c.Wanted[at] = c.Wanted[at] with { Year = Year };
                }
                else
                {
                    c.Wanted.RemoveAll(w => w.Realm == realm);
                    c.Wanted.Add(new WantedRecord(realm, Places.RulerOf(World, realm), Year));
                    c.Biography.Add($"{Age} 歲：被{Places.NameOf(World, realm)}通緝。");
                    result.Add($"你被{LifeText.Mark("地點", Places.NameOf(World, realm))}通緝了。");
                }
                DismissedForWarrant(result);
                break;
            case "赦免":
                var here = Places.RealmOf(World, Here);
                if (c.Wanted.RemoveAll(w => w.Realm == here) > 0)
                {
                    c.Biography.Add($"{Age} 歲：{Places.NameOf(World, here)}撤銷了對你的通緝。");
                    result.Add("你的通緝令撤銷了。");
                }
                break;
            case "過世" when c.People.FirstOrDefault(p => p.Alive && p.Kin == effect.Target) is { } parent: // 15-1：事件寫到父母去世
                PersonDies(parent, "過世", result, quiet: true);
                c.Biography.Add($"{Age} 歲：{effect.Target}{parent.Name}過世了。");
                break;
            case "過世":
                break;
            case "家人落魄": // 承-26
                FamilyFalls();
                break;
            case "遷居":
                if (Places.Destination(World, Here, c.Birth.SettlementId, c.Birth.Race, effect.Target, Next) is { } to)
                {
                    MoveTo(to, effect.Target == "家鄉" ? "回到故鄉" : "遷居");
                    result.Add($"你來到了{LifeText.Mark("地點", Places.NameOf(World, to))}（{BirthStatuses.TierName(World.ChronicleOf(to).Tier)}）。");
                }
                else
                {
                    result.Add("你找不到可以去的地方，只好留了下來。");
                }
                break;
        }
    }

    /// <summary>族-11：家鄉怎麼對待玩家這個種族（同族、歡迎、冷淡、排斥；信仰會變，所以每次重看）。</summary>
    public string Treated => Treatment.At(World, Here, Character.Birth.Race);

    /// <summary>
    /// 族-11：被排斥的外族，善名不夠就受封不了騎士以上（晉爵也一樣）；被擋下時記下「冊封受阻」，讓後續事件接手。
    /// </summary>
    private bool UpperBlocked(string rank, List<string> result)
    {
        if (!SocialRank.Groups["上流"].Contains(rank, StringComparer.Ordinal))
            return false;
        // 態-17：被通緝的人不能受封。
        if (WantedHere)
        {
            Character.Flags.Add("冊封受阻");
            result.Add($"可是你正被通緝，受封{rank}的事只能作罷。");
            return true;
        }
        if (Treated != "排斥" || Character.GoodFame >= Treatment.TempShunnedFameForUpper)
            return false;
        Character.Flags.Add("冊封受阻");
        Character.Biography.Add($"{Age} 歲：因為是{Character.Birth.Race}，受封{rank}的事被擱置了。");
        result.Add($"可是當地人不肯讓一個{Character.Birth.Race}成為{rank}，冊封的事被擱置了。");
        return true;
    }

    private bool Holds(LifeCondition condition)
    {
        var c = Character;
        if (condition.Key is "關係" or "無關係" or "宿敵" or "人物" or "後宮" or "手足" or "偷情")
            return HoldsPerson(condition); // 人-6、人-11～人-14、承-16
        if (condition.Key == "對方")
            return true; // 人-6a：整個事件一起看（CounterpartFits）
        if (condition.Key is "出事" or "宿敵出事")
            return HoldsTrouble(condition); // 人-19
        if (condition.Key is "大事線" or "大事結局")
            return HoldsArc(condition); // 線-3、線-7
        if (condition.Key is "組織" or "叛逃" or "吃住" or "探親")
            return HoldsOrg(condition); // 組-1、組-6～組-8
        // 權-10：國策=苛徵|迫害異教＝玩家的國度目前有其中任一項國策。
        if (condition.Key == "國策")
        {
            var any = RealmTop is { } realm && condition.Value.Split('|').Any(v => DemoPolicies.Choices.Any(kv => kv.Value.Contains(v) && World.PolicyOf(realm, kv.Key) == v));
            return condition.Op == "=" ? any : !any;
        }
        // 態-20：性格=勇敢|貪婪＝偏向其中任一邊 20 以上。
        if (condition.Key == "性格")
        {
            var any = condition.Value.Split('|').Any(side => Temperament.Has(c, side));
            return condition.Op == "=" ? any : !any;
        }
        // 商-7：國君性格=狡詐|暴虐＝所在國度的國君有其中任一種性格。
        if (condition.Key == "國君性格")
        {
            var has = RulerHas(condition.Value);
            return condition.Op == "=" ? has : !has;
        }
        // 時-22：時局類=戰爭|瘟疫＝目前有其中任一類時局。
        if (condition.Key == "時局類")
            return HoldsSituationKind(condition);
        // 時-15：知識類=社會|信仰＝這一段家鄉學會的新知識是其中一類（2026-12-27 遊玩反饋第 27 條）。
        if (condition.Key == "知識類")
        {
            var kind = KnowledgeKindNow();
            var match = kind is not null && condition.Value.Split('|').Contains(kind);
            return condition.Op == "!=" ? kind is not null && !match : match;
        }
        // 怨-2：民怨=此地|國內|無。
        if (condition.Key == "民怨")
            return HoldsUnrest(condition);
        // 團-2：誓言=守貞|清貧＝你的騎士團要立其中任一條誓言。
        if (condition.Key == "誓言")
        {
            var vowed = condition.Value.Split('|').Any(MyVows.Contains);
            return condition.Op == "=" ? vowed : !vowed;
        }
        if (condition.Key == "機率")
            return Next(100) < int.Parse(condition.Value, System.Globalization.CultureInfo.InvariantCulture);
        int? number = condition.Key switch
        {
            "年齡" => HumanAge, // 族-4：事件的年齡條件用人類年齡寫
            "金幣" => (int)Math.Min(int.MaxValue, c.Gold),
            "健康" => c.Health,
            "善惡" => c.Morality,
            "善名" => c.GoodFame,
            "惡名" => c.BadFame,
            // 判-8：目前位階（凡人 0、英雄 1、傳說 2、半神 3）。
            "超凡" => c.GearMax("超凡", _catalog),
            "秩序" => c.Order,
            "勇敢" => c.Courage,
            "謙遜" => c.Humility,
            "清廉" => c.Integrity,
            "地位" => StandingNow, // 行-5：身分，也看名望
            "線上戰功" => ArcMeritNow, // 線-4
            "子女" => LivingChildren.Count,
            "成年子女" => LivingChildren.Count(k => AgeOf(k) >= AdultYears),
            "未成年子女" => LivingChildren.Count(k => AgeOf(k) < AdultYears), // 疫-3
            "懂事的子女" => LivingChildren.Count(k => AgeOf(k) >= Race.Years(TempSensibleChildYears) && AgeOf(k) < AdultYears), // 承-22
            "嬰孩" => LivingChildren.Count(k => AgeOf(k) < 1), // 承-28
            "殘疾" => c.Disabilities.Count,
            "船級" => Seafaring.Tier(c.Ship), // 海-2
            "騎士團階級" => OrderLevel, // 團-1
            "商會階級" => HouseLevel, // 商-1
            "匠人階級" => CraftLevel, // 匠-2
            "戰況" => RealmTop is { } scoreTop && World.WarOf(scoreTop) is { } war ? war.Score : 0,
            "臣屬" => RealmTop is { } vassalTop ? World.VassalLoyalties(vassalTop).Count : 0,
            _ when condition.Key.StartsWith("計數:", StringComparison.Ordinal) => c.Counters.GetValueOrDefault(condition.Key[3..]),
            // 參-10：能力條件，用含道具與專長加成的屬性值。
            _ when Rules.ParseAbility(condition.Key) is { } ability => c.Infinite(ability, _catalog) ? int.MaxValue : c.EffectiveScore(ability, _catalog),
            _ => null,
        };
        if (number is { } n)
        {
            var v = int.Parse(condition.Value, System.Globalization.CultureInfo.InvariantCulture);
            return condition.Op switch
            {
                ">=" => n >= v,
                "<=" => n <= v,
                ">" => n > v,
                "<" => n < v,
                "=" => n == v,
                "!=" => n != v,
                _ => false,
            };
        }
        string? text = condition.Key switch
        {
            "出身" => BirthStatuses.Name(c.Birth.Status),
            "身分" => c.Rank,
            "種族" => c.Birth.Race,
            "外族待遇" => Treated,
            "奴隸制" => Slavery.StanceAt(World, Here),
            "婚姻" => MarriageNorm, // 承-14
            "近親" => MarriageNorm == "婚姻自由" ? "接受" : "禁忌", // 承-17
            "邪教" or "邪教身分" or "邪神" or "邪神暗" or "當地邪教" => CultText(condition.Key), // 教-9
            "血脈" => Bloodlines.KindOf(Character.Bloodline)?.Name ?? "無", // 血-1
            "血脈名" => Character.Bloodline,
            "港口" => CanSailHere ? "是" : "否", // 海-1
            "做工" => SlaveWork(), // 態-28
            "船" => Character.Ship.Length == 0 ? "無" : Character.Ship, // 海-2
            "私掠" => MarqueText, // 海-6
            "航線封鎖" => BlockedLane() is null ? "否" : "是", // 海-7
            "瘟疫" => PlagueText, // 疫-2
            "時局" => SituationLevels[SituationLevel], // 時-22
            "上級" => World.Realms().Liege.TryGetValue(Here, out var overlord) && overlord != Here ? "有" : "無", // 怨-4
            "騎士團" => c.KnightOrder == 0 ? "無" : "任何", // 團-1
            "當地騎士團" => World.Culture.Faith.MainFaithOf(Here) is null ? "無" : "有", // 團-1：所在地有信仰才有騎士團
            "國君" => KingText, // 團-4
            "商會" => c.House.Length == 0 ? "無" : "任何", // 商-1
            "貨物" => c.Cargo.Length == 0 ? "無" : c.Cargo, // 商-2
            "行情" => MoodText,
            "宮廷" => c.Court.Length == 0 ? "無" : c.Court, // 謀-1
            "陰謀" => c.Scheme.Length == 0 ? "無" : c.Scheme, // 謀-2
            "匠人" => c.Craft.Length == 0 ? "無" : c.Craft, // 匠-1
            "傳說武具" => FreeRelics.Count > 0 ? "有" : "無", // 匠-5
            "通緝" => WantedHere ? "此地" : c.Wanted.Count > 0 ? "他國" : "無",
            "所在地" => Here == c.Birth.SettlementId ? "家鄉" : "異鄉",
            "聚落" => BirthStatuses.TierName(World.ChronicleOf(Here).Tier),
            "領地" => DemoRaces.Name(World.RaceOf(Here)),
            "陣營" => Temperament.Alignment(c),
            "在位" => RealmTop is null ? "否" : "是",
            "列國" => World.Era == DemoEra.Hope ? "否" : "是", // 權-14：希望時代還沒有國家，沒有戰爭
            "交戰" => RealmTop is { } fightTop && World.Realms().Wars.Values.Any(w => w.AttackerId == fightTop || w.DefenderId == fightTop) ? "是" : "否",
            "性別" => c.Sex == DemoTempSex.Male ? "男" : "女",
            "父親" or "母親" => c.People.Any(p => p.Alive && p.Kin == condition.Key) ? "在世" : "過世", // 15-1：父母還在不在
            "父親落魄" or "母親落魄" => c.People.Any(p => p.Alive && p.Kin == condition.Key[..2] && p.RankBeforeFall.Length > 0 && p.Rank == "流民") ? "是" : "否", // 15-1：父母家道中落了（田、作坊、家已經不在了；接回家、恢復身分就不算）
            "重心" => _focus ?? "",
            "配偶" => c.People.FirstOrDefault(p => p.Alive && p.Kin == "配偶" && p.Name == c.Spouse) is { } mate ? (mate.Sex == c.Sex ? "同性" : "異性") : "無", // 承-12（2026-12-30）：和配偶生孩子要是異性
            _ => null,
        };
        if (text is not null)
        {
            var values = condition.Key == "身分" ? SocialRank.Expand(condition.Value) : condition.Key == "聚落" ? ExpandSettlement(condition.Value) : condition.Value.Split('|');
            var match = values.Contains(text) || condition.Key is "邪教" or "當地邪教" or "血脈" or "船" or "貨物" or "宮廷" or "陰謀" or "匠人" && text != "無" && values.Contains("任何"); // 教-9、血-1、海-2
            return condition.Op == "=" ? match : !match;
        }
        return condition.Key switch
        {
            "標記" => c.Flags.Contains(condition.Value),
            "往事" => c.Flags.Contains(condition.Value) && OldEnough(condition.Value) && !TooOld(condition.Value), // 時-27
            "多年往事" => c.Flags.Contains(condition.Value) && OldEnough(condition.Value, TempLongEchoYears) && !TooOld(condition.Value), // 時-27a：當年的孩子長大了
            "近事" => c.Flags.Contains(condition.Value) && _markDays.ContainsKey(condition.Value) && !OldEnough(condition.Value), // 時-27b：才發生不久（剛搬來的頭幾年）
            "無標記" => !c.Flags.Contains(condition.Value),
            "道具" => c.Items.Contains(condition.Value),
            "專長" => c.Feats.Contains(condition.Value),
            "無專長" => !c.Feats.Contains(condition.Value),
            "特質" => c.Traits.Contains(condition.Value), // 生-12
            "天賦" => HoldsTalent(condition), // 賦-2
            "無特質" => !c.Traits.Contains(condition.Value),
            "有殘疾" => c.Disabilities.Contains(condition.Value),
            "無道具" => !c.Items.Contains(condition.Value),
            "部屬" => c.Followers.Contains(condition.Value),
            "無部屬" => !c.Followers.Contains(condition.Value),
            "稱號" => c.Titles.Contains(condition.Value),
            "無稱號" => !c.Titles.Contains(condition.Value),
            "熟練" => c.Proficiencies.Contains(condition.Value),
            "專精" => c.Expertise.Contains(condition.Value),
            "世界" => _worldFlags.Contains(condition.Value),
            _ => false,
        };
    }

    // ── 畫面 ──

    private LifePrompt FocusPrompt()
    {
        var c = Character;
        var keep = _focus is not null && AvailableFocuses().Any(f => f.Name == _focus);
        var lines = new List<string>
        {
            $"第 {Year} 年，你 {Age} 歲。",
            $"{c.Rank}｜健康 {c.Health}/{MaxHealth}｜金幣 {c.Gold}｜在{HereName}{(WantedHere ? "（被通緝）" : "")}{TravelingWith()}",
        };
        if (InjuryNote() is { Length: > 0 } note)
            lines.Add(note); // 態-22：傷還沒好，有些重心選不了
        lines.Add(keep && !_wantFocusChange
            ? $"這幾年你都在{_focus}。接下來要繼續，還是換個方向？（選了之後就一直這樣過下去，每{Race.PeriodName}結算一次；想換隨時可以換）"
            : $"從現在起，你要把心力放在哪裡？（選了之後就一直這樣過下去，每{Race.PeriodName}結算一次；想換隨時可以換）");
        return new LifePrompt("人生重心", lines, FocusChoices().Select(f => new LifeChoice(
            (f.Name == _focus && keep ? "照舊・" : "") + (f.Name == Arcs.Focus ? $"{ArcLabel}：{ArcDescription}" : $"{f.Name}：{f.Description}"), null, null)).ToArray());
    }

    /// <summary>時-5：人生重心的選項（現在的重心還能選，就排第一個＝照舊）。</summary>
    private IReadOnlyList<LifeFocus> FocusChoices()
    {
        var all = AvailableFocuses();
        return all.Where(f => f.Name == _focus).Concat(all.Where(f => f.Name != _focus)).ToList();
    }

    /// <summary>態-15：可選的人生重心——沒寫適用身分的給自由人；奴隸只能選寫了「奴隸」的。</summary>
    private IReadOnlyList<LifeFocus> AvailableFocuses()
    {
        var open = _catalog.Focuses.Where(f => f.Ranks.Length == 0 ? Character.Rank != SocialRank.Slave : SocialRank.Expand(f.Ranks).Contains(Character.Rank)).ToList();
        // 組-2：在組織裡只剩效忠、脫離與不衝突的；淪為奴隸之類的處境選不到這些時，照一般的選。
        var allowed = open.Where(FocusAllowed).ToList();
        return allowed.Count > 0 ? allowed : open.Where(f => Orgs.OfFocus(f.Name) is null && f.Name is not (Orgs.LeaveFocus or Arcs.Focus or Arcs.LeaveFocus)).ToList();
    }

    /// <summary>
    /// 態-15：奴隸在少年以後，只會遇到明寫適用於奴隸的事件（身分條件含奴隸、或重心是奴隸的重心）與世界事件；童年事件照常。
    /// </summary>
    private bool SlaveMaySee(LifeEvent e, string stage)
    {
        if (Character.Rank != SocialRank.Slave || (stage is "幼年" or "少年" && e.Stage != "少年起"))
            return true;
        if (e.Conditions.Any(c => c.Key == "世界"))
            return true;
        if (e.Focus is { } f && _catalog.Focuses.FirstOrDefault(x => x.Name == f) is { Ranks.Length: > 0 })
            return true;
        return e.Conditions.Any(c => c.Key == "身分" && c.Op == "=" && SocialRank.Expand(c.Value).Contains(SocialRank.Slave));
    }

    private LifePrompt DeathPrompt()
    {
        var c = Character;
        var lines = new List<string>
        {
            $"第 {Year} 年，{c.Name}{DeathText(c.CauseOfDeath, "離開人世")}，享年 {Age} 歲。",
            $"世人記得你是{Remembered(c)}。",
            Trajectory(), // 承-27
            $"遺產 {c.Gold} 金幣",
            $"熟練：{(c.Proficiencies.Count == 0 ? "無" : string.Join("、", c.TrainedSkillLabels(x => LifeText.Mark("技能", x))))}",
            $"特質：{(c.Traits.Count == 0 ? "無" : string.Join("、", c.Traits.Select(x => LifeText.Mark("特質", x))))}",
            $"專長：{(c.Feats.Count == 0 ? "無" : string.Join("、", c.Feats.Select(x => LifeText.Mark("專長", x))))}",
            $"遺物：{(c.Items.Count == 0 ? "無" : string.Join("、", c.Items.Distinct().Select(x => LifeText.Mark("道具", x))))}",
            $"稱號：{(c.Titles.Count == 0 ? "無" : string.Join("、", c.Titles.Select(x => LifeText.Mark("稱號", x))))}",
            $"部屬：{(c.Followers.Count == 0 ? "無" : string.Join("、", c.Followers.Select(x => LifeText.Mark("部屬", x))))}",
            // 承-3、承-5：活著的子女與繼承人。
            $"子女：{(LivingChildren.Count == 0 ? "無" : string.Join("、", LivingChildren.Select(k => $"{k.Name}（{(k.Sex == DemoTempSex.Female ? "女" : "男")}，{AgeOf(k)} 歲{(k == LawHeir ? "，繼承人" : "")}）")))}",
        };
        lines.AddRange(PeopleEpilogue()); // 承-24
        lines.AddRange(LegacyLines()); // 承-29
        lines.AddRange(DeedLines()); // 業-4、業-5
        lines.Add("");
        lines.Add("── 生平 ──");
        lines.AddRange(c.Biography);
        return new LifePrompt("這一生", lines, Array.Empty<LifeChoice>());
    }

    private static readonly System.Text.RegularExpressions.Regex RankChangeLine = new(@"^\d+ 歲：(?:身分成為|身分變回|受封為)(?<r>[^。，]+)。"); // 只看自己的（家人受封的消息是「○ 歲：母親…受封為騎士。」）

    /// <summary>承-27（2026-12-31）：結算時一句話說完這一生身分的起落（從生平裡的身分變化整理出來）。</summary>
    private string Trajectory()
    {
        var c = Character;
        var start = SocialRank.AtBirth(c.Birth);
        var seq = new List<string> { start };
        foreach (var line in c.Biography)
        {
            var m = RankChangeLine.Match(line);
            var r = m.Success ? m.Groups["r"].Value : line.Contains("不再當兵，成了流民") || line.Contains("被收留，不再是奴隸") ? "流民" : null;
            if (r is not null && SocialRank.Level(r) >= 0 && r != seq[^1])
                seq.Add(r);
        }
        if (c.Rank != seq[^1])
            seq.Add(c.Rank);
        var origin = BirthStatuses.Name(c.Birth.Status);
        var head = $"你生在{origin}之家";
        if (seq.Count == 1)
            return $"{head}，一輩子都是{c.Rank}。";
        var final = seq[^1];
        var middle = seq.Skip(1).Take(seq.Count - 2).Where(r => r != final && r != start).Distinct().ToList(); // 「生在流民之家，做過士兵、流民」：出身的身分不再列一次
        var top = SocialRank.Level(final) > SocialRank.Level(start) && seq.All(r => SocialRank.Level(r) <= SocialRank.Level(final))
            && (SocialRank.Expand("上流").Contains(final) || start is "奴隸" or "流民"); // 平民的行業不分高低（態-21），換行業不算「做到了」
        var lead = start == origin || origin == "貴族" && SocialRank.Peerage.Contains(start) ? head : $"{head}，從{start}做起";
        return $"{lead}{(middle.Count > 0 ? $"，做過{string.Join("、", middle)}" : "")}，{(top ? "最後做到了" : "最後是")}{final}。";
    }

    internal string TrajectoryForTest() => Trajectory();

    /// <summary>【TEMP】態-9：結算時以文字描述世人怎麼記得你（不給數字）。</summary>
    private static string Remembered(Character c) => (c.GoodFame - c.BadFame) switch
    {
        > 5 when c.Morality <= -20 => "一位受人敬重的人——只有少數人知道你不為人知的另一面",
        > 5 => "一位仁義之士",
        < -5 => "一個惡名昭彰的人",
        _ when c.Morality >= 40 => "一個默默行善的好人",
        _ when c.Morality <= -40 => "一個沒人看清的人",
        _ => "一個平凡的人",
    };

    /// <summary>世界事件的敘述（去掉引擎記錄的「第 N 天｜」前綴）。</summary>
    /// <summary>
    /// 時-15：這一段家鄉學會的新知識是哪一類。凍結的世界（試玩、測試）只有世界記號、沒有史書的消息，
    /// 照日子輪流給一類，每一類的事件都測得到。沒有新知識＝null。
    /// </summary>
    private string? KnowledgeKindNow()
    {
        if (WorldNewsText.KnowledgeKind(_worldNews.GetValueOrDefault("新知識")) is { } kind)
            return kind;
        if (!_worldFlags.Contains("新知識") && !(_current?.Conditions.Any(c => c is { Key: "世界", Value: "新知識" }) ?? false))
            return null;
        return WorldNewsText.KnowledgeKinds[(int)(_days / 7 % WorldNewsText.KnowledgeKinds.Count)];
    }

    /// <summary>時-15：{世界事件}——給玩家看的一句話（2026-12-25：不再直接用史書原文）。</summary>
    private static string NewsText(DemoSettlementEvent e) => WorldNewsText.For(e);

    private static string CheckTerm(string check) => LifeText.Mark(Rules.Skill(check) is null ? "屬性" : "技能", check);

    /// <summary>15-1（2026-12-30）：標題也可以寫 {族:鍵} 這類替換字（〈剛來的{族:族人}〉；之前畫面上直接印出大括號）。</summary>
    private string TitleOf(LifeEvent e) => e.Title.Contains('{') ? LifeText.Plain(Format(e.Title)) : e.Title;

    private string Format(string text)
    {
        var c = Character;
        text = FormatPerson(text).Replace("{名字}", c.Name).Replace("{父親}", "父親" + LifeText.Mark("人物", c.Birth.Father.Name)).Replace("{母親}", "母親" + LifeText.Mark("人物", c.Birth.Mother.Name)) // 15-1（2026-12-30）：讀的人不一定記得名字
            .Replace("{聚落}", LifeText.Mark("地點", c.Birth.SettlementName)).Replace("{年齡}", Age.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Replace("{所在地}", LifeText.Mark("地點", HereName))
            .Replace("{君主}", RulerName())
            .Replace("{統治者}", World.RulerLine(Here) is { Length: > 0 } r ? r : "這裡不屬於任何國度。")
            .Replace("{世界事件}", _currentNewsText ?? "")
            .Replace("{天災}", _currentDisaster ?? "災難")
            .Replace("{事件地點}", LifeText.Mark("地點", _currentNewsPlace ?? c.Birth.SettlementName))
            .Replace("{身分}", c.Rank).Replace("{種族}", c.Birth.Race);
        // 教-9：{邪神}、{教派}＝你現在的邪教；{當地邪教}＝所在聚落的邪教信仰。
        if (text.Contains('{'))
            text = text.Replace("{邪神}", c.Cult is { } cult ? LifeText.Mark("邪神", cult.God.God) : "邪神").Replace("{教派}", c.Cult?.Name ?? "邪教")
                .Replace("{當地邪教}", text.Contains("{當地邪教}", StringComparison.Ordinal) ? LocalCult()?.Faith ?? "邪教" : "");
        // 團-1：{騎士團}＝你的騎士團（不在騎士團裡＝所在地信仰的騎士團）。
        if (text.Contains("{騎士團}", StringComparison.Ordinal))
            text = text.Replace("{騎士團}", OrderText);
        if (text.Contains("{商會}", StringComparison.Ordinal))
            text = text.Replace("{商會}", HouseText); // 商-1
        if (text.Contains("{叛逃組織}", StringComparison.Ordinal))
            text = text.Replace("{叛逃組織}", DesertedText); // 組-6
        text = FillArcText(text); // 線-8
        // 態-14：依目前身分換的文字，例：{爵:聯姻對象}；族-12：依種族換的文字，例：{族:長者}。
        return RaceText.Fill(RankText.Fill(text, c.Rank), c.Birth.Race);
    }

    // ── 規則細節 ──

    /// <summary>受傷；致命時若持有能回復健康的消耗品就自動用掉（參-3，例：治療藥水）。</summary>
    // ── 物-1、物-3：穿戴 ──

    private GlossaryEntry? ItemEntry(string item) => _catalog.Glossary.TryGetValue(("道具", item), out var g) ? g : null;

    private bool IsCursed(string item) => ItemEntry(item)?.Cursed == true;

    /// <summary>物-1：拿到裝備時，那一欄有空位或它比較好就換上；詛咒裝備一定穿上（除非那一欄全是詛咒）。</summary>
    private void Wear(string item, List<string> result)
    {
        if (ItemEntry(item) is not { Wearable: true } g || Character.Equipped.Contains(item))
            return;
        var worn = Character.Equipped.Where(n => ItemEntry(n)?.Slot == g.Slot).ToList();
        if (worn.Count < Gear.Capacity(g.Slot))
        {
            Character.Equipped.Add(item);
            result.Add(g.Cursed ? $"你穿上了{LifeText.Mark("道具", item)}——它一碰到你，就再也脫不下來了。" : $"你穿戴上了{LifeText.Mark("道具", item)}。");
            return;
        }
        var weakest = worn.Where(n => !IsCursed(n)).OrderBy(n => Gear.Score(ItemEntry(n)!)).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        if (weakest is null)
        {
            result.Add($"身上的詛咒裝備卸不下來，{LifeText.Mark("道具", item)}只能收進背包。");
            return;
        }
        if (!g.Cursed && Gear.Score(g) <= Gear.Score(ItemEntry(weakest)!))
            return;
        Character.Equipped.Remove(weakest);
        Character.Equipped.Add(item);
        result.Add(g.Cursed
            ? $"你換上了{LifeText.Mark("道具", item)}——它一碰到你，就再也脫不下來了。"
            : $"你換上了{LifeText.Mark("道具", item)}，把{LifeText.Mark("道具", weakest)}收進背包。");
    }

    /// <summary>物-1：拿掉某件裝備後，從背包挑最好的（不挑詛咒裝備）補上那一欄。</summary>
    private void Refill(string removed, List<string> result)
    {
        if (ItemEntry(removed) is not { Wearable: true } g)
            return;
        while (Character.Equipped.Count(n => ItemEntry(n)?.Slot == g.Slot) < Gear.Capacity(g.Slot)
            && Character.Items.Distinct().Where(n => !Character.Equipped.Contains(n) && ItemEntry(n) is { Wearable: true, Cursed: false } e && e.Slot == g.Slot)
                .OrderByDescending(n => Gear.Score(ItemEntry(n)!)).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault() is { } next)
        {
            Character.Equipped.Add(next);
            result.Add($"你換上了{LifeText.Mark("道具", next)}。");
        }
    }

    private void Hurt(int amount, string cause, List<string>? result = null, int? maim = null)
    {
        if (HasRule("傷減半"))
            amount = (amount + 1) / 2; // 賦-8 規則「傷減半」
        var before = MaxHealth;
        Character.Health = Math.Max(0, Character.Health - amount);
        if (Character.Health > 0 && _fight is { } fight)
            fight.WorstHit = Math.Max(fight.WorstHit, amount); // 態-22：戰鬥中受的傷，打完才算傷勢
        else if (Character.Health > 0)
            Injure(amount, before, cause + string.Concat(result?.TakeLast(3) ?? Array.Empty<string>()), result); // 態-22
        // 戰-10：重傷可能落下殘疾（戰鬥以外：一次損失夠多才算）。
        var percent = maim ?? (amount >= TempMaimOtherHit ? TempMaimOtherPercent : 0);
        if (Character.Health > 0 && Character.Health <= TempMaimHealth && percent > 0)
            Maim(percent, result);
        while (Character.Health == 0 && Character.Items
            .FirstOrDefault(i => _catalog.Glossary.TryGetValue(("道具", i), out var g) && g.Consume.Any(e => e.Key == "健康" && e.Amount > 0)) is { } potion)
        {
            Character.Items.Remove(potion);
            foreach (var e in _catalog.Glossary[("道具", potion)].Consume)
                if (e.Key == "健康")
                    Character.Health = Math.Min(MaxHealth, Character.Health + e.Amount);
            result?.Add($"千鈞一髮之際，你用了{LifeText.Mark("道具", potion)}，撐了過來。");
        }
        if (Character.Health == 0 && TakeStand())
        {
            Character.Health = 1;
            result?.Add("你倒下了，又咬著牙站了起來。"); // 賦-8 規則「不倒」
        }
        if (Character.Health == 0 && Undying(cause))
        {
            Character.Health = 1;
            result?.Add(Immortal ? "你倒下了，又站了起來。不死之身不會死去。" : UndyingText); // 物-4、血-2
        }
        if (Character.Health == 0)
            Die(cause);
    }

    /// <summary>物-4：不老不死（真神）。</summary>
    public bool Immortal => Character.GearMax("不老不死", _catalog) > 0;

    /// <summary>死因的說法：「年老」這類名詞寫成「因年老去世」；「死在競技場上」「被處決」這類本身就是說法，照寫。</summary>
    internal static string DeathText(string cause, string verb)
        => cause is "年老" or "傷病" or "叛亂失敗" || cause.Length == 0 ? $"因{(cause.Length == 0 ? "不明的原因" : cause)}{verb}" : cause;

    private void Die(string cause)
    {
        if (!Character.Alive)
            return;
        SlainBy(); // 人-15
        Character.Alive = false;
        Character.CauseOfDeath = cause;
        Character.Biography.Add($"{Age} 歲：{DeathText(cause, "去世")}。");
        _pending.Clear();
        CheckDeeds(null); // 業-4：壽終正寢
        Pass();
    }

    // ── 權-7、權-8：玩家在歷史引擎裡的領袖身分 ──

    /// <summary>玩家成為某聚落的具名領袖（原本的領袖讓位）。</summary>
    private void Crown(int settlementId, List<string>? result = null)
    {
        World.IssueDecree(DemoDecreeKind.Crown, settlementId, $"{Character.Name}成為{Places.NameOf(World, settlementId)}的主人",
            Character.Name, Character.Sex, DemoCohortDemography.YearOfDay(_birthWorldDay));
        // 權-17（2026-12-31 讀完整人生：寵臣毒死國王坐上王座，同一年還在自己的國度上了通緝告示、被「新王的密探」盯上）：
        // 成了這裡的主人，這裡對你的通緝就作廢；在宮裡當差的身分也跟著結束。
        var c = Character;
        var realm = Places.RealmOf(World, settlementId);
        if (c.Wanted.RemoveAll(w => w.Realm == realm) > 0)
            c.Biography.Add($"{Age} 歲：成了這裡的主人，{Places.NameOf(World, realm)}對你的通緝作廢了。");
        if (c.Loyalty == "宮廷" && Orgs.Of("宮廷") is { } court)
        {
            c.Biography.Add($"{Age} 歲：坐上了王座，不再在宮裡當差。");
            Quit(court, result ?? new List<string>());
            SyncOrgs(result ?? new List<string>());
        }
    }

    internal void CrownForTest() => Crown(Here);

    /// <summary>玩家在歷史引擎裡還擔任領袖的聚落（即位過、還沒辭世）。</summary>
    public IReadOnlyList<int> RuledSettlements => World.Decrees.Where(d => d.Person == Character.Name && d.Kind is DemoDecreeKind.Crown or DemoDecreeKind.Passing)
        .GroupBy(d => d.SettlementId).Where(g => g.Last().Kind == DemoDecreeKind.Crown).Select(g => g.Key).ToArray();

    /// <summary>
    /// 權-7：開拓詔令的結果。新聚落建好了：玩家搬過去、即位（世界記號「建城成功」）；那一週沒有出發（找不到空地或人不夠）：
    /// 世界記號「建城失敗」。還在路上就再等。
    /// </summary>
    private void CheckFounding()
    {
        if (!Character.Flags.Contains("開拓中") || World.Decrees.LastOrDefault(d => d.Kind == DemoDecreeKind.Found && d.Person == Character.Name) is not { } decree
            || decree.Week > World.CommittedWeeks)
            return;
        var (departed, founded) = World.FoundingOutcome(decree);
        if (departed && founded is null)
            return;
        Character.Flags.Remove("開拓中");
        if (founded is { } id && Places.Living(World, id))
        {
            MoveTo(id, "帶著追隨者開拓新家");
            Tally("建城"); // 業-4
            Crown(id);
            _worldFlags.Add("建城成功");
        }
        else
        {
            _worldFlags.Add("建城失敗");
        }
    }

    /// <summary>權-10：玩家在位時統治的國度（頂層聚落；不在位＝null）。</summary>
    public int? RealmTop
    {
        get
        {
            if (!Character.Alive)
                return null;
            // 權-10：只有一國之君才開朝會、定國策、宣戰——玩家統治的聚落要是國度的頂層或王座所在（被併成臣屬就不算）。
            var realms = World.Realms();
            foreach (var seat in RuledSettlements.Where(id => Places.Living(World, id)))
            {
                var top = DemoRealms.Top(seat, realms.Liege);
                if (seat == top || seat == realms.Seat(top))
                    return top;
            }
            return null;
        }
    }

    /// <summary>權-14：宣戰詔令有沒有真的開打（那一週沒有宣戰紀錄＝找不到能打的鄰國，世界記號「出兵未成」）。</summary>
    private void CheckWar()
    {
        if (!Character.Flags.Contains("出兵中") || World.Decrees.LastOrDefault(d => d.Kind == DemoDecreeKind.War && d.Policy != DemoDecree.HolyWar && d.Person == Character.Name) is not { } decree
            || decree.Week > World.CommittedWeeks)
            return;
        Character.Flags.Remove("出兵中");
        var started = World.WeekReports().Where(w => w.Week == decree.Week).SelectMany(w => w.Events)
            .FirstOrDefault(e => e.Kind == DemoSettlementEventKind.WarDeclared && e.Cause.StartsWith(decree.Cause, StringComparison.Ordinal));
        if (started is null)
        {
            _worldFlags.Add("出兵未成");
            Character.Counters["出兵未成"] = Character.Counters.GetValueOrDefault("出兵未成") + 1;
            // 為什麼沒打起來（試玩報告用）：天下沒有別的國度、自己正在打仗、其他。
            var realms = World.Realms();
            var mine = DemoRealms.Top(decree.SettlementId, realms.Liege);
            var why = !World.Sites.Settlements.Any(s => Places.Living(World, s.Id) && DemoRealms.Top(s.Id, realms.Liege) != mine) ? "出兵未成：天下無敵手"
                : realms.Wars.Values.Any(w => w.AttackerId == mine || w.DefenderId == mine) ? "出兵未成：正在打仗"
                : World.Era == DemoEra.Hope ? "出兵未成：還沒有國家" : "出兵未成：其他";
            Character.Counters[why] = Character.Counters.GetValueOrDefault(why) + 1;
            return;
        }
        Character.Counters["出兵"] = Character.Counters.GetValueOrDefault("出兵") + 1;
        _warAttacker = (int)started.SettlementId;
        _warSince = decree.Week;
    }

    private int _warAttacker;
    private int _warSince;

    /// <summary>權-14：玩家下令打的仗怎麼結束的（戰報寫進傳記，計數：戰勝、戰敗、白和平）。</summary>
    private void TrackWar()
    {
        if (_warAttacker == 0)
            return;
        foreach (var e in World.WeekReports().Where(w => w.Week > _warSince).SelectMany(w => w.Events))
        {
            var mine = e.Kind == DemoSettlementEventKind.WarEnded && e.SettlementId == _warAttacker
                || e.Kind == DemoSettlementEventKind.Conquered && (e.Count == _warAttacker || e.Cause.Contains(Character.Name, StringComparison.Ordinal));
            if (!mine)
                continue;
            var outcome = e.Kind == DemoSettlementEventKind.Conquered && e.Count == _warAttacker ? "戰勝"
                : e.Cause.Contains("白和平", StringComparison.Ordinal) ? "白和平" : "戰敗";
            Character.Counters[outcome] = Character.Counters.GetValueOrDefault(outcome) + 1;
            Character.Biography.Add($"{Age} 歲：戰報——{e.Cause}");
            _warAttacker = 0;
            return;
        }
        _warSince = Math.Max(_warSince, World.CommittedWeeks - 1);
    }

    /// <summary>玩家死了（或昇神）：他的領袖位子照當地繼承法傳下去。</summary>
    private void Pass()
    {
        WriteLegend(); // 業-9
        ReleaseRelics(); // 匠-5
        _ruledAtDeath = RuledSettlements;
        foreach (var id in RuledSettlements)
            World.IssueDecree(DemoDecreeKind.Passing, id, $"{Character.Name}辭世", Character.Name, Character.Sex, DemoCohortDemography.YearOfDay(_birthWorldDay));
    }

    /// <summary>【TEMP】態-20：天生的性格。每條刻度＝種族傾向＋（－10～＋10）；再挑一、兩條天生偏向某一邊 20～40。
    /// 用獨立的亂數（同一個人生編號加「#性格」），不影響其他抽選。</summary>
    private void BornTemperament(PlayerCharacter player, NewLifeOptions options)
    {
        var temper = EntityLocalRandom.Create(RngRegistry.Create(options.Seed), EntityId.From(checked((ulong)Math.Max(1, player.SettlementId))),
            RngStreams.Character, $"{RngNamespace}#{options.StartNumber}#性格");
        ulong draws = 0;
        int Roll(int n) => (int)(temper.GetUInt64(draws++) % (ulong)n);
        var keys = new[] { "秩序", "勇敢", "謙遜", "清廉" };
        foreach (var k in keys)
            Temperament.Add(Character, k, Race.Leans.GetValueOrDefault(k) + Roll(21) - 10);
        var marked = 1 + Roll(2);
        foreach (var k in keys.OrderBy(_ => Roll(1000)).Take(marked))
            Temperament.Add(Character, k, (Roll(2) == 0 ? 1 : -1) * (20 + Roll(21)));
    }

    /// <summary>判-3：天賦＝4d6 去掉最低一顆（3～18）。</summary>
    private int RollAbility()
    {
        var dice = Enumerable.Range(0, 4).Select(_ => Next(6) + 1).OrderBy(d => d).ToArray();
        return Rules.Talent(dice[1] + dice[2] + dice[3]);
    }

    private LifeEvent Weighted(IReadOnlyList<LifeEvent> events)
    {
        var total = events.Sum(e => Math.Max(1, e.Weight) * Boost(e) * Relevance(e)); // 晉-2、承-20、時-23
        var roll = Next(total);
        foreach (var e in events)
        {
            roll -= Math.Max(1, e.Weight) * Boost(e) * Relevance(e);
            if (roll < 0)
                return e;
        }
        return events[^1];
    }

    private int Next(int count) => (int)(_random.GetUInt64(_draws++) % (ulong)count);

    private bool Roll(double p) => Next(1_000_000) < (int)Math.Round(p * 1_000_000);

    /// <summary>【TEMP】態-3：起始金幣。</summary>
    private static long StartingGold(BirthStatus status) => status switch
    {
        BirthStatus.Merchant => 30,
        BirthStatus.SlaveTrader => 40,
        BirthStatus.Slave => 0,
        BirthStatus.Vagrant => 0,
        BirthStatus.Noble => 100,
        BirthStatus.Royal => 300,
        BirthStatus.Artisan => 10,
        BirthStatus.Peasant => 5,
        _ => 8,
    };

}
