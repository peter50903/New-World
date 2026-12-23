using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 承-20：尋找伴侶——邂逅更常出現、保底說親。</summary>
public sealed class CourtshipTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·婚", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 2) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void RomanceWeighsMoreWhileSearchingAndSingle()
    {
        var events = LifeCatalog.Default.Events;
        var meeting = events.Single(e => e.Id == "P2_01"); // 市集上的邂逅：結識:戀人
        var plain = events.First(e => e.Options.All(o => o.Success.All(x => x.Key is not ("結識" or "成婚" or "配偶" or "標記"))));
        var s = Adult();
        Assert.True(s.Courts(meeting));
        Assert.False(s.Courts(plain));
        Assert.Equal(1, s.Boost(meeting));
        s.FocusForTest(LifeSession.FamilyFocus);
        Assert.True(s.Searching);
        Assert.Equal(LifeSession.TempCourtBoost, s.Boost(meeting));
        Assert.Equal(1, s.Boost(plain));
        // MM 系列（說媒與聯姻）每個都會帶來戀人、婚約或婚姻。
        Assert.All(events.Where(e => e.Id.StartsWith("MM", StringComparison.Ordinal)), e => Assert.True(s.Courts(e), e.Id));
        Assert.True(events.Count(e => e.Id.StartsWith("MM", StringComparison.Ordinal)) >= 10);
        // 結了婚就不找了。
        s.ApplyForTest("標記:已婚");
        Assert.False(s.Searching);
        Assert.Equal(1, s.Boost(meeting));
    }

    [Fact]
    public void SearchingForYearsAlwaysBringsSomeone()
    {
        // 承-20：一直選經營人脈與家庭、單身，幾年內一定遇到邂逅或說親。
        foreach (var start in new ulong[] { 3, 4, 5 })
        {
            var s = Adult(start);
            var courted = new List<int>();
            s.OnPresent = (e, _) =>
            {
                if (s.Courts(e))
                    courted.Add(s.WorldDay);
            };
            var begin = s.WorldDay;
            for (var i = 0; i < 400 && !s.Ended && courted.Count == 0; i++)
            {
                var family = s.Prompt.Title == "人生重心" ? s.Prompt.Choices.ToList().FindIndex(c => c.Text.Contains(LifeSession.FamilyFocus, StringComparison.Ordinal)) : -1;
                s.Choose(family >= 0 ? family : 0);
            }
            if (s.Ended && courted.Count == 0)
                continue; // 早死的不算
            Assert.NotEmpty(courted);
            Assert.True(courted[0] - begin <= (LifeSession.TempMatchYears + 2) * 365 * s.Race.HalfYearsPerPeriod, $"等了 {courted[0] - begin} 天");
        }
    }
}
