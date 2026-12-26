using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 時-22：時局。</summary>
public sealed class SituationTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·時局", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.FrozenWorld = true; // 凍結的世界只看世界記號（不看交戰中），測試才穩定
        return h;
    }

    private static bool Plain(LifeEvent e)
        => e.Weight < LifeSession.RouteWeight // 路線事件先排、不受時局影響（例：TL 天賦的路線）
            && !e.Conditions.Any(c => c.Key == "世界" || c.Op == "=" && (c.Key == "瘟疫" && c.Value != "無" || c.Key is "時局" or "時局類" || c.Key == "交戰" && c.Value == "是" || c.Key == "民怨" && c.Value != "無")); // 怨-2：民怨事件也是時局事件

    [Fact]
    public void SituationsComeFromWorldFlagsAndHaveTwoLevels()
    {
        var s = Adult();
        Assert.True(s.HoldsForTest("時局=無"));
        Assert.False(s.HoldsForTest("時局類=戰爭|饑荒"));
        // 遠方的戰爭＝輕微；家鄉鬧饑荒＝強烈（取最強的一級）。
        s.NoteFlagsForTest("國度開戰");
        Assert.True(s.HoldsForTest("時局=輕微"));
        Assert.True(s.HoldsForTest("時局類=戰爭"));
        s.NoteFlagsForTest("家鄉饑荒");
        Assert.True(s.HoldsForTest("時局=強烈"));
        Assert.True(s.HoldsForTest("時局!=無"));
        Assert.False(s.HoldsForTest("時局!=強烈"));
        Assert.True(s.HoldsForTest("時局類=瘟疫|饑荒"));
        // 存檔帶著時局。
        var (life, world) = LifeSave.Export(s);
        var loaded = LifeSave.Import(life, world);
        loaded.FrozenWorld = true;
        Assert.True(loaded.HoldsForTest("時局=強烈"));
        // 此地鬧瘟疫也是強烈的時局。
        var p = Adult(5);
        p.ApplyForTest("瘟疫爆發");
        Assert.True(p.HoldsForTest("時局類=瘟疫"));
        Assert.True(p.HoldsForTest("時局=強烈"));
    }

    [Fact]
    public void StrongSituationsThinOutPlainEventsAndLetWorldEventsReturnSooner()
    {
        // 時-22：強烈的時局裡平淡事件變少；同類世界記號帶出事件後只休息 1 年。
        var calm = Adult();
        var crisis = Adult();
        Assert.Equal(LifeSession.TempFlagRestDays, crisis.FlagRestDays("家鄉饑荒") / calm.Race.HalfYearsPerPeriod);
        crisis.NoteFlagsForTest("家鄉饑荒");
        Assert.Equal(LifeSession.TempStrongFlagRestDays, crisis.FlagRestDays("家鄉饑荒") / crisis.Race.HalfYearsPerPeriod);
        Assert.Equal(LifeSession.TempFlagRestDays, crisis.FlagRestDays("國度開戰") / crisis.Race.HalfYearsPerPeriod); // 別類不受影響
        var calmPlain = Enumerable.Range(0, 40).Sum(_ => calm.QueueForTest(2).Count(Plain));
        var crisisPlain = Enumerable.Range(0, 40).Sum(_ => crisis.QueueForTest(2).Count(Plain));
        Assert.True(crisisPlain * 2 < calmPlain, $"強烈時局裡平淡事件 {crisisPlain} 個，平時 {calmPlain} 個");
    }

    [Fact]
    public void SituationConditionsParse()
    {
        Assert.Equal("時局", LifeCondition.Parse("時局!=強烈", "測試").Key);
        Assert.Equal("時局類", LifeCondition.Parse("時局類=戰爭|瘟疫", "測試").Key);
        Assert.ThrowsAny<Exception>(() => LifeCondition.Parse("時局=很亂", "測試"));
    }
}
