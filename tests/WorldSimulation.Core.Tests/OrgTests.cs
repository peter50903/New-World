using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 組-1～組-6：效忠的重心、在組織裡的重心選單、正規與非正規脫離、叛逃與追兵。</summary>
public sealed class OrgTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·忠", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    private static int ChoiceIndex(LifeSession s, string start)
    {
        var i = s.Prompt.Choices.ToList().FindIndex(c => LifeText.Plain(c.Text).Contains(start, StringComparison.Ordinal));
        Assert.True(i >= 0, string.Join(" / ", s.Prompt.Choices.Select(c => c.Text)));
        return i;
    }

    [Fact]
    public void JoiningSwitchesTheFocusAndNarrowsTheMenu()
    {
        var s = Adult();
        s.FocusForTest("外出冒險");
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        Assert.Equal("軍隊", s.Character.Loyalty);
        Assert.Equal("效忠軍隊", s.Focus);
        Assert.True(s.HoldsForTest("組織=軍隊"));
        Assert.True(s.HoldsForTest("組織=任何"));
        s.OpenFocusMenuForTest();
        var names = s.Prompt.Choices.Select(c => LifeText.Plain(c.Text)).ToList();
        Assert.Contains(names, n => n.Contains("效忠軍隊", StringComparison.Ordinal));
        Assert.Contains(names, n => n.Contains(Orgs.LeaveFocus, StringComparison.Ordinal));
        Assert.DoesNotContain(names, n => n.Contains("外出冒險", StringComparison.Ordinal) || n.Contains("遠行他鄉", StringComparison.Ordinal));
    }

    [Fact]
    public void ASoldiersChildEnlistsAndLeavesByTakingUpATrade()
    {
        // 組-12（2026-12-31）：身分是士兵、卻不在軍中的成年人——成年就進了軍營；解甲回家種田就離開了軍隊。
        var s = Adult();
        s.Character.Rank = "士兵";
        s.ComeOfAgeForTest();
        Assert.Contains("從軍", s.Character.Flags);
        Assert.Equal("軍隊", s.Character.Loyalty);
        Assert.Equal("流民", s.Character.RankBefore["軍隊"]);
        s.ApplyForTest("身分:農民");
        Assert.Equal("農民", s.Character.Rank);
        Assert.DoesNotContain("從軍", s.Character.Flags);
        Assert.Equal("", s.Character.Loyalty);
    }

    [Fact]
    public void TakingTheThroneEndsTheWarrantAndTheCourtService()
    {
        // 權-17（2026-12-31）：坐上王座，那個國度對你的通緝作廢、在宮裡當差的身分結束。
        var s = Adult();
        s.ApplyForTest("進宮:書記");
        s.SyncOrgsForTest();
        Assert.Equal("宮廷", s.Character.Loyalty);
        s.CrownForTest();
        Assert.NotEqual("宮廷", s.Character.Loyalty);
        Assert.False(s.HoldsForTest("宮廷=任何"));
        var wanted = Adult();
        wanted.ApplyForTest("通緝");
        Assert.NotEmpty(wanted.Character.Wanted);
        wanted.CrownForTest();
        Assert.Empty(wanted.Character.Wanted);
    }

    [Fact]
    public void AWarrantEndsYourServiceInTheArmyAndAtCourt()
    {
        // 組-14（2026-12-31 讀完整人生：被通緝的騎士在同一個國度的軍隊又待了六年）：被所在國度通緝，軍隊除名、宮廷的差事也沒了——不算叛逃。
        var s = Adult();
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        Assert.Equal("軍隊", s.Character.Loyalty);
        var lines = s.ApplyForTest("通緝");
        Assert.Contains(lines, l => l.Contains("軍隊就把你除了名"));
        Assert.DoesNotContain("從軍", s.Character.Flags);
        Assert.Equal("", s.Character.Loyalty);
        Assert.Empty(s.Character.Desertions);
        var court = Adult();
        court.ApplyForTest("進宮:書記");
        court.SyncOrgsForTest();
        court.ApplyForTest("通緝");
        Assert.False(court.HoldsForTest("宮廷=任何"));
        var monk = Adult();
        monk.ApplyForTest("標記:祭司");
        monk.SyncOrgsForTest();
        monk.ApplyForTest("通緝");
        Assert.Contains("祭司", monk.Character.Flags); // 神殿不是國度的，不會除名
    }

    [Fact]
    public void LoyalLivesDoNotGetAdventuresButGetDrill()
    {
        var s = Adult();
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        var queued = Enumerable.Range(0, 30).SelectMany(_ => s.QueueForTest(3)).ToList();
        Assert.DoesNotContain(queued, e => e.Focus == "外出冒險");
        Assert.DoesNotContain(queued, e => e.Focus == "營生工作");
    }

    [Fact]
    public void LeavingFormallyRestoresTheRankAndFreesTheMenu()
    {
        var s = Adult();
        var rank = s.Character.Rank;
        s.ApplyForTest("標記:傭兵");
        s.SyncOrgsForTest();
        Assert.Equal("士兵", s.Character.Rank);
        s.OpenFocusMenuForTest();
        s.Choose(ChoiceIndex(s, Orgs.LeaveFocus));
        Assert.Equal(Orgs.LeaveFocus, s.Prompt.Title);
        var lines = s.Choose(0);
        Assert.Contains(lines, l => l.Contains("工錢", StringComparison.Ordinal));
        Assert.Equal("", s.Character.Loyalty);
        Assert.Equal(rank, s.Character.Rank);
        Assert.False(s.HoldsForTest("叛逃=任何"));
        Assert.Equal("人生重心", s.Prompt.Title);
        Assert.DoesNotContain(s.Prompt.Choices, c => c.Text.Contains(Orgs.LeaveFocus, StringComparison.Ordinal));
    }

    [Fact]
    public void TheArmyMustBeServedBeforeRetiring()
    {
        var s = Adult();
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        s.OpenFocusMenuForTest();
        s.Choose(ChoiceIndex(s, Orgs.LeaveFocus));
        Assert.Contains("還不能退", s.Prompt.Choices[0].Text, StringComparison.Ordinal);
        s.Choose(0);
        Assert.Equal("軍隊", s.Character.Loyalty); // 沒滿四年，還在軍隊裡
        s.PassYearsForTest(Orgs.TempArmyYears);
        s.OpenFocusMenuForTest();
        s.Choose(ChoiceIndex(s, Orgs.LeaveFocus));
        s.Choose(0);
        Assert.Equal("", s.Character.Loyalty);
    }

    [Fact]
    public void DesertersAreWantedPursuedAndCanAtone()
    {
        var s = Adult();
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        s.OpenFocusMenuForTest();
        s.Choose(ChoiceIndex(s, Orgs.LeaveFocus));
        var lines = s.Choose(1);
        Assert.Contains(lines, l => l.Contains("逃出了軍營", StringComparison.Ordinal));
        Assert.Equal("", s.Character.Loyalty);
        Assert.True(s.HoldsForTest("叛逃=軍隊"));
        Assert.True(s.HoldsForTest("通緝=此地"));
        Assert.True(s.PursuitPercent() > 0);
        s.PassYearsForTest(Orgs.TempPursuitYears);
        Assert.Equal(0, s.PursuitPercent());
        Assert.False(s.HoldsForTest("叛逃=任何")); // 十幾年後淡掉了
        var t = Adult(4);
        t.ApplyForTest("加入騎士團");
        t.SyncOrgsForTest();
        if (t.Character.Loyalty == "騎士團")
        {
            t.DesertForTest();
            Assert.True(t.HoldsForTest("叛逃=騎士團"));
            t.ApplyForTest("贖罪");
            Assert.False(t.HoldsForTest("叛逃=任何"));
            Assert.False(t.HoldsForTest("通緝=此地"));
        }
    }

    [Fact]
    public void AWantedNoticeIsForgottenAfterManyQuietYears()
    {
        // 態-17：告示貼了太久沒再犯就沒人記得；又犯案，從那年重新算起。
        var s = Adult();
        var fade = s.Race.Years(LifeSession.TempWantedFadeYears);
        s.ApplyForTest("通緝");
        Assert.True(s.HoldsForTest("通緝=此地"));
        s.PassYearsForTest(fade - 1);
        s.ForgetOldWantedForTest();
        s.ApplyForTest("通緝");
        s.PassYearsForTest(fade - 1);
        s.ForgetOldWantedForTest();
        Assert.True(s.HoldsForTest("通緝=此地"));
        s.PassYearsForTest(2);
        s.ForgetOldWantedForTest();
        Assert.False(s.HoldsForTest("通緝=此地"));
        Assert.Contains(s.Character.Biography, l => l.Contains("沒有人記得通緝你的告示", StringComparison.Ordinal));
    }

    [Fact]
    public void LoyaltySurvivesASave()
    {
        var s = Adult();
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        s.DesertForTest();
        s.ApplyForTest("學藝:鐵匠");
        s.SyncOrgsForTest();
        Assert.Equal("匠人", s.Character.Loyalty);
        s.OpenFocusMenuForTest();
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.Equal("匠人", back.Character.Loyalty);
        Assert.True(back.Character.OrgJoined.ContainsKey("匠人"));
        Assert.Single(back.Character.Desertions);
        Assert.True(back.HoldsForTest("叛逃=軍隊"));
    }

    [Fact]
    public void OrgConditionsParse()
    {
        Assert.Equal(new LifeCondition("組織", "=", "騎士團|軍隊"), LifeCondition.Parse("組織=騎士團|軍隊", "測試"));
        Assert.Equal(new LifeCondition("叛逃", "=", "任何"), LifeCondition.Parse("叛逃=任何", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("組織=海盜", "測試"));
        Assert.Equal(new LifeEffect("贖罪", "", 0), LifeEffect.Parse("贖罪", "測試"));
        Assert.Contains("追兵", LifeSession.WorldFlags);
        Assert.All(Orgs.All, o => Assert.Contains(LifeCatalog.Default.Focuses, f => f.Name == o.Focus));
    }

    [Fact]
    public void PursuersFindDesertersOnly()
    {
        // 組-6、系列 DS：叛逃的人遇到追兵，像世界大事一樣先排；沒叛逃的人不會遇到。
        var s = Adult();
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        var loyal = s.QueueWithFlagsForTest(2, "追兵");
        Assert.DoesNotContain(loyal, e => e.Id.StartsWith("DS1_", StringComparison.Ordinal));
        s.DesertForTest();
        var hunted = s.QueueWithFlagsForTest(2, "追兵");
        var ds = Assert.Single(hunted, e => e.Id.StartsWith("DS1_", StringComparison.Ordinal));
        s.PresentForTest(ds);
        Assert.Contains("軍隊", string.Join("", s.Prompt.Lines), StringComparison.Ordinal); // {叛逃組織}
    }

    [Fact]
    public void ResidentsOnlyMeetHomeEventsOnLeave()
    {
        // 組-7：住在組織裡的人，家鄉、村子的事只在探親那一段遇到；組-8：組織供吃住。
        Assert.True(LifeSession.HomeScene(LifeCatalog.Default.Events.First(e => e.Id == "J1_01"))); // 旱季：田裡的麥子、鄰居
        var s = Adult();
        Assert.True(s.HoldsForTest("吃住=無"));
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        Assert.True(s.Resident);
        Assert.True(s.HoldsForTest("吃住=有"));
        Assert.True(s.HoldsForTest("探親=否"));
        s.OnLeaveForTest = false;
        var away = Enumerable.Range(0, 40).SelectMany(_ => s.QueueForTest(3)).ToList();
        Assert.DoesNotContain(away, LifeSession.HomeScene);
        s.OnLeaveForTest = true;
        Assert.True(s.HoldsForTest("探親=是"));
        var home = Enumerable.Range(0, 40).SelectMany(_ => s.QueueForTest(3)).ToList();
        Assert.Contains(home, LifeSession.HomeScene);
        // 匠人的作坊在家鄉，不算住在組織裡。
        var t = Adult(4);
        t.ApplyForTest("學藝:鐵匠");
        t.SyncOrgsForTest();
        Assert.Equal("匠人", t.Character.Loyalty);
        Assert.False(t.Resident);
    }

    [Fact]
    public void InAnOrgYouOnlyPickUpTheBasicsUnlessYouLeave()
    {
        // 組-9：傭兵團的人遇到老醫者收學徒——只學點皮毛（醫藥熟練），或先離開再正式拜師。
        var healer = LifeCatalog.Default.Events.First(e => e.Id == "Z2_A");
        int Find(LifeSession x, string start)
            => x.Prompt.Choices.ToList().FindIndex(c => LifeText.Plain(c.Text).StartsWith(start, StringComparison.Ordinal));
        var s = Adult();
        s.ApplyForTest("標記:傭兵");
        s.SyncOrgsForTest();
        s.PresentForTest(healer);
        var texts = s.Prompt.Choices.Select(c => LifeText.Plain(c.Text)).ToList();
        Assert.Contains("跟他學（只學點皮毛）", texts);
        Assert.Contains(texts, t => t.StartsWith("離開傭兵團", StringComparison.Ordinal));
        Assert.Contains("不學", texts); // 不入行的選項不變
        s.Choose(Find(s, "跟他學（只學點皮毛）"));
        Assert.DoesNotContain("醫者", s.Character.Flags);
        Assert.Contains("醫藥", s.Character.Proficiencies);
        Assert.Equal("傭兵團", s.Character.Loyalty);

        var t = Adult();
        t.ApplyForTest("標記:傭兵");
        t.SyncOrgsForTest();
        t.PresentForTest(healer);
        t.Choose(Find(t, "離開傭兵團"));
        Assert.Contains("醫者", t.Character.Flags);
        Assert.Equal("", t.Character.Loyalty);
        Assert.False(t.HoldsForTest("叛逃=任何")); // 傭兵團可以正規離開
    }

    [Fact]
    public void FallingToVagrancyEndsTheOrganization()
    {
        // 組-11：身分降為流民或奴隸時，原本效忠的組織也就沒了（不算叛逃）。
        var s = Adult();
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        Assert.Equal("軍隊", s.Character.Loyalty);
        var lines = s.ApplyForTest("降為:流民");
        s.SyncOrgsForTest();
        Assert.Equal("", s.Character.Loyalty);
        Assert.False(s.HoldsForTest("組織=任何"));
        Assert.Contains(lines, l => LifeText.Plain(l).Contains("不再是", StringComparison.Ordinal));
        Assert.Empty(s.Character.Desertions);
    }

    [Fact]
    public void BecomingASoldierJoinsTheArmy()
    {
        // 組-12：當了兵就是進了軍隊；態-24：淪為奴隸，身上的錢被搜走。
        var s = Adult();
        s.Character.Rank = "農民";
        s.ApplyForTest("身分:士兵");
        s.SyncOrgsForTest();
        Assert.Equal("士兵", s.Character.Rank);
        Assert.Contains("從軍", s.Character.Flags);
        Assert.Equal("軍隊", s.Character.Loyalty);
        Assert.Equal("農民", s.Character.RankBefore["軍隊"]);
        var vagrant = Adult();
        vagrant.Character.Rank = "流民";
        vagrant.ApplyForTest("身分:士兵");
        vagrant.SyncOrgsForTest();
        vagrant.ApplyForTest("移除標記:從軍"); // 退伍：變回當兵前的身分
        Assert.Equal("流民", vagrant.Character.Rank);
        s.Character.Gold = 120;
        var lines = s.ApplyForTest("降為:奴隸");
        Assert.Equal(0, s.Character.Gold);
        Assert.Contains(lines, l => LifeText.Plain(l).Contains("搜走", StringComparison.Ordinal));
    }

    [Fact]
    public void SensibleChildrenAreOldEnoughButNotGrown()
    {
        // 承-22：懂事的子女＝6 歲以上（人類年，其他種族換算）、還沒成年。
        var s = Adult();
        s.Character.Children.Clear();
        s.Character.Children.Add(new ChildInfo { Name = "嬰兒", Sex = DemoTempSex.Female, BirthWorldDay = s.WorldDay - 100 });
        Assert.False(s.HoldsForTest("懂事的子女>=1"));
        Assert.True(s.HoldsForTest("未成年子女>=1"));
        s.Character.Children.Add(new ChildInfo { Name = "大孩子", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears - 2) * 365 });
        Assert.True(s.HoldsForTest("懂事的子女>=1"));
    }

    [Fact]
    public void ASlaveTakenInByAnOrganizationIsFree()
    {
        // 組-13：奴隸被組織收留就不再是奴隸，離開時回到流民。
        var s = Adult();
        s.Character.Rank = "奴隸";
        s.ApplyForTest("標記:從軍");
        s.SyncOrgsForTest();
        Assert.NotEqual("奴隸", s.Character.Rank);
        Assert.Equal("流民", s.Character.RankBefore["軍隊"]);
    }
}
