using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 匠-1～匠-6：行當、名號、打造（材料＋手藝）、附魔、傳說武具寫回世界與傳承。</summary>
public sealed class CraftTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·匠", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void EveryProductAndMaterialIsAnItemOfTheRightRarity()
    {
        var glossary = LifeCatalog.Default.Glossary;
        foreach (var (kind, items) in Craft.Products)
        {
            Assert.Equal(Gear.Rarities.Count, items.Length);
            for (var i = 0; i < items.Length; i++)
            {
                Assert.True(glossary.TryGetValue(("道具", items[i]), out var g), items[i]);
                Assert.Equal(Gear.Rarities[i], g!.Rarity);
                Assert.Equal(kind == "藥水" ? "消耗" : kind, g.Slot);
            }
        }
        foreach (var (item, rarity) in Craft.Materials)
            Assert.Equal(rarity, glossary[("道具", item)].Rarity);
        Assert.True(glossary.ContainsKey(("稱號", Craft.Divine)));
        // 匠-2：名號照作品。
        Assert.Equal("學徒", Craft.RankOf(0, false));
        Assert.Equal("大師", Craft.RankOf(Craft.Ranks[3].Works, false));
        Assert.Equal(4, Craft.Level(0, true));
    }

    [Fact]
    public void QualityFollowsSkillAndMaterial()
    {
        var s = Adult();
        Assert.True(s.HoldsForTest("匠人=無"));
        s.ApplyForTest("學藝:鐵匠");
        Assert.True(s.HoldsForTest("匠人=鐵匠"));
        Assert.True(s.HoldsForTest("匠人階級=0"));
        // 匠-1：鐵匠不打飾品。
        s.ApplyForTest("打造:飾品");
        Assert.DoesNotContain("銀戒指", s.Character.Items);
        // 匠-4：學徒最多普通。
        s.ApplyForTest("打造:武器");
        Assert.Contains("精鋼長劍", s.Character.Items);
        Assert.Equal(1, s.Character.Counters["作品"]);
        // 匠-4：大師＋星辰碎片＝神器（用掉碎片），是神匠，傳說武具有名字、寫回世界。
        s.ApplyForTest($"計數:作品+{Craft.Ranks[3].Works};道具:星辰碎片");
        Assert.True(s.HoldsForTest("匠人階級=3"));
        s.ApplyForTest("打造:護甲");
        Assert.Contains("星辰之鎧", s.Character.Items);
        Assert.DoesNotContain("星辰碎片", s.Character.Items);
        Assert.Contains(Craft.Divine, s.Character.Titles);
        Assert.Contains("神匠", s.Character.Deeds);
        Assert.Contains("傳說之作", s.Character.Deeds);
        var name = s.Character.Relics["星辰之鎧"];
        var decree = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Relic);
        Assert.Equal(DemoRelics.Key("星辰之鎧", name), decree.Policy);
        Assert.Empty(DemoRelics.Free(s.World.Decrees)); // 還在打造的人手上
        // 匠-1、匠-5：存檔帶著行當、附魔與傳說武具。
        s.Character.Enchants["精鋼長劍"] = "察覺";
        var (life, world) = LifeSave.Export(s);
        var loaded = LifeSave.Import(life, world);
        Assert.True(loaded.HoldsForTest("匠人=鐵匠"));
        Assert.Equal(name, loaded.Character.Relics["星辰之鎧"]);
        Assert.Equal("察覺", loaded.Character.Enchants["精鋼長劍"]);
        Assert.Contains(s.CraftLines(), l => l.Contains(name, StringComparison.Ordinal));
    }

    [Fact]
    public void EnchantmentsAddASkillWhileWorn()
    {
        var s = Adult();
        s.ApplyForTest("道具:精鋼長劍");
        var before = s.Character.GearBonus("察覺", LifeCatalog.Default);
        s.Character.Enchants["精鋼長劍"] = "察覺";
        Assert.Equal(before + Craft.TempEnchantBonus, s.Character.GearBonus("察覺", LifeCatalog.Default));
    }

    [Fact]
    public void RelicsStayInTheWorldAndPassToHeirs()
    {
        var s = Adult();
        s.ApplyForTest($"學藝:金匠;計數:作品+{Craft.Ranks[3].Works};道具:龍之素材;打造:飾品");
        var item = Assert.Single(s.Character.Relics).Key;
        var name = s.Character.Relics[item];
        // 匠-5：持有的人死了，武具留在世上；繼承人接續時拿回來。
        var heir = new ChildInfo { Name = "繼承人·匠", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 2) * 365 };
        s.Character.Children.Add(heir);
        s.ApplyForTest("死亡:測試");
        Assert.Contains(DemoRelics.Free(s.World.Decrees), r => r.Name == name && r.Item == item);
        var h = LifeSession.ContinueAs(s, heir);
        Assert.Contains(item, h.Character.Items);
        Assert.Equal(name, h.Character.Relics[item]);
        Assert.Empty(DemoRelics.Free(h.World.Decrees));
        Assert.True(h.HoldsForTest("傳說武具=無"));
        // 匠-5：繼承人也死了、沒人接續——留在世上，後來的人找得到。
        h.ApplyForTest("死亡:測試");
        Assert.Single(DemoRelics.Free(h.World.Decrees));
    }
}
