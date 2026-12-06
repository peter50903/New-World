using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 第 02-4 步：預製世界庫（企劃書 世-8～世-12）。</summary>
public sealed class WorldLibraryTests
{
    [Fact]
    public void SavedWorldLoadsIdenticallyAndContinuesTheSame()
    {
        var world = WorldLibrary.Generate(5, DemoMapSize.Small, 30);
        var path = Path.Combine(Path.GetTempPath(), $"nw-library-{Guid.NewGuid():N}.json.gz");
        try
        {
            WorldLibrary.Save(world, path);
            var loaded = WorldLibrary.Load(path);
            Assert.Equal(world.ExportTempSave(), loaded.ExportTempSave());
            for (var d = 0; d < 400; d++)
            {
                world.AdvanceOneDay();
                loaded.AdvanceOneDay();
            }
            Assert.Equal(world.ExportTempSave(), loaded.ExportTempSave());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void StartNumbersGiveDifferentBirthsInTheSameWorld()
    {
        var world = WorldLibrary.Generate(5, DemoMapSize.Small, 30);
        var options = new NewLifeOptions { Seed = 5 };
        var first = NewLifeStarter.Born(world, options with { StartNumber = 1 });
        Assert.Equal(first.Player, NewLifeStarter.Born(world, options with { StartNumber = 1 }).Player); // 同一序號可重現
        var births = Enumerable.Range(1, 8).Select(n => NewLifeStarter.Born(world, options with { StartNumber = (ulong)n }).Player).ToList();
        Assert.True(births.Select(p => p.Name).Distinct().Count() > 1); // 世-11：同一個世界，每局出生不同
    }

    [Fact]
    public void IndexRoundTripsAndDescribesTheWorld()
    {
        var world = WorldLibrary.Generate(5, DemoMapSize.Small, 30);
        var entry = WorldLibrary.Describe(world, 5, DemoMapSize.Small, 30);
        Assert.Equal(world.WorldPopulation, entry.Population);
        Assert.Equal("world-5.json.gz", entry.FileName);
        Assert.Equal(NewLifeStarter.CurrentYear(world), entry.Year);
        var back = WorldLibrary.ReadIndex(WorldLibrary.IndexJson(new[] { entry }));
        Assert.Equal(entry, Assert.Single(back));
    }

    [Fact]
    public void NoPregnancyOrPersonBelongsToADissolvedBatch()
    {
        // New-World 第 02-4 步：解散的隊伍不留下懷孕；任何時候都沒有屬於不存在隊伍的人或懷孕。
        var world = WorldLibrary.Generate(3, DemoMapSize.Small, 60);
        var snapshot = world.HumanPopulationSnapshot!;
        var live = world.MigrationsInTransit().Select(b => b.Id).ToHashSet();
        Assert.All(snapshot.Pregnancies, p => Assert.True(p.BatchId == 0 || live.Contains(p.BatchId)));
        Assert.All(snapshot.Groups, g => Assert.True(g.BatchId == 0 || live.Contains(g.BatchId)));
    }

    [Fact]
    public void PreverifiedLoadMatchesFullLoadAndTamperingFallsBackToFullVerification()
    {
        // 世-13：雜湊一致走快速讀檔，結果與完整驗證相同；雜湊不符就完整驗證（竄改過的內容會被拒）。
        var world = WorldLibrary.Generate(7, DemoMapSize.Small, 20);
        var path = Path.Combine(Path.GetTempPath(), $"nw-fast-{Guid.NewGuid():N}.json.gz");
        try
        {
            WorldLibrary.Save(world, path);
            var entry = WorldLibrary.Describe(world, 7, DemoMapSize.Small, 20) with { Sha256 = WorldLibrary.Sha256Of(path) };
            Assert.Equal(world.ExportTempSave(), WorldLibrary.LoadFromLibrary(path, entry).ExportTempSave());
            Assert.Equal(world.ExportTempSave(), WorldLibrary.LoadFromLibrary(path, entry with { Sha256 = "00" }).ExportTempSave());
        }
        finally
        {
            File.Delete(path);
        }
    }
}
