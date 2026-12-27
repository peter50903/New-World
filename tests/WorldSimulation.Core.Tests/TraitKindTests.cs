using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 賦-7、賦-8（2026-12-27 遊玩反饋第 28 條）：數值型、天賦型、綜合型；特性——多遇、專長於、成長、規則。</summary>
public sealed class TraitKindTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·型", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.Character.Traits.Clear();
        h.Character.Feats.Clear();
        h.Character.Health = h.MaxHealth;
        return h;
    }

    [Fact]
    public void EveryTraitAndRaceGiftHasAKind()
    {
        Assert.Equal("天賦", TraitKinds.KindOf("特質", "動物緣"));
        Assert.Empty(LifeCatalog.Default.Glossary[("特質", "動物緣")].Bonuses); // 純天賦型：沒有數值
        Assert.Equal("數值", TraitKinds.KindOf("特質", "力氣大"));
        foreach (var gift in new[] { "矮人體魄", "精靈之眼", "不屈", "魔血威壓", "龍裔血統", "多才多藝" })
            Assert.Equal("綜合", TraitKinds.KindOf("專長", gift)); // 種族特長全是綜合型
        Assert.Contains("天賦型", LifeCatalog.Default.Describe("特質", "動物緣")!, StringComparison.Ordinal);
        Assert.Contains(LifeCatalog.Default.Events, e => e.Themes.Contains("礦"));
    }

    [Fact]
    public void GiftsChangeWhatYouMeetAndWhatYouAreGoodAt()
    {
        var s = Adult();
        var mine = LifeCatalog.Default.Events.First(e => e.Themes.Contains("礦") && !e.Themes.Contains("森林"));
        var plain = s.Relevance(mine);
        s.Character.Feats.Add("矮人體魄");
        Assert.Equal(plain * TraitKinds.TempThemeWeight, s.Relevance(mine)); // 多遇:礦
        var beast = LifeCatalog.Default.Events.First(e => e.Themes.Contains("動物"));
        Assert.False(s.AdeptAt(beast));
        s.Character.Traits.Add("動物緣");
        Assert.True(s.AdeptAt(beast)); // 專長於:動物
        // 成長:作品——平均快一半。
        var total = Enumerable.Range(0, 400).Sum(_ => s.GrownForTest("作品", 1));
        Assert.InRange(total, 520, 680);
        Assert.Equal(400, Enumerable.Range(0, 400).Sum(_ => s.GrownForTest("戰功", 1)));
    }

    [Fact]
    public void RulesBendTheRules()
    {
        var s = Adult();
        s.Character.Traits.Add("鐵打的身子"); // 規則:傷減半
        var before = s.Character.Health;
        s.HurtForTest(6, "你被推倒在地。");
        Assert.Equal(before - 3, s.Character.Health);
        var o = Adult();
        o.Character.Feats.Add("不屈"); // 規則:不倒
        o.HurtForTest(o.Character.Health + 5, "刀砍了下來。");
        Assert.True(o.Character.Alive);
        Assert.Equal(1, o.Character.Health);
        o.HurtForTest(5, "又是一刀。");
        Assert.False(o.Character.Alive); // 一年只有一次
    }
}
