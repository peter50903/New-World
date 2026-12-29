using System.Globalization;
using System.Text;
using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>參-11：自動試玩的設定。</summary>
public sealed record PlaytestOptions
{
    /// <summary>模擬幾個人生。</summary>
    public int Lives { get; init; } = 300;

    public ulong Seed { get; init; } = 7;
    public DemoMapSize MapSize { get; init; } = DemoMapSize.Small;
    public int PrehistoryYears { get; init; } = 40;

    /// <summary>一生最多幾個選擇（超過就當成卡住）。</summary>
    public int MaxChoices { get; init; } = 5000;

    /// <summary>【TEMP】參-11：同一歲連做幾個選擇還沒長一歲，就當成原地打轉（停下、算卡住）。</summary>
    public int TempLoopChoices { get; init; } = 80;

    /// <summary>【TEMP】凍結世界時，每段每個世界記號出現的機率（千分比）；罕見的大事（魔王崛起、帝國建立…）另用 <see cref="RareWorldFlagPermille"/>。</summary>
    public int WorldFlagPermille { get; init; } = 40;

    public int RareWorldFlagPermille { get; init; } = 3;

    /// <summary>
    /// 參-11（2026-12-13）：凍結世界時改用會動的世界實測的頻率（成年後每段、千分比）；表上沒有的才用 <see cref="WorldFlagPermille"/>、<see cref="RareWorldFlagPermille"/>。
    /// 關掉（false）就回到一律的頻率。
    /// </summary>
    public bool MeasuredWorldFlags { get; init; } = true;

    /// <summary>【TEMP】參-11：會動的世界實測的世界記號頻率（‰，成年後每段）。來源見 <see cref="MeasuredSource"/>。</summary>
    public static readonly IReadOnlyDictionary<string, double> MeasuredPermille = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["國度開戰"] = 273.9, ["屠龍"] = 149.5, ["篡位"] = 120.7, ["統治者更替"] = 95.5, ["附近出現地城"] = 86.5, ["魔物來襲"] = 84.7,
        ["信仰變動"] = 46.8, ["天災"] = 45, ["新知識"] = 45, ["內戰"] = 28.8, ["龍患"] = 25.2, ["家鄉被征服"] = 18, ["附近有龍巢"] = 16.2,
        ["新建築"] = 14.4, ["戰爭結束"] = 9, ["家鄉饑荒"] = 7.2,
    };

    /// <summary>實測的來源。18 個人生在同一個世界的同一段歷史裡，政治類（開戰、篡位）反映的是這個世界的局勢；小地圖太擠（龍患 167‰、天災 137‰）不採用。</summary>
    public const string MeasuredSource = "會動的世界、種子 7、中地圖、前史 100 年、18 生、成年後 555 段（2026-12-13）";

    /// <summary>參-11：凍結世界時這個世界記號每段出現的機率（‰）。實測表上沒有（會動的世界裡沒遇到）的，用罕見大事的頻率，讓它的事件也測得到。</summary>
    public double PermilleOf(string flag) => MeasuredWorldFlags
        ? Math.Max(RareWorldFlagPermille, MeasuredPermille.GetValueOrDefault(flag))
        : RareWorldFlags.Contains(flag) ? RareWorldFlagPermille : WorldFlagPermille;

    /// <summary>參-11：會動的世界——每個人生從同一個世界的存檔讀出自己的一份，世界照常往前跑（戰爭、開拓、詔令都會真的發生；慢，人生數要少）。</summary>
    public bool Live { get; init; }

    /// <summary>參-11：君主開局——成年後的第一段就在所在地建國、即位（測朝會、國策、戰爭）。</summary>
    public bool Rulers { get; init; }

    /// <summary>會動的世界裡，成年後最多跑幾段就收尾（不算卡住；0＝跑到死）。</summary>
    public int LivePeriods { get; init; } = 40;

    /// <summary>參-14：一生結束後接續子女，最多幾代（1＝不接續）。</summary>
    public int Generations { get; init; } = 1;

    /// <summary>參-23：會動的世界裡同時跑幾個人生（各自一份世界；報告和一個一個跑的相同）。凍結世界一律一個一個跑。</summary>
    public int Parallel { get; init; } = 1;

    /// <summary>參-25：世界庫的資料夾（有 index.json 與 world-種子.json.gz）。有設就讀出 <see cref="Seed"/> 那個世界，不自己生成前史。</summary>
    public string? LibraryDir { get; init; }

    /// <summary>罕見的世界大事：一生多半遇不到一次。</summary>
    public static readonly IReadOnlySet<string> RareWorldFlags = new HashSet<string>(StringComparer.Ordinal)
    {
        "魔王崛起", "帝國建立", "篡位", "內戰", "家鄉被征服", "家鄉成遺跡",
    };
}

/// <summary>
/// 參-11：自動試玩。世界只生成一次並凍結（世界事件改成隨機丟世界記號），模擬大量人生：
/// 三種玩法輪流（隨便選、偏好善行、偏好惡行），種族在這個世界住得到的種族間輪流、出身隨機。
/// 統計事件與選項有沒有出現、檢定成功率、死因、結局（身分、位階、專長、屬性、金幣）、記號，寫成報告。
/// 同樣的設定＝同樣的報告。
/// </summary>
public static class Playtest
{
    public static PlaytestReport Run(PlaytestOptions options, LifeCatalog? catalog = null, Action<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        catalog ??= LifeCatalog.Default;
        DemoObserverWorld world;
        NewLifeOptions start;
        if (options.LibraryDir is { } dir)
        {
            // 參-25：從世界庫讀出這個種子的世界；地圖與前史照世界庫。
            var (loaded, entry) = LoadLibraryWorld(dir, options.Seed);
            var size = Enum.GetValues<DemoMapSize>().FirstOrDefault(m => DemoMapSizes.Name(m) == entry.MapSize, WorldLibrary.TempMapSize);
            options = options with { MapSize = size, PrehistoryYears = entry.PrehistoryYears };
            start = new NewLifeOptions { Seed = options.Seed, MapSize = options.MapSize, PrehistoryYears = options.PrehistoryYears, StartNumber = 1 };
            world = NewLifeStarter.Born(loaded, start).World;
        }
        else
        {
            start = new NewLifeOptions { Seed = options.Seed, MapSize = options.MapSize, PrehistoryYears = options.PrehistoryYears, StartNumber = 1 };
            world = NewLifeStarter.Start(start).World;
        }
        var places = NewLifeStarter.BirthPlaces(world);
        var living = RaceProfile.Names.Where(r => places.Any(p => p.RaceOdds.GetValueOrDefault(r) > 0)).ToList();
        var races = RaceProfile.Names;
        var report = new PlaytestReport(options, catalog, living);
        // 參-11：會動的世界——每個人生讀出同一個世界的一份副本（存檔一次、讀檔多次）。
        var baseSave = options.Live ? world.ExportTempSave() : null;
        // 參-23：會動的世界可以同時跑好幾個人生（各自一份世界），報告依人生順序合併，和一個一個跑的逐字相同。
        var workers = options.Live ? Math.Clamp(options.Parallel, 1, options.Lives) : 1;
        if (workers == 1)
        {
            for (var i = 0; i < options.Lives; i++)
            {
                var lineWorld = baseSave is not null ? DemoObserverWorld.ImportPreverifiedTempSave(baseSave) : world;
                progress?.Invoke(i);
                RunLine(i, options, catalog, start, races, living, lineWorld, report);
            }
            return report;
        }
        var parts = new PlaytestReport[options.Lives];
        var next = -1;
        var finished = 0;
        Exception? failure = null;
        var threads = Enumerable.Range(0, workers).Select(_ => new Thread(() =>
        {
            try
            {
                for (int i; Volatile.Read(ref failure) is null && (i = Interlocked.Increment(ref next)) < options.Lives;)
                {
                    var part = new PlaytestReport(options, catalog, living);
                    RunLine(i, options, catalog, start, races, living, DemoObserverWorld.ImportPreverifiedTempSave(baseSave!), part);
                    parts[i] = part;
                    lock (parts)
                        progress?.Invoke(++finished);
                }
            }
            catch (Exception e)
            {
                Interlocked.CompareExchange(ref failure, e, null);
            }
        }, TempWorkerStackBytes)).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());
        if (failure is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        foreach (var part in parts)
            report.MergeFrom(part);
        return report;
    }

    /// <summary>【TEMP】參-23：平行跑人生的執行緒堆疊（和主執行緒一樣寬裕）。</summary>
    private const int TempWorkerStackBytes = 16 * 1024 * 1024;

    /// <summary>參-11、參-14：一條人生線——出生、一代一代玩到結束，全部記進 <paramref name="report"/>。</summary>
    /// <summary>參-25：世界庫裡這個種子的世界在哪個檔案；沒有就說明有哪些種子。</summary>
    public static (string Path, WorldLibraryEntry Entry) FindLibraryWorld(string dir, ulong seed)
    {
        var indexPath = Path.Combine(dir, WorldLibrary.IndexFileName);
        if (!File.Exists(indexPath))
            throw new FileNotFoundException($"世界庫的資料夾裡沒有 {WorldLibrary.IndexFileName}：{dir}");
        var entries = WorldLibrary.ReadIndex(File.ReadAllText(indexPath));
        var entry = entries.FirstOrDefault(e => e.Seed == seed)
            ?? throw new FileNotFoundException($"世界庫裡沒有種子 {seed} 的世界；有的種子：{string.Join("、", entries.Select(e => e.Seed))}。");
        var path = Path.Combine(dir, entry.FileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"世界庫的資料夾裡沒有 {entry.FileName}：{dir}");
        return (path, entry);
    }

    private static (DemoObserverWorld World, WorldLibraryEntry Entry) LoadLibraryWorld(string dir, ulong seed)
    {
        var (path, entry) = FindLibraryWorld(dir, seed);
        return (WorldLibrary.LoadFromLibrary(path, entry), entry);
    }

    private static void RunLine(int i, PlaytestOptions options, LifeCatalog catalog, NewLifeOptions start, IReadOnlyList<string> races,
        List<string> living, DemoObserverWorld world, PlaytestReport report)
    {
        var policy = (Policy)(i % 3);
        var random = new Dice(options.Seed, i);
        // 六族輪流；這個世界住不到的種族，就照常出生後把種族改掉（外族待遇看當地）。
        var race = races[i / 3 % races.Count];
        var life = start with { StartNumber = (ulong)i + 1, Race = living.Contains(race) ? race : null };
        LifeSession session;
        try
        {
            var born = NewLifeStarter.Born(world, life);
            if (born.Player.Race != race)
                born = born with { Player = born.Player with { Race = race } };
            session = LifeSession.Start(born, life, catalog);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            report.Crash(i, "出生", e);
            return;
        }
        // 參-14：一生結束後接續子女，最多 Generations 代。
        for (var generation = 1; ; generation++)
        {
            session.FrozenWorld = !options.Live;
            if (!options.Live)
                session.ExtraWorldFlags = () => LifeSession.WorldFlags
                    .Where(f => random.Next(100000) < options.PermilleOf(f) * 100).ToArray();
            var presented = new HashSet<string>(StringComparer.Ordinal);
            session.OnPresent = (e, opts) => report.Presented(e, opts, presented);
            session.OnResolve = report.Resolved;
            session.OnWorldFlags = report.WorldFlagsSeen;
            session.OnSituation = report.SituationSeen; // 時-22
            session.OnUnrest = report.UnrestSeen; // 怨-6
            ChildInfo? next = null;
            try
            {
                var crowned = generation > 1;
                var adultPeriods = 0;
                var lastAge = session.Age;
                var loopAge = session.Age;
                var loopStart = session.ChoicesMade;
                var looped = false;
                while (!session.Ended && session.ChoicesMade < options.MaxChoices)
                {
                    if (session.Age != loopAge)
                    {
                        loopAge = session.Age;
                        loopStart = session.ChoicesMade;
                    }
                    else if (session.ChoicesMade - loopStart > options.TempLoopChoices)
                    {
                        report.Looped(i, generation, session); // 參-11：原地打轉
                        looped = true;
                        break;
                    }
                    if (options.Rulers && !crowned && session.Age >= session.AdultYears)
                    {
                        session.ApplyForTest("身分:男爵;建國"); // 參-11：君主開局
                        crowned = true;
                    }
                    if (session.Ageless && session.Age >= PlaytestReport.AgelessYears)
                        break; // 血-2、物-4：不老的人生（純血、始祖、真神）活到這裡就收尾，不算卡住
                    if (session.Age != lastAge && session.Age >= session.AdultYears)
                    {
                        lastAge = session.Age;
                        if (options.Live && options.LivePeriods > 0 && ++adultPeriods > options.LivePeriods)
                            break;
                    }
                    Shop(session); // 市-1：傷重、染疫、被詛咒時上市集花錢
                    report.Chose(session); // 參-19：這個選擇是什麼
                    var pick = Pick(session, policy, random);
                    // 參-16：這個選擇帶來的偉業與道具記在哪個事件、哪個選項上。
                    var source = session.PresentedEvent is { } shown
                        ? $"{shown.Id}〈{shown.Title}〉「{LifeText.Plain(session.Prompt.Choices[pick].Text)}」"
                        : $"（{session.Prompt.Title}）";
                    var deedsBefore = session.Character.Deeds.Count;
                    var itemsBefore = session.Character.Items.ToHashSet(StringComparer.Ordinal);
                    session.Choose(pick);
                    report.Gained(source, session.Character.Deeds.Skip(deedsBefore),
                        session.Character.Items.Where(i => !itemsBefore.Contains(i)).Distinct(StringComparer.Ordinal));
                }
                next = session.Ended && generation < options.Generations ? session.LawHeir ?? session.LivingChildren.FirstOrDefault() : null;
                report.Finished(session, policy, capped: options.Live && !looped && !session.Ended && session.ChoicesMade < options.MaxChoices,
                    generation: generation, lastOfLine: next is null, seen: presented);
            }
            catch (Exception e)
            {
                report.Crash(i, $"第 {generation} 代 {session.Age} 歲、第 {session.ChoicesMade} 個選擇（{session.Prompt.Title}）", e);
            }
            if (next is null)
                break;
            try
            {
                var heir = next == session.LawHeir;
                session = LifeSession.ContinueAs(session, next);
                report.Continued(session, heir);
            }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException)
            {
                report.Crash(i, $"第 {generation + 1} 代接續", e);
                break;
            }
        }
    }

    internal enum Policy { Random, Good, Evil }

    /// <summary>試玩器自己的抽選（歷史引擎的實體局部亂數，命名空間與遊戲分開；不影響人生本身的亂數）。</summary>
    private sealed class Dice(ulong seed, int life)
    {
        private readonly EntityLocalRandom _random = EntityLocalRandom.Create(RngRegistry.Create(seed), EntityId.From(checked((ulong)life + 1UL)),
            RngStreams.Character, "NEWWORLD-PLAYTEST-v1");
        private ulong _index;

        public int Next(int count) => (int)(_random.GetUInt64(_index++) % (ulong)count);
    }

    internal static string PolicyName(Policy p) => p switch { Policy.Good => "偏好善行", Policy.Evil => "偏好惡行", _ => "隨便選" };

    /// <summary>六成照玩法挑最合的選項，四成隨便選（人生重心一律隨便選）。</summary>
    /// <summary>【TEMP】市-1：試玩器的人健康低於上限的幾成（%）時，會上市集找醫者。</summary>
    public const int TempShopHealthPercent = 50;

    /// <summary>市-1、市-6：試玩器的人每段逛一次市集：染疫找法師、被詛咒找神官、傷重找醫者（錢夠才做）。</summary>
    private static void Shop(LifeSession session)
    {
        if (!session.CanShop || !session.OpenMarket())
            return;
        var c = session.Character;
        foreach (var want in new[] { "瘟疫", "解咒", "治傷" })
        {
            if (want == "治傷" && c.Health * 100 >= session.MaxHealth * TempShopHealthPercent)
                continue;
            var offers = session.MarketOffers();
            for (var i = 0; i < offers.Count; i++)
            {
                if ((offers[i].Name == want || offers[i].Kind == want) && offers[i].Price <= c.Gold)
                {
                    session.MarketDeal(i);
                    break;
                }
            }
        }
        session.CloseMarket();
    }

    private static int Pick(LifeSession session, Policy policy, Dice random)
    {
        var count = session.Prompt.Choices.Count;
        // 戰-4：戰鬥中多半挑勝算最高的一招（有時賭一把）。
        if (session.InFight && random.Next(10) < 6)
            return session.Prompt.Choices.Select((c, i) => (Chance: c.Chance ?? 0, i)).OrderByDescending(x => x.Chance).First().i;
        var opts = session.PresentedOptions;
        // 組-4：重心選單上的「脫離組織」只偶爾選（不然組織裡的人生太短）。
        if (session.Prompt.Title == "人生重心")
        {
            var pick = random.Next(count);
            if ((session.Prompt.Choices[pick].Text.Contains(Orgs.LeaveFocus, StringComparison.Ordinal)
                    || session.Prompt.Choices[pick].Text.Contains(Arcs.LeaveFocus, StringComparison.Ordinal)) && random.Next(10) < 8) // 線-6
                pick = (pick + 1) % count;
            return pick;
        }
        if (policy == Policy.Random || opts.Count != count || random.Next(10) >= 6)
            return random.Next(count);
        var sign = policy == Policy.Good ? 1 : -1;
        int Rate(LifeEventOption o)
        {
            var s = o.Success.Sum(e => e.Key switch { "善惡" => e.Amount, "暗中惡行" => -e.Amount, _ => 0 });
            s += o.Conditions.Sum(c => c.Key == "善惡" ? (c.Op.StartsWith('>') ? 20 : -20) : 0);
            return sign * s;
        }
        var best = opts.Select((o, i) => (Score: Rate(o), i)).OrderByDescending(x => x.Score).ThenBy(_ => random.Next(1 << 30)).First();
        return best.i;
    }
}

/// <summary>參-11：自動試玩的統計與報告。</summary>
public sealed class PlaytestReport
{
    private readonly PlaytestOptions _options;
    private readonly LifeCatalog _catalog;
    private readonly IReadOnlyList<string> _races;
    private readonly Dictionary<string, int> _eventLives = new(StringComparer.Ordinal);
    private readonly Dictionary<(string, int), int> _optionShown = new();
    private readonly Dictionary<(string, int), (int Checks, int Successes)> _optionRolls = new();
    private readonly Dictionary<string, int> _flags = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _deaths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _ranks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _birth = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _feats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _alignments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _traits = new(StringComparer.Ordinal);
    private readonly Dictionary<int, int> _tiers = new();
    private readonly List<int> _humanAges = new();
    private readonly List<int> _choices = new();
    private readonly List<long> _gold = new();
    private readonly List<int> _bestScore = new();
    private readonly List<int> _featCounts = new();
    private readonly List<string> _crashes = new();
    private int _stuck, _ageless;

    /// <summary>參-11：原地打轉的人生（第幾生、幾歲、在哪個選單）。</summary>
    private readonly List<string> _loops = new();

    public void Looped(int life, int generation, LifeSession s)
        => _loops.Add($"第 {life} 生第 {generation} 代 {s.Age} 歲：在「{s.Prompt.Title}」繞圈（選項：{string.Join(" / ", s.Prompt.Choices.Select(c => LifeText.Plain(c.Text)))}）");

    /// <summary>血-2、物-4：不老的人生（純血、始祖、真神）在試玩裡活到這個歲數就收尾（不算卡住）。</summary>
    public const int AgelessYears = 500;

    internal PlaytestReport(PlaytestOptions options, LifeCatalog catalog, IReadOnlyList<string> races)
    {
        _options = options;
        _catalog = catalog;
        _races = races;
    }

    public int Lives { get; private set; }
    public IReadOnlyList<string> Crashes => _crashes;

    /// <summary>參-23：設定本身與只在一個人生裡暫存的欄位（每生結束就清空），合併時略過。</summary>
    private static readonly HashSet<string> MergeSkip = new(StringComparer.Ordinal)
    {
        nameof(_options), nameof(_catalog), nameof(_races), nameof(_lastCounted), nameof(_lifeKinds), nameof(_lifeTimes), nameof(_lifeFlags),
    };

    /// <summary>參-23：世界本身的數字（第一個人生死時量的），合併時取第一個量到的。</summary>
    private static readonly HashSet<string> MergeFirst = new(StringComparer.Ordinal) { nameof(_ports), nameof(_coastal) };

    /// <summary>參-23：取最大值的統計。</summary>
    private static readonly HashSet<string> MergeMax = new(StringComparer.Ordinal) { nameof(_flagMax) };

    /// <summary>
    /// 參-23：把後面人生的報告併進來（依人生順序呼叫，結果與一個一個跑的相同）：計數相加、清單接在後面、集合取聯集，
    /// <see cref="MergeMax"/> 取最大、<see cref="MergeFirst"/> 取第一個量到的。新增的欄位型別不認得就丟例外，不會悄悄漏掉。
    /// </summary>
    internal void MergeFrom(PlaytestReport other)
    {
        foreach (var field in typeof(PlaytestReport).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
        {
            if (MergeSkip.Contains(field.Name))
                continue;
            var mine = field.GetValue(this);
            var theirs = field.GetValue(other);
            if (MergeFirst.Contains(field.Name))
            {
                if ((int)mine! < 0)
                    field.SetValue(this, theirs);
            }
            else if (mine is int a && theirs is int b)
                field.SetValue(this, a + b);
            else if (mine is long la && theirs is long lb)
                field.SetValue(this, la + lb);
            else
                MergeInto(mine, theirs, MergeMax.Contains(field.Name), field.Name);
        }
    }

    private static object? MergeValue(object? mine, object? theirs, bool max, string name) => (mine, theirs) switch
    {
        (null, _) => theirs,
        (int a, int b) => max ? Math.Max(a, b) : a + b,
        (long a, long b) => max ? Math.Max(a, b) : a + b,
        (ValueTuple<int, int> a, ValueTuple<int, int> b) => (a.Item1 + b.Item1, a.Item2 + b.Item2),
        _ => MergeInto(mine, theirs, max, name),
    };

    private static object MergeInto(object? mine, object? theirs, bool max, string name)
    {
        switch (mine)
        {
            case System.Collections.IDictionary target when theirs is System.Collections.IDictionary source:
                foreach (System.Collections.DictionaryEntry kv in source)
                    target[kv.Key] = MergeValue(target.Contains(kv.Key) ? target[kv.Key] : null, kv.Value, max, name);
                return target;
            case System.Collections.IList target when theirs is System.Collections.IList source:
                foreach (var item in source)
                    target.Add(item);
                return target;
            case HashSet<string> target when theirs is HashSet<string> source:
                target.UnionWith(source);
                return target;
            default:
                throw new NotSupportedException($"參-23：試玩報告的欄位 {name}（{mine?.GetType().Name}）不知道怎麼合併。");
        }
    }

    /// <summary>從來沒出現過的事件。</summary>
    public IReadOnlyList<LifeEvent> NeverSeen => _catalog.Events.Where(e => !_eventLives.ContainsKey(e.Id)).ToList();

    /// <summary>事件出現過、但這個選項從來沒出現過（條件也許永遠不會成立）。</summary>
    public IReadOnlyList<(LifeEvent Event, LifeEventOption Option)> NeverOffered
        => _catalog.Events.Where(e => _eventLives.ContainsKey(e.Id))
            .SelectMany(e => e.Options.Where(o => !_optionShown.ContainsKey((e.Id, o.No))).Select(o => (e, o))).ToList();

    internal void Presented(LifeEvent e, IReadOnlyList<LifeEventOption> options, HashSet<string> seenThisLife)
    {
        if (seenThisLife.Add(e.Id))
            _eventLives[e.Id] = _eventLives.GetValueOrDefault(e.Id) + 1;
        foreach (var o in options)
            _optionShown[(e.Id, o.No)] = _optionShown.GetValueOrDefault((e.Id, o.No)) + 1;
    }

    /// <summary>參-16：偉業與道具是從哪裡得到的（來源→次數）。</summary>
    private readonly Dictionary<string, Dictionary<string, int>> _deedSources = new(StringComparer.Ordinal), _itemSources = new(StringComparer.Ordinal);

    internal void Gained(string source, IEnumerable<string> deeds, IEnumerable<string> items)
    {
        static void Note(Dictionary<string, Dictionary<string, int>> d, string what, string from)
        {
            if (!d.TryGetValue(what, out var sources))
                d[what] = sources = new Dictionary<string, int>(StringComparer.Ordinal);
            sources[from] = sources.GetValueOrDefault(from) + 1;
        }
        foreach (var deed in deeds)
            Note(_deedSources, deed, source);
        foreach (var item in items)
            Note(_itemSources, item, source);
    }

    internal void Resolved(LifeEvent e, LifeEventOption o, bool success)
    {
        if (o.Check is null)
            return;
        var (checks, successes) = _optionRolls.GetValueOrDefault((e.Id, o.No));
        _optionRolls[(e.Id, o.No)] = (checks + 1, successes + (success ? 1 : 0));
    }

    /// <summary>參-14：接續的子女（繼承人或其他子女）開始時的樣子。</summary>
    internal void Continued(LifeSession s, bool heir)
    {
        var c = s.Character;
        Add(_heirs, heir ? "繼承人" : "其他子女");
        _heirAges.Add(s.HumanAge);
        _heirGold.Add(c.Gold);
        Add(_heirRanks, c.Rank);
    }

    internal void Finished(LifeSession s, Playtest.Policy policy, bool capped = false, int generation = 1, bool lastOfLine = true,
        IReadOnlyCollection<string>? seen = null)
    {
        Lives++;
        if (seen is not null)
            _lifeEvents.Add(seen.ToHashSet(StringComparer.Ordinal)); // 參-18
        var c = s.Character;
        _childCounts.Add(c.Children.Count);
        foreach (var d in c.Deeds) // 業-4
            Add(_deeds, d);
        if (c.Deeds.Count == 0)
            _noDeeds++;
        _kills.Add(c.Counters.GetValueOrDefault("殺人"));
        _slain.Add(c.Counters.GetValueOrDefault("斬殺魔物"));
        _spells.Add(c.Counters.GetValueOrDefault("施法"));
        _goodFame.Add(c.GoodFame);
        _badFame.Add(c.BadFame);
        // 參-11：偉業門檻用的分布。
        foreach (var key in new[] { "交手", "殺人", "斬殺魔物", "施法", "遷居", "最多金幣", "地城通關", "死裡逃生", "治癒" })
            Spread(key, c.Counters.GetValueOrDefault(key));
        Spread("精通技能", c.Expertise.Count);
        Spread("熟練技能", c.Proficiencies.Count);
        Spread("馴服的部屬", c.Followers.Count(f => Encounters.Beings.Values.Any(b => b.Tame == f)));
        Spread("殘疾", c.Disabilities.Count);
        Spread("子女", c.Children.Count);
        Spread("相當人類的歲數", s.HumanAge);
        Spread("善名", c.GoodFame);
        Spread("惡名", c.BadFame);
        // 戰-3～戰-10：戰鬥結果（傳記裡的「（打贏）」之類）、苦戰得勝、死時的殘疾。
        foreach (var line in c.Biography)
            foreach (var outcome in FightOutcomes)
                if (line.EndsWith($"（{outcome}）。", StringComparison.Ordinal))
                    Add(_fightOutcomes, outcome);
        if (c.Counters.GetValueOrDefault("苦戰得勝") > 0)
            _hardWins++;
        foreach (var d in c.Disabilities)
            Add(_disabilities, d);
        if (c.Disabilities.Count > 0)
            _disabled++;
        _generationLives[generation] = _generationLives.GetValueOrDefault(generation) + 1;
        if (lastOfLine)
            _lineLengths.Add(generation);
        if (capped)
            _capped++;
        else if (!s.Ended && s.Ageless)
            _ageless++;
        else if (!s.Ended)
            _stuck++;
        Add(_deaths, s.Ended ? c.CauseOfDeath ?? "不明" : capped ? "（跑滿段數收尾）" : s.Ageless ? "（不老，活到收尾）" : "（超過選擇上限，沒有結束）");
        // 參-11：會動的世界裡，玩家寫回世界的詔令與國度的戰爭（參-14：同一個家族共用一個世界，只在最後一代算一次）。
        // 怪-15～怪-18：會動的世界裡的龍（以家族為單位算一次）。
        if (lastOfLine && !s.FrozenWorld)
            foreach (var e in s.World.SettlementEvents().Where(e => DemoDragons.IsDragonEvent(e.Kind)))
                Add(_dragonEvents, DemoEventTypes.Of(e.Kind).Name);
        foreach (var d in lastOfLine ? s.World.Decrees : Array.Empty<DemoDecree>())
            Add(_decrees, d.Kind switch
            {
                DemoDecreeKind.Independence => d.Person == LifeSession.UprisingPeople ? "起義獨立" : "建國", DemoDecreeKind.Usurp => "篡位", DemoDecreeKind.Crown => "即位", DemoDecreeKind.Passing => "辭世",
                DemoDecreeKind.Found => "開拓", DemoDecreeKind.Policy => "國策", DemoDecreeKind.War => d.Policy == DemoDecree.HolyWar ? "聖戰" : "宣戰", DemoDecreeKind.Promote => "提拔",
                DemoDecreeKind.Depose => d.Person == LifeSession.UprisingPeople ? "起義換主" : "廢黜", DemoDecreeKind.Amnesty => "大赦", DemoDecreeKind.SlayDragon => "屠龍", DemoDecreeKind.Legend => "傳奇事蹟",
                DemoDecreeKind.Cult => "邪教", DemoDecreeKind.Purge => "肅清", DemoDecreeKind.Assassinate => "刺殺", DemoDecreeKind.PirateRaid => "海盜劫掠", DemoDecreeKind.SlaySeaMonster => "討伐海怪",
                DemoDecreeKind.Outbreak => "瘟疫爆發", DemoDecreeKind.PlagueEnd => "遏止瘟疫",
                DemoDecreeKind.WarChest => "軍費", DemoDecreeKind.Hoard => "囤糧", DemoDecreeKind.TradePost => "商路",
                DemoDecreeKind.Poison => "毒殺", DemoDecreeKind.PoisonConsort => "毒殺王后", DemoDecreeKind.PoisonHeir => "毒殺王儲",
                DemoDecreeKind.Incite => "挑撥", DemoDecreeKind.Puppet => "傀儡", DemoDecreeKind.Unrest => "民怨", DemoDecreeKind.Appease => "安撫", DemoDecreeKind.Suppress => "鎮壓",
                DemoDecreeKind.Relic => "傳說武具", DemoDecreeKind.RelicClaimed => "拿走傳說武具", DemoDecreeKind.RelicReleased => "傳說武具留在世上",
                DemoDecreeKind.WarAid => "戰功", DemoDecreeKind.Watch => "守夜", DemoDecreeKind.Rebuild => "重建", DemoDecreeKind.Relief => "賑糧", // 線-4、局-6、局-9
                _ => d.Policy is { Length: > 0 } mode ? mode : "求和",
            });
        foreach (var (k, n) in c.Counters.Where(kv => kv.Key is "出兵" or "戰勝" or "戰敗" or "白和平" || kv.Key.StartsWith("出兵未成", StringComparison.Ordinal)))
            _warOutcomes[k] = _warOutcomes.GetValueOrDefault(k) + n;
        if (c.Counters.GetValueOrDefault("出兵") > 0)
            _wars++;
        Add(_ranks, c.Rank);
        Add(_birth, $"{c.Birth.Race}・{BirthStatuses.Name(c.Birth.Status)}");
        foreach (var f in c.Flags)
            Add(_flags, f);
        foreach (var f in c.Feats.Distinct())
            Add(_feats, f);
        foreach (var it in c.Items.Distinct())
            Add(_items, it);
        // 態-19、態-20：死時的陣營與性格。
        Add(_alignments, Temperament.Alignment(c));
        foreach (var k in Temperament.TraitKeys)
            if (Math.Abs(Temperament.Value(c, k)) >= Temperament.TempLeanThreshold)
                Add(_traits, Temperament.Value(c, k) > 0 ? Temperament.Axes.First(a => a.Key == k).Plus : Temperament.Axes.First(a => a.Key == k).Minus);
        _tiers[c.GearMax("超凡", _catalog)] = _tiers.GetValueOrDefault(c.GearMax("超凡", _catalog)) + 1;
        _humanAges.Add(s.HumanAge);
        _choices.Add(s.ChoicesMade);
        _gold.Add(c.Gold);
        _bestScore.Add(Enum.GetValues<Ability>().Max(a => c.EffectiveScore(a, _catalog)));
        _featCounts.Add(c.Feats.Distinct().Count());
        NotePeople(c);
        NoteCult(c);
        NoteGuild(c);
        NoteBlood(c);
        NoteArena(c);
        NoteSea(c);
        NoteShore(s);
        NotePlague(c);
        NoteKnights(c);
        NoteTrade(c);
        NoteCourt(c);
        NoteCraft(c);
        FinishFeel(s);
        _ = policy;
    }

    /// <summary>參-19：一生的體感——這一生的選擇各是什麼、同一個事件出現幾次、同一種世界局勢帶出幾個事件。</summary>
    private readonly Dictionary<string, int> _lifeKinds = new(StringComparer.Ordinal), _lifeTimes = new(StringComparer.Ordinal),
        _lifeFlags = new(StringComparer.Ordinal), _eventTimes = new(StringComparer.Ordinal), _repeatTotals = new(StringComparer.Ordinal), _flagMax = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<int>> _kindPerLife = new(StringComparer.Ordinal);
    private readonly List<int> _repeats = new(), _maxRepeat = new(), _adultYears = new();
    private LifeEvent? _lastCounted;

    internal void Chose(LifeSession s)
    {
        var e = s.PresentedEvent;
        var kind = s.InFight ? "戰鬥回合" : s.Prompt.Title == "人生重心" ? "人生重心"
            : e is null ? "其他" : e.Conditions.Any(c => c.Key == "世界") ? "世界事件" : "一般事件";
        Add(_lifeKinds, kind);
        if (kind is "世界事件" or "一般事件" && e is not null && !ReferenceEquals(e, _lastCounted))
        {
            _lastCounted = e;
            Add(_lifeTimes, e.Id);
            foreach (var flag in e.Conditions.Where(c => c.Key == "世界").Select(c => c.Value))
                Add(_lifeFlags, flag);
        }
        if (kind is not ("世界事件" or "一般事件"))
            _lastCounted = null;
    }

    private void FinishFeel(LifeSession s)
    {
        foreach (var kind in new[] { "人生重心", "一般事件", "世界事件", "戰鬥回合", "其他" })
        {
            if (!_kindPerLife.TryGetValue(kind, out var list))
                _kindPerLife[kind] = list = new List<int>();
            list.Add(_lifeKinds.GetValueOrDefault(kind));
        }
        _repeats.Add(_lifeTimes.Values.Sum(n => n - 1));
        _maxRepeat.Add(_lifeTimes.Count == 0 ? 0 : _lifeTimes.Values.Max());
        foreach (var (id, n) in _lifeTimes)
        {
            _eventTimes[id] = _eventTimes.GetValueOrDefault(id) + n;
            if (n > 1)
                _repeatTotals[id] = _repeatTotals.GetValueOrDefault(id) + n - 1; // 時-14：一生裡又出現的
        }
        foreach (var (flag, n) in _lifeFlags)
            _flagMax[flag] = Math.Max(_flagMax.GetValueOrDefault(flag), n);
        foreach (var (flag, n) in _lifeFlags)
            Add(_flagLives, flag);
        foreach (var (flag, n) in _lifeFlags)
            _flagTotal[flag] = _flagTotal.GetValueOrDefault(flag) + n;
        _adultYears.Add(Math.Max(0, s.Age - s.AdultYears));
        _lifeKinds.Clear();
        _lifeTimes.Clear();
        _lifeFlags.Clear();
        _lastCounted = null;
    }

    private readonly Dictionary<string, int> _flagLives = new(StringComparer.Ordinal), _flagTotal = new(StringComparer.Ordinal);

    /// <summary>參-18：每個人生出現過的事件（量人生有多像）。</summary>
    private readonly List<HashSet<string>> _lifeEvents = new();

    /// <summary>參-18：隨機兩個人生的相似度（共同事件÷兩者出現過的事件，Jaccard），只看某些事件。</summary>
    private (double Median, double P90) Likeness(Func<string, bool> counts)
    {
        var n = _lifeEvents.Count;
        if (n < 2)
            return (0, 0);
        var values = new List<double>();
        for (var k = 0; k < Math.Min(4000, n * 4); k++)
        {
            var a = _lifeEvents[(int)((k * 7919L + 13) % n)];
            var b = _lifeEvents[(int)((k * 104729L + 7 + k / n) % n)];
            if (ReferenceEquals(a, b))
                continue;
            var union = a.Where(counts).Union(b.Where(counts)).Count();
            if (union == 0)
                continue;
            values.Add((double)a.Where(counts).Count(b.Contains) / union);
        }
        if (values.Count == 0)
            return (0, 0);
        values.Sort();
        return (values[values.Count / 2], values[Math.Min(values.Count - 1, values.Count * 9 / 10)]);
    }

    /// <summary>血-1～血-7：血脈的統計。</summary>
    private readonly Dictionary<string, int> _bloodAtDeath = new(StringComparer.Ordinal);
    private int _bloodEver, _bloodCured, _bloodBorn, _moonKills;
    private readonly List<int> _bloodHunts = new();

    private void NoteBlood(Character c)
    {
        bool Has(string text) => c.Biography.Any(l => l.Contains(text, StringComparison.Ordinal));
        if (c.Bloodline.Length > 0 || Has("擺脫了"))
            _bloodEver++;
        if (c.Bloodline.Length > 0)
            Add(_bloodAtDeath, c.Bloodline);
        if (Has("擺脫了"))
            _bloodCured++;
        if (c.Flags.Contains("繼承者") && c.Bloodline is "純血吸血鬼" or "天生狼人")
            _bloodBorn++;
        _moonKills += c.People.Count(p => !p.Alive && p.Death == "死在野獸的爪下");
        if (c.Counters.GetValueOrDefault("獵殺血族") > 0)
            _bloodHunts.Add(c.Counters["獵殺血族"]);
    }

    /// <summary>海-1～海-7：海盜與航海的統計（從生平與計數讀）。</summary>
    private readonly Dictionary<string, int> _shipsAtDeath = new(StringComparer.Ordinal), _pirateRanks = new(StringComparer.Ordinal);
    private int _shipEver, _sunk, _pirates, _marques, _drowned, _seaMonsters, _treasures, _portRaids;
    private readonly List<int> _plunders = new();

    /// <summary>疫-1～疫-6：瘟疫與醫者的統計（從生平與計數讀）。</summary>
    private readonly Dictionary<string, int> _medicRanks = new(StringComparer.Ordinal);
    private int _infected, _plagueDeaths, _scarred, _survivors, _outbreaks, _spreaders, _stopped, _medics;
    private readonly List<int> _cured = new();

    private void NotePlague(Character c)
    {
        bool Has(string text) => c.Biography.Any(l => l.Contains(text, StringComparison.Ordinal));
        if (Has("染上了瘟疫"))
            _infected++;
        if (c.CauseOfDeath == "死於瘟疫")
            _plagueDeaths++;
        if (c.Disabilities.Contains(Plague.Scar))
            _scarred++;
        if (c.Counters.GetValueOrDefault("撐過瘟疫") > 0)
            _survivors++;
        _outbreaks += c.Biography.Count(l => l.EndsWith("爆發了瘟疫。", StringComparison.Ordinal));
        if (c.Counters.GetValueOrDefault("散播瘟疫") > 0)
            _spreaders++;
        _stopped += c.Counters.GetValueOrDefault("遏止瘟疫");
        var cured = c.Counters.GetValueOrDefault("救治");
        if (c.Flags.Contains("醫者") || cured > 0)
        {
            _medics++;
            _cured.Add(cured);
            Add(_medicRanks, c.Titles.Contains("神醫") ? "神醫" : Plague.RankOf(cured));
        }
    }

    /// <summary>匠-1～匠-6：匠人的統計（從行當、計數、稱號與傳說武具讀）。</summary>
    private readonly Dictionary<string, int> _crafts = new(StringComparer.Ordinal), _craftRanks = new(StringComparer.Ordinal);
    private int _relics, _enchanted;
    private readonly List<int> _works = new();

    private void NoteCraft(Character c)
    {
        if (c.Craft.Length == 0)
            return;
        Add(_crafts, c.Craft);
        var works = c.Counters.GetValueOrDefault("作品");
        _works.Add(works);
        Add(_craftRanks, Craft.RankOf(works, c.Titles.Contains(Craft.Divine)));
        _relics += c.Counters.GetValueOrDefault("傳說之作");
        _enchanted += c.Enchants.Count;
    }

    /// <summary>謀-1～謀-5：宮廷陰謀與毒殺的統計（從生平、標記與計數讀）。</summary>
    private readonly Dictionary<string, int> _schemes = new(StringComparer.Ordinal), _strikes = new(StringComparer.Ordinal);
    private int _courtiers, _plotters, _exposed, _hunted, _poisoned, _poisoners;

    private void NoteCourt(Character c)
    {
        if (c.Biography.Any(l => l.Contains("：進了", StringComparison.Ordinal) && l.Contains("的宮廷", StringComparison.Ordinal)))
            _courtiers++;
        var plotted = c.Biography.Where(l => l.Contains("：開始密謀", StringComparison.Ordinal)).ToList();
        if (plotted.Count > 0)
            _plotters++;
        foreach (var line in plotted)
            Add(_schemes, line[(line.IndexOf("開始密謀", StringComparison.Ordinal) + 4)..].TrimEnd('。'));
        foreach (var line in c.Biography.Where(l => l.Contains("得手（", StringComparison.Ordinal)))
        {
            var start = line.IndexOf('：') + 1;
            Add(_strikes, line[start..line.IndexOf("得手", StringComparison.Ordinal)]);
        }
        if (c.Biography.Any(l => l.Contains("的陰謀敗露了", StringComparison.Ordinal) || l.Contains("的陰謀走漏了風聲", StringComparison.Ordinal)))
            _exposed++;
        if (c.Flags.Contains("有人要毒你"))
            _hunted++;
        if (c.CauseOfDeath == "中毒身亡")
            _poisoned++;
        if (c.Counters.GetValueOrDefault("毒殺") >= Court.TempPoisoner)
            _poisoners++;
    }

    /// <summary>商-1～商-8：商會與貿易的統計（從生平、標記與計數讀）。</summary>
    private readonly Dictionary<string, int> _houseRanks = new(StringComparer.Ordinal);
    private int _merchants, _founders, _traders, _lenders, _badDebts, _repaid, _hoarders, _branches, _bankrupt, _seized, _investors;
    private readonly List<int> _profits = new();

    private void NoteTrade(Character c)
    {
        var joined = c.Biography.Any(l => l.Contains("：加入了", StringComparison.Ordinal) && l.EndsWith("商會。", StringComparison.Ordinal));
        var founded = c.Biography.Any(l => l.Contains("：開了", StringComparison.Ordinal) && l.EndsWith("家商號。", StringComparison.Ordinal));
        if (joined || founded)
        {
            _merchants++;
            Add(_houseRanks, c.House.Length == 0 ? "離開了" : Trade.RankOf(c.Counters.GetValueOrDefault("商譽"), c.Flags.Contains(Trade.MasterFlag)));
        }
        if (founded)
            _founders++;
        if (c.Counters.GetValueOrDefault("商利") is > 0 and var profit)
        {
            _traders++;
            _profits.Add(profit);
        }
        if (c.Biography.Any(l => l.Contains("：借給", StringComparison.Ordinal)))
            _lenders++;
        if (c.Counters.GetValueOrDefault("呆帳") > 0)
            _badDebts++;
        if (c.Counters.GetValueOrDefault("王室還款") > 0)
            _repaid++;
        if (c.Counters.GetValueOrDefault("囤糧") > 0)
            _hoarders++;
        _branches += c.Counters.GetValueOrDefault("分號");
        if (c.Flags.Contains("破產"))
            _bankrupt++;
        if (c.Flags.Contains("遭抄家"))
            _seized++;
        if (c.Counters.GetValueOrDefault("投資") > 0)
            _investors++;
    }

    /// <summary>團-1～團-5：騎士團與聖戰的統計（從生平、標記與計數讀）。</summary>
    private readonly Dictionary<string, int> _orderRanks = new(StringComparer.Ordinal);
    private int _knights, _expelled, _purged, _crusaders, _popes;
    private readonly List<int> _merits = new();

    private void NoteKnights(Character c)
    {
        var merit = c.Counters.GetValueOrDefault("團功");
        if (c.Biography.Any(l => l.Contains("加入了", StringComparison.Ordinal) && l.EndsWith("騎士團。", StringComparison.Ordinal)))
        {
            _knights++;
            _merits.Add(merit);
            Add(_orderRanks, Knights.RankOf(merit, c.Flags.Contains(Knights.MasterFlag)));
        }
        if (c.Flags.Contains("被逐出騎士團"))
            _expelled++;
        if (c.Flags.Contains("騎士團遭清算"))
            _purged++;
        if (c.Counters.GetValueOrDefault("發起聖戰") > 0)
            _crusaders++;
        if (c.Titles.Contains("教宗"))
            _popes++;
    }

    private int _bornCoastal, _diedCoastal, _ports = -1, _coastal = -1;

    /// <summary>海-1：出生地、死時所在地靠不靠海；世界裡有幾個港口、幾個靠海的聚落（看海上的內容到不到得了）。</summary>
    private void NoteShore(LifeSession s)
    {
        if (Places.Coastal(s.World, s.Character.Birth.SettlementId))
            _bornCoastal++;
        if (s.CanSailHere)
            _diedCoastal++;
        if (_ports < 0)
        {
            _ports = s.World.Ports().Count;
            _coastal = s.World.Sites.Settlements.Count(x => Places.Living(s.World, x.Id) && Places.Coastal(s.World, x.Id));
        }
    }

    private void NoteSea(Character c)
    {
        bool Has(string text) => c.Biography.Any(l => l.Contains(text, StringComparison.Ordinal));
        if (Has("有了自己的船") || c.Ship.Length > 0)
            _shipEver++;
        if (c.Ship.Length > 0)
            Add(_shipsAtDeath, c.Ship);
        _sunk += c.Biography.Count(l => l.EndsWith("沉了。", StringComparison.Ordinal));
        var fame = c.Counters.GetValueOrDefault("海盜聲望");
        if (c.Flags.Contains("海盜") || fame > 0)
        {
            _pirates++;
            Add(_pirateRanks, Seafaring.RankOf(c.Titles.Contains("海盜王"), c.Ship.Length > 0, fame));
        }
        if (c.Marque is not null)
            _marques++;
        if (c.CauseOfDeath == "葬身大海")
            _drowned++;
        if (c.Counters.GetValueOrDefault("討伐海怪") > 0)
            _seaMonsters++;
        if (c.Counters.GetValueOrDefault("寶藏") > 0)
            _treasures++;
        _portRaids += c.Counters.GetValueOrDefault("劫掠港口");
        if (c.Counters.GetValueOrDefault("劫掠") + c.Counters.GetValueOrDefault("劫掠港口") > 0)
            _plunders.Add(c.Counters.GetValueOrDefault("劫掠") + c.Counters.GetValueOrDefault("劫掠港口"));
    }

    /// <summary>鬥-1～鬥-6：競技場與比武大會的統計。</summary>
    private readonly Dictionary<string, int> _arenaRanks = new(StringComparer.Ordinal);
    private int _arenaEver, _arenaDeaths, _arenaFreed, _arenaKings, _boutEver, _boutChampions, _maskedKnights;
    private readonly List<int> _arenaWins = new(), _boutWins = new();

    private void NoteArena(Character c)
    {
        var wins = c.Counters.GetValueOrDefault("勝場");
        if (c.Flags.Contains("角鬥士") || wins > 0 || c.CauseOfDeath == "死在競技場上")
        {
            _arenaEver++;
            _arenaWins.Add(wins);
            Add(_arenaRanks, c.Titles.Contains("競技場之王") ? "競技場之王" : Arena.RankOf(wins));
        }
        if (c.CauseOfDeath == "死在競技場上")
            _arenaDeaths++;
        if (c.Flags.Contains("以劍贖身"))
            _arenaFreed++;
        if (c.Titles.Contains("競技場之王"))
            _arenaKings++;
        var bouts = c.Counters.GetValueOrDefault("比武勝場");
        if (bouts > 0 || c.Flags.Contains("比武冠軍") || c.Flags.Contains("無名騎士") || c.Flags.Contains("面具騎士"))
        {
            _boutEver++;
            _boutWins.Add(bouts);
        }
        if (c.Flags.Contains("比武冠軍"))
            _boutChampions++;
        if (c.Flags.Contains("面具騎士"))
            _maskedKnights++;
    }

    /// <summary>會-1～會-5：公會的統計。</summary>
    private readonly Dictionary<string, int> _guildRanks = new(StringComparer.Ordinal);
    private int _guildThief, _guildAssassin, _executed, _maimed;
    private readonly List<int> _priors = new(), _assassinations = new();

    private void NoteGuild(Character c)
    {
        foreach (var g in Guilds.All)
        {
            if (!c.Flags.Contains(g.Flag) && !c.Flags.Contains(g.LeaderFlag) && c.Counters.GetValueOrDefault(g.Fame) <= 0)
                continue;
            if (g.Flag == "盜賊公會")
                _guildThief++;
            else
                _guildAssassin++;
            Add(_guildRanks, $"{g.Name}・{(c.Flags.Contains(g.LeaderFlag) ? "首領" : Guilds.RankOf(g, c.Counters.GetValueOrDefault(g.Fame)))}");
        }
        if (c.Counters.GetValueOrDefault("前科") > 0)
            _priors.Add(c.Counters["前科"]);
        if (c.Counters.GetValueOrDefault("刺殺") > 0)
            _assassinations.Add(c.Counters["刺殺"]);
        if (c.Disabilities.Contains("斷手"))
            _maimed++;
        if (c.Biography.Any(l => l.Contains("被處決", StringComparison.Ordinal)))
            _executed++;
    }

    /// <summary>教-1～教-8：邪教的統計（從生平讀）。</summary>
    private int _cultJoined, _cultLed, _cultReal, _cultFake, _cultHunted;
    private readonly Dictionary<string, int> _cultGods = new(StringComparer.Ordinal);
    private readonly List<int> _cultFollowers = new(), _cultsDestroyed = new();

    private void NoteCult(Character c)
    {
        bool Has(string text) => c.Biography.Any(l => l.Contains(text, StringComparison.Ordinal));
        if (Has("加入了邪教「") || Has("創立了邪教「"))
            _cultJoined++;
        if (Has("創立了邪教「") || Has("的教主。"))
            _cultLed++;
        if (Has("真的存在。"))
            _cultReal++;
        if (Has("：發現根本沒有"))
            _cultFake++;
        foreach (var god in Cults.All.Where(g => c.Biography.Any(l => l.Contains(g.Sect + "」", StringComparison.Ordinal))))
            Add(_cultGods, god.Cult);
        if (c.Cult is { Role: "教主" } || c.CultWritten.Length > 0)
            _cultFollowers.Add(c.Counters.GetValueOrDefault("信徒"));
        var destroyed = c.Counters.GetValueOrDefault("剿滅邪教");
        if (destroyed > 0)
        {
            _cultHunted++;
            _cultsDestroyed.Add(destroyed);
        }
    }

    /// <summary>參-17：人物與宿敵的統計。</summary>
    private readonly Dictionary<string, int> _relationLives = new(StringComparer.Ordinal), _nemesisSources = new(StringComparer.Ordinal),
        _nemesisEvents = new(StringComparer.Ordinal);
    private readonly List<int> _met = new(), _bouts = new(), _nemesisPower = new(), _partners = new(), _childParents = new();
    private int _nemesisLives, _returns, _returnLives, _betrayals, _betrayalLives, _sworn, _victims, _slainByNemesis, _grudges;

    private void NotePeople(Character c)
    {
        var known = c.People.Where(p => p.Kin.Length == 0).ToList();
        _met.Add(known.Count);
        // 承-11：走后宮王路線的人生，伴侶與「和幾位伴侶生了孩子」的分布（偉業「後宮之主」的門檻用）。
        if (c.Flags.Contains("後宮之心"))
        {
            _partners.Add(c.People.Count(p => p.Intimate));
            _childParents.Add(c.Children.Select(k => k.OtherParent).Where(n => n.Length > 0).Distinct().Count());
        }
        foreach (var relation in Relations.All.Where(r => known.Any(p => p.Relation == r)))
            Add(_relationLives, relation);
        var nemeses = known.Where(p => p.Relation == "宿敵").ToList();
        if (nemeses.Count > 0)
        {
            _nemesisLives++;
            _nemesisPower.Add(nemeses.Max(p => p.Power));
        }
        foreach (var p in nemeses)
        {
            var source = p.Reason.Contains("〉那個", StringComparison.Ordinal) ? "打鬥（人-16）"
                : p.Reason == "背叛了你" ? "背叛（人-13）"
                : p.Bouts.FirstOrDefault() is "弒父" or "弒母" or "仇父" or "仇母" ? "繼承（人-15）"
                : "事件或好感";
            Add(_nemesisSources, source);
            if (source == "事件或好感")
                Add(_nemesisEvents, p.Reason.Length > 0 ? p.Reason : "（沒有起因）");
        }
        _bouts.Add(known.Sum(p => p.Bouts.Count(b => Nemesis.Bouts.Contains(b))));
        var back = c.Biography.Count(l => l.Contains("：聽說", StringComparison.Ordinal) && l.EndsWith("沒有死。", StringComparison.Ordinal));
        _returns += back;
        if (back > 0)
            _returnLives++;
        var betrayed = c.Biography.Count(l => l.EndsWith("背叛了你。", StringComparison.Ordinal));
        _betrayals += betrayed;
        if (betrayed > 0)
            _betrayalLives++;
        _sworn += c.Biography.Count(l => l.Contains("：收服了", StringComparison.Ordinal));
        _grudges += c.Biography.Count(l => l.EndsWith("結下了仇。", StringComparison.Ordinal));
        _victims += c.People.Count(p => !p.Alive && p.Death.StartsWith("死在", StringComparison.Ordinal) && p.Death != "死在你手裡");
        if (known.Any(p => p.Bouts.Contains("弒")))
            _slainByNemesis++;
    }

    internal void Crash(int life, string where, Exception e)
    {
        Lives++;
        _crashes.Add($"第 {life + 1} 個人生，{where}：{e.GetType().Name}：{e.Message}");
    }

    private static void Add(Dictionary<string, int> d, string key) => d[key] = d.GetValueOrDefault(key) + 1;

    private readonly Dictionary<string, int> _decrees = new(StringComparer.Ordinal);
    private int _capped;
    private readonly List<int> _childCounts = new();
    private static readonly string[] FightOutcomes = { "打贏", "落敗", "脫身", "談和", "不分勝負", "認輸", "戰死", "死在競技場上", "葬身大海" };
    private readonly Dictionary<string, int> _fightOutcomes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _disabilities = new(StringComparer.Ordinal);
    private int _hardWins, _disabled;
    private readonly Dictionary<string, int> _dragonEvents = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _deeds = new(StringComparer.Ordinal);
    /// <summary>參-11：成年後每一段出現的世界記號（會動的世界裡量真實的頻率，給凍結世界參考）。</summary>
    private readonly Dictionary<string, int> _worldFlagPeriods = new(StringComparer.Ordinal);
    private int _adultPeriods;

    /// <summary>時-22：成年後每段的時局（最強的一級、各類）。</summary>
    private readonly Dictionary<string, int> _situationLevels = new(StringComparer.Ordinal), _situationKinds = new(StringComparer.Ordinal);

    internal void SituationSeen(int level, IReadOnlyCollection<string> kinds)
    {
        Add(_situationLevels, LifeSession.SituationLevels[level]);
        foreach (var kind in kinds)
            Add(_situationKinds, kind);
    }

    /// <summary>怨-6：成年後每段的民怨範圍。</summary>
    private readonly Dictionary<string, int> _unrestScopes = new(StringComparer.Ordinal);

    internal void UnrestSeen(string scope) => Add(_unrestScopes, scope);

    internal void WorldFlagsSeen(IReadOnlyCollection<string> flags)
    {
        _adultPeriods++;
        foreach (var flag in flags)
            Add(_worldFlagPeriods, flag);
    }

    /// <summary>參-11：各項統計的分布（偉業門檻用）。</summary>
    private readonly SortedDictionary<string, List<int>> _spread = new(StringComparer.Ordinal);

    private void Spread(string key, int value)
    {
        if (!_spread.TryGetValue(key, out var list))
            _spread[key] = list = new List<int>();
        list.Add(value);
    }

    private readonly List<int> _kills = new(), _slain = new(), _spells = new(), _goodFame = new(), _badFame = new();
    private int _noDeeds;
    private readonly List<int> _lineLengths = new();
    private readonly Dictionary<int, int> _generationLives = new();
    private readonly Dictionary<string, int> _heirs = new(StringComparer.Ordinal);
    private readonly List<int> _heirAges = new();
    private readonly List<long> _heirGold = new();
    private readonly Dictionary<string, int> _heirRanks = new(StringComparer.Ordinal);
    private int _wars;
    private readonly Dictionary<string, int> _warOutcomes = new(StringComparer.Ordinal);

    private static double Median<T>(IReadOnlyList<T> xs) where T : IConvertible
    {
        if (xs.Count == 0)
            return 0;
        var sorted = xs.Select(x => x.ToDouble(CultureInfo.InvariantCulture)).Order().ToList();
        return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }

    private string Pct(int n) => Lives == 0 ? "0%" : (100.0 * n / Lives).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    private static string Conds(IEnumerable<LifeCondition> cs)
        => string.Join(";", cs.Select(c => c.Op.Length == 0 ? $"{c.Key}:{c.Value}" : $"{c.Key}{c.Op}{c.Value}")) is { Length: > 0 } t ? t : "（無）";

    /// <summary>一行摘要（給命令列與 CI 註記）。</summary>
    public string Summary
        => $"{Lives} 個人生｜崩潰 {_crashes.Count}｜卡住 {_stuck}｜事件出現 {_eventLives.Count}/{_catalog.Events.Count}｜"
           + $"從沒出現的選項 {NeverOffered.Count}｜選擇數中位 {Median(_choices):0}｜相當人類壽命中位 {Median(_humanAges):0} 歲";

    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        void L(string line = "") => sb.Append(line).Append('\n');
        L("# 自動試玩報告（參-11）");
        L();
        L(_options.Live
            ? $"世界：{(_options.LibraryDir is null ? "" : "世界庫的")}種子 {_options.Seed}、{DemoMapSizes.Name(_options.MapSize)}地圖、前史 {_options.PrehistoryYears} 年（**會動的世界**：每個人生一份副本，成年後最多跑 {_options.LivePeriods} 段{(_options.Rulers ? "；君主開局：成年就建國即位" : "")}）。"
            : $"世界：{(_options.LibraryDir is null ? "" : "世界庫的")}種子 {_options.Seed}、{DemoMapSizes.Name(_options.MapSize)}地圖、前史 {_options.PrehistoryYears} 年（凍結；" + (_options.MeasuredWorldFlags ? $"世界記號照實測的頻率出現——{PlaytestOptions.MeasuredSource}" : $"每段每個世界記號 {_options.WorldFlagPermille}‰ 機率出現，罕見大事 {_options.RareWorldFlagPermille}‰") + "）。");
        L($"六族輪流（這個世界住得到的：{string.Join("、", _races)}；其他種族照常出生後改寫種族）。玩法輪流：隨便選、偏好善行、偏好惡行。");
        L();
        L($"**{Summary}**");
        L();
        L("## 崩潰與卡住");
        if (_crashes.Count == 0 && _stuck == 0)
            L("沒有。");
        foreach (var c in _crashes)
            L($"- {c}");
        if (_stuck > _loops.Count)
            L($"- {_stuck - _loops.Count} 個人生超過 {_options.MaxChoices} 個選擇還沒結束。");
        foreach (var l in _loops.Take(10))
            L($"- 原地打轉：{l}");
        if (_capped > 0)
            L($"- （{_capped} 個人生跑滿 {_options.LivePeriods} 段收尾，不算卡住。）");
        if (_ageless > 0)
            L($"- （{_ageless} 個不老的人生活到 {AgelessYears} 歲收尾，不算卡住。）");
        if (_options.Live)
        {
            L();
            L("## 寫回世界（會動的世界）");
            L("- 詔令：" + (_decrees.Count == 0 ? "沒有" : string.Join("、", _decrees.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
            L($"- 玩家的國度真的宣戰開打：{_wars} 個人生；" + string.Join("、", _warOutcomes.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}")));
            L("- 世界裡的龍（怪-15～怪-18，各世界加總）：" + (_dragonEvents.Count == 0 ? "沒有" : string.Join("、", _dragonEvents.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
        }
        if (_adultPeriods > 0)
            L($"- 世界記號每段出現率（成年後 {_adultPeriods} 段）：" + (_worldFlagPeriods.Count == 0 ? "沒有"
                : string.Join("、", _worldFlagPeriods.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal)
                    .Select(x => $"{x.Key} {x.Value * 1000.0 / _adultPeriods:0.#}‰"))));
        L();
        L("## 戰鬥（戰-3～戰-10）");
        L("- 戰鬥結果：" + (_fightOutcomes.Count == 0 ? "（沒有戰鬥）" : string.Join("、", FightOutcomes.Where(_fightOutcomes.ContainsKey).Select(o => $"{o} {_fightOutcomes[o]}"))));
        L($"- 苦戰得勝過的人生 {Pct(_hardWins)}；死時帶著殘疾的 {Pct(_disabled)}" + (_disabilities.Count == 0 ? "" : "：" + string.Join("、", _disabilities.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
        L();
        L("## 偉業與生平統計（業-4、業-5）");
        L($"- 沒有任何偉業的人生 {Pct(_noDeeds)}；" + string.Join("、", LifeSession.DeedNames.Select(n => $"{n} {Pct(_deeds.GetValueOrDefault(n))}")));
        static int P80(List<int> xs) => xs.Count == 0 ? 0 : xs.OrderBy(x => x).ElementAt(xs.Count * 4 / 5);
        L($"- 死時的善名：中位 {Median(_goodFame):0}、前 20% 在 {P80(_goodFame)} 以上、最高 {(_goodFame.Count == 0 ? 0 : _goodFame.Max())}；惡名：中位 {Median(_badFame):0}、前 20% 在 {P80(_badFame)} 以上、最高 {(_badFame.Count == 0 ? 0 : _badFame.Max())}");
        L($"- 殺人：中位 {Median(_kills):0}、最多 {(_kills.Count == 0 ? 0 : _kills.Max())}；斬殺魔物：中位 {Median(_slain):0}、最多 {(_slain.Count == 0 ? 0 : _slain.Max())}；施法：中位 {Median(_spells):0}、最多 {(_spells.Count == 0 ? 0 : _spells.Max())}");
        // 參-11：分布（中位／前 20%／前 5%／前 1%／最多）。
        static int At(List<int> sorted, double q) => sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * q))];
        foreach (var (key, values) in _spread)
        {
            var sorted = values.OrderBy(x => x).ToList();
            L($"- 分布・{key}：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／前 1% {At(sorted, 0.99)}／最多 {sorted[^1]}");
        }
        L();
        L("## 一生的體感（參-19）");
        var situationPeriods = _situationLevels.Values.Sum();
        if (situationPeriods > 0)
        {
            string SituationShare(int n) => $"{n * 100.0 / situationPeriods:0.#}%";
            L($"- 成年後每段的時局（時-22，{situationPeriods} 段）：" + string.Join("、", LifeSession.SituationLevels.Select(l => $"{l} {SituationShare(_situationLevels.GetValueOrDefault(l))}"))
                + "；各類：" + (_situationKinds.Count == 0 ? "（沒有）" : string.Join("、", LifeSession.SituationKinds.Where(_situationKinds.ContainsKey).Select(k => $"{k} {SituationShare(_situationKinds[k])}"))));
        }
        var unrestPeriods = _unrestScopes.Values.Sum();
        if (unrestPeriods > 0)
            L($"- 成年後每段的民怨（怨-6，{unrestPeriods} 段）：" + string.Join("、", new[] { "此地", "國內", "無" }.Select(k => $"{k} {_unrestScopes.GetValueOrDefault(k) * 100.0 / unrestPeriods:0.#}%")));
        string Dist(List<int> xs) { var o = xs.OrderBy(x => x).ToList(); return o.Count == 0 ? "（沒有）" : $"中位 {At(o, 0.5)}／前 20% {At(o, 0.8)}／最多 {o[^1]}"; }
        foreach (var (kind, list) in _kindPerLife)
            L($"- 每一生的選擇・{kind}：{Dist(list)}");
        var adult = _adultYears.OrderBy(x => x).ToList();
        if (adult.Count > 0 && _kindPerLife.TryGetValue("人生重心", out var focuses))
        {
            var events = _kindPerLife.GetValueOrDefault("一般事件") ?? new List<int>();
            var worlds = _kindPerLife.GetValueOrDefault("世界事件") ?? new List<int>();
            double PerYear(List<int> xs) => xs.Count == 0 ? 0 : xs.Zip(_adultYears, (n, y) => y == 0 ? 0.0 : (double)n / y).OrderBy(x => x).ElementAt(xs.Count / 2);
            L($"- 成年後每年：人生重心 {PerYear(focuses):0.#} 次、一般事件 {PerYear(events):0.#} 個、世界事件 {PerYear(worlds):0.#} 個（中位）");
        }
        L($"- 同一個事件在一生裡又出現（重複的次數）：{Dist(_repeats)}；一生裡同一個事件最多出現：{Dist(_maxRepeat)}");
        L("- 平均每一生出現最多次的事件：" + string.Join("、", _eventTimes.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(12)
            .Select(x => $"{x.Key}〈{_catalog.Events.First(e => e.Id == x.Key).Title}〉{(double)x.Value / Math.Max(1, Lives):0.#}")));
        // 時-14（2026-12-23）：又出現的是哪些事件——推進路線、魔物池、其他。
        string Kind(string id) => _catalog.RouteEvents.Contains(id) ? "路線" : _catalog.ProgressEvents.Contains(id) ? "累積日常" : id.Contains('·') && !LifeSession.IsVersion(id) ? "魔物池" : "其他";
        L("- 一生裡又出現的（平均每生）：" + string.Join("、", _repeatTotals.GroupBy(x => Kind(x.Key)).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Key} {(double)g.Sum(x => x.Value) / Math.Max(1, Lives):0.#}")) + "；最常又出現：" + string.Join("、", _repeatTotals.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(10)
            .Select(x => $"{x.Key}〈{_catalog.Events.First(e => e.Id == x.Key).Title}〉{(double)x.Value / Math.Max(1, Lives):0.##}")));
        L("- 同一種世界局勢一生裡帶出幾個事件（遇過的人生平均／最多）：" + string.Join("、", _flagTotal.OrderByDescending(x => (double)x.Value / _flagLives[x.Key])
            .Select(x => $"{x.Key} {(double)x.Value / _flagLives[x.Key]:0.#}／{_flagMax[x.Key]}")));
        L();
        L("## 人生有多像（參-18）");
        string Ratio(double x) => (100 * x).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        var stageOf = _catalog.Events.ToDictionary(e => e.Id, e => e.Stage, StringComparer.Ordinal);
        foreach (var (name, filter) in new (string, Func<string, bool>)[]
        {
            ("全部事件", _ => true),
            ("成年以後的事件", id => stageOf.GetValueOrDefault(id) == "成年"),
        })
        {
            var (median, p90) = Likeness(filter);
            L($"- 隨機兩個人生的{name}有多少相同（共同÷合計）：中位 {Ratio(median)}、最像的一成在 {Ratio(p90)} 以上");
        }
        var common = _eventLives.Where(x => x.Value * 2 >= Lives).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
        L($"- 一半以上的人生都會遇到的事件（{common.Count}）：" + (common.Count == 0 ? "（沒有）"
            : string.Join("、", common.Select(x => $"{x.Key}〈{_catalog.Events.First(e => e.Id == x.Key).Title}〉{Pct(x.Value)}"))));
        L();
        L("## 人物與宿敵（人-1～人-16，參-17）");
        L("- 死時身邊（含已故）有這種關係的人生：" + string.Join("、", Relations.All.Select(r => $"{Relations.Label(r)} {Pct(_relationLives.GetValueOrDefault(r))}")));
        L($"- 死時有宿敵的人生 {Pct(_nemesisLives)}；宿敵的來源：" + (_nemesisSources.Count == 0 ? "（沒有）"
            : string.Join("、", _nemesisSources.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
        if (_nemesisEvents.Count > 0)
            L("- 「事件或好感」的宿敵是從哪裡結識的（前 8）：" + string.Join("、", _nemesisEvents.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(8).Select(x => $"{x.Key} {x.Value}")));
        L($"- 打鬥生出宿敵 {_grudges} 次；死而復生 {_returns} 次（{Pct(_returnLives)} 的人生）；背叛 {_betrayals} 次（{Pct(_betrayalLives)} 的人生）；收服 {_sworn} 次");
        L($"- 身邊的人死在宿敵手裡 {_victims} 人；死在宿敵手裡的人生 {Pct(_slainByNemesis)}");
        foreach (var (name, values) in new[] { ("結識的人", _met), ("交手次數", _bouts), ("宿敵最高威勢（有宿敵的人生）", _nemesisPower),
            ("伴侶（有後宮之心的人生）", _partners), ("和幾位伴侶生了孩子（有後宮之心的人生）", _childParents) })
        {
            if (values.Count == 0)
                continue;
            var sorted = values.OrderBy(x => x).ToList();
            L($"- 分布・{name}：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／前 1% {At(sorted, 0.99)}／最多 {sorted[^1]}");
        }
        L();
        L("## 吸血鬼與狼人（血-1～血-7）");
        L($"- 有過血脈的人生 {Pct(_bloodEver)}；治好的 {_bloodCured}；接續時天生帶著的 {_bloodBorn}；月圓失控害死的身邊人 {_moonKills}");
        L("- 死時的血脈：" + (_bloodAtDeath.Count == 0 ? "（沒有）" : string.Join("、", _bloodAtDeath.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
        if (_bloodHunts.Count > 0)
        {
            var sorted = _bloodHunts.OrderBy(x => x).ToList();
            L($"- 分布・獵殺血族（獵過的人生）：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／最多 {sorted[^1]}");
        }
        L();
        L("## 匠人（匠-1～匠-6）");
        L($"- 當過匠人的人生 {Pct(_works.Count)}：" + (_crafts.Count == 0 ? "（沒有）" : string.Join("、", Craft.TradeNames.Where(_crafts.ContainsKey).Select(k => $"{k} {_crafts[k]}")))
            + $"；打出的傳說武具 {_relics} 件、附魔的道具 {_enchanted} 件");
        L("- 死時的名號：" + (_craftRanks.Count == 0 ? "（沒有）" : string.Join("、", Craft.Ranks.Select(r => r.Name).Append(Craft.Divine).Where(_craftRanks.ContainsKey).Select(k => $"{k} {_craftRanks[k]}"))));
        if (_works.Count > 0)
        {
            var sorted = _works.OrderBy(x => x).ToList();
            L($"- 分布・作品（當過匠人的人生）：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／最多 {sorted[^1]}");
        }
        L();
        L("## 宮廷陰謀與毒殺（謀-1～謀-5）");
        L($"- 進過宮廷的人生 {Pct(_courtiers)}；密謀過 {Pct(_plotters)}；陰謀敗露 {Pct(_exposed)}；被人盯上要毒死 {Pct(_hunted)}；中毒身亡 {Pct(_poisoned)}；毒師 {_poisoners}");
        L("- 密謀的目標：" + (_schemes.Count == 0 ? "（沒有）" : string.Join("、", Court.Targets.Where(_schemes.ContainsKey).Select(k => $"{k} {_schemes[k]}"))));
        L("- 得手：" + (_strikes.Count == 0 ? "（沒有）" : string.Join("、", Court.Targets.Where(_strikes.ContainsKey).Select(k => $"{k} {_strikes[k]}"))));
        L();
        L("## 商會與貿易（商-1～商-8）");
        L($"- 進過商會的人生 {Pct(_merchants)}（自己開商號 {_founders}）；賺過商利的人生 {Pct(_traders)}；放過貸 {Pct(_lenders)}、遇過賴帳 {Pct(_badDebts)}、國王還過錢 {Pct(_repaid)}；入股過 {Pct(_investors)}；囤過糧 {Pct(_hoarders)}；開了 {_branches} 間分號；破產 {Pct(_bankrupt)}；被盯上家產 {Pct(_seized)}");
        L("- 死時的商會階級：" + (_houseRanks.Count == 0 ? "（沒有）" : string.Join("、", Trade.Ranks.Select(r => r.Name).Append(Trade.Master).Append("離開了").Where(_houseRanks.ContainsKey).Select(k => $"{k} {_houseRanks[k]}"))));
        if (_profits.Count > 0)
        {
            var sorted = _profits.OrderBy(x => x).ToList();
            L($"- 分布・商利（賺過的人生）：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／最多 {sorted[^1]}");
        }
        L();
        L("## 騎士團與聖戰（團-1～團-5）");
        L($"- 入過騎士團的人生 {Pct(_knights)}；被逐出 {Pct(_expelled)}；遭國君清算 {Pct(_purged)}；發起過聖戰 {Pct(_crusaders)}；教宗 {_popes}");
        L("- 死時的階級：" + (_orderRanks.Count == 0 ? "（沒有）" : string.Join("、", Knights.Ranks.Select(r => r.Name).Append(Knights.Master).Where(_orderRanks.ContainsKey).Select(k => $"{k} {_orderRanks[k]}"))));
        if (_merits.Count > 0)
        {
            var sorted = _merits.OrderBy(x => x).ToList();
            L($"- 分布・團功（入過騎士團的人生）：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／最多 {sorted[^1]}");
        }
        L();
        L("## 瘟疫與醫者（疫-1～疫-6）");
        L($"- 染過瘟疫的人生 {Pct(_infected)}；死於瘟疫 {Pct(_plagueDeaths)}；撐過來的 {Pct(_survivors)}；留下病根 {_scarred}；爆發 {_outbreaks} 次、散播過瘟疫的人生 {_spreaders}、遏止 {_stopped} 次");
        L($"- 當過醫者的人生 {Pct(_medics)}；死時的名號：" + (_medicRanks.Count == 0 ? "（沒有）" : string.Join("、", Plague.Ranks.Select(r => r.Name).Append("神醫").Where(_medicRanks.ContainsKey).Select(k => $"{k} {_medicRanks[k]}"))));
        if (_cured.Count > 0)
        {
            var sorted = _cured.OrderBy(x => x).ToList();
            L($"- 分布・救治（當過醫者的人生）：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／前 1% {At(sorted, 0.99)}／最多 {sorted[^1]}");
        }
        L();
        L("## 海盜與航海（海-1～海-7）");
        L($"- 出生在靠海聚落的人生 {Pct(_bornCoastal)}、死時在靠海聚落 {Pct(_diedCoastal)}；世界裡（第一個人生死時）有港口的聚落 {_ports}、靠海的聚落 {_coastal}");
        L($"- 有過船的人生 {Pct(_shipEver)}；沉過的船 {_sunk}；葬身大海 {Pct(_drowned)}；當過海盜 {Pct(_pirates)}；拿過私掠許可 {Pct(_marques)}；劫掠港口 {_portRaids} 次；討伐過海怪 {_seaMonsters}；尋得寶藏 {_treasures}");
        L("- 死時的船：" + (_shipsAtDeath.Count == 0 ? "（沒有）" : string.Join("、", _shipsAtDeath.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
        L("- 死時的海盜名號：" + (_pirateRanks.Count == 0 ? "（沒有）" : string.Join("、", Professions.Ladder("海盜").Select(r => r.Name).Concat(Professions.Specials("海盜")).Where(_pirateRanks.ContainsKey).Select(k => $"{k} {_pirateRanks[k]}"))));
        if (_plunders.Count > 0)
        {
            var sorted = _plunders.OrderBy(x => x).ToList();
            L($"- 分布・劫掠（劫掠過的人生）：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／前 1% {At(sorted, 0.99)}／最多 {sorted[^1]}");
        }
        L();
        L("## 競技場與比武大會（鬥-1～鬥-6）");
        L($"- 上過競技場的人生 {Pct(_arenaEver)}；死在競技場上 {Pct(_arenaDeaths)}；以劍贖身 {_arenaFreed}；競技場之王 {_arenaKings}");
        L("- 死時的名號：" + (_arenaRanks.Count == 0 ? "（沒有）" : string.Join("、", Arena.Ranks.Select(r => r.Name).Append("競技場之王").Where(_arenaRanks.ContainsKey).Select(k => $"{k} {_arenaRanks[k]}"))));
        L($"- 上過比武大會的人生 {Pct(_boutEver)}；比武冠軍 {Pct(_boutChampions)}；面具騎士 {_maskedKnights}");
        foreach (var (name, values) in new[] { ("勝場（上過競技場的人生）", _arenaWins), ("比武勝場（上過比武大會的人生）", _boutWins) })
        {
            if (values.Count == 0)
                continue;
            var sorted = values.OrderBy(x => x).ToList();
            L($"- 分布・{name}：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／前 1% {At(sorted, 0.99)}／最多 {sorted[^1]}");
        }
        L();
        L("## 地下公會（會-1～會-5）");
        L($"- 入過盜賊公會的人生 {Pct(_guildThief)}、刺客公會 {Pct(_guildAssassin)}；被砍手 {Pct(_maimed)}、被處決 {Pct(_executed)}");
        L("- 死時的階級：" + (_guildRanks.Count == 0 ? "（沒有）" : string.Join("、", _guildRanks.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
        foreach (var (name, values) in new[] { ("前科（被抓過的人生）", _priors), ("刺殺成功（刺殺過的人生）", _assassinations) })
        {
            if (values.Count == 0)
                continue;
            var sorted = values.OrderBy(x => x).ToList();
            L($"- 分布・{name}：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／前 1% {At(sorted, 0.99)}／最多 {sorted[^1]}");
        }
        L();
        L("## 邪教（教-1～教-8）");
        L($"- 入過邪教的人生 {Pct(_cultJoined)}；當過教主 {Pct(_cultLed)}；揭曉：真有其神 {_cultReal}、一場騙局 {_cultFake}；剿滅過邪教的人生 {Pct(_cultHunted)}");
        L("- 各邪教（入過的人生）：" + (_cultGods.Count == 0 ? "（沒有）" : string.Join("、", _cultGods.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
        foreach (var (name, values) in new[] { ("教主死時的信徒", _cultFollowers), ("剿滅的邪教（剿滅過的人生）", _cultsDestroyed) })
        {
            if (values.Count == 0)
                continue;
            var sorted = values.OrderBy(x => x).ToList();
            L($"- 分布・{name}：中位 {At(sorted, 0.5)}／前 20% {At(sorted, 0.8)}／前 5% {At(sorted, 0.95)}／前 1% {At(sorted, 0.99)}／最多 {sorted[^1]}");
        }
        L();
        L("## 家族（承-3～承-6）");
        L($"- 每一生的子女數：中位 {Median(_childCounts):0}、最多 {(_childCounts.Count == 0 ? 0 : _childCounts.Max())}；沒有子女的 {Pct(_childCounts.Count(n => n == 0))}");
        if (_options.Generations > 1)
        {
            L($"- 家族延續（最多 {_options.Generations} 代）：" + string.Join("、", _lineLengths.GroupBy(n => n).OrderBy(g => g.Key).Select(g => $"{g.Key} 代 {g.Count()} 家")));
            L("- 各代人生數：" + string.Join("、", _generationLives.OrderBy(x => x.Key).Select(x => $"第 {x.Key} 代 {x.Value}")));
            L("- 接續的是：" + (_heirs.Count == 0 ? "（沒有）" : string.Join("、", _heirs.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}"))));
            L($"- 接續時相當人類的年紀：中位 {Median(_heirAges):0} 歲；未成年接續的 {(_heirAges.Count == 0 ? "0" : (100.0 * _heirAges.Count(a => a < 16) / _heirAges.Count).ToString("0.#", CultureInfo.InvariantCulture))}%");
            L($"- 接續時的金幣：中位 {Median(_heirGold):0}、最多 {(_heirGold.Count == 0 ? 0 : _heirGold.Max())}；身分：" + string.Join("、", _heirRanks.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}")));
        }
        L();
        L("## 一生");
        L($"- 選擇數：中位 {Median(_choices):0}、最少 {(_choices.Count == 0 ? 0 : _choices.Min())}、最多 {(_choices.Count == 0 ? 0 : _choices.Max())}");
        L($"- 相當人類的壽命：中位 {Median(_humanAges):0} 歲；未滿 16 歲就死的 {Pct(_humanAges.Count(a => a < 16))}");
        L("- 死因：" + string.Join("、", _deaths.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(12).Select(x => $"{x.Key} {Pct(x.Value)}")));
        L("- 出生：" + string.Join("、", _birth.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {x.Value}")));
        L();
        L("## 結局");
        L("- 死時的身分：" + string.Join("、", _ranks.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {Pct(x.Value)}")));
        L("- 位階：" + string.Join("、", _tiers.OrderBy(x => x.Key).Select(x => $"{Rules.TierName(x.Key)} {Pct(x.Value)}")));
        L($"- 最高屬性（含加成）：中位 {Median(_bestScore):0}；達 18 的 {Pct(_bestScore.Count(x => x >= 18))}、破 20 的 {Pct(_bestScore.Count(x => x > 20))}");
        L($"- 專長數：中位 {Median(_featCounts):0}、最多 {(_featCounts.Count == 0 ? 0 : _featCounts.Max())}；遺產金幣：中位 {Median(_gold):0}、最多 {(_gold.Count == 0 ? 0 : _gold.Max())}");
        L("- 最常拿到的專長：" + string.Join("、", _feats.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(15).Select(x => $"{x.Key} {Pct(x.Value)}")));
        L("- 最常拿到的道具：" + string.Join("、", _items.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(15).Select(x => $"{x.Key} {Pct(x.Value)}")));
        var neverFeats = _catalog.Glossary.Keys.Where(k => k.Category == "專長" && !_feats.ContainsKey(k.Name)).Select(k => k.Name).Order(StringComparer.Ordinal).ToList();
        var neverItems = _catalog.Glossary.Keys.Where(k => k.Category == "道具" && !_items.ContainsKey(k.Name)).Select(k => k.Name).Order(StringComparer.Ordinal).ToList();
        L($"- 沒人拿到的專長（{neverFeats.Count}）：{string.Join("、", neverFeats)}");
        L($"- 沒人拿到的道具（{neverItems.Count}）：{string.Join("、", neverItems)}");
        // 物-3、物-4：詛咒裝備與世界道具（世界道具的傳說只在對應種族的領地完成，看世界裡住了哪些種族）。
        string Share(Func<GlossaryEntry, bool> kind) => string.Join("、", _catalog.Glossary.Values.Where(g => g.Category == "道具" && kind(g))
            .OrderBy(g => g.Name, StringComparer.Ordinal).Select(g => $"{g.Name} {Pct(_items.GetValueOrDefault(g.Name))}"));
        L($"- 詛咒裝備：{Share(g => g.Cursed)}");
        L("- 死時的陣營：" + string.Join("、", _alignments.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {Pct(x.Value)}")));
        L("- 死時的性格（偏 20 以上）：" + string.Join("、", _traits.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {Pct(x.Value)}")));
        L($"- 世界道具：{Share(g => g.World.Length > 0)}；成為真神 {Pct(_feats.GetValueOrDefault("真神"))}");
        L();
        // 參-20：稀有不是問題，只有結構上到不了的要修。
        var unreachable = ContentReach.Problems(_catalog);
        L($"## 結構上到不了的內容（要修，{unreachable.Count}）");
        L(unreachable.Count == 0 ? "沒有。" : "條件要的東西沒有任何事件給、或只有自己給——不論怎麼玩都不會出現。");
        foreach (var (where, problem) in unreachable)
            L($"- {where}：{problem}");
        L();
        var never = NeverSeen;
        L($"## 從沒出現的事件（{never.Count}；這次的世界與次數裡沒遇到，稀有的照樣保留，參-20）");
        foreach (var e in never.OrderBy(e => e.Id, StringComparer.Ordinal))
            L($"- {e.Id}〈{e.Title}〉{e.Stage}{(e.Focus is null ? "" : "／" + e.Focus)}｜條件 {Conds(e.Conditions)}");
        L();
        var rare = _catalog.Events.Where(e => _eventLives.TryGetValue(e.Id, out var n) && n * 100 < Lives).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        L($"## 很少出現的事件（不到 1% 的人生，{rare.Count}）");
        foreach (var e in rare)
            L($"- {e.Id}〈{e.Title}〉{_eventLives[e.Id]} 次｜條件 {Conds(e.Conditions)}");
        L();
        var offered = NeverOffered;
        L($"## 事件出現過、選項卻從沒出現（{offered.Count}；同上，稀有的保留）");
        foreach (var (e, o) in offered)
            L($"- {e.Id}#{o.No}〈{e.Title}〉「{LifeText.Plain(o.Text)}」｜條件 {Conds(o.Conditions)}");
        L();
        var skewed = _optionRolls.Where(x => x.Value.Checks >= 20 && (x.Value.Successes * 100 >= x.Value.Checks * 95 || x.Value.Successes * 100 <= x.Value.Checks * 5))
            .OrderBy(x => x.Key.Item1, StringComparer.Ordinal).ThenBy(x => x.Key.Item2).ToList();
        L($"## 檢定太簡單或太難（擲過 20 次以上、成功率 ≥95% 或 ≤5%，{skewed.Count}）");
        foreach (var ((id, no), (checks, ok)) in skewed)
        {
            var e = _catalog.Events.First(x => x.Id == id);
            var o = e.Options.First(x => x.No == no);
            L($"- {id}#{no}〈{e.Title}〉{o.Check} 難度 {o.Dc}：{ok}/{checks}（{100.0 * ok / checks:0}%）");
        }
        L();
        L("## 偉業與道具的來源（參-16，每項前 5 個；次數／佔這一項的比例）");
        void Sources(string what, Dictionary<string, int> sources)
        {
            var total = sources.Values.Sum();
            L($"- {what}（{total} 次）：" + string.Join("；", sources.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(5)
                .Select(x => $"{x.Key} {x.Value}（{100.0 * x.Value / total:0}%）")));
        }
        foreach (var name in LifeSession.DeedNames.Where(_deedSources.ContainsKey))
            Sources($"偉業「{name}」", _deedSources[name]);
        bool Legendary(string item) => _catalog.Glossary.TryGetValue(("道具", item), out var g) && g.Rarity is "傳說" or "神器";
        foreach (var (item, sources) in _itemSources.Where(x => Legendary(x.Key) || x.Value.Values.Sum() >= Lives / 5)
                     .OrderByDescending(x => x.Value.Values.Sum()).ThenBy(x => x.Key, StringComparer.Ordinal))
            Sources($"道具「{item}」", sources);
        L();
        L("## 記號（拿到的人生比例）");
        L(string.Join("、", _flags.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key} {Pct(x.Value)}")));
        return sb.ToString();
    }
}
