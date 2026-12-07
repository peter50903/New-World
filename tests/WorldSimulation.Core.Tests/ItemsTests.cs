using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 物-1～物-5：裝備欄位、詛咒、世界道具。</summary>
public sealed class ItemsTests
{
    private const string Extra = "類別,名稱,說明,加成,消耗,欄位,稀有度,詛咒,世界\n"
        + "道具,測試詛咒劍,一把詛咒的劍。,運動+30;魅力-10,,武器,稀有,是,\n"
        + "道具,測試力量神器,世界道具。,,,工具,神器,,力量\n"
        + "專長,測試真神,不老不死。,不老不死+1,,,,,\n";

    [Fact]
    public void SlotsCursesAndWorldItemsWork()
    {
        var catalog = LifeCatalog.LoadWithExtra(Array.Empty<(string, string)>(), Array.Empty<(string, string)>(), new[] { ("g.csv", Extra) });
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options, catalog);
        var c = s.Character;

        // 物-1：武器一格，比較好的才換上；換下來的留在背包。
        s.ApplyForTest("道具:精鋼長劍");
        Assert.Contains("精鋼長劍", c.Equipped);
        s.ApplyForTest("道具:＋1 長劍");
        Assert.Contains("＋1 長劍", c.Equipped);
        Assert.DoesNotContain("精鋼長劍", c.Equipped);
        Assert.Contains("精鋼長劍", c.Items);

        // 物-1：飾品兩格，第三件放背包；背包裡的不算加成。
        s.ApplyForTest("道具:精靈斗篷;道具:古代護符;道具:女巫的護身符");
        Assert.Equal(2, c.Equipped.Count(n => catalog.Glossary[("道具", n)].Slot == "飾品"));
        Assert.Contains("精靈斗篷", c.Equipped);

        // 物-3：詛咒裝備一穿上就脫不下來，新的武器換不上去，解咒後背包裡最好的補上。
        s.ApplyForTest("道具:測試詛咒劍");
        Assert.Contains("測試詛咒劍", c.Equipped);
        s.ApplyForTest("失去道具:測試詛咒劍");
        Assert.Contains("測試詛咒劍", c.Equipped);
        s.ApplyForTest("道具:符文戰斧");
        Assert.DoesNotContain("符文戰斧", c.Equipped);
        s.ApplyForTest("解咒:測試詛咒劍");
        Assert.DoesNotContain("測試詛咒劍", c.Items);
        Assert.Contains("符文戰斧", c.Equipped);
        Assert.Contains("〔稀有・武器・詛咒〕", catalog.Describe("道具", "測試詛咒劍"), StringComparison.Ordinal);

        // 物-4：世界道具讓一項屬性真的無限。
        Assert.False(s.HoldsForTest("力量>=500"));
        s.ApplyForTest("道具:測試力量神器");
        Assert.True(c.Infinite(Ability.Strength, catalog));
        Assert.True(s.HoldsForTest("力量>=500"));
        Assert.Contains("世界道具", catalog.Describe("道具", "測試力量神器"), StringComparison.Ordinal);
    }

    [Fact]
    public void TrueGodIsAgelessAndDeathless()
    {
        // 物-4：真神不老不死；事件的死亡結局無效，只有昇神能結束這一生。
        var catalog = LifeCatalog.LoadWithExtra(Array.Empty<(string, string)>(), Array.Empty<(string, string)>(), new[] { ("g.csv", Extra) });
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options, catalog);
        Assert.False(s.Immortal);
        s.ApplyForTest("專長:測試真神");
        Assert.True(s.Immortal);
        Assert.Contains("不老不死", catalog.Describe("專長", "測試真神"), StringComparison.Ordinal);
        s.ApplyForTest("健康-9999;死亡:測試");
        Assert.True(s.Character.Alive);
        Assert.Equal(1, s.Character.Health);
        s.ApplyForTest("昇神");
        Assert.False(s.Character.Alive);
        Assert.Equal("登上神座，成為真神", s.Character.CauseOfDeath);
    }

    [Fact]
    public void RaceLandsAreConditionsAndDestinations()
    {
        // 物-4：`領地=種族`＝目前所在地是哪一族的地方；`遷居:矮人`＝搬到最近的矮人聚落。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var here = DemoRaces.Name(s.World.RaceOf(s.Here));
        Assert.True(s.HoldsForTest("領地=" + here));
        Assert.Equal(new LifeEffect("遷居", "矮人", 0), LifeEffect.Parse("遷居:矮人", "測試"));
        Assert.Equal(new LifeEffect("昇神", "", 0), LifeEffect.Parse("昇神", "測試"));
        Assert.Null(Places.Destination(s.World, s.Here, s.Here, "人類", here, _ => 0));
        foreach (var race in RaceProfile.Names.Where(r => r != here))
            if (Places.Destination(s.World, s.Here, s.Here, "人類", race, _ => 0) is { } to)
                Assert.Equal(race, DemoRaces.Name(s.World.RaceOf(to)));
    }

    [Fact]
    public void ChanceConditionIsSometimesTrue()
    {
        // 參-12：機率=50 有時成立、有時不成立；寫錯就擋下。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var results = Enumerable.Range(0, 200).Select(_ => s.HoldsForTest("機率=50")).ToList();
        Assert.Contains(true, results);
        Assert.Contains(false, results);
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("機率=0", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("機率>=5", "測試"));
    }

    [Fact]
    public void BadItemColumnsAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(Array.Empty<(string, string)>(), Array.Empty<(string, string)>(),
            new[] { ("g.csv", "類別,名稱,說明,加成,消耗,欄位,稀有度,詛咒,世界\n道具,壞道具,說明。,,,腰帶,普通,,\n") }));
        Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(Array.Empty<(string, string)>(), Array.Empty<(string, string)>(),
            new[] { ("g.csv", "類別,名稱,說明,加成,消耗,欄位,稀有度,詛咒,世界\n道具,壞道具,說明。,,,武器,史詩,,\n") }));
    }
}
