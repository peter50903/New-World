using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 承-21：有戀人時的婚事（2026-12-25 遊玩反饋：有了戀人，卻立刻跟一個不認識的人結婚）。</summary>
public sealed class LoverMarriageTests
{
    private static LifeSession Adult()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·戀", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 2) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void WithALoverOnlyMarryingThatLoverCounts()
    {
        var events = LifeCatalog.Default.Events;
        var proposal = events.Single(e => e.Id == "P1_11"); // 戀人的心事：關係:戀人＋成婚
        var arranged = events.Single(e => e.Id == "H1_08"); // 門當戶對：跟陌生人成婚
        var s = Adult();
        Assert.True(s.Courts(arranged));
        s.ApplyForTest("結識:戀人:芙蕾:女");
        Assert.True(s.Courts(proposal));
        Assert.False(s.Courts(arranged));
        // 說親（A_F01）不會找上已經有戀人的人，見面談得來是交往，不是當場成婚。
        var matchmaker = events.Single(e => e.Id == "A_F01");
        Assert.Contains(matchmaker.Conditions, c => c.Key == "無關係" && c.Value == "戀人");
        Assert.DoesNotContain(matchmaker.Options.SelectMany(o => o.Success), x => x.Key == "標記" && x.Target == "已婚");
    }

    [Fact]
    public void MarryingSomeoneElseMakesTheLoverLeave()
    {
        var s = Adult();
        s.ApplyForTest("結識:戀人:芙蕾:女");
        s.ApplyForTest("配偶:貝絲·阿什");
        var lover = Assert.Single(s.Character.People, p => p.Name == "芙蕾");
        Assert.NotEqual("戀人", lover.Relation);
        Assert.True(lover.Relation == "對手" || lover.Opinion <= LifeSession.TempJiltedOpinion);
        Assert.Contains(s.Character.Biography, b => b.Contains("芙蕾聽說你和貝絲·阿什成婚", StringComparison.Ordinal));
        // 和戀人本人成婚就不會。
        var t = Adult();
        t.ApplyForTest("結識:戀人:莉亞:女");
        t.ApplyForTest("配偶:莉亞");
        Assert.Equal("配偶", Assert.Single(t.Character.People, p => p.Name == "莉亞").Kin);
        Assert.DoesNotContain(t.Character.Biography, b => b.Contains("離開了你", StringComparison.Ordinal));
    }
}
