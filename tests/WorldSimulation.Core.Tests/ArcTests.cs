using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 線-1～線-9：大事線——投身、暫時換重心、照世界的結果收尾、抽身而退、戰功寫回世界。</summary>
public sealed class ArcTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·線", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.Character.Traits.Clear(); // 賦-8：特性（成長:戰功之類）不影響這裡要量的數字
        h.Character.Feats.Clear();
        return h;
    }

    [Fact]
    public void JoiningAnArcChangesTheFocus()
    {
        // 線-2：投身之後重心換成「投身大事」，選單只剩它和抽身而退；線-3：條件看得到線。
        var s = Adult();
        Assert.True(s.HoldsForTest("大事線=無"));
        s.ApplyForTest("投身:內戰:叛軍");
        Assert.NotNull(s.Arc);
        Assert.Equal("叛軍", s.Arc!.Side);
        Assert.Equal(Arcs.Focus, s.Focus);
        Assert.True(s.HoldsForTest("大事線=內戰"));
        Assert.True(s.HoldsForTest("大事線=內戰:叛軍|戰爭"));
        Assert.False(s.HoldsForTest("大事線=內戰:忠臣"));
        Assert.False(s.HoldsForTest("大事結局=勝"));
        s.OpenFocusMenuForTest();
        Assert.Equal(2, s.Prompt.Choices.Count);
        Assert.Contains(s.Prompt.Choices, c => c.Text.Contains("投身內戰（叛軍）", StringComparison.Ordinal));
        Assert.Contains(s.Prompt.Choices, c => c.Text.Contains(Arcs.LeaveFocus, StringComparison.Ordinal));
        // 已經在線上時再投身沒有作用。
        s.ApplyForTest("投身:戰爭:上前線");
        Assert.Equal("內戰", s.Arc!.Kind);
        // 線-6：倒戈到忠臣之後不能再倒戈、忠臣不能投降；沒有別的國度可逃時，選單就不列抽身而退。
        s.ApplyForTest("抽身:倒戈");
        s.OpenFocusMenuForTest();
        Assert.Equal(s.Arc!.Side == "忠臣" && s.ArcExitsForTest().Count == 0, !s.Prompt.Choices.Any(c => c.Text.Contains(Arcs.LeaveFocus, StringComparison.Ordinal)));
    }

    [Fact]
    public void OccupationEndsByTheClockAndRestoresTheFocus()
    {
        // 線-5：占領 8 年都沒變＝征服者坐穩（抵抗的人輸了）；線-7：先排結局事件，選完換回原本的重心。
        var s = Adult();
        var before = s.Focus;
        s.ApplyForTest("投身:占領:抵抗");
        s.PassYearsForTest(Arcs.TempOccupyYears);
        s.CheckArcForTest(new List<string>());
        Assert.Equal("敗", s.Arc!.Result);
        var ending = s.QueueForTest(1)[0];
        Assert.Equal("AR3_05", ending.Id);
        s.PresentForTest(ending);
        var give = s.Prompt.Choices.ToList().FindIndex(c => c.Text.Contains("自首", StringComparison.Ordinal));
        Assert.True(give >= 0, string.Join(" / ", s.Prompt.Choices.Select(c => c.Text)));
        var lines = s.Choose(give);
        Assert.True(s.Arc is null, string.Join(" / ", lines) + " | " + s.Arc?.Kind + s.Arc?.Side + s.Arc?.Result);
        if (before is not null && before != Arcs.Focus)
            Assert.Equal(before, s.Focus);
    }

    [Fact]
    public void ExitsFromAnArc()
    {
        // 線-6：倒戈換到對立的一邊、戰功減半；投降罰錢、不再追究；逃走的士兵被通緝、離開這個國度。
        var s = Adult();
        s.ApplyForTest("投身:內戰:忠臣");
        s.ApplyForTest("計數:戰功+5");
        s.ApplyForTest("抽身:倒戈");
        Assert.Equal("叛軍", s.Arc!.Side);
        Assert.Equal(2, s.ArcMeritNow);
        Assert.True(s.HoldsForTest("線上戰功>=2"));
        Assert.Contains("倒戈", s.Character.Flags);
        // 時-27：倒戈的人記下「叛徒」，幾年後舊日的同伴才會找上門（不是當下就來）。
        Assert.Contains("叛徒", s.Character.Flags);
        Assert.False(s.HoldsForTest("往事:叛徒"));
        // 線-6：同一條線只能倒戈一次，不會再倒戈回忠臣那一邊。
        s.ApplyForTest("抽身:倒戈");
        Assert.Equal("叛軍", s.Arc!.Side);
        s.Character.Gold = 50;
        s.ApplyForTest("抽身:投降");
        Assert.Null(s.Arc);
        Assert.Equal(50 - Arcs.TempSurrenderGold, s.Character.Gold);

        var t = Adult(4);
        var realm = Places.RealmOf(t.World, t.Here);
        t.ApplyForTest("投身:戰爭:上前線");
        t.ApplyForTest("抽身:逃走");
        Assert.Null(t.Arc);
        Assert.Contains(t.Character.Wanted, w => w.Realm == realm);
        Assert.Contains("逃兵", t.Character.Flags);
        Assert.False(t.HoldsForTest("往事:逃兵"));
    }

    [Fact]
    public void MeritWritesBackToTheWorld()
    {
        // 線-4：戰功每滿 3 替那一邊記一道戰功詔令，一條線最多 3 道。
        var s = Adult();
        s.ApplyForTest("投身:戰爭:上前線");
        var before = s.World.Decrees.Count(d => d.Kind == DemoDecreeKind.WarAid);
        s.ApplyForTest("計數:戰功+7");
        s.ArcMeritForTest(new List<string>());
        Assert.Equal(before + 2, s.World.Decrees.Count(d => d.Kind == DemoDecreeKind.WarAid));
        s.ApplyForTest("計數:戰功+20");
        s.ArcMeritForTest(new List<string>());
        Assert.Equal(before + Arcs.TempAidMax, s.World.Decrees.Count(d => d.Kind == DemoDecreeKind.WarAid));
        var d = s.World.Decrees.Last(x => x.Kind == DemoDecreeKind.WarAid);
        Assert.Equal(100 * DemoTrade.TempWarAidPercent / 100 * DemoTrade.TempWarAidPercent / 100 * DemoTrade.TempWarAidPercent / 100,
            DemoTrade.AidPercent(s.World.Decrees, d.SettlementId, d.Week));
        Assert.Equal(100, DemoTrade.AidPercent(s.World.Decrees, d.SettlementId, d.Week + DemoTrade.TempWarAidWeeks));
    }

    [Fact]
    public void ArcSurvivesASave()
    {
        var s = Adult();
        s.ApplyForTest("投身:篡位:舊主黨");
        s.ApplyForTest("計數:戰功+2");
        s.OpenFocusMenuForTest();
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.NotNull(back.Arc);
        Assert.Equal("舊主黨", back.Arc!.Side);
        Assert.True(back.HoldsForTest("大事線=篡位:舊主黨"));
    }

    [Fact]
    public void ArcEventsComeFirstAndTheEndingClosesTheArc()
    {
        // 線-3：在線上時每段先排一件線上的事件；線-7：有結果時先排結局事件，選完線就結束。
        var s = Adult();
        s.ApplyForTest("投身:內戰:叛軍");
        var queued = s.QueueForTest(2);
        Assert.NotEmpty(queued);
        Assert.StartsWith("AR1_", queued[0].Id);
        Assert.True(LifeSession.ArcEvent(queued[0]));
        Assert.False(LifeSession.ArcEnding(queued[0]));
        s.Arc!.Result = "勝";
        s.Arc.Outcome = "叛軍攻進了王都";
        var ending = s.QueueForTest(2)[0];
        Assert.Equal("AR1_09", ending.Id);
        s.PresentForTest(ending);
        Assert.Contains("叛軍攻進了王都", string.Join("", s.Prompt.Lines), StringComparison.Ordinal);
        var home = s.Prompt.Choices.ToList().FindIndex(c => c.Text.Contains("回家去", StringComparison.Ordinal));
        Assert.True(home >= 0);
        s.Choose(home);
        Assert.Null(s.Arc);
    }

    [Fact]
    public void EveryArcSideHasEventsAndEndings()
    {
        // 線-1、線-7：每個陣營都有線上的事件，每個會出現的結局都有結局事件。
        var catalog = LifeCatalog.Default;
        foreach (var arc in Arcs.All)
        {
            foreach (var side in arc.Sides)
            {
                var key = $"{arc.Kind}:{side}";
                bool For(LifeEvent e) => e.Conditions.Any(c => c.Key == "大事線" && c.Value.Split('|').Contains(key));
                Assert.True(catalog.Events.Count(e => For(e) && !LifeSession.ArcEnding(e)) >= 2, key);
                var results = side == "中立" ? new[] { "和" } : arc.Kind is "占領" or "篡位" ? new[] { "勝", "敗" } : new[] { "勝", "敗", "和" };
                foreach (var r in results.Where(r => !(arc.Kind == "內戰" && r == "和")))
                    Assert.True(catalog.Events.Any(e => For(e) && e.Conditions.Any(c => c.Key == "大事結局" && c.Value.Split('|').Contains(r))), $"{key} {r}");
            }
            // 入口：每個陣營都有事件給 投身。
            foreach (var side in arc.Sides)
                Assert.Contains(catalog.Events, e => e.Options.Any(o => o.Success.Concat(o.Failure).Any(x => x.Key == "投身" && x.Target == $"{arc.Kind}:{side}")));
        }
    }
}
