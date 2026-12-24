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
        Assert.Equal(2, s.FameBonus("說服")); // 80 ÷ 40（d20，判-4）
        Assert.Equal(2, s.FameBonus("求饒"));
        s.Character.BadFame = 200;
        Assert.Equal(0, s.FameBonus("說服")); // 2 − 2
        Assert.Equal(3, s.FameBonus("恐嚇")); // 最多 +3
        Assert.Equal(0, s.FameBonus("戰鬥"));
        Assert.Equal(0, s.FameBonus(null));
    }

    [Fact]
    public void MoreDeedsFromStatsAndStanding()
    {
        // 業-10
        var s = Adult();
        Assert.True(LifeSession.DeedNames.Count >= 35);
        Assert.Equal(LifeSession.DeedNames.Count, LifeSession.DeedNames.Distinct().Count());
        s.Character.Counters["地城通關"] = LifeSession.TempDungeonMaster;
        s.Character.Counters["交手"] = LifeSession.TempManyFights;
        s.ApplyForTest("殘疾:斷臂;殘疾:獨眼");
        Assert.Contains("地城征服者", s.Character.Deeds);
        Assert.Contains("百戰之身", s.Character.Deeds);
        Assert.Contains("傷痕累累", s.Character.Deeds);
        s.ApplyForTest("治癒;部屬:獵狼;部屬:偽龍;部屬:龍血狼");
        Assert.Contains("重獲新生", s.Character.Deeds);
        Assert.Contains("馴獸大師", s.Character.Deeds);
        Assert.DoesNotContain("富可敵國", s.Character.Deeds);
    }
}
