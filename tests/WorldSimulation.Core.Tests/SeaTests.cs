using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 海-1～海-7：船、海戰、劫掠、私掠許可、招安。</summary>
public sealed class SeaTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·海", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    private static LifeEvent Naval(string being)
        => new("測試海戰", "成年", null, 1, false, Array.Empty<LifeCondition>(), "海上的帆影", "遠處的海面上出現了一片帆。",
            Encounters.Options(being, "", "", 1, "測試").Select(o => o.Foe is null ? o : o with { Match = "海戰" }).ToArray());

    private static int Index(LifeSession s, string text)
        => s.Prompt.Choices.Select((c, i) => (c, i)).First(x => x.c.Text.StartsWith(text, StringComparison.Ordinal)).i;

    [Fact]
    public void ShipsComeAndGo()
    {
        Assert.All(Seafaring.Ships.Keys, n => Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("船", n)), n));
        var s = Adult();
        Assert.True(s.HoldsForTest("船=無"));
        Assert.True(s.HoldsForTest("船級<1"));
        var before = s.Character.Target("威嚇", LifeCatalog.Default);
        s.ApplyForTest("船:快船");
        Assert.Equal("快船", s.Character.Ship);
        Assert.True(s.HoldsForTest("船=任何"));
        Assert.True(s.HoldsForTest("船=快船"));
        Assert.True(s.HoldsForTest("船級>=2"));
        s.ApplyForTest("船:戰艦");
        Assert.Equal("戰艦", s.Character.Ship); // 同一時間只有一艘
        Assert.Equal(before + 3, s.Character.Target("威嚇", LifeCatalog.Default)); // 船的加成常駐（d20，判-9）
        Assert.Contains(s.SeaLines(), l => l.Contains("戰艦", StringComparison.Ordinal));

        // 海-2：存檔帶著船。
        var (life, world) = LifeSave.Export(s);
        Assert.Equal("戰艦", LifeSave.Import(life, world).Character.Ship);

        s.ApplyForTest("沉船");
        Assert.Equal("", s.Character.Ship);
        Assert.True(s.HoldsForTest("船=無"));
    }

    [Fact]
    public void MarqueSparesTheLicensingRealm()
    {
        // 海-5：沒有許可的劫掠會被所在國度通緝。
        var pirate = Adult();
        Assert.False(pirate.WantedHere);
        pirate.ApplyForTest("劫掠:商船");
        Assert.True(pirate.WantedHere);
        Assert.Equal(1, pirate.Character.Counters["海盜聲望"]);
        Assert.Equal(1, pirate.Character.Counters["劫掠"]);
        // 海-6：招安＝撤銷通緝、發給私掠許可。
        pirate.ApplyForTest("招安");
        Assert.False(pirate.WantedHere);
        Assert.True(pirate.HoldsForTest("私掠=本國"));

        var privateer = Adult(4);
        Assert.True(privateer.HoldsForTest("私掠=無"));
        privateer.ApplyForTest("私掠許可");
        Assert.True(privateer.HoldsForTest("私掠=本國"));
        var fame = privateer.Character.GoodFame;
        for (var i = 0; i < Seafaring.TempPrivateer; i++)
            privateer.ApplyForTest("劫掠:商船");
        Assert.False(privateer.WantedHere);
        Assert.Equal(Seafaring.TempPrivateer, privateer.Character.Counters["私掠"]);
        Assert.True(privateer.Character.GoodFame > fame);
        Assert.Contains("私掠船長", privateer.Character.Deeds);
        var (life, world) = LifeSave.Export(privateer);
        Assert.True(LifeSave.Import(life, world).HoldsForTest("私掠=本國"));
    }

    [Fact]
    public void NavalFightsUseTheShip()
    {
        // 海-3：海戰可以談判；撤退換成揚帆逃走；船級讓猛攻更容易。
        var s = Adult();
        s.PresentForTest(Naval("海軍戰艦"));
        s.Choose(Index(s, "和海軍戰艦打一場"));
        Assert.True(s.InFight);
        Assert.Contains(s.Prompt.Choices, c => c.Text == "揚帆逃走" && c.Check!.Contains("求生", StringComparison.Ordinal));
        Assert.Contains(s.Prompt.Choices, c => c.Text.Contains("談判", StringComparison.Ordinal));
        Assert.DoesNotContain(s.Prompt.Choices, c => c.Text == "撤退");

        double Odds(bool ship)
        {
            var t = Adult();
            if (ship)
                t.ApplyForTest("船:戰艦");
            t.PresentForTest(Naval("海盜船"));
            t.Choose(Index(t, "和海盜船打一場"));
            return t.Prompt.Choices[Index(t, "猛攻")].Chance ?? 0;
        }
        Assert.True(Odds(ship: true) > Odds(ship: false));
    }

    [Fact]
    public void SeaConditionsParse()
    {
        var s = Adult();
        Assert.True(s.HoldsForTest("港口=是") != s.HoldsForTest("港口=否"));
        Assert.True(s.HoldsForTest("航線封鎖=是") != s.HoldsForTest("航線封鎖=否"));
        // 海-5：附近有港口就劫掠得到，沒有就沒得搶；都不會出錯。
        var result = s.ApplyForTest("劫掠:港口");
        Assert.True(s.Character.Counters.GetValueOrDefault("劫掠港口") == 1 || result.Any(r => r.Contains("沒有可以下手的港口", StringComparison.Ordinal)));
        var moved = s.ApplyForTest("遷居:海路");
        Assert.NotNull(moved);
        var hunt = s.ApplyForTest("討伐海怪");
        Assert.True(s.Character.Counters.GetValueOrDefault("討伐海怪") == 1 || hunt.Any(r => r.Contains("沒有擋路的海怪", StringComparison.Ordinal)));
    }

    [Fact]
    public void APirateRaidReallyStrikesThePort()
    {
        // 海-5：劫掠港口寫回世界——那一週那個聚落記一筆「海盜劫掠」、有人罹難；海-7：討伐海怪的詔令找不到海怪也不出錯。
        var tried = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 8 })
        {
            var s = Adult(start);
            var home = s.Here;
            var raid = s.World.IssueDecree(DemoDecreeKind.PirateRaid, home, "海盜測試劫掠了這裡", "測試");
            s.World.IssueDecree(DemoDecreeKind.SlaySeaMonster, 0, "測試斬殺了不存在的海怪", "測試");
            for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < raid.Week; i++)
                s.Choose(0);
            var hits = s.World.SettlementEvents().Where(e => e.Kind == DemoSettlementEventKind.PirateRaid && e.SettlementId == home).ToList();
            tried.Add($"人生 {start}：週 {s.World.CommittedWeeks}／{raid.Week}、結束 {s.Ended}、劫掠 {hits.Count}");
            if (hits.Count == 0)
                continue; // 那一週別的天災、怪物先到
            var hit = Assert.Single(hits);
            Assert.Equal(raid.Week, hit.Week);
            Assert.Contains("海盜測試劫掠了這裡", hit.Cause, StringComparison.Ordinal);
            return;
        }
        Assert.Fail(string.Join("；", tried));
    }
}
