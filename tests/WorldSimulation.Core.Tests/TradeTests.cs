using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 商-1～商-8：商會、跑商、投資、放貸、囤糧、分號、債務。</summary>
public sealed class TradeTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·商", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void PricesFollowTheWorld()
    {
        // 商-2：饑荒的糧、打仗的兵器、瘟疫的藥草貴；港口的香料便宜、內陸城鎮的貴。
        var calm = new Trade.Market(false, false, false, false, 0, false);
        Assert.Equal(70, Trade.Percent("糧食", calm));
        Assert.Equal(300, Trade.Percent("糧食", calm with { Famine = true }));
        Assert.Equal(250, Trade.Percent("兵器", calm with { War = true }));
        Assert.Equal(300, Trade.Percent("藥草", calm with { Plague = 2 }));
        Assert.Equal(60, Trade.Percent("香料", calm with { Port = true, Town = true }));
        Assert.Equal(200, Trade.Percent("香料", calm with { Town = true }));
        Assert.Equal("好", Trade.Mood(300));
        Assert.Equal("差", Trade.Mood(60));
        Assert.Equal(Trade.Goods["糧食"] * 3, Trade.Price("糧食", calm with { Famine = true }));
        Assert.Equal("布朗家商號", Trade.HouseOf("艾莉絲·布朗"));
        Assert.Equal("學徒", Trade.RankOf(0, false));
        Assert.Equal("代理人", Trade.RankOf(Trade.Ranks[2].Fame, false));
        Assert.Equal(4, Trade.Level(0, true));
        Assert.Equal("大師", Trade.RankOf(Trade.Ranks[3].Fame, false));
    }

    [Fact]
    public void JoiningRisingAndFoundingAHouse()
    {
        var s = Adult();
        Assert.True(s.HoldsForTest("商會=無"));
        Assert.True(s.HoldsForTest("商會階級<0"));
        s.ApplyForTest("加入商會");
        Assert.True(s.HoldsForTest("商會=任何"));
        Assert.True(s.HoldsForTest("商會階級=0"));
        s.ApplyForTest($"計數:商譽+{Trade.Ranks[1].Fame}");
        Assert.True(s.HoldsForTest("商會階級=1"));
        Assert.Contains(s.TradeLines(), l => l.Contains("書記", StringComparison.Ordinal));
        // 商-1：存檔帶著商會。
        var (life, world) = LifeSave.Export(s);
        Assert.True(LifeSave.Import(life, world).HoldsForTest("商會階級=1"));
        s.ApplyForTest("創立商會");
        Assert.True(s.HoldsForTest("商會階級=4"));
        Assert.Contains("商會會長", s.Character.Deeds);
        s.ApplyForTest("離開商會");
        Assert.True(s.HoldsForTest("商會=無"));
    }

    [Fact]
    public void BuyingRunningAndSelling()
    {
        var s = Adult();
        s.Character.Gold = 1000;
        s.ApplyForTest("進貨:布匹");
        Assert.True(s.HoldsForTest("貨物=布匹"));
        Assert.True(s.HoldsForTest("貨物=任何"));
        Assert.Equal(Trade.TempLoadUnits, s.Character.CargoUnits);
        Assert.True(s.Character.Gold < 1000);
        // 商-2：一次只帶一種貨。
        s.ApplyForTest("進貨:香料");
        Assert.True(s.HoldsForTest("貨物=布匹"));
        var (life, world) = LifeSave.Export(s);
        Assert.True(LifeSave.Import(life, world).HoldsForTest("貨物=布匹"));
        var before = s.Character.Gold;
        s.ApplyForTest("跑商");
        Assert.True(s.HoldsForTest("貨物=無"));
        Assert.True(s.Character.Gold > before);
        s.ApplyForTest("進貨:糧食;失去貨物");
        Assert.True(s.HoldsForTest("貨物=無"));
    }

    [Fact]
    public void StakesLoansAndDebts()
    {
        var s = Adult();
        s.Character.Gold = 1000;
        // 商-3：入股、撤資。
        s.ApplyForTest("投資:商隊");
        Assert.Single(s.Character.Stakes);
        Assert.Equal(1000 - Trade.TempStake, s.Character.Gold);
        s.ApplyForTest("撤資");
        Assert.Empty(s.Character.Stakes);
        Assert.Equal(1000, s.Character.Gold);
        // 商-4：借給國王＝寫回世界的軍費詔令。
        s.ApplyForTest("放貸:國王");
        if (s.Character.Loans.Count == 1)
        {
            var decree = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.WarChest);
            Assert.Equal(s.World.Realms().Seat(Places.RealmOf(s.World, s.Here)), decree.SettlementId);
            Assert.Contains(s.TradeLines(), l => l.StartsWith("放貸：", StringComparison.Ordinal));
            var (life, world) = LifeSave.Export(s);
            Assert.Single(LifeSave.Import(life, world).Character.Loans);
        }
        // 商-7：借債、利息、還債。
        s.ApplyForTest("借債");
        Assert.Equal(Trade.TempOwe, s.Character.Counters["債務"]);
        s.TradeTickForTest();
        Assert.Equal(Trade.TempOwe + Trade.TempOwe * Trade.TempInterestPercent / 100, s.Character.Counters["債務"]);
        s.ApplyForTest("還債");
        Assert.Equal(0, s.Character.Counters["債務"]);
        s.ApplyForTest("借債;標記:破產;免債");
        Assert.False(s.Character.Counters.ContainsKey("債務"));
        Assert.False(s.HoldsForTest("標記:破產"));
        // 商-7：抄家只留一成。
        s.Character.Gold = 1000;
        s.ApplyForTest("投資:商隊;抄家");
        Assert.Empty(s.Character.Stakes);
        Assert.Equal(90, s.Character.Gold);
    }

    [Fact]
    public void BranchesAndHoardingWriteBackToTheWorld()
    {
        // 商-6：會長開分號＝寫回世界的商路詔令；商-5：囤糧＝那個聚落下一週鬧饑荒。
        var tried = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 8 })
        {
            var s = Adult(start);
            s.Character.Gold = 1000;
            s.ApplyForTest("開分號");
            Assert.Empty(s.Character.Branches); // 不是會長
            s.ApplyForTest("創立商會;開分號");
            var post = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.TradePost);
            Assert.Equal(post.SettlementId, Assert.Single(s.Character.Branches));
            var home = s.Here;
            s.ApplyForTest("囤糧");
            Assert.True(s.HoldsForTest("貨物=糧食"));
            Assert.True(s.HoldsForTest("行情=好"));
            var hoard = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Hoard);
            for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < hoard.Week; i++)
                s.Choose(0);
            var hits = s.World.SettlementEvents().Where(e => e.Kind == DemoSettlementEventKind.Hoarding && e.SettlementId == home).ToList();
            tried.Add($"人生 {start}：週 {s.World.CommittedWeeks}／{hoard.Week}、結束 {s.Ended}、饑荒 {hits.Count}");
            if (hits.Count == 0)
                continue; // 那一週別的天災、怪物先到
            Assert.Equal(hoard.Week, hits[0].Week);
            Assert.True(hits[0].Count >= 1);
            Assert.Contains(s.World.SettlementEvents(), e => e.Kind == DemoSettlementEventKind.TradePostOpened && e.SettlementId == post.SettlementId);
            return;
        }
        Assert.Fail(string.Join("；", tried));
    }
}
