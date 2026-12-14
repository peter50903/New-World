using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 權-7：玩家的建國、篡位變成歷史引擎的詔令。</summary>
public sealed class WriteBackTests
{
    [Fact]
    public void FoundingAndUsurpingIssueDecrees()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        Assert.Empty(s.World.Decrees);
        s.ApplyForTest("建國");
        s.ApplyForTest("登基");
        Assert.Equal(new[] { DemoDecreeKind.Independence, DemoDecreeKind.Crown, DemoDecreeKind.Usurp, DemoDecreeKind.Crown },
            s.World.Decrees.Where(d => d.Kind != DemoDecreeKind.Legend).Select(d => d.Kind)); // 業-9：開國之君另記傳奇事蹟
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Legend);
        Assert.Equal(s.Here, s.World.Decrees[0].SettlementId);
        Assert.All(s.World.Decrees, d => Assert.Contains(s.Character.Name, d.Cause, StringComparison.Ordinal));
        Assert.Contains(s.Here, s.RuledSettlements);
        // 權-7：玩家死了，領袖位子照繼承法傳下去。
        s.ApplyForTest("死亡:測試");
        Assert.Empty(s.RuledSettlements);
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Passing && d.SettlementId == s.Here);
        Assert.Equal(s.World.CommittedWeeks + 1, s.World.Decrees[0].Week);
        Assert.Equal(LifeEffect.Parse("建國", "測試"), new LifeEffect("建國", "", 0));
    }
    [Fact]
    public void FoundingIssuesADecreeAndWaits()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.ApplyForTest("開拓");
        var d = Assert.Single(s.World.Decrees);
        Assert.Equal((DemoDecreeKind.Found, s.Here, s.Character.Name), (d.Kind, d.SettlementId, d.Person));
        Assert.True(s.HoldsForTest("標記:開拓中"));
        Assert.Contains("建城成功", LifeSession.WorldFlags);
    }

    [Fact]
    public void FoundingActuallyBuildsANewSettlement()
    {
        // 參-20：開拓新城不能是結構上到不了——開拓之後，會動的世界真的長出新聚落，玩家搬過去、成為那裡的主人。
        var built = 0;
        var tried = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 8 })
        {
            var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
            var s = LifeSession.Start(NewLifeStarter.Start(options), options);
            for (var i = 0; i < 300 && !s.Ended && (s.DraftingTraits || s.Age < s.AdultYears); i++)
                s.Choose(0);
            if (s.Ended)
                continue;
            var home = s.Here;
            s.ApplyForTest("開拓");
            for (var i = 0; i < 80 && !s.Ended && s.HoldsForTest("標記:開拓中"); i++)
                s.Choose(0);
            var n = s.Character.Counters.GetValueOrDefault("建城");
            tried.Add($"人生 {start}：建城 {n}、還在開拓 {s.HoldsForTest("標記:開拓中")}、結束 {s.Ended}、從 {home} 到 {s.Here}、出發 {s.World.Decrees.Count(d => d.Kind == DemoDecreeKind.Found)} 次");
            built += n;
        }
        Assert.True(built > 0, string.Join("；", tried));
    }
}
