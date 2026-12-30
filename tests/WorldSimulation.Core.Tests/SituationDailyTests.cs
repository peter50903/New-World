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
        Assert.Contains(new DemoLoyaltyFactor("民怨沸騰", DemoDecree.TempUnrestLoyalty), DemoDecree.Favor(new[] { unrest }, 5, 1, 20));
        Assert.Empty(DemoDecree.Favor(new[] { unrest }, 6, 1, 20)); // 別的聚落不受影響
        Assert.Empty(DemoDecree.Favor(new[] { unrest }, 5, 1, 10 + DemoDecree.TempLongWeeks)); // 一年後就過去了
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

    [Fact]
    public void NightWatchAndRebuildingWriteBackForAYear()
    {
        // 局-6：守夜隊讓所在聚落一年內對魔物的守方戰力加 30；帶頭重建讓施工的工時多一倍。
        var s = Adult();
        var here = s.Here;
        var before = s.World.Defense(here).MonsterPercent;
        s.ApplyForTest("守夜");
        Assert.Contains(s.Character.Biography, b => b.Contains("守夜隊", StringComparison.Ordinal));
        Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Watch && d.SettlementId == here);
        Assert.Equal(before + DemoDecree.TempWatchPercent, s.World.Defense(here).MonsterPercent);
        s.ApplyForTest("重建");
        Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Rebuild && d.SettlementId == here);
        var issued = s.World.Decrees.Last().Week;
        Assert.True(DemoDecree.Active(s.World.Decrees, DemoDecreeKind.Rebuild, here, issued + DemoDecree.TempRebuildWeeks - 1, DemoDecree.TempRebuildWeeks));
        Assert.False(DemoDecree.Active(s.World.Decrees, DemoDecreeKind.Rebuild, here, issued + DemoDecree.TempRebuildWeeks, DemoDecree.TempRebuildWeeks)); // 一年後就過去了
        Assert.False(DemoDecree.Active(s.World.Decrees, DemoDecreeKind.Watch, here + 1, issued, DemoDecree.TempWatchWeeks)); // 別的聚落不受影響
        // 推進一年，世界照樣跑得動；守夜隊過期了，守方戰力回到原本的。
        for (var d = 0; d < 7 * (DemoDecree.TempWatchWeeks + 1); d++)
            s.World.AdvanceOneDay();
        Assert.False(DemoDecree.Active(s.World.Decrees, DemoDecreeKind.Watch, here, checked(s.World.CommittedWeeks + 1), DemoDecree.TempWatchWeeks));
    }

    [Fact]
    public void PoliticalDailyLifeIsOnlyForBystanders()
    {
        // 局-5：國政動盪的日常只給沒投身大事的人。
        var political = LifeCatalog.Default.Events.Where(e => e.Id.StartsWith("SK3_", StringComparison.Ordinal)).ToList();
        Assert.Equal(8, political.Select(e => e.Id.Split('·')[0]).Distinct().Count()); // 版本（·2、·3）算同一件事
        Assert.All(political, e => Assert.Contains(e.Conditions, c => c.Key == "大事線" && c.Value == "無"));
    }

    [Fact]
    public void WorldNewsKeepsItsSlotAheadOfSituationEvents()
    {
        // 局-2：家鄉鬧饑荒時，時局事件很多，但「世界=家鄉饑荒」的世界大事照樣先排進來。
        var news = 0;
        foreach (var start in new ulong[] { 3, 5, 7, 9, 11 })
        {
            var s = Adult(start);
            var queued = s.QueueWithFlagsForTest(2, "家鄉饑荒");
            if (queued.Any(e => e.Conditions.Any(c => c.Key == "世界")))
                news++;
            // 時局事件不會排在世界大事前面。
            var firstNews = queued.ToList().FindIndex(e => e.Conditions.Any(c => c.Key == "世界"));
            if (firstNews > 0)
                Assert.DoesNotContain(queued.Take(firstNews), e => e.Conditions.Any(c => c.Key is "時局" or "時局類"));
        }
        Assert.True(news >= 4, $"世界大事只排進了 {news}／5 次");
    }

    [Fact]
    public void MildSituationsDoNotTakeEveryPeriod()
    {
        // 局-2（2026-12-28）：國政動盪只有輕微一級（遠方、背景）——國政的日常不會每一段都佔優先名額。
        var periods = 0;
        var political = 0;
        foreach (var start in new ulong[] { 3, 5, 7 })
        {
            var s = Adult(start);
            for (var i = 0; i < 12; i++)
            {
                var queued = s.QueueWithFlagsForTest(2, "統治者更替");
                periods++;
                if (queued.Any(e => e.Conditions.Any(c => c is { Key: "時局類" } && c.Value.Contains("國政"))))
                    political++;
            }
        }
        Assert.True(political > 0, "國政動盪時一件國政的日常都沒有");
        Assert.True(political < periods * 7 / 10, $"國政的日常出現在 {political}／{periods} 段");
    }

    [Fact]
    public void ReliefWritesBackForAYear()
    {
        // 局-9：開倉賑糧讓所在聚落一年內採集與耕作的人手效率多 50 個百分點；別的聚落不受影響。
        var s = Adult();
        var here = s.Here;
        var week = checked(s.World.CommittedWeeks + 1);
        var before = s.World.YieldPercent(here, week);
        s.ApplyForTest("賑糧");
        Assert.Contains(s.Character.Biography, b => b.Contains("開倉賑糧", StringComparison.Ordinal));
        var relief = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Relief && d.SettlementId == here);
        Assert.Equal(before + DemoDecree.TempReliefYieldPercent, s.World.YieldPercent(here, relief.Week));
        Assert.True(DemoDecree.Active(s.World.Decrees, DemoDecreeKind.Relief, here, relief.Week + DemoDecree.TempReliefWeeks - 1, DemoDecree.TempReliefWeeks));
        Assert.False(DemoDecree.Active(s.World.Decrees, DemoDecreeKind.Relief, here, relief.Week + DemoDecree.TempReliefWeeks, DemoDecree.TempReliefWeeks));
        Assert.False(DemoDecree.Active(s.World.Decrees, DemoDecreeKind.Relief, here + 1, relief.Week, DemoDecree.TempReliefWeeks));
        for (var d = 0; d < 14; d++)
            s.World.AdvanceOneDay(); // 世界照樣跑得動
    }

    [Fact]
    public void ConquestBringsOccupation()
    {
        // 局-10：家鄉被征服——戰爭（強烈），也是占領（強烈），拖上一年。
        var s = Adult();
        s.NoteFlagsForTest("家鄉被征服");
        Assert.Equal(2, s.Situations()["戰爭"]);
        Assert.Equal(2, s.Situations()["占領"]);
        Assert.Contains("占領", LifeSession.SituationKinds);
    }

    [Fact]
    public void ThirdBatchCoversFamineOccupationExileAndPeace()
    {
        // 局-8：饑荒、被占領、流離失所、仗打完之後各 8 個；被占領的日常給所有人（不看大事線）；饑荒裡有開倉賑糧。
        var events = LifeCatalog.Default.Events.Where(e => e.Id.StartsWith("SL", StringComparison.Ordinal)).ToList();
        foreach (var (series, need) in new[] { ("SL1_", "饑荒"), ("SL2_", "占領"), ("SL3_", "流離") })
        {
            var batch = events.Where(e => e.Id.StartsWith(series, StringComparison.Ordinal)).ToList();
            Assert.Equal(8, batch.Count);
            Assert.All(batch, e => Assert.Contains(e.Conditions, c => c.Key == "時局類" && c.Value == need));
        }
        Assert.All(events.Where(e => e.Id.StartsWith("SL2_", StringComparison.Ordinal)), e => Assert.DoesNotContain(e.Conditions, c => c.Key == "大事線"));
        Assert.All(events.Where(e => e.Id.StartsWith("SL4_", StringComparison.Ordinal)), e => Assert.Contains(e.Conditions, c => c.Key == "世界" && c.Value == "戰爭結束"));
        Assert.True(events.Where(e => e.Id.StartsWith("SL1_", StringComparison.Ordinal))
            .SelectMany(e => e.Options).Count(o => o.Success.Any(x => x.Key == "賑糧")) >= 3);
    }
}
