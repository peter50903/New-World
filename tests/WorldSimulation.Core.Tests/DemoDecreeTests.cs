using System.Text.Json;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 權-7、權-8：玩家的詔令寫回歷史引擎。</summary>
public sealed class DemoDecreeTests
{
    private static (DemoWorldSites Sites, int A, int B) Setup()
    {
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(1UL, null, DemoMapSize.Medium), DemoWeeklyTempConfig.LivingForagingSample);
        var alive = world.Sites.Settlements.Where(s => !s.IsRuin).OrderBy(s => s.Id).ToList();
        return (world.Sites, alive[0].Id, alive[1].Id);
    }

    private static DemoRealms.Fold Kingdom(int a, int b)
    {
        var fold = new DemoRealms.Fold();
        fold.Apply(new DemoSettlementEvent(-200, TimeSpan.Zero, b, "", DemoSettlementEventKind.VassalJoined, a, ""));
        return fold;
    }

    private static IReadOnlyList<DemoSettlementEvent> Week(DemoRealms.Fold fold, DemoWorldSites sites, int a, int b, int week, params DemoDecree[] decrees)
    {
        var ctx = new DemoRealmContext(sites, id => id == a || id == b ? 100 : 0, _ => 1, _ => null,
            id => id == a ? DemoSettlementTier.City : DemoSettlementTier.Village, _ => false) { Decrees = decrees };
        var events = DemoRealms.Advance(week, TimeSpan.FromDays(week * 7), fold, ctx, new Dictionary<int, int>(), RngRegistry.Create(5), false, week * 100 + 50, conquestEra: true);
        foreach (var e in events)
            fold.Apply(e);
        return events;
    }

    [Fact]
    public void IndependenceDecreeFreesThePlayersSettlement()
    {
        var (sites, a, b) = Setup();
        var fold = Kingdom(a, b);
        // 別週的詔令不套用。
        Assert.DoesNotContain(Week(fold, sites, a, b, 10, new DemoDecree(11, DemoDecreeKind.Independence, b, "玩家自立")), e => e.Kind == DemoSettlementEventKind.Independence);
        var events = Week(fold, sites, a, b, 11, new DemoDecree(11, DemoDecreeKind.Independence, b, "玩家自立"));
        var free = Assert.Single(events, e => e.Kind == DemoSettlementEventKind.Independence);
        Assert.Equal((b, (long)a), (free.SettlementId, free.Count));
        Assert.Contains("玩家自立", free.Cause, StringComparison.Ordinal);
        Assert.False(fold.Liege.ContainsKey(b));
        // 已經獨立的再下詔不記。
        Assert.Empty(Week(fold, sites, a, b, 12, new DemoDecree(12, DemoDecreeKind.Independence, b, "再一次")));
    }

    [Fact]
    public void UsurpDecreeTakesTheThroneWithoutMovingIt()
    {
        var (sites, a, b) = Setup();
        var fold = Kingdom(a, b);
        // 玩家在臣屬 b 下詔篡位：記在王座所在的 a，國家與隸屬不變。
        var events = Week(fold, sites, a, b, 20, new DemoDecree(20, DemoDecreeKind.Usurp, b, "玩家奪得了王位"));
        var usurped = Assert.Single(events, e => e.Kind == DemoSettlementEventKind.Usurped);
        Assert.Equal((a, (long)a), (usurped.SettlementId, usurped.Count));
        Assert.Equal(a, fold.Seat(a));
        Assert.Equal(a, fold.Liege[b]);
        Assert.Equal(20, fold.ReignWeek(a));
    }

    [Fact]
    public void DecreesAreSavedAndOnlyChangeSavesThatHaveThem()
    {
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(3UL, null, DemoMapSize.Small), DemoWeeklyTempConfig.LivingForagingSample);
        for (var i = 0; i < 14; i++)
            world.AdvanceOneDay();
        var plain = world.ExportTempSave();
        Assert.DoesNotContain("\"Decrees\"", plain, StringComparison.Ordinal);
        var target = world.Sites.Settlements.First(s => !s.IsRuin).Id;
        var decree = world.IssueDecree(DemoDecreeKind.Independence, target, "玩家自立");
        Assert.Equal(world.CommittedWeeks + 1, decree.Week);
        var saved = world.ExportTempSave();
        Assert.Contains("\"Decrees\"", saved, StringComparison.Ordinal);
        var loaded = DemoObserverWorld.ImportTempSave(saved);
        Assert.Equal(world.Decrees, loaded.Decrees);
        Assert.Equal(saved, loaded.ExportTempSave());
        for (var i = 0; i < 7; i++)
        {
            world.AdvanceOneDay();
            loaded.AdvanceOneDay();
        }
        Assert.Equal(world.ExportTempSave(), loaded.ExportTempSave());
        Assert.True(DemoObserverWorld.VerifyTempSaveByReplay(world.ExportTempSave()).Ok);
        Assert.Throws<ArgumentOutOfRangeException>(() => world.IssueDecree((DemoDecreeKind)99, target, "x"));
    }

    [Fact]
    public void PlayerCrownedThenPassesByLaw()
    {
        // 權-8：即位——原本的領袖讓位，玩家成為具名領袖；辭世——照繼承法另立一位，存檔重播照樣一致。
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(3UL, null, DemoMapSize.Small), DemoWeeklyTempConfig.LivingForagingSample);
        for (var i = 0; i < 14; i++)
            world.AdvanceOneDay();
        var (site, old) = world.Sites.Settlements.Where(s => !s.IsRuin)
            .Select(s => (s.Id, Leader: world.RepresentativesOf(s.Id).FirstOrDefault(r => r.Role == DemoRepresentativeRole.Leader)))
            .First(x => x.Leader is not null);
        world.IssueDecree(DemoDecreeKind.Crown, site, "玩家即位", "測試·玩家", old!.Sex, old.BirthYear);
        for (var i = 0; i < 7; i++)
            world.AdvanceOneDay();
        var leader = Assert.Single(world.RepresentativesOf(site), r => r.Role == DemoRepresentativeRole.Leader);
        Assert.Equal("測試·玩家", leader.Name);
        Assert.Contains(world.WeekReports()[^1].RepresentativeExits, x => x.Id == old.Id && x.Reason.Contains("讓位給測試·玩家", StringComparison.Ordinal));
        Assert.True(DemoDecree.PlayerAt(world.Decrees, world.CommittedWeeks)(leader));

        world.IssueDecree(DemoDecreeKind.Passing, site, "玩家辭世", "測試·玩家", old.Sex, old.BirthYear);
        for (var i = 0; i < 7; i++)
            world.AdvanceOneDay();
        Assert.Contains(world.WeekReports()[^1].RepresentativeExits, x => x.Id == leader.Id && x.Reason.StartsWith("辭世", StringComparison.Ordinal));
        Assert.DoesNotContain(world.RepresentativesOf(site), r => r.Name == "測試·玩家");
        Assert.False(DemoDecree.PlayerAt(world.Decrees, world.CommittedWeeks + 1)(leader));
        Assert.True(DemoObserverWorld.VerifyTempSaveByReplay(world.ExportTempSave()).Ok);
        Assert.Throws<ArgumentException>(() => world.IssueDecree(DemoDecreeKind.Crown, site, "沒名字"));
    }

    [Fact]
    public void FoundingDecreeSendsAPartyThatBuildsANewSettlement()
    {
        // 權-7：開拓詔令——不缺糧也派一隊人照開拓隊的規則去附近的空地，抵達後建立新聚落；存檔重播照樣一致。
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(3UL, null, DemoMapSize.Small), DemoWeeklyTempConfig.LivingForagingSample);
        for (var i = 0; i < 70; i++)
            world.AdvanceOneDay();
        var from = world.Sites.Settlements.Where(s => !s.IsRuin).OrderByDescending(s => world.RepresentativesOf(s.Id).Count).ThenBy(s => s.Id).First().Id;
        var before = world.Sites.Settlements.Count;
        var decree = world.IssueDecree(DemoDecreeKind.Found, from, "玩家帶著追隨者出走", "測試·玩家");
        for (var i = 0; i < 7; i++)
            world.AdvanceOneDay();
        var (departed, founded) = world.FoundingOutcome(decree);
        Assert.True(departed);
        Assert.Contains(world.WeekReports()[^1].Events, e => e.Kind == DemoSettlementEventKind.Emigration && e.Cause.Contains("玩家帶著追隨者出走", StringComparison.Ordinal));
        for (var week = 0; week < 30 && founded is null; week++)
        {
            for (var i = 0; i < 7; i++)
                world.AdvanceOneDay();
            founded = world.FoundingOutcome(decree).Founded;
        }
        Assert.NotNull(founded);
        Assert.True(world.Sites.Settlements.Count > before);
        Assert.True(DemoObserverWorld.VerifyTempSaveByReplay(world.ExportTempSave()).Ok);
    }

    [Fact]
    public void WarAndPeaceDecrees()
    {
        // 權-14：玩家宣戰——向最近的鄰國出兵；求和——攻方收兵白和平。
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(1UL, null, DemoMapSize.Medium), DemoWeeklyTempConfig.LivingForagingSample);
        var alive = world.Sites.Settlements.Where(s => !s.IsRuin).ToList();
        var (a, b) = alive.SelectMany(x => alive.Where(y => y.Id > x.Id).Select(y => (x, y)))
            .OrderBy(p => DemoHexWorld.Distance(new DemoCellRef(p.x.Column, p.x.Row), new DemoCellRef(p.y.Column, p.y.Row))).ThenBy(p => p.x.Id).First();
        var fold = new DemoRealms.Fold();
        var declared = Week(fold, world.Sites, a.Id, b.Id, 30, new DemoDecree(30, DemoDecreeKind.War, a.Id, "玩家下令出兵"));
        var war = Assert.Single(declared, e => e.Kind == DemoSettlementEventKind.WarDeclared && e.SettlementId == a.Id);
        Assert.Contains("玩家下令出兵", war.Cause, StringComparison.Ordinal);
        Assert.Contains(fold.Wars.Values, w => w.AttackerId == a.Id);
        var ended = Week(fold, world.Sites, a.Id, b.Id, 31, new DemoDecree(31, DemoDecreeKind.Peace, a.Id, "玩家遣使求和"));
        Assert.Contains(ended, e => e.Kind == DemoSettlementEventKind.WarEnded && e.Cause.Contains("白和平", StringComparison.Ordinal));
        Assert.DoesNotContain(fold.Wars.Values, w => w.AttackerId == a.Id);
        // 照 CK3：戰況好時勝利議和——攻方拿下戰爭目標。
        Week(fold, world.Sites, a.Id, b.Id, 40, new DemoDecree(40, DemoDecreeKind.War, a.Id, "再戰"));
        var won = Week(fold, world.Sites, a.Id, b.Id, 41, new DemoDecree(41, DemoDecreeKind.Peace, a.Id, "逼和", Policy: DemoDecree.Victory));
        Assert.Contains(won, e => e.Kind == DemoSettlementEventKind.Conquered && e.SettlementId == b.Id && e.Count == a.Id);
        Assert.Equal(a.Id, fold.Liege[b.Id]);
    }

    [Fact]
    public void FavorDecreesChangeLoyalty()
    {
        var log = new[]
        {
            new DemoDecree(10, DemoDecreeKind.Promote, 5, "提拔", Policy: "1"),
            new DemoDecree(10, DemoDecreeKind.Depose, 6, "廢黜", Policy: "1"),
            new DemoDecree(10, DemoDecreeKind.Amnesty, 1, "大赦"),
        };
        Assert.Contains(DemoDecree.Favor(log, 5, 1, 20), f => f.Text == "受國王提拔" && f.Value > 0);
        Assert.Contains(DemoDecree.Favor(log, 6, 1, 20), f => f.Text == "領主遭廢黜" && f.Value < 0);
        Assert.Contains(DemoDecree.Favor(log, 7, 1, 20), f => f.Text == "國王任意廢黜貴族");
        Assert.Contains(DemoDecree.Favor(log, 7, 1, 20), f => f.Text == "大赦天下");
        Assert.Empty(DemoDecree.Favor(log, 7, 1, 10 + DemoDecree.TempShortWeeks));
        Assert.Empty(DemoDecree.Favor(log, 7, 2, 20));
        Assert.Empty(DemoDecree.Favor(log, 5, 1, 9));
    }

    [Fact]
    public void DeposedLeaderIsReplacedByLaw()
    {
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(3UL, null, DemoMapSize.Small), DemoWeeklyTempConfig.LivingForagingSample);
        for (var i = 0; i < 14; i++)
            world.AdvanceOneDay();
        var (site, old) = world.Sites.Settlements.Where(s => !s.IsRuin)
            .Select(s => (s.Id, Leader: world.RepresentativesOf(s.Id).FirstOrDefault(r => r.Role == DemoRepresentativeRole.Leader)))
            .First(x => x.Leader is not null);
        world.IssueDecree(DemoDecreeKind.Depose, site, "國王廢黜領主", "測試·國王");
        for (var i = 0; i < 7; i++)
            world.AdvanceOneDay();
        Assert.Contains(world.WeekReports()[^1].RepresentativeExits, x => x.Id == old!.Id && x.Reason == "遭測試·國王廢黜");
        Assert.True(DemoObserverWorld.VerifyTempSaveByReplay(world.ExportTempSave()).Ok);
    }
}
