using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 業-4～業-9：偉業、生平統計、名聲影響行為、惡名震懾、寫進史書。</summary>
public sealed class DeedsTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        return s;
    }

    [Fact]
    public void DeedsAreAnnouncedOnceAndGreatOnesReachTheChronicle()
    {
        var s = Adult();
        var result = s.ApplyForTest("道具:真龍之心");
        Assert.Contains("【偉業】傳奇之器", result);
        Assert.DoesNotContain(s.ApplyForTest("金幣+1"), r => r.StartsWith("【偉業】", StringComparison.Ordinal));
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Legend && d.Cause.Contains("傳奇之器", StringComparison.Ordinal));
        s.ApplyForTest("專長:屠龍者;生子;生子;生子");
        Assert.Contains("屠龍", s.Character.Deeds);
        Assert.Contains("開創家族", s.Character.Deeds);
        Assert.Equal(s.Character.Deeds.Count, s.Character.Deeds.Distinct().Count());
        s.ApplyForTest("死亡:測試");
        Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Legend && d.Cause.Contains("一生的偉業", StringComparison.Ordinal));
    }

    [Fact]
    public void FameMakesSomeActionsEasierAndInfamyOthers()
    {
        var s = Adult();
        Assert.Equal(0, s.FameBonus("說服"));
        s.Character.GoodFame = 80;
        Assert.Equal(10, s.FameBonus("說服"));
        Assert.Equal(10, s.FameBonus("求饒"));
        s.Character.BadFame = 200;
        Assert.Equal(0, s.FameBonus("說服")); // 10 − 10
        Assert.Equal(15, s.FameBonus("恐嚇"));
        Assert.Equal(0, s.FameBonus("戰鬥"));
        Assert.Equal(0, s.FameBonus(null));
    }
}
