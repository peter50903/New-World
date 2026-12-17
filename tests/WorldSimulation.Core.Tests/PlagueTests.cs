using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 疫-1～疫-6：瘟疫寫回世界、染疫、醫者。</summary>
public sealed class PlagueTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·疫", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void FoldTracksOutbreaksAndCures()
    {
        // 疫-1：鬧 12 週、被遏止就停、10 年內不會再染上。
        var fold = new DemoPlagues.Fold();
        DemoSettlementEvent Ev(int week, int id, DemoSettlementEventKind kind)
            => new(week, TimeSpan.Zero, id, "測試村", kind, kind == DemoSettlementEventKind.Plague ? 5 : 0, "測試");
        fold.Apply(Ev(10, 1, DemoSettlementEventKind.Plague));
        Assert.True(fold.Active(1, 10));
        Assert.True(fold.Active(1, 10 + DemoPlagues.TempWeeks - 1));
        Assert.False(fold.Active(1, 10 + DemoPlagues.TempWeeks));
        Assert.True(fold.Immune(1, 10 + DemoPlagues.TempWeeks));
        Assert.False(fold.Immune(1, 10 + DemoPlagues.TempImmuneWeeks));
        fold.Apply(Ev(20, 2, DemoSettlementEventKind.Plague));
        fold.Apply(Ev(22, 2, DemoSettlementEventKind.PlagueEnded));
        Assert.False(fold.Active(2, 23));
        Assert.Equal(new[] { 1 }, fold.ActiveAt(21).Where(id => id == 1));
    }

    [Fact]
    public void OutbreaksAndCuresAreRemembered()
    {
        var s = Adult();
        Assert.True(s.HoldsForTest("瘟疫=無"));
        s.ApplyForTest("瘟疫爆發");
        Assert.True(s.HoldsForTest("瘟疫=此地"));
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Outbreak && d.SettlementId == s.Here);
        // 疫-1：存檔帶著這一生記下的瘟疫。
        var (life, world) = LifeSave.Export(s);
        Assert.True(LifeSave.Import(life, world).HoldsForTest("瘟疫=此地"));
        s.ApplyForTest("遏止瘟疫");
        Assert.True(s.HoldsForTest("瘟疫=無"));
        Assert.Equal(1, s.Character.Counters["遏止瘟疫"]);
    }

    [Fact]
    public void PlagueHereComesFirstLikeAWorldEvent()
    {
        // 疫-2（2026-12-17 試玩：凍結的小地圖 600 生爆發 207 次，〈城裡的瘟疫〉卻只出現 2 次）：
        // 此地在鬧瘟疫的事件和世界事件一樣優先——平靜的一段（0 個一般事件）也排得進來，一段只帶出一個。
        var s = Adult();
        Assert.DoesNotContain(s.QueueForTest(0), e => e.Conditions.Any(c => c.Key == "瘟疫" && c.Value != "無"));
        s.ApplyForTest("瘟疫爆發");
        var queued = s.QueueForTest(0);
        Assert.Single(queued, e => e.Conditions.Any(c => c.Key == "瘟疫" && c.Value != "無"));
    }

    [Fact]
    public void AnOutbreakReallyKillsAndSpreadsInTheWorld()
    {
        // 疫-1：瘟疫爆發寫回世界——那一週那個聚落記一筆「瘟疫」、有人病死。
        var tried = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 8 })
        {
            var s = Adult(start);
            var home = s.Here;
            s.ApplyForTest("瘟疫爆發");
            var decree = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Outbreak);
            for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < decree.Week; i++)
                s.Choose(0);
            var hits = s.World.SettlementEvents().Where(e => e.Kind == DemoSettlementEventKind.Plague && e.SettlementId == home).ToList();
            tried.Add($"人生 {start}：週 {s.World.CommittedWeeks}／{decree.Week}、結束 {s.Ended}、瘟疫 {hits.Count}");
            if (hits.Count == 0)
                continue; // 那一週別的天災、怪物先到
            Assert.Equal(decree.Week, hits[0].Week);
            Assert.True(hits[0].Count >= 1);
            return;
        }
        Assert.Fail(string.Join("；", tried));
    }

    [Fact]
    public void SicknessHurtsAndCanLeaveAScar()
    {
        Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("殘疾", Plague.Scar)));
        var s = Adult();
        s.ApplyForTest("染疫");
        Assert.True(s.HoldsForTest("標記:染疫"));
        Assert.Contains(s.PlagueLines(), l => l.Contains("瘟疫", StringComparison.Ordinal));
        s.ApplyForTest("治好瘟疫");
        Assert.False(s.HoldsForTest("標記:染疫"));
        Assert.Contains("劫後餘生", s.Character.Deeds);

        // 疫-4：醫者的名號照救治人數。
        Assert.Equal("學徒", Plague.RankOf(0));
        Assert.Equal("名醫", Plague.RankOf(Plague.Ranks[2].Cured));
        Assert.Equal("大師", Plague.RankOf(Plague.Ranks[3].Cured));
        s.ApplyForTest("標記:醫者;計數:救治+5");
        Assert.Contains(s.PlagueLines(), l => l.Contains("醫者・醫者", StringComparison.Ordinal));
        s.ApplyForTest("稱號:神醫");
        Assert.Contains("神醫", s.Character.Deeds);
    }
}
