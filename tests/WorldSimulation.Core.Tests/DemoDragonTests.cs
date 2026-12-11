using System.Text.Json;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 怪-14～怪-19：歷史引擎裡的龍巢、龍患、龍佔王城與屠龍。</summary>
public sealed class DemoDragonTests
{
    private static int Week(int year) => year * DemoWildlife.TempYearWeeks + DemoDragons.TempYearWeek;

    [Fact]
    public void LairsAppearOnHighScoringCellsAwayFromPeople()
    {
        var world = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        var first = world.Sites.Settlements.OrderBy(s => s.Id).First();
        var rng = RngRegistry.Create(7);
        var none = Array.Empty<DemoDragonLair>();
        IReadOnlyList<DemoSettlementEvent> Found(int week, DemoEra era)
            => DemoDragons.Found(week, TimeSpan.FromDays(week * 7), era, world.Map, world.Sites, new[] { first.Id }, Array.Empty<DemoDungeon>(), none, rng, 1000);
        Assert.Empty(Found(Week(5) + 1, DemoEra.Pioneer));
        var appeared = 0;
        var ancient = 0;
        for (var year = 1; year <= 300; year++)
        {
            Assert.Empty(Found(Week(year), DemoEra.Hope));
            var events = Found(Week(year), DemoEra.Pioneer);
            Assert.Equal(events, Found(Week(year), DemoEra.Pioneer)); // 重跑相同
            if (events.Count == 0)
                continue;
            var e = Assert.Single(events);
            appeared++;
            Assert.Equal(DemoSettlementEventKind.DragonLairFounded, e.Kind);
            var (cellId, isAncient) = DemoDragons.Decode(e.Count);
            if (isAncient)
                ancient++;
            var at = DemoLandClearing.CellOf(world.Map, cellId);
            var cell = world.Map.GetCell(at.Column, at.Row);
            Assert.NotEqual(DemoTerrain.Water, cell.Terrain);
            Assert.True(DemoWorldSites.HexDistance(world.Map.GetCell(first.Column, first.Row), cell) >= DemoDragons.TempMinSettlementDistance);
            // 怪-15：挑分數最高的格。
            var best = world.Map.Cells.Where(c => c.Terrain != DemoTerrain.Water && world.Sites.SettlementAt(c.Column, c.Row) is null
                    && DemoWorldSites.HexDistance(world.Map.GetCell(first.Column, first.Row), c) >= DemoDragons.TempMinSettlementDistance)
                .Max(c => DemoDragons.Score(world.Map, c, new[] { first }, Array.Empty<DemoDungeon>()));
            Assert.Equal(best, DemoDragons.Score(world.Map, cell, new[] { first }, Array.Empty<DemoDungeon>()));
            Assert.Contains("築巢", e.Cause, StringComparison.Ordinal);
        }
        Assert.InRange(appeared, 30, 90); // 20%
        Assert.InRange(ancient, 1, appeared / 2);
        Assert.Equal(DemoDragons.NameOf(42, false), DemoDragons.NameOf(42, false));
    }

    [Fact]
    public void RaidsStrikeTheNearestSettlementAndAncientsCanTakeACapital()
    {
        var world = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        var prey = world.Sites.Settlements.OrderBy(s => s.Id).First();
        var cell = new DemoCellRef(prey.Column + 2, prey.Row);
        var cellId = DemoLandClearing.CellId(world.Map, cell);
        var rng = RngRegistry.Create(7);
        var raids = 0;
        var taken = 0;
        foreach (var ancient in new[] { false, true })
        {
            var lair = new DemoDragonLair(cell, cellId, ancient, DemoDragons.NameOf(cellId, ancient), 1, prey.Id);
            for (var week = 1; week <= 2000; week++)
            {
                var (strikes, moves) = DemoDragons.Raid(week, world.Map, world.Sites, id => id == prey.Id ? 200 : 0, new[] { lair }, new HashSet<int>(), id => id == prey.Id, rng);
                if (strikes.Count == 0)
                    continue;
                var s = Assert.Single(strikes).Value;
                Assert.Equal(prey.Id, s.SettlementId);
                Assert.Equal(DemoSettlementEventKind.DragonRaid, s.Kind);
                raids++;
                if (moves.Count > 0)
                {
                    Assert.True(ancient); // 只有古龍佔王城
                    Assert.True(s.Annihilate);
                    Assert.Equal(200, s.Deaths);
                    taken++;
                }
                else
                    Assert.Equal(ancient ? 30 : 16, s.Deaths);
            }
        }
        Assert.InRange(raids, 40, 120); // 1.5%＋2% × 2000 週
        Assert.True(taken > 0);
    }

    [Fact]
    public void LairsFoldFromEventsAndPlayerCanSlayOne()
    {
        var world = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        var map = world.Map;
        var near = world.Sites.Settlements.OrderBy(s => s.Id).First();
        DemoSettlementEvent E(DemoSettlementEventKind kind, long count) => new(1, TimeSpan.Zero, near.Id, near.Name, kind, count, "測試");
        var lairs = new List<DemoDragonLair>();
        DemoDragons.Collect(new[] { E(DemoSettlementEventKind.DragonLairFounded, DemoDragons.Encode(5, true)), E(DemoSettlementEventKind.DragonLairFounded, DemoDragons.Encode(9, false)) }, map, lairs);
        Assert.Equal(2, lairs.Count);
        Assert.True(lairs[0].Ancient);
        DemoDragons.Collect(new[] { E(DemoSettlementEventKind.DragonOccupied, DemoDragons.EncodeMove(5, 77)) }, map, lairs);
        Assert.Equal(77, lairs[0].CellId);
        Assert.Equal(DemoDragons.NameOf(5, true), lairs[0].Name); // 搬巢不改名
        DemoDragons.Collect(new[] { E(DemoSettlementEventKind.DragonSlain, 9) }, map, lairs);
        Assert.Single(lairs);

        var decree = new DemoDecree(3, DemoDecreeKind.SlayDragon, 77, "測試", "勇者");
        var events = DemoDragons.Events(3, TimeSpan.Zero, map, world.Sites, id => 10, id => DemoSettlementTier.Village, lairs,
            Array.Empty<(int, string, DemoDragonLair, long)>(), new[] { decree }, RngRegistry.Create(1), 500);
        var slain = Assert.Single(events);
        Assert.Equal(DemoSettlementEventKind.DragonSlain, slain.Kind);
        Assert.Equal(77, slain.Count);
        Assert.Contains("勇者", slain.Cause, StringComparison.Ordinal);
        Assert.Equal(500, slain.EventId);
    }

    [Fact]
    public void LivingWorldDragonsPassCausalCheckAndOldSavesHaveNoDragons()
    {
        var world = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        for (var d = 0; d < 100 * TestCalendar.DaysPerYear; d++)
            world.AdvanceOneDay();
        Assert.True(world.DragonsEnabled);
        Assert.InRange(world.DragonLairs.Count, 0, DemoDragons.TargetCount(world.Map));
        Assert.Empty(world.BuildCausalIndex().Problems);
        var save = world.ExportTempSave();
        Assert.Contains("\"Dragons\":true", save, StringComparison.Ordinal);
        var reloaded = DemoObserverWorld.ImportTempSave(save);
        Assert.True(reloaded.DragonsEnabled);
        Assert.Equal(save, reloaded.ExportTempSave());
        Assert.Equal(world.DragonLairs, reloaded.DragonLairs);
        // 怪-14：沒有「Dragons」一欄的存檔＝沒有龍。
        using var doc = JsonDocument.Parse("{\"Decrees\":[]}");
        Assert.False(DemoObserverWorld.ReadDragons(doc.RootElement));
    }
}
