using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 市-1～市-8：市集（買賣、老師、雇人、治療、解咒）與每段收支。</summary>
public sealed class MarketTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·市", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    /// <summary>搬到某個規模的聚落（找不到就回傳 false）。</summary>
    private static bool LiveIn(LifeSession s, DemoSettlementTier tier)
    {
        var place = s.World.Sites.Settlements.FirstOrDefault(x => s.World.ChronicleOf(x.Id).Tier == tier);
        if (place is null)
            return false;
        s.Character.Residence = place.Id;
        return true;
    }

    private static int Rank(LifeSession s, string item)
        => Gear.Rarities.ToList().IndexOf(LifeCatalog.Default.Glossary[("道具", item)].Rarity);

    [Fact]
    public void GoodsFollowTheSizeOfThePlace()
    {
        // 市-2：村莊只有普通的貨，越大的地方貨越多、越稀有；傳說、神器、世界道具、詛咒道具從來不賣。
        var s = Adult();
        var max = new Dictionary<DemoSettlementTier, int>();
        foreach (var (tier, top) in new[] { (DemoSettlementTier.Village, 0), (DemoSettlementTier.Town, 1), (DemoSettlementTier.City, 2), (DemoSettlementTier.Capital, 3) })
        {
            if (!LiveIn(s, tier))
                continue;
            var goods = s.MarketOffers().Where(o => o.Kind == "買").ToList();
            Assert.NotEmpty(goods);
            Assert.All(goods, o => Assert.InRange(Rank(s, o.Name), 0, top));
            max[tier] = goods.Count;
            Assert.Equal(goods.Select(o => o.Name), s.MarketOffers().Where(o => o.Kind == "買").Select(o => o.Name)); // 同一年同一地方擺的貨一樣
        }
        Assert.Contains(DemoSettlementTier.Village, max.Keys);
        if (max.TryGetValue(DemoSettlementTier.Town, out var town))
            Assert.True(town > max[DemoSettlementTier.Village] - 1);
        var catalog = LifeCatalog.Default;
        Assert.All(catalog.Glossary.Values.Where(g => g.Market), g => Assert.True(Gear.Rarities.ToList().IndexOf(g.Rarity) <= 3 && g.World.Length == 0 && !g.Cursed));
    }

    [Fact]
    public void OneVisitEachPeriod()
    {
        // 市-1：成年才能逛；逛過之後這一段可以一直回來，過了一段才能再逛。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var child = LifeSession.Start(NewLifeStarter.Start(options), options);
        Assert.False(child.CanShop);
        Assert.Equal("成年之後才能自己上市集。", child.MarketClosedReason);
        var s = Adult();
        Assert.True(s.OpenMarket());
        Assert.True(s.MarketOpen);
        Assert.False(s.OpenMarket());
        Assert.Equal("", s.MarketClosedReason);
        s.CloseMarket();
        Assert.Equal("這一段已經逛過市集了，下一段再來。", s.MarketClosedReason);
        var age = s.Age;
        for (var i = 0; i < 200 && !s.Ended && s.Age == age; i++)
            s.Choose(0);
        if (!s.Ended)
            Assert.True(s.CanShop);
    }

    [Fact]
    public void BuyingSellingAndPrices()
    {
        // 市-2：買要付錢、錢不夠買不了；賣出拿回一半；市-3：時局強烈時漲價。
        var s = Adult();
        Assert.True(LiveIn(s, DemoSettlementTier.Village));
        s.OpenMarket();
        s.Character.Gold = 0;
        var offers = s.MarketOffers();
        var buy = offers.ToList().FindIndex(o => o.Kind == "買");
        Assert.Contains("錢不夠", s.MarketDeal(buy)[0]);
        s.Character.Gold = 1000;
        var item = offers[buy];
        var before = s.Character.Items.Count(i => i == item.Name);
        s.MarketDeal(buy);
        Assert.Equal(1000 - item.Price, s.Character.Gold);
        Assert.Equal(before + 1, s.Character.Items.Count(i => i == item.Name));
        var sell = s.MarketOffers().ToList().FindIndex(o => o.Kind == "賣" && o.Name == item.Name);
        Assert.True(sell >= 0);
        var gold = s.Character.Gold;
        s.MarketDeal(sell);
        Assert.Equal(gold + s.ItemPrice(item.Name)!.Value * LifeSession.TempSellPercent / 100, s.Character.Gold);
        Assert.Equal(LifeSession.TempRarityPrices[0], s.ItemPrice("精鋼長劍"));
        Assert.Equal(LifeSession.TempRarityPrices[0] * LifeSession.TempConsumablePercent / 100, s.ItemPrice("治療藥水"));
        Assert.Null(s.ItemPrice("初王之冠")); // 世界道具不賣
    }

    [Fact]
    public void TeachersHealersAndPriests()
    {
        // 市-4：處處有老師（城市以上才有名師）；市-6：醫者治傷、殘疾，法師治瘟疫，神官解除詛咒。
        var s = Adult();
        Assert.True(LiveIn(s, DemoSettlementTier.Village), "沒有村莊");
        s.OpenMarket();
        s.Character.Gold = 5000;
        var lesson = s.MarketOffers().ToList().FindIndex(o => o.Kind == "學" && !s.Character.Proficiencies.Contains(o.Name));
        Assert.True(lesson >= 0, "沒有老師");
        var skill = s.MarketOffers()[lesson].Name;
        s.MarketDeal(lesson);
        Assert.Contains(skill, s.Character.Proficiencies);
        s.Character.Health = 1;
        s.MarketDeal(s.MarketOffers().ToList().FindIndex(o => o.Name == "治傷"));
        Assert.Equal(s.MaxHealth, s.Character.Health);
        s.ApplyForTest("染疫");
        s.MarketDeal(s.MarketOffers().ToList().FindIndex(o => o.Name == "瘟疫"));
        Assert.DoesNotContain("染疫", s.Character.Flags);
        var cursed = LifeCatalog.Default.Glossary.Values.First(g => g.Category == "道具" && g.Cursed).Name;
        s.ApplyForTest($"道具:{cursed}");
        Assert.Contains(cursed, s.Character.Equipped);
        s.MarketDeal(s.MarketOffers().ToList().FindIndex(o => o.Kind == "解咒" && o.Name == cursed));
        Assert.DoesNotContain(cursed, s.Character.Items);
    }

    [Fact]
    public void HiredFollowersWantWages()
    {
        // 市-5：雇人先付訂金，之後每半年付工錢；付不出來人就走了。
        var s = Adult();
        s.OpenMarket();
        s.Character.Gold = 100;
        var hire = s.MarketOffers().ToList().FindIndex(o => o.Kind == "雇");
        var name = s.MarketOffers()[hire].Name;
        s.MarketDeal(hire);
        Assert.Contains(name, s.Character.Followers);
        Assert.True(s.Character.Hired.ContainsKey(name));
        s.Character.Gold = 0;
        var age = s.Age;
        for (var i = 0; i < 200 && !s.Ended && s.Character.Hired.Count > 0; i++)
        {
            s.Character.Gold = 0;
            s.Choose(0);
        }
        if (!s.Ended)
            Assert.DoesNotContain(name, s.Character.Followers);
        Assert.True(s.Age >= age);
    }
}
