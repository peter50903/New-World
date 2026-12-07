using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 族-2～族-6：種族的年齡換算、開局地盤、聚落人口照種族生死。</summary>
public sealed class DemoRacesTests
{
    [Fact]
    public void ConvertAgeKeepsHumansAndScalesOtherRaces()
    {
        var rules = DemoHumanLifecycle.Rules;
        var elf = rules.For(DemoRaces.Elf);
        Assert.Equal(DemoRaces.Elf, elf.RaceId);
        foreach (var age in new[] { 0, 5, 17, 18, 45, 75, 90 })
            Assert.Equal(age, DemoRaces.ConvertAge(age, rules, rules));
        Assert.Equal(15, DemoRaces.ConvertAge(9, rules, elf)); // 成年前依成年比例：9 × 30 ÷ 18
        Assert.Equal(30, DemoRaces.ConvertAge(18, rules, elf));
        Assert.Equal(450, DemoRaces.ConvertAge(75, rules, elf));
        Assert.Equal(18, DemoRaces.HumanAge(30, 18, 75, 30, 450));
        // 育齡上限、老年依 族-4 換算。
        Assert.Equal(DemoRaces.ConvertAge(45, 18, 75, 30, 450, roundUp: true), elf.FertileAgeMaxYears);
        Assert.Equal(DemoRaces.ConvertAge(rules.Elder, 18, 75, 30, 450, roundUp: true), elf.Elder);
        // 未滿人類育齡上限的年齡，換算後也未滿各族的育齡上限（獸人 44 歲與 45 歲向下取整會相同）。
        foreach (var race in DemoRaces.Playable)
            Assert.True(DemoRaces.ConvertAge(44, rules, rules.For(race)) < rules.For(race).FertileAgeMaxYears, race);
        Assert.Same(rules, rules.For(DemoRaces.Human));
        Assert.Same(rules, rules.For("不存在"));
        foreach (var race in DemoRaces.Playable)
            Assert.Equal(race, rules.For(race).RaceId);
    }

    [Fact]
    public void TerrainWeightsFavourHomelands()
    {
        int W(DemoRaces.Terrain t, string race) => DemoRaces.WeightsFor(t).Single(x => x.Race == race).Weight;
        var plain = new DemoRaces.Terrain(false, false, false, false, false);
        Assert.Equal(40, W(plain with { Forest = true }, DemoRaces.Elf));
        Assert.Equal(40, W(plain with { Hills = true }, DemoRaces.Dwarf));
        Assert.Equal(18, W(plain, DemoRaces.Demon));
        Assert.Equal(6, W(plain with { River = true }, DemoRaces.Demon));
        Assert.Equal(DemoRaces.Human, DemoRaces.Pick(DemoRaces.WeightsFor(plain), 0));
    }

    [Fact]
    public void OpeningClustersShareARaceAndCulturesCarryIt()
    {
        var world = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        foreach (var s in world.Sites.Settlements)
        {
            var race = world.RaceOf(s.Id);
            Assert.Contains(race, DemoRaces.Playable);
            Assert.Equal(race, world.Culture.Culture(world.Culture.MainCultureOf(s.Id)!.Value)!.Race);
        }
        foreach (var a in world.Sites.Settlements)
            foreach (var b in world.Sites.Settlements.Where(b => b.Id > a.Id && DemoKnowledge.Distance(world.Map, a, b) <= DemoCultures.TempClusterRange))
                Assert.Equal(world.RaceOf(a.Id), world.RaceOf(b.Id));
        var again = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        Assert.Equal(world.Sites.Settlements.Select(s => world.RaceOf(s.Id)), again.Sites.Settlements.Select(s => again.RaceOf(s.Id)));
    }

    [Fact]
    public void DragonbornClustersOpenWithAnAncientDragonFaith()
    {
        // 族-16：龍人的聚落群開局就信奉古龍信仰（封閉信仰、限制奴役、祖先）；其他種族開局沒有信仰。
        var world = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        var dragons = DemoCultures.Open(world.Map, world.Sites, RngRegistry.Create(3), world.Sites.Settlements.ToDictionary(s => s.Id, _ => DemoRaces.Dragonborn));
        Assert.NotEmpty(dragons.Faith.Faiths);
        foreach (var s in world.Sites.Settlements)
        {
            var f = dragons.Faith.Faith(dragons.Faith.MainFaithOf(s.Id)!.Value)!;
            Assert.EndsWith("古龍信仰", f.Name, StringComparison.Ordinal);
            Assert.Contains("RDX_ISOLATIONIST", f.Doctrines);
            Assert.Contains("RDS_RESTRICT", f.Doctrines);
            Assert.DoesNotContain(f.Doctrines, d => d is "RDX_MISSIONARY" or "RDX_PLURALIST" or "RDX_EXCLUSIVIST" or "RDS_OPPOSE" or "RDS_ACCEPT");
            Assert.Contains(DemoFaiths.DragonTenet, f.Tenets);
            Assert.InRange(f.Tenets.Count, 2, DemoFaiths.MaxTenets);
            Assert.Equal(f.FounderSettlementId, f.HolySite);
        }
        var humans = DemoCultures.Open(world.Map, world.Sites, RngRegistry.Create(3), world.Sites.Settlements.ToDictionary(s => s.Id, _ => DemoRaces.Human));
        Assert.Empty(humans.Faith.Faiths);
    }

    [Fact]
    public void BatchesCarryTheirRaceToNewSettlementsAndSnapshotsKeepIt()
    {
        var rules = DemoHumanLifecycle.Rules;
        var draws = new DemoOpeningDraws(RngRegistry.Create(7));
        var population = DemoCohortDemography.Open(new Dictionary<int, int> { [1] = 20, [2] = 20 }, rules, draws,
            new Dictionary<int, string> { [1] = DemoRaces.Elf });
        Assert.Equal(DemoRaces.Elf, population.RaceOf(1));
        Assert.Equal(DemoRaces.Human, population.RaceOf(2));
        // 開局精靈的年齡照 族-4 換算：三對建村夫婦都在精靈的育齡內。
        Assert.True(population.StatsOf(1, 0, 0, rules).FertileWomen >= 3);

        var group = population.GroupsAt(1, 0).First();
        var moved = population.Depart(1, new Dictionary<(int, DemoTempSex), long> { [(group.BirthYear, group.Sex)] = 1 }, 0, 5);
        Assert.Equal(DemoRaces.Elf, moved.RaceOf(0, 5));
        var founded = moved.Arrive(5, 3);
        Assert.Equal(DemoRaces.Elf, founded.RaceOf(3));
        Assert.Equal(DemoRaces.Human, founded.RaceOf(0, 5));
        // 移入有人住的人類聚落：聚落仍是人類。
        var joined = moved.Arrive(5, 2);
        Assert.Equal(DemoRaces.Human, joined.RaceOf(2));

        var restored = DemoCohortDemography.Restore(founded.Snapshot());
        Assert.Equal(DemoRaces.Elf, restored.RaceOf(1));
        Assert.Equal(DemoRaces.Elf, restored.RaceOf(3));
        Assert.Equal(DemoRaces.Human, restored.RaceOf(2));
    }

    [Fact]
    public void DifferentRacesDoNotAssimilate()
    {
        var shares = new[] { new DemoCultureShare(1, 800), new DemoCultureShare(2, 200) };
        Assert.Equal(shares, DemoCultures.Assimilate(shares, 1, _ => false));
        Assert.Equal(160, DemoCultures.Assimilate(shares, 1, _ => true).Single(s => s.CultureId == 2).Permille);
    }
}
