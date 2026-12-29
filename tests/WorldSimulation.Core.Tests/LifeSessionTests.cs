using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 第 03 步：人生時鐘、事件、角色狀態、判定（企劃書 時-、態-、判-）。</summary>
public sealed class LifeSessionTests
{
    [Fact]
    public void CatalogLoadsAndEveryFocusHasEvents()
    {
        var catalog = LifeCatalog.Default;
        Assert.True(catalog.Events.Count >= 30);
        // 自由人 9 種（態-18 多了遠行他鄉）＋組-1 的 7 種效忠與「脫離組織」；態-15：奴隸另有 5 種
        Assert.Equal(9, catalog.Focuses.Count(f => f.Ranks.Length == 0 && Orgs.OfFocus(f.Name) is null && f.Name is not (Orgs.LeaveFocus or Arcs.Focus or Arcs.LeaveFocus)));
        Assert.Equal(Orgs.All.Count, catalog.Focuses.Count(f => Orgs.OfFocus(f.Name) is not null));
        Assert.Equal(5, catalog.Focuses.Count(f => f.Ranks == "奴隸"));
        foreach (var focus in catalog.Focuses.Where(f => f.Name is not (Orgs.LeaveFocus or Arcs.Focus or Arcs.LeaveFocus))) // 線-3：投身大事看的是線上的事件
        {
            // 組-3：效忠的重心帶進和組織生活相合的重心事件與寫著組織的事件。
            var related = Orgs.OfFocus(focus.Name) is { } org
                ? catalog.Events.Count(e => e.Focus is not null && org.Focuses.Contains(e.Focus) || LifeSession.AboutOrg(e, org.Name))
                : catalog.Events.Count(e => e.Focus == focus.Name);
            Assert.True(related >= 2, focus.Name);
        }
        Assert.All(new[] { "幼年", "少年" }, stage => Assert.True(catalog.Events.Count(e => e.Stage == stage) >= 4));
    }

    [Fact]
    public void ChanceFollowsTheD20Rule()
    {
        // 判-4、判-5：d20＋加值 ≥ 難度；一般事件沒有大成功、大失敗（0%～100%）。
        Assert.Equal(0.55, Rules.Chance(0, 10), 6);
        Assert.Equal(0.30, Rules.Chance(0, 15), 6);
        Assert.Equal(0.05, Rules.Chance(0, 20), 6);
        Assert.Equal(0.0, Rules.Chance(0, 30), 6);
        Assert.Equal(1.0, Rules.Chance(40, 1), 6);
        // 判-10：戰鬥與製作擲出 20 一定成功、擲出 1 一定失敗（5%～95%）。
        Assert.Equal(0.05, Rules.Chance(0, 30, crits: true), 6);
        Assert.Equal(0.95, Rules.Chance(40, 1, crits: true), 6);
        Assert.True(Rules.Succeeds(20, 0, 30, crits: true));
        Assert.False(Rules.Succeeds(20, 0, 30, crits: false));
        Assert.False(Rules.Succeeds(1, 40, 2, crits: true));
        Assert.True(Rules.Succeeds(1, 40, 2, crits: false));
        Assert.Equal(1, Rules.Critical(20, crits: true));
        Assert.Equal(-1, Rules.Critical(1, crits: true));
        Assert.Equal(0, Rules.Critical(20, crits: false));
        // 判-12：屬性加值＝（屬性－10）÷2，無條件捨去。
        Assert.Equal(-1, Rules.Modifier(9));
        Assert.Equal(0, Rules.Modifier(11));
        Assert.Equal(5, Rules.Modifier(20));
        Assert.Equal(10, Rules.Modifier(30));
        Assert.Equal(3, Rules.Talent(3));
        Assert.Equal(18, Rules.Talent(18));
        Assert.Equal(20, Rules.ScoreCap(0));
        Assert.Equal(24, Rules.ScoreCap(1));
        Assert.Equal(30, Rules.ScoreCap(2));
        Assert.Equal(0.4, Character.Growth(3, 16), 1);
        Assert.Equal(1.0, Character.Growth(30, 16), 6);
    }

    [Fact]
    public void BadDataIsRejectedWithAClearMessage()
    {
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("魔力+3", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("熟練:飛行", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("身高>=3", "測試"));
        Assert.Equal(new LifeEffect("健康上限", "", -5), LifeEffect.Parse("健康上限-5", "測試"));
        Assert.Equal(new LifeEffect("屬性", "力量", 1), LifeEffect.Parse("屬性:力量+1", "測試"));
    }

    private static (LifeSession Session, List<string> Log) PlayWholeLife(ulong start, bool prepare = false, int limit = int.MaxValue, bool defer = false)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var session = LifeSession.Start(NewLifeStarter.Start(options), options);
        session.DeferProceed = defer;
        var log = new List<string>();
        var n = 0UL;
        while (!session.Ended && session.ChoicesMade < 3000)
        {
            if (prepare && session.CanPrepareWorld)
                session.PrepareWorld(default, limit);
            var pick = (int)((n++ * 2654435761UL + 7UL) % (ulong)session.Prompt.Choices.Count);
            log.AddRange(session.Choose(pick));
            if (session.ProceedPending)
            {
                Assert.False(session.CanSave);
                Assert.False(session.CanPrepareWorld);
                log.AddRange(session.Continue());
            }
        }
        return (session, log);
    }

    [Fact]
    public void AWholeLifeRunsFromBirthToDeathAndIsReproducible()
    {
        var (life, log) = PlayWholeLife(1);
        Assert.True(life.Ended);
        Assert.Empty(life.Prompt.Choices);
        Assert.False(life.Character.Alive);
        Assert.NotNull(life.Character.CauseOfDeath);
        Assert.True(life.ChoicesMade > 10);
        Assert.StartsWith("0 歲：出生於", life.Character.Biography[0], StringComparison.Ordinal);
        Assert.Contains(life.Prompt.Lines, l => l.Contains("享年", StringComparison.Ordinal));
        // 承-24：有重要的人（配偶、旅伴、摯友…）時，結算畫面寫出他們後來怎麼了，放在偉業之前。
        var epilogue = life.Prompt.Lines.ToList().IndexOf("── 身邊的人 ──");
        if (epilogue >= 0)
            Assert.True(epilogue < life.Prompt.Lines.ToList().IndexOf("── 偉業 ──"));
        Assert.All(life.Character.Abilities, a => Assert.InRange(a, 0, life.Character.ScoreCap(LifeCatalog.Default))); // 判-8：上限看位階（英雄 119…）

        var (again, logAgain) = PlayWholeLife(1);
        Assert.Equal(life.Character.Biography, again.Character.Biography);
        Assert.Equal(log, logAgain);
    }

    [Fact]
    public void RacesScaleAgesPeriodsAndAbilities()
    {
        // 族-4、族-9：年齡換算與一段的長度。
        Assert.Equal(16, RaceProfile.Human.Years(16));
        Assert.Equal(1, RaceProfile.Human.HalfYearsPerPeriod);
        Assert.Equal("半年", RaceProfile.Human.PeriodName);
        var elf = RaceProfile.Of("精靈");
        Assert.Equal(27, elf.Years(16, roundUp: true));
        Assert.Equal(16, elf.HumanAge(27));
        Assert.Equal((6, "三年"), (elf.HalfYearsPerPeriod, elf.PeriodName));
        Assert.Equal((2, "一年"), (RaceProfile.Of("矮人").HalfYearsPerPeriod, RaceProfile.Of("矮人").PeriodName));
        Assert.Equal((3, "一年半"), (RaceProfile.Of("魔族").HalfYearsPerPeriod, RaceProfile.Of("魔族").PeriodName));
        Assert.Equal(1, RaceProfile.Of("獸人").HalfYearsPerPeriod);
        Assert.Equal(("龍血", 100), RaceProfile.Of("龍人").BirthCounter);
        Assert.Null(RaceProfile.Human.BirthCounter);
        // 族-7、族-8：每族都有特長，而且特長在詞彙表裡；加值總和照壽命排。
        Assert.All(RaceProfile.All, r => Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("專長", r.Feat)), r.Name));
        Assert.Equal(0, RaceProfile.Human.Bonuses.Values.Sum());
        Assert.Equal(6, elf.Bonuses.Values.Sum()); // 判-1：1～20

        // 族-10、族-4：自選種族出生，成年年齡、種族特長、第一次選人生重心時的說法都照種族。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 9 };
        var world = NewLifeStarter.Start(options).World;
        var places = NewLifeStarter.BirthPlaces(world);
        foreach (var race in RaceProfile.All.Where(r => places.Any(p => p.RaceOdds.GetValueOrDefault(r.Name) > 0)))
        {
            var o = options with { Race = race.Name };
            var session = LifeSession.Start(NewLifeStarter.Born(world, o), o);
            Assert.Same(race, session.Race);
            // 族-11：生在同族為主的地方＝同族；生為外族時是另外三種待遇之一。
            var home = places.Single(p => p.SettlementId == session.Character.Birth.SettlementId);
            Assert.Equal(home.Race == race.Name, session.Treated == "同族");
            Assert.Contains(session.Treated, Treatment.Levels);
            Assert.Contains(race.Feat, session.Character.Feats);
            // 族-14：龍人出生就有隱藏的龍血濃度。
            if (race.BirthCounter is { } bc)
                Assert.InRange(session.Character.Counters[bc.Name], 1, bc.Sides);
            var n = 0;
            while (session.Prompt.Title != "人生重心" && !session.Ended && n++ < 200)
                session.Choose(0);
            if (session.Ended)
                continue;
            Assert.Equal(session.AdultYears, session.Age);
            Assert.True(session.HumanAge >= LifeSession.AdultAge);
            Assert.Contains(session.Prompt.Lines, l => l.Contains($"每{race.PeriodName}", StringComparison.Ordinal));
            Assert.Equal(LifeSession.PeriodDays * race.HalfYearsPerPeriod, session.PeriodLength);
            break; // 世界只推進一次就好（同一個世界物件會被 Born 共用）
        }
    }

    [Fact]
    public void RaceConditionsAndTextWork()
    {
        // 族-12：種族條件、{種族}、{族:鍵}。
        Assert.Equal(new LifeCondition("種族", "=", "精靈|矮人"), LifeCondition.Parse("種族=精靈|矮人", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("種族=半身人", "測試"));
        // 族-11：外族待遇的條件只接受四個等級。
        Assert.Equal(new LifeCondition("外族待遇", "=", "排斥"), LifeCondition.Parse("外族待遇=排斥", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("外族待遇=討厭", "測試"));
        Assert.Equal("森林長老", RaceText.Lookup("精靈", "長者"));
        Assert.Equal("麥酒", RaceText.Lookup("人類", "酒"));   // 沒有專屬文字時用「任何」
        Assert.Equal("氏族長端來了烈性黑啤。", RaceText.Fill("{族:長者}端來了{族:酒}。", "矮人"));
        const string head = "編號,階段,重心,權重,只發生一次,條件,標題,內容\n";
        const string optHead = "事件,序號,選項,條件,檢定,難度,成功效果,成功文字,失敗效果,失敗文字\n";
        var bad = Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(
            new[] { ("events_t.csv", head + "T_009,成年,,10,否,,測試,{族:不存在}來了。\n") },
            new[] { ("event_options_t.csv", optHead + "T_009,1,看看,,說服,12,,好。,,不好。\n") }));
        Assert.Contains("race_text.csv", bad.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PreparingTheWorldAheadGivesTheSameLife()
    {
        // 時-10：背景先算下一段世界，結果與當場算完全相同（人生與世界都一樣）。
        var (plain, plainLog) = PlayWholeLife(2);
        var (ahead, aheadLog) = PlayWholeLife(2, prepare: true);
        Assert.Equal(plain.Character.Biography, ahead.Character.Biography);
        Assert.Equal(plainLog, aheadLog);
        // 2026-12-28：玩家選得快、背景只推進了一部分就被打斷（剩下的當場算），結果也一樣。
        var (partial, partialLog) = PlayWholeLife(2, prepare: true, limit: 40);
        Assert.Equal(plain.Character.Biography, partial.Character.Biography);
        Assert.Equal(plainLog, partialLog);
        // 2026-12-28：選擇的結果先回來、接下來的時光另外算（介面在擲骰動畫時算），結果也一樣。
        var (deferred, deferredLog) = PlayWholeLife(2, prepare: true, limit: 40, defer: true);
        Assert.Equal(plain.Character.Biography, deferred.Character.Biography);
        Assert.Equal(plainLog, deferredLog);
    }

    [Fact]
    public void PreparingAheadNeverChangesALifeAcrossSeveralStarts()
    {
        // 時-10（2026-12-28，成年的事件也先算）：換幾個開局，先算（一部分或全部）和當場算都一樣。
        foreach (var start in new ulong[] { 3, 5, 7 })
        {
            var (plain, plainLog) = PlayWholeLife(start);
            var (ahead, aheadLog) = PlayWholeLife(start, prepare: true, defer: true);
            Assert.Equal(plain.Character.Biography, ahead.Character.Biography);
            Assert.Equal(plainLog, aheadLog);
        }
    }

    [Fact]
    public void ChildhoodIsPreparedWhileYouPickTraitsAndReadEachEvent()
    {
        // 時-10（2026-12-28，開局不能等超過一分鐘）：挑特質時先算到第一件童年事件；童年每一格的最後一件事時，先算到下一格。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        Assert.True(s.DraftingTraits);
        var target = s.PrepareTargetDays; // 第一格童年事件（人類 3 歲，其他種族照族-4 換算）
        Assert.Equal(0, target % 365);
        Assert.True(target > 0);
        var before = s.World.CommittedWeeks;
        s.PrepareWorld(new CancellationToken(canceled: true));
        Assert.Equal(before, s.World.CommittedWeeks); // 已經選好了＝不推進
        s.PrepareWorld();
        Assert.False(s.CanPrepareWorld);
        Assert.True(s.World.CommittedWeeks > before);
        var week = s.World.CommittedWeeks;
        while (s.DraftingTraits)
            s.Choose(0);
        Assert.Equal(target / 365, s.Age);
        Assert.Equal(week, s.World.CommittedWeeks); // 先算好的不再推進
        Assert.True(s.PrepareTargetDays is 0 or > 0); // 這一格還有事件時是 0
    }

    [Fact]
    public void MarkedTermsParseAndEveryItemHasADescription()
    {
        // 介-8：[[類別:名稱]] 標註；命令列只留名稱；道具、技能、屬性都有說明。
        var segs = LifeText.Parse("你拿到了[[道具:精鋼長劍]]，練了[[技能:運動]]。");
        Assert.Equal(new[] { null, "道具", null, "技能", null }, segs.Select(x => x.Category).ToArray());
        Assert.Equal("你拿到了精鋼長劍，練了運動。", LifeText.Plain("你拿到了[[道具:精鋼長劍]]，練了[[技能:運動]]。"));
        var catalog = LifeCatalog.Default;
        Assert.Contains("運動 +2", catalog.Describe("道具", "精鋼長劍"), StringComparison.Ordinal);
        Assert.NotNull(catalog.Describe("技能", "說服"));
        Assert.NotNull(catalog.Describe("屬性", "魅力"));
        Assert.True(catalog.Events.Count >= 130);
        // 態-10：有些事件只在前面的選擇之後才會出現。
        Assert.True(catalog.Events.Count(e => e.Conditions.Any(c => c.Key == "標記")) >= 10);
        // 態-6：有只給好人／壞人的選項。
        Assert.Contains(catalog.Events.SelectMany(e => e.Options), o => o.Conditions.Any(c => c.Key == "善惡" && c.Op == "<="));
    }

    [Fact]
    public void ItemsAddTheirSkillBonusToChecks()
    {
        // 態-11：持有道具時，檢定自動加上道具的技能加成。
        var birth = new PlayerCharacter("測試·泰恩", DemoTempSex.Male, "人類", BirthStatus.Peasant, 1, 1, 1, 1, "測試村",
            new BirthParent("父", DemoTempSex.Male, 30, 0, "農民"), new BirthParent("母", DemoTempSex.Female, 28, 0, "農民"));
        var c = new Character(birth, new[] { 14, 10, 10, 10, 10, 10 }, 0);
        var catalog = LifeCatalog.Default;
        Assert.Equal(2, c.Target("運動", catalog)); // 判-12：力量 14＝+2
        c.Items.Add("精鋼長劍");
        c.Equipped.Add("精鋼長劍"); // 物-1：穿戴中才算
        Assert.Equal(4, c.Target("運動", catalog));
        c.Proficiencies.Add("運動");
        Assert.Equal(7, c.Target("運動", catalog));
        Assert.Equal(new[] { ("力量", 2), ("熟練", 3), ("道具與專長", 2) }, c.CheckParts("運動", catalog)); // 判-2
    }

    [Fact]
    public void AbilityConditionsAndYouthStage()
    {
        // 參-10：能力條件（屬性、熟練、專精）；「少年起」在少年與成年都會出現；屬性上限加成。
        Assert.Equal(new LifeCondition("力量", ">=", "14"), LifeCondition.Parse("力量>=14", "測試"));
        Assert.Equal(new LifeCondition("熟練", "", "運動"), LifeCondition.Parse("熟練:運動", "測試"));
        Assert.Equal(new LifeCondition("專精", "", "宗教"), LifeCondition.Parse("專精:宗教", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("熟練:飛行", "測試"));
        Assert.True(LifeCatalog.StageCovers("少年起", "少年"));
        Assert.True(LifeCatalog.StageCovers("少年起", "成年"));
        Assert.False(LifeCatalog.StageCovers("少年起", "幼年"));
        Assert.False(LifeCatalog.StageCovers("成年", "少年"));
        var birth = new PlayerCharacter("測試·泰恩", DemoTempSex.Male, "人類", BirthStatus.Peasant, 1, 1, 1, 1, "測試村",
            new BirthParent("父", DemoTempSex.Male, 30, 0, "農民"), new BirthParent("母", DemoTempSex.Female, 28, 0, "農民"));
        var c = new Character(birth, new[] { 19, 10, 10, 10, 10, 10 }, 0);
        c.Items.Add("食人魔力量護手");
        c.Equipped.Add("食人魔力量護手"); // 物-1：穿戴中才算
        Assert.Equal(20, c.ScoreCap(LifeCatalog.Default));
        Assert.Equal(20, c.EffectiveScore(Ability.Strength, LifeCatalog.Default));
        c.Feats.Add("神之騎士");   // 判-8：超凡+1＝英雄位階，上限 24
        Assert.Equal(24, c.ScoreCap(LifeCatalog.Default));
        Assert.Equal(23, c.EffectiveScore(Ability.Strength, LifeCatalog.Default));
    }

    [Fact]
    public void SocialRankConditionsAndEffects()
    {
        // 態-12、態-13：目前身分可以改變；條件接受身分與群組。
        Assert.Equal(new LifeCondition("身分", "=", "平民|神職"), LifeCondition.Parse("身分=平民|神職", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("身分=皇帝", "測試"));
        Assert.Equal(new LifeEffect("身分", "騎士", 0), LifeEffect.Parse("身分:騎士", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("身分:神仙", "測試"));
        Assert.Equal(new LifeEffect("降為", "流民", 0), LifeEffect.Parse("降為:流民", "測試"));
        Assert.True(SocialRank.Level("騎士") > SocialRank.Level("神職"));
        Assert.Contains("騎士", SocialRank.Expand("上流"));
        Assert.Contains("流民", SocialRank.Expand("平民|神職"));
        Assert.DoesNotContain("貴族", SocialRank.Expand("平民|神職"));
        Assert.True(SocialRank.Stipend("騎士") > 0);
        // 態-14：五等爵、出生爵位、晉爵、依身分換文字。
        Assert.Contains("伯爵", SocialRank.Expand("貴族"));
        Assert.DoesNotContain("騎士", SocialRank.Expand("貴族"));
        Assert.Equal("伯爵", SocialRank.BirthTitle(DemoSettlementTier.Town));
        Assert.Equal("子爵", SocialRank.Promote("男爵", 1));
        Assert.Equal("公爵", SocialRank.Promote("侯爵", 5));
        Assert.Equal("騎士", SocialRank.Promote("農民", 1));
        Assert.Equal("王族", SocialRank.Promote("王族", 2));
        Assert.Equal(new LifeEffect("晉爵", "", 1), LifeEffect.Parse("晉爵+1", "測試"));
        Assert.Equal("鄰近貴族家的繼承人", RankText.Fill("{爵:聯姻對象}", "騎士"));
        // 態-15：奴隸最低、奴隸商人屬於平民；奴隸制條件；奴隸的人生重心。
        Assert.Equal(0, SocialRank.Level("奴隸"));
        Assert.Contains("奴隸商人", SocialRank.Expand("平民"));
        Assert.DoesNotContain("奴隸", SocialRank.Expand("平民"));
        Assert.Equal(new LifeCondition("奴隸制", "=", "合法|受限"), LifeCondition.Parse("奴隸制=合法|受限", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("奴隸制=也許", "測試"));
        Assert.Contains(LifeCatalog.Default.Focuses, f => f.Name == "策劃逃跑" && f.Ranks == "奴隸");
        Assert.Equal("奴隸", BirthStatuses.Name(BirthStatus.Slave));
        Assert.Equal("鄰領伯爵家的繼承人", RankText.Fill("{爵:聯姻對象}", "伯爵"));
    }

    [Fact]
    public void RegenItemsHealSlowly()
    {
        // 參-9：「每年回復」加成；火精暖石每年回復 4 點健康。
        var birth = new PlayerCharacter("測試·泰恩", DemoTempSex.Male, "人類", BirthStatus.Peasant, 1, 1, 1, 1, "測試村",
            new BirthParent("父", DemoTempSex.Male, 30, 0, "農民"), new BirthParent("母", DemoTempSex.Female, 28, 0, "農民"));
        var c = new Character(birth, new[] { 10, 10, 10, 10, 10, 10 }, 0);
        Assert.Equal(0, c.GearBonus("每年回復", LifeCatalog.Default));
        c.Items.Add("火精暖石");
        c.Equipped.Add("火精暖石"); // 物-1：穿戴中才算
        Assert.Equal(4, c.GearBonus("每年回復", LifeCatalog.Default));
        Assert.Contains("每年回復 +4", LifeCatalog.Default.Describe("道具", "火精暖石"), StringComparison.Ordinal);
        // 態-16：部屬的加成和道具一樣常駐。
        c.Followers.Add("鬥士斷牙");
        Assert.Equal(2, c.GearBonus("運動", LifeCatalog.Default));
        Assert.Equal(new LifeEffect("部屬", "鬥士斷牙", 0), LifeEffect.Parse("部屬:鬥士斷牙", "測試"));
        Assert.Equal(new LifeCondition("無部屬", "", "刺客無聲"), LifeCondition.Parse("無部屬:刺客無聲", "測試"));
    }

    [Fact]
    public void SkillsRaiseFromProficientToExpert()
    {
        // 判-6：「熟練:技能」第一次提升到熟練（+3），第二次提升到專精（+6），之後不再提升。
        var birth = new PlayerCharacter("測試·泰恩", DemoTempSex.Male, "人類", BirthStatus.Peasant, 1, 1, 1, 1, "測試村",
            new BirthParent("父", DemoTempSex.Male, 30, 0, "農民"), new BirthParent("母", DemoTempSex.Female, 28, 0, "農民"));
        var c = new Character(birth, new[] { 10, 10, 10, 10, 10, 10 }, 0);
        Assert.Equal(0, c.Target("察覺"));
        Assert.Equal("熟練", c.RaiseSkill("察覺"));
        Assert.Equal(3, c.Target("察覺"));
        Assert.Equal("專精", c.RaiseSkill("察覺"));
        Assert.Equal(6, c.Target("察覺"));
        Assert.Null(c.RaiseSkill("察覺"));
        Assert.Equal(new[] { "察覺（專精）" }, c.TrainedSkillLabels(x => x));
    }

    [Fact]
    public void FeatsCountersAndMagicItemsWork()
    {
        // 參-1～參-5：專長、計數、會加屬性的道具、消耗品。
        Assert.Equal(new LifeEffect("計數", "旅伴好感", -3), LifeEffect.Parse("計數:旅伴好感-3", "測試"));
        Assert.Equal(new LifeEffect("專長", "警覺", 0), LifeEffect.Parse("專長:警覺", "測試"));
        Assert.Equal(new LifeCondition("計數:怪事進度", "=", "1"), LifeCondition.Parse("計數:怪事進度=1", "測試"));
        Assert.Equal(new LifeCondition("專長", "", "警覺"), LifeCondition.Parse("專長:警覺", "測試"));

        var birth = new PlayerCharacter("測試·泰恩", DemoTempSex.Male, "人類", BirthStatus.Peasant, 1, 1, 1, 1, "測試村",
            new BirthParent("父", DemoTempSex.Male, 30, 0, "農民"), new BirthParent("母", DemoTempSex.Female, 28, 0, "農民"));
        var c = new Character(birth, new[] { 10, 10, 10, 10, 10, 10 }, 0);
        var catalog = LifeCatalog.Default;
        c.Items.Add("食人魔力量護手");
        c.Equipped.Add("食人魔力量護手"); // 物-1：穿戴中才算
        Assert.Equal(14, c.EffectiveScore(Ability.Strength, catalog));
        Assert.Equal(2, c.Target("運動", catalog));
        c.Feats.Add("擒抱者");
        Assert.Equal(4, c.Target("運動", catalog));
        c.Items.Add("強健護符");
        c.Equipped.Add("強健護符"); // 物-1：穿戴中才算
        Assert.Equal(3, c.GearBonus("健康上限", catalog)); // 態-2：健康上限約 30
        Assert.NotEmpty(catalog.Glossary[("道具", "治療藥水")].Consume);
        Assert.Contains("效果", catalog.Describe("專長", "警覺"), StringComparison.Ordinal);
    }

    [Fact]
    public void ImportCheckerAcceptsGoodDraftsAndExplainsBadOnes()
    {
        // 參-6：新事件併進內建事件庫一起驗證。
        const string head = "編號,階段,重心,權重,只發生一次,條件,標題,內容\n";
        const string optHead = "事件,序號,選項,條件,檢定,難度,成功效果,成功文字,失敗效果,失敗文字\n";
        var good = LifeCatalog.LoadWithExtra(
            new[] { ("events_t.csv", head + "T_001,成年,,10,否,,測試,一件小事。\n") },
            new[] { ("event_options_t.csv", optHead + "T_001,1,試試看,,說服,12,金幣+5,成功了。,,失敗了。\n") });
        Assert.Equal(LifeCatalog.Default.Events.Count + 1, good.Events.Count);

        var badFlag = Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(
            new[] { ("events_t.csv", head + "T_002,成年,,10,否,世界:外星人,測試,一件怪事。\n") },
            new[] { ("event_options_t.csv", optHead + "T_002,1,看看,,,,,,,\n") }));
        Assert.Contains("世界記號", badFlag.Message, StringComparison.Ordinal);

        var badItem = Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(
            new[] { ("events_t.csv", head + "T_003,成年,,10,否,,測試,撿到東西。\n") },
            new[] { ("event_options_t.csv", optHead + "T_003,1,撿起來,,,,道具:不存在的寶劍,撿到了。,,\n") }));
        Assert.Contains("不存在的寶劍", badItem.Message, StringComparison.Ordinal);
        Assert.Contains("國度開戰", LifeSession.WorldFlags);
    }

    [Fact]
    public void SpansAndCausesOfDeathReadNaturally()
    {
        // 時-21：一段時間寫「這一年」「這一年半」「這 3 年」，不寫小數。
        var year = DemoSettlementHistory.DaysPerYear;
        Assert.Equal("這半年", LifeSession.SpanText(year / 2));
        Assert.Equal("這一年", LifeSession.SpanText(year));
        Assert.Equal("這一年半", LifeSession.SpanText(year * 3 / 2));
        Assert.Equal("這 3 年", LifeSession.SpanText(year * 3));
        Assert.Equal("這 2 年半", LifeSession.SpanText(year * 5 / 2));
        // 死因：名詞寫「因……」，本身就是說法的照寫。
        Assert.Equal("因年老離開人世", LifeSession.DeathText("年老", "離開人世"));
        Assert.Equal("死在競技場上", LifeSession.DeathText("死在競技場上", "離開人世"));
        Assert.Equal("被處決", LifeSession.DeathText("被處決", "去世"));
    }

    [Fact]
    public void Style_check_flags_wuxia_and_chinese_words()
    {
        // 參-7：中世紀魔法奇幻，草稿不可出現中式、武俠用詞。
        const string head = "編號,階段,重心,權重,只發生一次,條件,標題,內容\n";
        var bad = EventStyle.Problems(new[] { ("events_t.csv", head + "T_009,成年,,10,否,,江湖郎中,客棧掌櫃說他練過內功。\n") });
        Assert.Contains(bad, p => p.Contains("「江湖」", StringComparison.Ordinal));
        Assert.Contains(bad, p => p.Contains("「客棧」", StringComparison.Ordinal));
        Assert.Contains(bad, p => p.Contains("「內功」", StringComparison.Ordinal));
        Assert.Empty(EventStyle.Problems(new[] { ("events_t.csv", head + "T_010,成年,,10,否,,旅店,旅店老闆說北方的山裡有龍。\n") }));
        // 內建事件也要守風格。
        Assert.Empty(EventStyle.BuiltInProblems());
    }
}
