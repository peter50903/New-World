using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 承-3～承-6：子女、繼承人與接續。</summary>
public sealed class HeirTests
{
    private static LifeSession Ruler()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.ApplyForTest("身分:男爵;建國");
        return s;
    }

    [Fact]
    public void BirthsAndLossesAreNamedChildren()
    {
        var s = Ruler();
        Assert.False(s.HoldsForTest("子女>=1"));
        s.ApplyForTest("生子;生子");
        Assert.Equal(2, s.LivingChildren.Count);
        Assert.True(s.HoldsForTest("子女>=2"));
        Assert.False(s.HoldsForTest("成年子女>=1"));
        Assert.All(s.LivingChildren, k => Assert.EndsWith("·" + DemoNames.FamilyOf(s.Character.Name), k.Name, StringComparison.Ordinal));
        Assert.Equal(2, s.LivingChildren.Select(k => k.Name).Distinct().Count());
        s.ApplyForTest("夭折");
        Assert.Single(s.LivingChildren);
        Assert.Equal(2, s.Character.Children.Count);
    }

    [Fact]
    public void HeirInheritsEstateRankAndThrone()
    {
        var s = Ruler();
        var day = s.WorldDay;
        s.Character.Children.Add(new ChildInfo { Name = "長子·測", Sex = DemoTempSex.Male, BirthWorldDay = day - (s.AdultYears + 4) * 365 });
        s.Character.Children.Add(new ChildInfo { Name = "長女·測", Sex = DemoTempSex.Female, BirthWorldDay = day - (s.AdultYears + 6) * 365 });
        s.Character.Gold = 900;
        s.Character.BadFame = 8;
        s.ApplyForTest("道具:父親的舊劍");
        Assert.True(s.HoldsForTest("成年子女>=2"));
        var heir = Assert.IsType<ChildInfo>(s.LawHeir);
        var here = s.Here;
        var rank = s.Character.Rank;
        s.ApplyForTest("死亡:測試");

        var h = LifeSession.ContinueAs(s, heir);
        Assert.Equal(heir.Name, h.Character.Name);
        Assert.Equal(heir.AgeAt(day), h.Age);
        Assert.Equal(900, h.Character.Gold);
        Assert.Equal(rank, h.Character.Rank);
        Assert.Contains("父親的舊劍", h.Character.Items);
        Assert.Equal(4, h.Character.BadFame);
        Assert.True(h.HoldsForTest("標記:家族仇敵"));
        Assert.True(h.HoldsForTest("標記:繼承者"));
        Assert.Contains(h.World.Decrees, d => d.Kind == DemoDecreeKind.Crown && d.Person == heir.Name && d.SettlementId == here);
        Assert.Contains(here, h.RuledSettlements);
        Assert.Equal("接續", h.Prompt.Title);
        h.Choose(0);
        Assert.True(h.CanSave); // 已經成年：直接選人生重心
        Assert.Equal(heir.AgeAt(day), h.Age);

        // 承-6：存檔帶著子女。
        h.ApplyForTest("生子");
        var (life, world) = LifeSave.Export(h);
        Assert.Single(LifeSave.Import(life, world).LivingChildren);
    }

    [Fact]
    public void OtherChildGetsAShareAndPlaysOnFromTheirAge()
    {
        var s = Ruler();
        var day = s.WorldDay;
        // 兩個 5 歲的雙胞胎（一男一女）：不論繼承法是什麼，總有一個不是繼承人。
        s.Character.Children.Add(new ChildInfo { Name = "兄·測", Sex = DemoTempSex.Male, BirthWorldDay = day - 5 * 365 });
        s.Character.Children.Add(new ChildInfo { Name = "妹·測", Sex = DemoTempSex.Female, BirthWorldDay = day - 5 * 365 });
        s.Character.Gold = 900;
        s.ApplyForTest("道具:父親的舊劍");
        var other = s.LivingChildren.First(k => k != s.LawHeir);
        s.ApplyForTest("死亡:測試");
        var y = LifeSession.ContinueAs(s, other);
        Assert.Equal(5, y.Age);
        Assert.Equal(450, y.Character.Gold);
        Assert.Empty(y.Character.Items);
        Assert.Equal("騎士", y.Character.Rank);
        Assert.False(y.HoldsForTest("標記:家族仇敵"));
        Assert.DoesNotContain(y.World.Decrees, d => d.Kind == DemoDecreeKind.Crown && d.Person == other.Name);
        y.Choose(0);
        Assert.True(y.Age > 5); // 從 5 歲接著過童年
        Assert.Throws<ArgumentException>(() => LifeSession.ContinueAs(s, new ChildInfo { Name = "陌生人·測", Sex = DemoTempSex.Male, BirthWorldDay = day }));
    }

    [Fact]
    public void NewLifeInTheSameWorldKeepsWhatTheLastOneLeft()
    {
        var s = Ruler();
        Assert.Throws<InvalidOperationException>(() => LifeSession.NewLifeInSameWorld(s, 9));
        s.ApplyForTest("死亡:測試");
        var n = LifeSession.NewLifeInSameWorld(s, 9);
        Assert.Same(s.World, n.World);
        Assert.Equal(0, n.Age);
        Assert.Contains(n.World.Decrees, d => d.Kind == DemoDecreeKind.Independence && d.Cause.Contains(s.Character.Name, StringComparison.Ordinal));
        Assert.Contains(n.World.Decrees, d => d.Kind == DemoDecreeKind.Passing && d.Person == s.Character.Name);
        Assert.Equal("新的一生", n.Prompt.Title);
    }
}
