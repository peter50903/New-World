namespace NewWorld.Rpg;

/// <summary>New-World 戰-3～戰-10：遭遇裡的戰鬥、最後的機會、看風險的獎勵與殘疾。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】戰-6：戰力多少以上算重要戰鬥（一輪一輪打）。</summary>
    public const int TempMajorFoeMight = 4;

    /// <summary>【TEMP】戰-6：重要戰鬥要擊中對方幾次、最多幾輪。</summary>
    public const int TempFoeEndurance = 3, TempMaxRounds = 6;

    /// <summary>【TEMP】戰-6：穩紮穩打的檢定加值（d20，判-4）。</summary>
    public const int TempSteadyBonus = 3;

    /// <summary>【TEMP】判-10、戰-11：大失敗挨幾倍的傷；戰力多少以上的強敵（巨龍、惡魔、巨人……）大失敗不給最後的機會。</summary>
    public const int TempBlunderWound = 2, TempDeadlyFoeMight = 7;

    /// <summary>【TEMP】戰-8：最後的機會（背水一戰）多加的檢定加值。2026-12-25 試玩：改 d20 後最後一擊的成功率掉了，戰死從 3.3% 升到 6%。</summary>
    public const int TempLastStandBonus = 3;

    /// <summary>【TEMP】戰-7：失敗效果沒寫健康損失時，一記全傷多少；對方戰力每點加多少。</summary>
    public const int TempBaseWound = 5, TempWoundPerMightTenths = 6;

    /// <summary>【TEMP】戰-6、戰-8：撤退、逃跑的基本難度；談判的基本難度。</summary>
    public const int TempFleeDc = 12, TempParleyDc = 13;

    /// <summary>【TEMP】戰-10：落下殘疾的機率——戰鬥中重傷、最後的機會、戰鬥以外的重傷；重傷＝健康這麼低以下。</summary>
    public const int TempMaimInFightPercent = 30, TempMaimLastChancePercent = 50, TempMaimOtherPercent = 20, TempMaimHealth = 6, TempMaimOtherHit = 6;

    private enum FightPhase { Second, Round, LastChance }

    private sealed class FightState
    {
        public required LifeEvent Event { get; init; }
        public required LifeEventOption Option { get; init; }
        public required Being Foe { get; init; }
        public required bool Major { get; init; }
        public required int Wound { get; init; }

        /// <summary>賦-8 規則「先機」：這一仗的第一記閃開了沒。</summary>
        public bool Dodged { get; set; }

        /// <summary>態-22：這一仗挨過最重的一記（打完才看留下什麼傷勢）。</summary>
        public int WorstHit { get; set; }
        public required double StartChance { get; init; }
        public FightPhase Phase { get; set; }
        public int Hits { get; set; }
        public int Rounds { get; set; }
        public bool LastChanceUsed { get; set; }
        public List<(string Move, string? Use)> Moves { get; } = new();

        /// <summary>鬥-2：競技場的生死戰（看觀眾給不給活路）。</summary>
        public bool Arena => Option.Match == "生死";

        /// <summary>鬥-2：比武大會，點到為止（不會死）。</summary>
        public bool Bout => Option.Match == "點到為止";

        /// <summary>海-3：海戰（船級加成功率、揚帆逃走、葬身大海）。</summary>
        public bool Naval => Option.Match == "海戰";
    }

    /// <summary>鬥-2：比武大會的認輸不用檢定。</summary>
    private static bool Yields(FightState f, string move) => f.Bout && move is "撤退" or "逃跑";

    /// <summary>鬥-2、海-3：戰死的死因（競技場寫「死在競技場上」、海戰寫「葬身大海」）。</summary>
    private static string FightDeath(FightState f) => f.Arena ? "死在競技場上" : f.Naval ? "葬身大海" : "戰死";

    /// <summary>海-3：海戰時船級給的成功率加成（沒有船＝0）。</summary>
    private int ShipBonus(FightState f) => f.Naval ? Seafaring.Tier(Character.Ship) * Seafaring.TempTierBonus : 0;

    private FightState? _fight;

    /// <summary>戰-3：現在是不是在戰鬥中（自動試玩用）。</summary>
    public bool InFight => _fight is not null;

    /// <summary>戰-4：勝算的說法。</summary>
    public static string OddsWord(double chance) => chance switch
    {
        >= 0.8 => "穩操勝券",
        >= 0.6 => "占上風",
        >= 0.4 => "勢均力敵",
        >= 0.2 => "處於下風",
        _ => "九死一生",
    };

    private static int FleeDc(Being foe) => Math.Clamp(TempFleeDc + foe.Might, 1, 30);

    private static int ParleyDc(Being foe) => Math.Clamp(TempParleyDc + foe.Will, 1, 30);

    /// <summary>施法用的技能（奧秘、宗教熟練以上取目標值高的；都沒有＝null）。</summary>
    private string? SpellSkill()
        => new[] { "奧秘", "宗教" }.Where(s => Character.Proficiencies.Contains(s) || Character.Expertise.Contains(s))
            .OrderByDescending(s => Character.Target(s, _catalog)).FirstOrDefault();

    /// <summary>一個策略的檢定：技能、難度、加值（判-4 d20），以及屬性、熟練、道具以外的加值（給擲骰動畫）。</summary>
    private (string Check, int Dc, int Target, (string Label, int Value)[] Extras) MoveCheck(FightState f, string move, string? use)
    {
        var o = f.Option;
        var penalty = Temperament.Penalty(Character, o.Against);
        var ship = ShipBonus(f); // 海-3
        var (check, dc, extras) = move switch
        {
            "穩紮穩打" => (o.Check!, o.Dc, new[] { ("違背本性", -penalty), ("穩紮穩打", TempSteadyBonus), ("船", ship) }),
            "施法" when SpellSkill() is { } spell => (spell, o.Dc, new[] { ("違背本性", -penalty), ("船", ship) }),
            "談判" => ("說服", ParleyDc(f.Foe), new[] { ("名聲", FameBonus("說服")) }), // 業-6
            "逃跑" or "撤退" when f.Arena => ("表演", FleeDc(f.Foe), Array.Empty<(string, int)>()), // 鬥-2：看觀眾給不給活路
            "逃跑" or "撤退" when f.Naval => ("求生", FleeDc(f.Foe), new[] { ("快船", Seafaring.Swift(Character.Ship) ? Seafaring.TempSwiftBonus : 0) }), // 海-3：揚帆逃走
            "逃跑" or "撤退" => ("特技", FleeDc(f.Foe), Array.Empty<(string, int)>()),
            _ => (o.Check!, o.Dc, new[] { ("違背本性", -penalty), ("船", ship) }), // 猛攻、再拚一次、拚死一搏
        };
        if (use is not null)
            extras = extras.Append((use, UseBonus(use, check))).ToArray();
        if (f.Phase == FightPhase.LastChance)
            extras = extras.Append(("背水一戰", TempLastStandBonus)).ToArray(); // 戰-8
        return (check, dc, CheckTarget(f.Event, check) + extras.Sum(x => x.Item2), extras);
    }

    /// <summary>判-10：會一擊分出勝負的策略（逃跑、撤退、談判擲出 20、1 只是一定成功、一定失敗）。</summary>
    private static bool Strikes(string move) => move is not ("逃跑" or "撤退" or "談判");

    private double MoveChance(FightState f, string move, string? use)
    {
        if (Yields(f, move))
            return 1.0;
        var (check, dc, target, _) = MoveCheck(f, move, use);
        return InfiniteFor(check) ? 1.0 : Rules.Chance(target, dc, crits: true);
    }

    /// <summary>判-10：上一次交手的大成功（＋1）、大失敗（－1）。</summary>
    private int _strike;

    /// <summary>交手一次：擲骰、寫進結果，回傳成功與否（用掉消耗品）。判-10：攻擊的策略擲出 20、1 記在 _strike。</summary>
    private bool Exchange(FightState f, string move, string? use, List<string> result)
    {
        _strike = 0;
        if (use is not null && Character.Items.Remove(use))
            result.Add($"你用了{LifeText.Mark("道具", use)}。");
        if (move == "施法")
            Tally("施法"); // 業-5
        var (check, dc, target, extras) = MoveCheck(f, move, use);
        if (InfiniteFor(check))
            return true;
        var (success, critical) = RollCheck(check, target, dc, crits: true, result, extras, ChildExtra(f.Event, check), $"{move}——");
        if (Strikes(move))
            _strike = critical;
        return success;
    }

    /// <summary>判-10：大成功——一擊打倒對手。</summary>
    private bool Felled(FightState f, List<string> result)
    {
        if (_strike <= 0)
            return false;
        Tally("一擊制敵");
        result.Add($"你抓住了一瞬間的破綻——一擊就打倒了{f.Foe.Name}。");
        return true;
    }

    /// <summary>
    /// 判-10：大失敗——露出致命的破綻，挨兩倍的傷。戰力 <see cref="TempDeadlyFoeMight"/> 以上的強敵這一記沒有最後的機會，可能當場喪命；
    /// 其他對手照樣先停在 1、給最後的機會（2026-12-25 試玩：都不給時戰死從 3.3% 升到 8.4%，重要戰鬥不給時 6.9%）。回傳＝還能繼續選擇。
    /// </summary>
    private bool Blundered(FightState f, List<string> result)
    {
        result.Add($"你腳下一滑，露出了致命的破綻——{f.Foe.Name}狠狠地擊中了你。");
        return Hit(f, f.Wound * TempBlunderWound, result, fatal: f.Foe.Might >= TempDeadlyFoeMight);
    }

    /// <summary>戰-3：選了戰鬥的選項——開打。小衝突先交手一次；重要戰鬥進入一輪一輪的選擇。</summary>
    private void StartFight(LifeEvent e, LifeEventOption option, string? use, List<string> result)
    {
        var foe = option.Foe!;
        var wound = option.Failure.Where(x => x.Key == "健康" && x.Amount < 0).Sum(x => -x.Amount);
        var probe = new FightState { Event = e, Option = option, Foe = foe, Major = false, Wound = 0, StartChance = 0 };
        var f = new FightState
        {
            Event = e,
            Option = option,
            Foe = foe,
            Major = foe.Might >= TempMajorFoeMight,
            Wound = (wound > 0 ? wound : TempBaseWound) + (Math.Max(0, foe.Might) * TempWoundPerMightTenths + 5) / 10, // 態-2：健康上限約 30
            StartChance = MoveChance(probe, "猛攻", use),
        };
        _fight = f;
        _current = null;
        result.Add($"你和{foe.Name}交手了——{OddsWord(f.StartChance)}。");
        if (f.Major)
        {
            f.Phase = FightPhase.Round;
            return;
        }
        if (Exchange(f, "猛攻", use, result))
        {
            Felled(f, result);
            Win(f, result);
            return;
        }
        // 戰-5：輸了先挨一記半傷，再給第二次機會。判-10：大失敗挨兩倍的傷。
        if (_strike < 0 ? Blundered(f, result) : Hit(f, f.Wound / 2, result, announce: "你吃了一記。"))
        {
            if (f.Phase != FightPhase.LastChance)
                f.Phase = FightPhase.Second;
        }
    }

    /// <summary>
    /// 戰-7、戰-8：挨一記。會致命時（藥水、不死之身擋不住）先停在 1，進入最後的機會。回傳＝還能繼續選擇。
    /// 判-10：fatal＝大失敗的一記，不給最後的機會。
    /// </summary>
    private bool Hit(FightState f, int amount, List<string> result, bool fatal = false, string? announce = null)
    {
        if (announce is not null)
            result.Add(announce);
        if (!f.Dodged && HasRule("先機"))
        {
            f.Dodged = true;
            result.Add("你早一步察覺，閃開了這一記。"); // 賦-8 規則「先機」
            return true;
        }
        var lethal = Character.Health - amount <= 0;
        if (lethal && f.Bout)
        {
            // 鬥-2：點到為止——停在 1，裁判喊停，算輸。
            Character.Health = 1;
            result.Add("你被打倒在地，裁判喊停。");
            Maim(Arena.TempBoutMaimPercent, result);
            Yield(f, null, result);
            return false;
        }
        var saved = Undying(FightDeath(f)) || Character.Items.Any(i => _catalog.Glossary.TryGetValue(("道具", i), out var g) && g.Consume.Any(x => x.Key == "健康" && x.Amount > 0));
        if (lethal && !saved && !f.LastChanceUsed && !fatal)
        {
            Character.Health = 1;
            f.LastChanceUsed = true;
            f.Phase = FightPhase.LastChance;
            result.Add("你倒在地上，眼前一片血紅——再挨一下就完了。");
            Maim(TempMaimLastChancePercent, result);
            return true;
        }
        Hurt(amount, FightDeath(f), result, maim: TempMaimInFightPercent);
        if (!Character.Alive)
        {
            EndFight(f, FightDeath(f), null, result);
            return false;
        }
        return true;
    }

    /// <summary>戰-6～戰-8：戰鬥中的一個選擇。</summary>
    private void FightChoose(int index, List<string> result)
    {
        var f = _fight!;
        var (move, use) = f.Moves[index];
        if (Yields(f, move))
        {
            Yield(f, "你丟下兵器，向裁判認輸。", result);
            return;
        }
        switch (f.Phase)
        {
            case FightPhase.LastChance:
                if (move == "逃跑")
                {
                    if (Exchange(f, move, use, result))
                    {
                        Tally("死裡逃生"); // 業-10
                        Escape(f, result);
                    }
                    else
                        Fall(f, f.Arena ? "看台上的拇指朝下。" : "你沒能逃掉。", result);
                }
                else if (Exchange(f, move, use, result))
                {
                    Tally("死裡逃生"); // 業-10
                    Felled(f, result);
                    Win(f, result, desperate: true);
                }
                else
                    Fall(f, $"{f.Foe.Name}的最後一擊落了下來。", result);
                return;
            case FightPhase.Second:
                if (Exchange(f, move, use, result))
                {
                    if (move == "逃跑")
                        Escape(f, result);
                    else
                    {
                        Felled(f, result);
                        Win(f, result);
                    }
                    return;
                }
                if (_strike < 0 && !Blundered(f, result))
                    return;
                LoseMinor(f, result, hurt: _strike >= 0);
                return;
        }
        // 戰-6：重要戰鬥的一輪。
        f.Rounds++;
        var success = Exchange(f, move, use, result);
        switch (move)
        {
            case "談判" when success:
                result.Add($"{f.Foe.Name}收起了武器。你們各自退去。");
                EndFight(f, "談和", null);
                return;
            case "撤退" when success:
                Escape(f, result);
                return;
            case not ("談判" or "撤退") when success && Felled(f, result):
                Win(f, result);
                return;
            case not ("談判" or "撤退") when !success && _strike < 0:
                if (!Blundered(f, result) || f.Phase == FightPhase.LastChance)
                    return;
                break;
            case "猛攻" or "施法" when success:
                f.Hits += 2;
                result.Add($"你重重擊中了{f.Foe.Name}。");
                break;
            case "穩紮穩打" when success:
                f.Hits += 1;
                result.Add($"你擊中了{f.Foe.Name}。");
                break;
            default:
                var share = move switch { "猛攻" => 4, "施法" => 3, _ => 2 };
                result.Add($"{f.Foe.Name}擊中了你。");
                if (!Hit(f, f.Wound * share / 4, result) || f.Phase == FightPhase.LastChance)
                    return;
                break;
        }
        if (f.Hits >= TempFoeEndurance)
            Win(f, result);
        else if (f.Rounds >= TempMaxRounds)
        {
            result.Add($"打到筋疲力竭，你和{f.Foe.Name}各自退去。");
            EndFight(f, "不分勝負", null);
        }
    }

    /// <summary>戰-5：小衝突第二次也輸了——照失敗效果（傷害換成一記全傷）。</summary>
    private void LoseMinor(FightState f, List<string> result, bool hurt = true)
    {
        if (f.Option.FailureText.Length > 0)
            result.Add(Format(f.Option.FailureText));
        if (hurt && !Hit(f, f.Wound, result) || f.Phase == FightPhase.LastChance)
            return;
        foreach (var effect in f.Option.Failure.Where(x => x.Key != "健康"))
            Apply(effect, result);
        EndFight(f, "落敗", false, result);
    }

    private void Fall(FightState f, string text, List<string> result)
    {
        result.Add(text);
        EndFight(f, FightDeath(f), false, result);
        Character.Health = 0;
        Die(FightDeath(f));
    }

    private void Escape(FightState f, List<string> result)
    {
        if (f.Arena)
        {
            Yield(f, "看台上的拇指朝上——觀眾饒了你一命。", result); // 鬥-2
            return;
        }
        result.Add("你脫身了，全身而退。");
        EndFight(f, "脫身", false, result);
    }

    /// <summary>鬥-2：認輸、被饒命、被裁判喊停——算輸：照失敗效果（傷已經挨過了）。</summary>
    private void Yield(FightState f, string? text, List<string> result)
    {
        if (text is not null)
            result.Add(text);
        if (f.Option.FailureText.Length > 0)
            result.Add(Format(f.Option.FailureText));
        foreach (var effect in f.Option.Failure.Where(x => x.Key != "健康"))
            Apply(effect, result);
        EndFight(f, "認輸", false, result);
    }

    /// <summary>戰-9：打贏——照成功效果，再依開打時的勝算加碼。</summary>
    private void Win(FightState f, List<string> result, bool desperate = false)
    {
        if (f.Option.SuccessText.Length > 0)
            result.Add(Format(f.Option.SuccessText));
        foreach (var effect in f.Option.Success)
            Apply(effect, result);
        var tier = desperate || f.StartChance < 0.2 ? 3 : f.StartChance < 0.4 ? 2 : f.StartChance < 0.6 ? 1 : 0;
        if (tier > 0)
        {
            result.Add(tier switch { 3 => "這是一場九死一生的勝利。", 2 => "這一仗打得很險。", _ => "這一仗不好打。" });
            var gold = tier switch { 3 => f.Foe.Wealth * 2, 2 => f.Foe.Wealth, _ => f.Foe.Wealth / 2 };
            if (gold > 0)
                Apply(new LifeEffect("金幣", "", gold), result);
            Apply(new LifeEffect("勇敢", "", tier), result);
            if (tier >= 2)
                Apply(new LifeEffect("熟練", "運動", 0), result);
            if (f.Foe.Villain || f.Foe.Hostile)
                Apply(new LifeEffect("善名", "", tier), result);
            Character.Counters["苦戰得勝"] = Character.Counters.GetValueOrDefault("苦戰得勝") + 1;
        }
        EndFight(f, "打贏", true, result);
    }

    /// <summary>戰鬥結束：寫進傳記、通知試玩器、重算屬性。</summary>
    private void EndFight(FightState f, string outcome, bool? won, List<string>? result = null)
    {
        _fight = null;
        if (f.WorstHit > 0 && Character.Alive)
            Injure(f.WorstHit, MaxHealth, "戰鬥", result); // 態-22：打完才看最重的那一記留下什麼傷
        if (result is not null)
            Grudge(f.Event, f.Foe, outcome, result); // 人-16
        // 海-3：海戰打輸（落敗、認輸，或在最後的機會裡逃走）時船可能沉掉。
        if (f.Naval && Character.Alive && (outcome is "落敗" or "認輸" || outcome == "脫身" && f.LastChanceUsed) && Next(100) < Seafaring.TempSinkPercent)
            Sink(result);
        // 業-5：交手、打贏；打贏殺害或怪物＝殺了人、斬殺魔物；業-4：屠戮古龍。
        Tally("交手");
        if (won == true)
        {
            Tally("打贏");
            if (f.Arena)
                Tally("勝場"); // 鬥-2
            else if (f.Bout)
                Tally("比武勝場");
            if (f.Foe.Kind.Length > 0)
                Tally("斬殺魔物");
            else if (f.Option.Action == "殺害")
                Tally("殺人");
            if (f.Foe.DragonTier == "古龍")
                Tally("屠龍:古龍");
        }
        Character.Biography.Add($"{Age} 歲：{f.Event.Title}——{LifeText.Plain(Format(f.Option.Text))}（{outcome}）。");
        OnResolve?.Invoke(f.Event, f.Option, won == true);
        Character.Recompute(Age, AdultYears, _catalog);
    }

    /// <summary>戰-10：重傷時可能落下殘疾（同一種不重複）。</summary>
    private void Maim(int percent, List<string>? result)
    {
        if (!Character.Alive || Next(100) >= percent)
            return;
        var choices = _catalog.Glossary.Keys.Where(k => k.Item1 == "殘疾" && k.Item2 != Plague.Scar && !Character.Disabilities.Contains(k.Item2)).Select(k => k.Item2) // 疫-3：病根不是傷
            .OrderBy(n => n, StringComparer.Ordinal).ToArray();
        if (choices.Length == 0)
            return;
        var d = choices[Next(choices.Length)];
        Character.Disabilities.Add(d);
        result?.Add($"你落下了殘疾：{LifeText.Mark("殘疾", d)}。");
        Character.Biography.Add($"{Age} 歲：落下殘疾「{d}」。");
        Character.Health = Math.Min(Character.Health, MaxHealth);
    }

    /// <summary>戰-10：治好一個殘疾（指定名稱，或最近得到的一個）。</summary>
    private void Cure(string name, List<string> result)
    {
        var d = name.Length > 0 ? Character.Disabilities.FirstOrDefault(x => x == name) : Character.Disabilities.LastOrDefault();
        if (d is null)
            return;
        Character.Disabilities.Remove(d);
        Tally("治癒"); // 業-10
        result.Add($"你的{LifeText.Mark("殘疾", d)}治好了。");
        Character.Biography.Add($"{Age} 歲：治好了「{d}」。");
    }

    /// <summary>戰-5、戰-6、戰-8：戰鬥中的畫面。</summary>
    private LifePrompt FightPrompt()
    {
        var f = _fight!;
        f.Moves.Clear();
        var moves = f.Phase switch
        {
            FightPhase.LastChance => new[] { "逃跑", "拚死一搏" },
            FightPhase.Second => new[] { "再拚一次", "逃跑" },
            _ => new[] { "猛攻", "穩紮穩打", "施法", "談判", "撤退" }
                .Where(m => m != "施法" || SpellSkill() is not null)
                .Where(m => m != "談判" || !f.Foe.Excluded.Contains("說服") && !f.Arena && !f.Bout).ToArray(), // 鬥-2：比試沒有談判（海戰有）
        };
        var choices = new List<LifeChoice>();
        foreach (var move in moves)
        {
            var (check, _, _, _) = MoveCheck(f, move, null);
            var uses = InfiniteFor(check) || Yields(f, move) ? Array.Empty<string?>()
                : Character.Items.Distinct().Where(i => UseBonus(i, check) > 0).OrderBy(i => i, StringComparer.Ordinal).Select(i => (string?)i).ToArray();
            foreach (var use in new string?[] { null }.Concat(uses))
            {
                f.Moves.Add((move, use));
                var chance = MoveChance(f, move, use);
                choices.Add(new LifeChoice(MoveText(f, move) + (use is null ? "" : $"（用{LifeText.Mark("道具", use)}）"),
                    Yields(f, move) ? "不用檢定" : $"{CheckTerm(check)}｜{OddsWord(chance)}", Yields(f, move) ? null : chance)); // 鬥-2：認輸不是勝算
            }
        }
        var lines = new List<string> { $"（{Age} 歲）", $"你的健康 {Character.Health}/{MaxHealth}。" };
        lines.Add(f.Phase switch
        {
            FightPhase.LastChance => f.Arena ? "這是最後的機會。再打不贏，觀眾又不肯饒你，你就會死在這片沙地上。" : "這是最後的機會。逃不掉又打不贏，你就會死在這裡。",
            FightPhase.Second => $"你處於劣勢。{(Character.Health <= f.Wound ? "再輸一次，你可能會死。" : "再輸一次，傷會更重。")}",
            _ => $"第 {f.Rounds + 1} 輪。{f.Foe.Name}還要再被擊中 {TempFoeEndurance - f.Hits} 次。{(Character.Health <= f.Wound ? "再挨一記全傷，你可能會死。" : "")}",
        });
        return new LifePrompt($"{f.Event.Title}——對上{f.Foe.Name}", lines, choices);
    }

    private static string MoveText(FightState f, string move) => move switch
    {
        "撤退" or "逃跑" when f.Bout => "認輸", // 鬥-2
        "撤退" when f.Arena => "舉手認輸",
        "撤退" or "逃跑" when f.Naval => "揚帆逃走", // 海-3
        "逃跑" when f.Arena => "求觀眾饒命",
        "猛攻" => "猛攻",
        "穩紮穩打" => "穩紮穩打",
        "施法" => "施法",
        "談判" => $"和{f.Foe.Name}談判",
        "撤退" => "撤退",
        "再拚一次" => "爬起來再拚一次",
        "逃跑" => "逃跑",
        _ => "拚死一搏",
    };
}
