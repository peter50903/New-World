using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 謀-1～謀-5：宮廷、有進度的陰謀、毒殺與傀儡寫回世界、被下毒。</summary>
public sealed class CourtTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·謀", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    private static string? LeaderName(LifeSession s, int settlementId)
        => s.World.RepresentativesOf(settlementId).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id).FirstOrDefault()?.Name;

    [Fact]
    public void CourtPostsAndSchemesAreKept()
    {
        var s = Adult();
        Assert.True(s.HoldsForTest("宮廷=無"));
        s.ApplyForTest("進宮:書記");
        Assert.True(s.HoldsForTest("宮廷=書記"));
        Assert.True(s.HoldsForTest("宮廷=任何"));
        s.ApplyForTest("密謀:毒殺領主");
        Assert.True(s.HoldsForTest("陰謀=毒殺領主"));
        Assert.True(s.HoldsForTest("陰謀=任何"));
        // 謀-2：一次一樁。
        s.ApplyForTest("密謀:挑撥叛變");
        Assert.True(s.HoldsForTest("陰謀=毒殺領主"));
        s.ApplyForTest("拉攏同謀;拉攏同謀");
        Assert.Equal(2, s.Character.Counters["同謀"]);
        var (life, world) = LifeSave.Export(s);
        var loaded = LifeSave.Import(life, world);
        Assert.True(loaded.HoldsForTest("陰謀=毒殺領主"));
        Assert.True(loaded.HoldsForTest("宮廷=書記"));
        Assert.Contains(s.CourtLines(), l => l.StartsWith("陰謀：", StringComparison.Ordinal));
        // 謀-2：每段不是往前推進，就是走漏。
        for (var i = 0; i < 40 && s.HoldsForTest("陰謀=毒殺領主") && !s.HoldsForTest("標記:陰謀就緒"); i++)
            s.CourtTickForTest();
        Assert.True(s.HoldsForTest("標記:陰謀就緒") || s.HoldsForTest("標記:陰謀敗露"));
        s.ApplyForTest("放棄陰謀");
        Assert.True(s.HoldsForTest("陰謀=無"));
    }

    [Fact]
    public void PoisoningALordAndRaisingAPuppetWriteBackToTheWorld()
    {
        // 謀-3：毒殺領主＝那位領主中毒身亡、照繼承法另立；扶植傀儡＝國君被迫讓位給你扶植的人。
        var tried = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 8 })
        {
            var s = Adult(start);
            var lord = LeaderName(s, s.Here);
            s.ApplyForTest("密謀:毒殺領主;動手");
            if (lord is null || !s.World.Decrees.Any(d => d.Kind == DemoDecreeKind.Poison))
            {
                tried.Add($"人生 {start}：沒有領主");
                continue;
            }
            Assert.Equal(1, s.Character.Counters["毒殺"]);
            var poison = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Poison);
            for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < poison.Week; i++)
                s.Choose(0);
            tried.Add($"人生 {start}：週 {s.World.CommittedWeeks}／{poison.Week}、領主 {lord} → {LeaderName(s, poison.SettlementId)}");
            if (s.Ended || s.World.CommittedWeeks < poison.Week)
                continue;
            Assert.NotEqual(lord, LeaderName(s, poison.SettlementId));
            if (s.RealmTop is not null)
                return;
            s.ApplyForTest("密謀:扶植傀儡;動手");
            var puppet = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Puppet);
            Assert.True(s.HoldsForTest("標記:幕後掌權"));
            for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < puppet.Week; i++)
                s.Choose(0);
            if (s.Ended || s.World.CommittedWeeks < puppet.Week)
                continue;
            Assert.Equal(puppet.Person, LeaderName(s, puppet.SettlementId));
            Assert.Contains("幕後之手", s.Character.Deeds);
            return;
        }
        Assert.Fail(string.Join("；", tried));
    }

    [Fact]
    public void PoisoningYourHeirAndBeingPoisoned()
    {
        var s = Adult();
        var heir = new ChildInfo { Name = "長子·謀", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 2) * 365 };
        s.Character.Children.Add(heir);
        s.ApplyForTest("密謀:毒殺繼承人");
        Assert.True(s.HoldsForTest("陰謀=毒殺繼承人"));
        s.ApplyForTest("動手");
        Assert.False(heir.Alive);
        Assert.True(s.HoldsForTest("陰謀=無"));
        // 謀-4：公爵每段都有機會被盯上；中毒扣健康，帶著解毒劑會自動喝下。
        s.Character.Rank = "公爵";
        for (var i = 0; i < 300 && !s.HoldsForTest("標記:有人要毒你"); i++)
            s.CourtTickForTest();
        Assert.True(s.HoldsForTest("標記:有人要毒你"));
        s.Character.Health = 100;
        s.ApplyForTest("中毒");
        Assert.Equal(100 - Court.TempPoisonHealth, s.Character.Health);
        Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("道具", "解毒劑")));
        Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("部屬", Court.Taster)));
    }
}
