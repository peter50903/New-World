using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 物-1～物-5：裝備欄位、詛咒、世界道具。</summary>
public sealed class ItemsTests
{
    private const string Extra = "類別,名稱,說明,加成,消耗,欄位,稀有度,詛咒,世界\n"
        + "道具,測試詛咒劍,一把詛咒的劍。,運動+30;魅力-10,,武器,稀有,是,\n"
        + "道具,測試力量神器,世界道具。,,,工具,神器,,力量\n";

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
    public void BadItemColumnsAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(Array.Empty<(string, string)>(), Array.Empty<(string, string)>(),
            new[] { ("g.csv", "類別,名稱,說明,加成,消耗,欄位,稀有度,詛咒,世界\n道具,壞道具,說明。,,,腰帶,普通,,\n") }));
        Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(Array.Empty<(string, string)>(), Array.Empty<(string, string)>(),
            new[] { ("g.csv", "類別,名稱,說明,加成,消耗,欄位,稀有度,詛咒,世界\n道具,壞道具,說明。,,,武器,史詩,,\n") }));
    }
}
