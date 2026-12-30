using System.Globalization;
using System.Text;
using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>參-24：銜接檢查器的設定。</summary>
public sealed record CoherenceOptions
{
    /// <summary>幾個人生（出身 × 人生重心輪流）。</summary>
    public int Lives { get; init; } = 70;

    public ulong Seed { get; init; } = 7;
    public DemoMapSize MapSize { get; init; } = DemoMapSize.Small;
    public int PrehistoryYears { get; init; } = 100;

    /// <summary>前幾個人生印出完整的經過。</summary>
    public int Transcripts { get; init; } = 3;

    /// <summary>每類可疑事件列幾個。</summary>
    public int Top { get; init; } = 40;

    /// <summary>只玩這些出身（空＝農民、工匠、士兵、商人、神職、貴族、王族輪流）。</summary>
    public IReadOnlyList<BirthStatus> Births { get; init; } = Array.Empty<BirthStatus>();

    /// <summary>只玩這些人生重心（空＝所有不限身分的重心與爭取晉升輪流）。</summary>
    public IReadOnlyList<string> Focuses { get; init; } = Array.Empty<string>();
}

/// <summary>
/// 參-24（使用者 2026-12-23：給 Claude 自己用的試玩裝置）：照「出身 × 人生重心」輪流玩完一生，一路檢查遇到的事件合不合理——
/// 合不合目前的身分與職業、重心的事件佔多少、有沒有一直遇到一樣的事件——列出可疑的事件與前後經過。
/// 遊戲本身不讀它；判斷用的關鍵字只是線索，最後由人看前後文決定。
/// </summary>
public static class Coherence
{
    private static readonly BirthStatus[] Births =
        { BirthStatus.Peasant, BirthStatus.Artisan, BirthStatus.Soldier, BirthStatus.Merchant, BirthStatus.Clergy, BirthStatus.Noble, BirthStatus.Royal };

    /// <summary>男爵以上遇到就可疑的平民處境（被雇用、領賞、討生活）。</summary>
    internal static readonly string[] CommonerWords =
    {
        "工錢", "雇", "僱", "懸賞", "賞金", "招人", "應徵", "打工", "臨時工", "零工", "討活", "討生活", "找活", "房東", "鄰居", "隔壁",
        "零錢", "銅幣", "進城稅", "排隊", "路邊的小酒館", "路邊小酒館", "扛", "搬貨", "老闆讓你", "老闆要你", "工頭", "主人家", "你家的田", "你的田",
    };

    /// <summary>平民遇到就可疑的上流處境（自己的城堡、領地、家臣）。</summary>
    internal static readonly string[] UpperWords =
        { "你的城堡", "你的領地", "你的封地", "你的佃農", "你的家臣", "你的扈從", "你的騎士們", "你的臣民", "你的領民", "你的封臣" };

    /// <summary>職業的線索（文字 → 要是什麼才合理）。</summary>
    private static readonly (string Word, string Need)[] CareerWords =
    {
        ("你的商會", "商會"), ("你的商號", "商會"), ("你的工坊", "匠人"), ("你的鐵鋪", "匠人"), ("你的騎士團", "騎士團"), ("團長要你", "騎士團"),
        ("公會要你", "公會"), ("你的船", "船"), ("你的教派", "邪教"), ("你的信徒", "邪教或神職"),
        // 2026-12-24 擴大：軍中、店鋪與作坊、田裡、主人、教區的處境。
        ("你所在的軍隊", "軍中"), ("你的部隊", "軍中"), ("你的長官", "軍中"), ("隊長命令你", "軍中"), ("你的連隊", "軍中"), ("營裡的弟兄", "軍中"),
        ("你的店", "店鋪"), ("你的攤", "店鋪"), ("你的鋪子", "店鋪"), ("你的客人", "店鋪"), ("你的作坊", "作坊"), ("你的學徒", "作坊"),
        ("你的田", "田"), ("你的麥", "田"), ("你家的田", "田"), ("你的羊", "田"), ("你的牛", "田"),
        ("你的主人", "奴隸"), ("主人要你", "奴隸"), ("主人叫你", "奴隸"), ("監工", "奴隸"),
        ("你的教區", "神職"), ("你的信眾", "神職"), ("你講道", "神職"),
        ("你家", "有家"), ("你的屋子", "有家"), ("你的房子", "有家"), ("回到家", "有家"), ("你住的", "有家"),
        ("下田", "農事"), ("割麥", "農事"), ("犁田", "農事"), ("播種", "農事"), ("你的麥田", "農事"),
        ("收你當學徒", "當學徒"), ("收你做學徒", "當學徒"), ("在找學徒", "當學徒"),
    };

    public static string Run(CoherenceOptions options, LifeCatalog? catalog = null, Action<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        catalog ??= LifeCatalog.Default;
        var start = new NewLifeOptions { Seed = options.Seed, MapSize = options.MapSize, PrehistoryYears = options.PrehistoryYears, StartNumber = 1 };
        var world = NewLifeStarter.Start(start).World;
        var focuses = options.Focuses.Count > 0 ? options.Focuses.ToList()
            : catalog.Focuses.Where(f => (f.Ranks.Length == 0 || f.Name == LifeSession.ClimbFocus) && Orgs.OfFocus(f.Name) is null && f.Name is not (Orgs.LeaveFocus or Arcs.Focus or Arcs.LeaveFocus))
                .Select(f => f.Name).ToList(); // 組-1：效忠的重心是加入組織後自動換的，不另外指定
        var births = options.Births.Count > 0 ? options.Births.ToArray() : Births;
        var flagOdds = new PlaytestOptions();
        var findings = new Dictionary<string, Dictionary<string, Finding>>(StringComparer.Ordinal);
        var focusShare = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        var relevantShare = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        var worldShares = new List<double>();
        var focusAll = new List<double>();
        var repeats = new List<int>();
        var routine = new Dictionary<string, int>(StringComparer.Ordinal);
        var transcripts = new StringBuilder();
        var lives = 0;
        for (var i = 0; i < options.Lives; i++)
        {
            progress?.Invoke(i);
            var birth = births[i % births.Length];
            var focus = focuses[i / births.Length % focuses.Count];
            LifeSession s;
            try
            {
                var life = start with { StartNumber = (ulong)i + 1, Status = birth };
                s = LifeSession.Start(NewLifeStarter.Born(world, life), life, catalog);
            }
            catch (Exception e) when (e is InvalidOperationException or ArgumentException)
            {
                continue; // 這個世界沒有這種出身的地方
            }
            lives++;
            var dice = new Dice(options.Seed, i);
            s.FrozenWorld = true;
            s.ExtraWorldFlags = () => LifeSession.WorldFlags.Where(f => dice.Next(100000) < flagOdds.PermilleOf(f) * 100).ToArray();
            var times = new Dictionary<string, int>(StringComparer.Ordinal);
            int matched = 0, general = 0, relevant = 0, all = 0, worldly = 0, onFocus = 0;
            var writing = i < options.Transcripts;
            if (writing)
                transcripts.AppendLine(CultureInfo.InvariantCulture, $"\n### 第 {i + 1} 生：{s.Character.Name}（{s.Character.Birth.Race}，{s.Character.Rank}出身，重心「{focus}」）\n");
            s.OnPresent = (e, _) =>
            {
                if (s.Age < s.AdultYears)
                    return;
                times[e.Id] = times.GetValueOrDefault(e.Id) + 1;
                var where = $"第 {i + 1} 生 {s.Age} 歲 {s.RankLine}／{s.Focus ?? "－"}";
                var notes = Check(s, e).ToList();
                foreach (var (kind, why) in notes)
                {
                    if (!findings.TryGetValue(kind, out var list))
                        findings[kind] = list = new Dictionary<string, Finding>(StringComparer.Ordinal);
                    if (!list.TryGetValue(e.Id, out var f))
                        list[e.Id] = f = new Finding(e, why, where);
                    f.Count++;
                }
                all++;
                if (WorldOrSituation(e))
                    worldly++;
                if (s.OnFocus(e))
                    onFocus++;
                if (!WorldOrSituation(e))
                {
                    general++;
                    if (s.OnFocus(e))
                        matched++; // 組-3：效忠的重心也算
                    if (s.Relevant(e))
                        relevant++; // 時-23
                }
                if (writing)
                    transcripts.AppendLine(CultureInfo.InvariantCulture,
                        $"- {s.Age} 歲［{s.RankLine}／{s.Focus ?? "－"}］{e.Id}〈{e.Title}〉{(e.Focus is null ? "" : $"（{e.Focus}）")}{string.Concat(notes.Select(n => $" ⚠{n.Kind}"))}");
            };
            for (var n = 0; n < 5000 && !s.Ended && !(s.Ageless && s.Age >= PlaytestReport.AgelessYears); n++)
            {
                var prompt = s.Prompt;
                var pick = prompt.Title == "人生重心"
                    ? Math.Max(0, prompt.Choices.ToList().FindIndex(c => LifeText.Plain(c.Text).Contains(focus, StringComparison.Ordinal)))
                    : dice.Next(prompt.Choices.Count);
                if (writing && s.PresentedEvent is { } shown && s.Age >= s.AdultYears)
                    transcripts.AppendLine(CultureInfo.InvariantCulture, $"  → {LifeText.Plain(prompt.Choices[pick].Text)}");
                s.Choose(pick);
            }
            if (general > 0)
            {
                if (!focusShare.TryGetValue(focus, out var shares))
                    focusShare[focus] = shares = new List<double>();
                shares.Add((double)matched / general);
                var origin = BirthStatuses.Name(s.Character.Birth.Status);
                if (!relevantShare.TryGetValue(origin, out var rel))
                    relevantShare[origin] = rel = new List<double>();
                rel.Add((double)relevant / general);
            }
            if (all > 0)
            {
                worldShares.Add((double)worldly / all); // 時-15
                focusAll.Add((double)onFocus / all); // 時-26
            }
            repeats.Add(times.Values.Sum(n => n - 1));
            foreach (var (id, n) in times.Where(x => x.Value >= 3))
                routine[id] = routine.GetValueOrDefault(id) + 1;
        }
        return Write(options, catalog, lives, findings, focusShare, relevantShare, repeats, routine, transcripts.ToString(), worldShares, focusAll);
    }

    private static bool WorldOrSituation(LifeEvent e)
        => e.Conditions.Any(c => c.Key is "世界" or "瘟疫" or "時局" or "時局類" or "民怨");

    /// <summary>參-24：這個事件此刻遇到可不可疑（身分、職業）。</summary>
    internal static IEnumerable<(string Kind, string Why)> Check(LifeSession s, LifeEvent e)
    {
        var rank = s.Character.Rank;
        var text = e.Title + e.Text;
        var ranked = e.Conditions.Any(c => c.Key == "身分");
        if (!ranked && SocialRank.Expand("貴族|王族").Contains(rank) && CommonerWords.FirstOrDefault(text.Contains) is { } low)
            yield return ("平民處境給了貴族", $"「{low}」");
        if (!ranked && (SocialRank.Expand("平民").Contains(rank) || rank == "奴隸") && UpperWords.FirstOrDefault(text.Contains) is { } high)
            yield return ("上流處境給了平民", $"「{high}」");
        foreach (var (word, need) in CareerWords)
        {
            if (!text.Contains(word, StringComparison.Ordinal))
                continue;
            var ok = need switch
            {
                "商會" => s.Character.House.Length > 0,
                "匠人" => s.Character.Craft.Length > 0,
                "騎士團" => s.Character.KnightOrder != 0,
                "公會" => Guilds.All.Any(g => s.Character.Flags.Contains(g.Flag) || s.Character.Flags.Contains(g.LeaderFlag)),
                "船" => s.Character.Ship.Length > 0,
                "邪教" => s.Character.Cult is not null,
                "軍中" => rank == "士兵" || SocialRank.Expand("上流").Contains(rank) || s.Character.Flags.Contains("從軍") || s.Character.Flags.Contains("傭兵") || s.Character.KnightOrder != 0,
                "店鋪" => rank is "商人" or "工匠" or "奴隸商人" || s.Character.House.Length > 0 || s.Character.Craft.Length > 0,
                "作坊" => rank == "工匠" || s.Character.Craft.Length > 0,
                "田" => rank is "農民" or "奴隸" || SocialRank.Expand("上流").Contains(rank),
                "奴隸" => rank == "奴隸",
                "神職" => rank == "神職" || s.Character.Flags.Contains("祭司"),
                "有家" => rank != "流民",
                "農事" => rank is "農民" or "奴隸" or "流民",
                "當學徒" => !SocialRank.Expand("上流").Contains(rank),
                _ => s.Character.Cult is not null || rank == "神職",
            };
            var guaranteed = e.Conditions.Any(c => c.Key is "商會" or "匠人" or "騎士團" or "船" or "邪教" or "邪教身分" or "標記"
                || c.Key == "身分" && c.Op == "=" && Situational(need) && SocialRank.Expand(c.Value).All(r => Fits(need, r)));
            if (!ok && !guaranteed)
                yield return (Situational(need) ? "處境與身分不合" : "職業不合", $"「{word}」，可是現在是{rank}");
        }
        // 參-24（2026-12-25）：開頭沒交代你為什麼在這裡（第一句沒有「你」，也不是事情找上門、世界大事、家裡的事）。
        var first = e.Text.Split('。', '！', '？')[0];
        if (!first.Contains('你') && !first.StartsWith('{') && !WorldOrSituation(e) && !ComesToYou.Any(first.Contains))
            yield return ("開頭沒交代你為什麼在這裡", $"「{(first.Length > 24 ? first[..24] + "…" : first)}」");
        // 組-10：窮困口吻的事件，卻給了身上有錢或組織供吃住的人。
        if (PoorWords.FirstOrDefault(text.Contains) is { } poor && !e.Conditions.Any(c => c.Key == "金幣" && c.Op is "<" or "<=")
            && (s.Character.Gold >= TempRichGold || s.Resident) && !e.Conditions.Any(c => c.Key == "吃住" && c.Value == "無"))
            yield return ("窮困口吻，可是有錢或有吃住", $"「{poor}」，金幣 {s.Character.Gold}{(s.Resident ? $"，住在{s.Character.Loyalty}" : "")}");
        // 組-10：家鄉的事件給了住在組織裡、沒在探親的人（排事件時就會擋掉，這裡是保險）。
        if (s.Resident && !s.HoldsForTest("探親=是") && LifeSession.HomeScene(e))
            yield return ("家鄉的事給了住在組織裡的人", $"住在{s.Character.Loyalty}");
    }

    /// <summary>參-24：事情自己找上門的開頭（不必另外交代你為什麼在這裡）。</summary>
    private static readonly string[] ComesToYou = { "上門", "來到", "找上", "登門", "敲門", "捎信", "送來", "傳來", "來找", "帶來", "貼著", "貼出", "家裡", "父親", "母親", "祖母", "祖父", "傳遍", "招人", "召集" };

    /// <summary>組-10：窮困口吻的字（排隊領救濟、討剩菜、挨餓……）。</summary>
    private static readonly string[] PoorWords = { "討飯", "發霉的麵包", "剩菜", "餓肚子", "挨餓", "乞討", "要飯", "排隊領", "城牆根", "熬不過這個冬天", "餓了兩天", "沒有生火煮飯" };

    /// <summary>【TEMP】組-10：身上有這麼多金幣就不算窮。</summary>
    public const int TempRichGold = 30;

    /// <summary>參-24：看身分的處境（不是看加入了哪個組織）。</summary>
    private static bool Situational(string need) => need is "軍中" or "店鋪" or "作坊" or "田" or "奴隸" or "神職" or "有家" or "農事" or "當學徒";

    /// <summary>參-24：這個身分本來就合這種處境（事件的身分條件全是這種身分，就不必再檢查）。</summary>
    private static bool Fits(string need, string rank) => need switch
    {
        "軍中" => rank == "士兵" || SocialRank.Expand("上流").Contains(rank),
        "店鋪" => rank is "商人" or "工匠" or "奴隸商人",
        "作坊" => rank == "工匠",
        "田" => rank is "農民" or "奴隸" || SocialRank.Expand("上流").Contains(rank),
        "奴隸" => rank == "奴隸",
        "有家" => rank != "流民",
        "農事" => rank is "農民" or "奴隸" or "流民",
        "當學徒" => !SocialRank.Expand("上流").Contains(rank),
        _ => rank == "神職",
    };

    private sealed class Finding(LifeEvent e, string why, string where)
    {
        public LifeEvent Event { get; } = e;
        public string Why { get; } = why;
        public string Where { get; } = where;
        public int Count { get; set; }
    }

    private static string Write(CoherenceOptions o, LifeCatalog catalog, int lives, Dictionary<string, Dictionary<string, Finding>> findings,
        Dictionary<string, List<double>> focusShare, Dictionary<string, List<double>> relevantShare, List<int> repeats, Dictionary<string, int> routine, string transcripts,
        List<double>? worldShares = null, List<double>? focusAll = null)
    {
        var sb = new StringBuilder();
        void L(string line) => sb.AppendLine(line);
        L($"# 銜接檢查（參-24）：{lives} 個人生（種子 {o.Seed}、{o.MapSize}、前史 {o.PrehistoryYears} 年；出身 × 人生重心輪流，凍結的世界）");
        L("");
        L("## 可疑的事件");
        foreach (var kind in new[] { "平民處境給了貴族", "上流處境給了平民", "處境與身分不合", "職業不合", "開頭沒交代你為什麼在這裡", "窮困口吻，可是有錢或有吃住", "家鄉的事給了住在組織裡的人" })
        {
            var list = findings.GetValueOrDefault(kind)?.Values.OrderByDescending(f => f.Count).ToList() ?? new List<Finding>();
            L($"\n### {kind}（{list.Count} 種、{list.Sum(f => f.Count)} 次）");
            foreach (var f in list.Take(o.Top))
                L($"- {f.Event.Id}〈{f.Event.Title}〉×{f.Count}　{f.Why}　例：{f.Where}｜{Short(f.Event.Text)}");
        }
        L("\n## 人生重心的事件佔多少（成年後不算世界、時局事件，重心對上的比例，各生平均）");
        foreach (var (focus, shares) in focusShare.OrderBy(x => x.Value.Average()))
            L($"- {focus}：{shares.Average():P0}（{shares.Count} 生；重心底下有 {catalog.Events.Count(e => e.Focus == focus)} 個事件）");
        if (worldShares is { Count: > 0 } && focusAll is { Count: > 0 })
        {
            L("\n## 成年後全部事件（含世界、時局事件，各生平均）");
            L($"- 世界與時局事件佔：{worldShares.Average():P0}（時-15）");
            L($"- 合現在人生重心的佔：{focusAll.Average():P0}（時-26）");
        }
        L("\n## 合重心、身分或職業的事件佔多少（時-23；成年後一般事件，依出身，各生平均）");
        foreach (var (birth, shares) in relevantShare.OrderBy(x => x.Key, StringComparer.Ordinal))
            L($"- {birth}出身：{shares.Average():P0}（{shares.Count} 生）");
        L($"- 全部：{(relevantShare.Count == 0 ? 0 : relevantShare.Values.SelectMany(x => x).Average()):P0}");
        L("\n## 重複");
        var sorted = repeats.OrderBy(x => x).ToList();
        L($"- 成年後同一個事件又出現：中位 {(sorted.Count == 0 ? 0 : sorted[sorted.Count / 2])}、最多 {(sorted.Count == 0 ? 0 : sorted[^1])}");
        L("- 一生遇到 3 次以上的事件（幾生遇到；多半是累積計數的日常，該寫幾個不同的版本）：");
        foreach (var (id, n) in routine.OrderByDescending(x => x.Value).Take(o.Top))
        {
            var e = catalog.Events.First(x => x.Id == id);
            L($"  - {id}〈{e.Title}〉{n} 生｜{Short(e.Text)}");
        }
        L("\n## 經過");
        sb.Append(transcripts);
        return sb.ToString();
    }

    private static string Short(string text) => text.Length <= 40 ? text : text[..40] + "…";

    /// <summary>檢查器自己的抽選（和遊戲的亂數分開）。</summary>
    private sealed class Dice(ulong seed, int life)
    {
        private readonly EntityLocalRandom _random = EntityLocalRandom.Create(RngRegistry.Create(seed), EntityId.From(checked((ulong)life + 1UL)),
            RngStreams.Character, "NEWWORLD-COHERENCE-v1");
        private ulong _index;

        public int Next(int count) => (int)(_random.GetUInt64(_index++) % (ulong)count);
    }
}
