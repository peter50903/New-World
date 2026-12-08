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
        Assert.Equal(new[] { DemoDecreeKind.Independence, DemoDecreeKind.Usurp }, s.World.Decrees.Select(d => d.Kind));
        Assert.All(s.World.Decrees, d => Assert.Equal(s.Here, d.SettlementId));
        Assert.All(s.World.Decrees, d => Assert.Contains(s.Character.Name, d.Cause, StringComparison.Ordinal));
        Assert.Equal(s.World.CommittedWeeks + 1, s.World.Decrees[0].Week);
        Assert.Equal(LifeEffect.Parse("建國", "測試"), new LifeEffect("建國", "", 0));
    }
}
