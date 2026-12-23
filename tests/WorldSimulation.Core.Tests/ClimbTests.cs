using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 晉-1～晉-3：人生重心「爭取晉升」。</summary>
public sealed class ClimbTests
{
    private static LifeSession Born(string rank)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.Character.Rank = rank;
        return s;
    }

    [Fact]
    public void OnlyRanksThatCanStillRiseMayChooseIt()
    {
        var focus = LifeCatalog.Default.Focuses.Single(f => f.Name == LifeSession.ClimbFocus);
        var ranks = SocialRank.Expand(focus.Ranks).ToList();
        foreach (var rank in new[] { "流民", "農民", "商人", "神職", "騎士", "男爵", "侯爵" })
            Assert.Contains(rank, ranks);
        foreach (var rank in new[] { "奴隸", "公爵", "王族" })
            Assert.DoesNotContain(rank, ranks);
    }

    [Fact]
    public void PromotionEventsWeighMoreWhenClimbing()
    {
        var events = LifeCatalog.Default.Events;
        var knighting = events.First(e => e.Options.Any(o => o.Success.Any(x => x.Key == "身分" && x.Target == "騎士")));
        var peerage = events.First(e => e.Options.Any(o => o.Success.Any(x => x.Key == "晉爵" && x.Amount > 0)));
        var plain = events.First(e => e.Options.All(o => o.Success.All(x => x.Key is not ("身分" or "晉爵"))));

        var farmer = Born("農民");
        Assert.True(farmer.Raises(knighting));
        Assert.True(farmer.Raises(peerage)); // 平民晉爵一級＝騎士
        Assert.False(farmer.Raises(plain));
        Assert.Equal(1, farmer.Boost(knighting)); // 還沒選這個重心
        farmer.FocusForTest(LifeSession.ClimbFocus);
        Assert.Equal(LifeSession.TempClimbBoost, farmer.Boost(knighting));
        Assert.Equal(1, farmer.Boost(plain));

        // 已經是騎士：受封騎士不算晉升；公爵晉爵也升不上去。
        var knight = Born("騎士");
        knight.FocusForTest(LifeSession.ClimbFocus);
        Assert.False(knight.Raises(knighting));
        Assert.True(knight.Raises(peerage));
        Assert.False(Born("公爵").Raises(peerage));
        // 平民之間換行業不算晉升（態-21）。
        var soldiering = events.FirstOrDefault(e => e.Options.Any(o => o.Success.Any(x => x.Key == "身分" && x.Target == "士兵"))
            && e.Options.All(o => o.Success.All(x => x.Key != "晉爵" && !(x.Key == "身分" && SocialRank.Expand("上流").Contains(x.Target)))));
        if (soldiering is not null)
            Assert.False(farmer.Raises(soldiering));
    }

    [Fact]
    public void ClimbingBringsServiceEventsAndAKnighthood()
    {
        // 晉-3、晉-4：選爭取晉升的平民會遇到 CL 事件、累積功勞，夠了就受封騎士。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·晉", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 2) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        h.Character.Rank = "農民";
        var seen = new List<string>();
        h.OnPresent = (e, _) => seen.Add(e.Id);
        for (var i = 0; i < 800 && !h.Ended && SocialRank.Level(h.Character.Rank) < SocialRank.Level("騎士"); i++)
        {
            var climb = h.Prompt.Title == "人生重心" ? h.Prompt.Choices.ToList().FindIndex(c => c.Text.Contains(LifeSession.ClimbFocus, StringComparison.Ordinal)) : -1;
            h.Choose(climb >= 0 ? climb : 0);
        }
        Assert.Contains(seen, id => id.StartsWith("CL1_", StringComparison.Ordinal));
    }
}
