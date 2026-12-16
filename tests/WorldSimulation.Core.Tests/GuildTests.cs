using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 會-1～會-7：盜賊公會與刺客公會。</summary>
public sealed class GuildTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·測", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void RanksFollowFameAndTheLeaderRules()
    {
        var thieves = Guilds.All[0];
        Assert.Equal(new[] { "學徒", "學徒", "扒手", "夜行者", "大盜", "大盜" },
            new[] { -3, 0, 5, 15, 30, 99 }.Select(f => Guilds.RankOf(thieves, f)));
        var s = Adult();
        Assert.Empty(s.GuildLines());
        s.ApplyForTest("標記:刺客公會;計數:刺客聲望+16");
        Assert.Equal("刺客公會・無聲者（聲望 16）", Assert.Single(s.GuildLines()));
        s.ApplyForTest("標記:盜賊首領;稱號:夜之王");
        Assert.Contains("盜賊公會・首領（夜之王）（聲望 0）", s.GuildLines());
        Assert.Contains("夜之王", s.Character.Deeds);
        Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("稱號", "黑手")));
    }

    [Fact]
    public void TheftIsFinedThenJailedThenTheHandIsCut()
    {
        var s = Adult();
        s.Character.Gold = Guilds.TempFine + 5;
        s.ApplyForTest("落網:竊盜");
        Assert.Equal(5, s.Character.Gold); // 初犯罰金
        Assert.True(s.WantedHere);
        Assert.Empty(s.Character.Disabilities);

        s.ApplyForTest("落網:竊盜");
        Assert.Contains("斷手", s.Character.Disabilities); // 再犯砍手

        s.Character.Health = 80;
        s.ApplyForTest("落網:竊盜");
        Assert.Equal(80 - Guilds.TempJailHealth, s.Character.Health); // 已經斷手：坐牢
        Assert.Equal(3, s.Character.Counters["前科"]);

        var poor = Adult(5);
        poor.Character.Gold = 0;
        poor.Character.Health = 80;
        poor.ApplyForTest("落網:竊盜");
        Assert.Equal(80 - Guilds.TempJailHealth, poor.Character.Health); // 付不出罰金：坐牢

        s.ApplyForTest("落網:刺殺");
        Assert.True(s.HoldsForTest("標記:死囚"));
    }

    [Fact]
    public void AnAssassinatedRulerReallyDiesInTheWorld()
    {
        // 會-4：刺殺寫回世界——那位領袖遇刺身亡，照當地繼承法換人。
        var tried = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 8 })
        {
            var s = Adult(start);
            var home = s.Here;
            var leader = s.World.RepresentativesOf(home).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id).FirstOrDefault();
            if (leader is null)
            {
                tried.Add($"人生 {start}：{home} 沒有領袖");
                continue;
            }
            s.ApplyForTest("刺殺:領主");
            Assert.Equal(1, s.Character.Counters["刺殺"]);
            var decree = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Assassinate);
            Assert.Equal((home, s.Character.Name), (decree.SettlementId, decree.Person));
            for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < decree.Week; i++)
                s.Choose(0);
            tried.Add($"人生 {start}：週 {s.World.CommittedWeeks}／{decree.Week}、結束 {s.Ended}");
            if (s.World.CommittedWeeks < decree.Week)
                continue;
            Assert.DoesNotContain(s.World.RepresentativesOf(home), r => r.Id == leader.Id);

            s.ApplyForTest("刺殺:國君");
            Assert.Contains("弒君者", s.Character.Deeds);
            return;
        }
        Assert.Fail(string.Join("；", tried));
    }

    [Fact]
    public void BadGuildTextIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("刺殺:皇帝", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("落網:偷看", "測試"));
    }
}
