using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 時-23：遇到的事合現在的自己——重心、身分、職業對上的事件加權。</summary>
public sealed class RelevanceTests
{
    [Fact]
    public void FocusRankAndCareerEventsWeighMore()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.Character.Traits.Clear(); // 賦-8：種族特長的「多遇」另外算
        s.Character.Feats.Clear();
        var events = LifeCatalog.Default.Events;
        var adventure = events.First(e => e.Focus == "外出冒險" && e.Conditions.Count == 0);
        var soldierly = events.First(e => e.Focus is null && e.Conditions.Count == 1 && e.Conditions[0] is { Key: "身分", Op: "=", Value: "士兵" });
        var merchantHouse = events.First(e => e.Focus is null && e.Conditions.Any(c => c.Key == "商會" && c.Value == "任何") && !e.Conditions.Any(c => c.Key == "身分"));
        var plain = events.First(e => e.Focus is null && e.Conditions.Count == 0);

        s.Character.Rank = "士兵";
        s.FocusForTest("外出冒險");
        Assert.Equal(LifeSession.TempFocusWeight, s.Relevance(adventure));
        Assert.Equal(LifeSession.TempRankWeight, s.Relevance(soldierly));
        Assert.Equal(LifeSession.TempCareerWeight, s.Relevance(merchantHouse));
        Assert.Equal(1, s.Relevance(plain));
        Assert.False(s.Relevant(plain));
        // 換了重心、身分，就不加了。
        s.FocusForTest("休養生息");
        s.Character.Rank = "農民";
        Assert.Equal(1, s.Relevance(adventure));
        Assert.Equal(1, s.Relevance(soldierly));
        // 2026-12-24：家庭的事件（要已婚、要有子女）也算有關。
        var birth = events.First(e => e.Id == "H1_01"); // 產房外：標記:已婚
        Assert.Equal(LifeSession.TempFamilyWeight, s.Relevance(birth));
        Assert.True(s.Relevant(birth));
    }
}
