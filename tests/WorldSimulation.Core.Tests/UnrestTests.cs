using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 怨-2～怨-5：民怨之後——安撫、鎮壓、起義。</summary>
public sealed class UnrestTests
{
    private static LifeSession Adult(ulong start = 3, int years = 60)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = years, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·起義", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void CalmingDecreesEndTheUnrestPenalty()
    {
        // 怨-3：民怨之後被安撫、鎮壓或廢黜，就不再扣分；安撫另外加分半年。
        var unrest = new DemoDecree(10, DemoDecreeKind.Unrest, 5, "測試");
        Assert.Contains(new DemoLoyaltyFactor("民怨沸騰", DemoDecree.TempUnrestLoyalty), DemoDecree.Favor(new[] { unrest }, 5, 1, 20));
        var appeased = new[] { unrest, new DemoDecree(12, DemoDecreeKind.Appease, 5, "安撫") };
        Assert.DoesNotContain(DemoDecree.Favor(appeased, 5, 1, 20), f => f.Text == "民怨沸騰");
        Assert.Contains(new DemoLoyaltyFactor("民怨平息", DemoDecree.TempAppeaseLoyalty), DemoDecree.Favor(appeased, 5, 1, 20));
        Assert.Contains(DemoDecree.Favor(appeased, 5, 1, 11), f => f.Text == "民怨沸騰"); // 安撫之前照樣扣
        var suppressed = new[] { unrest, new DemoDecree(12, DemoDecreeKind.Suppress, 5, "鎮壓") };
        Assert.Empty(DemoDecree.Favor(suppressed, 5, 1, 20));
        var other = new[] { unrest, new DemoDecree(12, DemoDecreeKind.Appease, 6, "別處") };
        Assert.Contains(DemoDecree.Favor(other, 5, 1, 20), f => f.Text == "民怨沸騰"); // 安撫別的聚落不算
    }

    [Fact]
    public void UnrestScopeAppeasingAndUprising()
    {
        // 怨-2：民怨記在這一生裡（凍結的世界也算）；安撫之後就平了；起義寫回世界。
        var s = Adult();
        Assert.True(s.HoldsForTest("民怨=無"));
        s.ApplyForTest("民怨");
        Assert.True(s.HoldsForTest("民怨=此地"));
        Assert.True(s.HoldsForTest("民怨=國內")); // 國內包含此地
        Assert.False(s.HoldsForTest("民怨=無"));
        // 存檔帶著民怨。
        var (life, world) = LifeSave.Export(s);
        Assert.True(LifeSave.Import(life, world).HoldsForTest("民怨=此地"));
        s.ApplyForTest("安撫");
        Assert.True(s.HoldsForTest("民怨=無"));
        Assert.Contains(s.Character.Biography, b => b.Contains("安撫了", StringComparison.Ordinal));
        if (s.World.Decrees.Any(d => d.Kind == DemoDecreeKind.Unrest))
            Assert.Contains(s.World.Decrees, d => d.Kind == DemoDecreeKind.Appease);

        // 起義：有上級就獨立，沒有就換主。
        foreach (var start in new ulong[] { 3, 5, 7, 9 })
        {
            var r = Adult(start);
            var here = r.Here;
            var vassal = r.World.Realms().Liege.TryGetValue(here, out var up) && up != here;
            Assert.Equal(vassal, r.HoldsForTest("上級=有")); // 怨-4
            Assert.Equal(!vassal, r.HoldsForTest("上級=無"));
            r.ApplyForTest("民怨");
            r.ApplyForTest("起義:獨立");
            Assert.True(r.HoldsForTest("民怨=無") || !r.HoldsForTest("民怨=此地"));
            var decree = r.World.Decrees.Last();
            Assert.Equal(LifeSession.UprisingPeople, decree.Person);
            Assert.Equal(here, decree.SettlementId);
            Assert.Equal(vassal ? DemoDecreeKind.Independence : DemoDecreeKind.Depose, decree.Kind);
        }
    }

    [Fact]
    public void UnrestConditionsAndEffectsParse()
    {
        Assert.Equal("民怨", LifeCondition.Parse("民怨=此地|國內", "測試").Key);
        Assert.ThrowsAny<Exception>(() => LifeCondition.Parse("民怨=很多", "測試"));
        Assert.Equal("起義", LifeEffect.Parse("起義:換主", "測試").Key);
        Assert.ThrowsAny<Exception>(() => LifeEffect.Parse("起義:造反", "測試"));
        Assert.Equal("安撫", LifeEffect.Parse("安撫", "測試").Key);
        Assert.Contains("家鄉加入叛黨", LifeSession.WorldFlags);
    }

    [Fact]
    public void TheWorldBreedsUnrestWithoutThePlayer()
    {
        // 怨-7：家鄉饑荒、被征服、鬧瘟疫時，此地自己有民怨（只當局勢，不寫回世界）；安撫之後一年內不再算。
        var s = Adult();
        s.FrozenWorld = true;
        Assert.True(s.HoldsForTest("民怨=無"));
        s.NoteFlagsForTest("家鄉饑荒");
        Assert.True(s.HoldsForTest("民怨=此地"));
        Assert.DoesNotContain(s.World.Decrees, d => d.Kind == DemoDecreeKind.Unrest); // 不扣忠誠
        s.ApplyForTest("安撫");
        Assert.True(s.HoldsForTest("民怨=無"));
        s.NoteFlagsForTest("家鄉饑荒");
        Assert.True(s.HoldsForTest("民怨=無")); // 平了之後一年內不再算

        var p = Adult(5);
        p.FrozenWorld = true;
        p.ApplyForTest("瘟疫爆發");
        Assert.True(p.HoldsForTest("民怨=此地"));
        var (life, world) = LifeSave.Export(p);
        var loaded = LifeSave.Import(life, world);
        loaded.FrozenWorld = true;
        loaded.ApplyForTest("鎮壓");
        Assert.True(loaded.HoldsForTest("民怨=無"));
        var (life2, world2) = LifeSave.Export(loaded);
        var again = LifeSave.Import(life2, world2);
        again.FrozenWorld = true;
        Assert.True(again.HoldsForTest("民怨=無")); // 存檔記得已經平了
    }
}
