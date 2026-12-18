using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 局-3：時局下的日常——民怨寫回世界。</summary>
public sealed class SituationDailyTests
{
    private static LifeSession Adult(ulong start = 3, int years = 60)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = years, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·民怨", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void UnrestLowersTheLordsLoyaltyForAYear()
    {
        // 局-3：民怨沸騰的聚落，領主忠誠 −25、52 週。
        var unrest = new DemoDecree(10, DemoDecreeKind.Unrest, 5, "測試");
        Assert.Contains(new DemoLoyaltyFactor("民怨沸騰", DemoDecree.TempUnrestLoyalty), DemoDecrees.Favor(new[] { unrest }, 5, 1, 20));
        Assert.Empty(DemoDecrees.Favor(new[] { unrest }, 6, 1, 20)); // 別的聚落不受影響
        Assert.Empty(DemoDecrees.Favor(new[] { unrest }, 5, 1, 10 + DemoDecree.TempLongWeeks)); // 一年後就過去了
    }

    [Fact]
    public void UnrestWritesBackToTheLordOrTheWeakestVassal()
    {
        // 局-3：所在地有上級＝那裡的領主；所在地是王都＝國內最不忠的臣屬；獨立又沒有臣屬＝只記在這一生裡。
        foreach (var start in new ulong[] { 3, 5, 7, 9, 11 })
        {
            var s = Adult(start);
            var here = s.Here;
            var vassal = s.World.Realms().Liege.TryGetValue(here, out var up) && up != here;
            var weakest = s.World.VassalLoyalties(Places.RealmOf(s.World, here)).FirstOrDefault();
            s.ApplyForTest("民怨");
            Assert.Contains(s.Character.Biography, b => b.EndsWith("民怨沸騰。", StringComparison.Ordinal));
            var decree = s.World.Decrees.SingleOrDefault(d => d.Kind == DemoDecreeKind.Unrest);
            if (vassal)
                Assert.Equal(here, decree?.SettlementId);
            else if (weakest.Id != 0)
                Assert.Equal(weakest.Id, decree?.SettlementId);
            else
                Assert.Null(decree);
        }
    }
}
