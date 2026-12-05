using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 第 02 步：人物落地（企劃書 生-1～生-8）。</summary>
public sealed class NewLifeTests
{
    private static readonly NewLifeOptions Small = new() { Seed = 3, MapSize = DemoMapSize.Small, PrehistoryYears = 60 };

    private static readonly Lazy<NewLife> Shared = new(() => NewLifeStarter.Start(Small));

    [Fact]
    public void RandomBirthIsReproducibleAndLandsInALivingSettlement()
    {
        var life = Shared.Value;
        var again = NewLifeStarter.Born(life.World, Small);

        Assert.Equal(life.Player, again.Player);
        var place = Assert.Single(NewLifeStarter.BirthPlaces(life.World), p => p.SettlementId == life.Player.SettlementId);
        Assert.True(NewLifeStarter.Allows(life.Player.Status, place));
        Assert.Equal("人類", life.Player.Race);
        Assert.Equal(NewLifeStarter.CurrentYear(life.World), life.Player.BirthYear);
        Assert.StartsWith($"第 {life.Player.BirthYear} 年", life.Opening[0], StringComparison.Ordinal);
        Assert.Contains("── 世界近況 ──", life.Opening);
    }

    [Fact]
    public void CustomChoicesAreRespected()
    {
        var world = Shared.Value.World;
        var place = NewLifeStarter.BirthPlaces(world).First();
        var life = NewLifeStarter.Born(world, Small with
        {
            Status = BirthStatus.Peasant,
            Sex = DemoTempSex.Male,
            SettlementId = place.SettlementId,
            GivenName = "測試",
        });

        Assert.Equal(BirthStatus.Peasant, life.Player.Status);
        Assert.Equal(DemoTempSex.Male, life.Player.Sex);
        Assert.Equal(place.SettlementId, life.Player.SettlementId);
        Assert.StartsWith("測試·", life.Player.Name, StringComparison.Ordinal);
        // 生-6：一般人出身時父母同姓，孩子也同姓。
        var family = DemoNames.FamilyOf(life.Player.Name);
        Assert.Equal(family, DemoNames.FamilyOf(life.Player.Father.Name));
        Assert.Equal(family, DemoNames.FamilyOf(life.Player.Mother.Name));
        Assert.Equal(0, life.Player.Father.PersonId);
    }

    [Fact]
    public void NobleAndRoyalParentsAreRealLeaders()
    {
        var world = Shared.Value.World;
        var places = NewLifeStarter.BirthPlaces(world);
        foreach (var status in new[] { BirthStatus.Noble, BirthStatus.Royal })
        {
            var allowed = places.Where(p => NewLifeStarter.Allows(status, p)).ToList();
            if (allowed.Count == 0)
            {
                var ex = Assert.Throws<InvalidOperationException>(() => NewLifeStarter.Born(world, Small with { Status = status }));
                Assert.Contains(BirthStatuses.Name(status), ex.Message, StringComparison.Ordinal);
                continue;
            }
            var life = NewLifeStarter.Born(world, Small with { Status = status });
            var place = allowed.Single(p => p.SettlementId == life.Player.SettlementId);
            var leader = place.Leader!;
            Assert.Contains(leader.Id, new[] { life.Player.Father.PersonId, life.Player.Mother.PersonId });
            Assert.InRange(place.LeaderAge, NewLifeStarter.ParentMinAge, NewLifeStarter.ParentMaxAge);
            // 生-6：孩子跟著領袖那一方的家族姓氏。
            Assert.Equal(DemoNames.FamilyOf(leader.Name), DemoNames.FamilyOf(life.Player.Name));
        }
    }

    [Fact]
    public void MerchantsNeedATownAndDeadSettlementsAreRejected()
    {
        var world = Shared.Value.World;
        foreach (var place in NewLifeStarter.BirthPlaces(world))
            Assert.Equal(place.Tier >= DemoSettlementTier.Town, NewLifeStarter.Allows(BirthStatus.Merchant, place));
        Assert.Throws<InvalidOperationException>(() => NewLifeStarter.Born(world, Small with { SettlementId = int.MaxValue }));
    }

    [Fact]
    public void StatusNamesParseBothWays()
    {
        foreach (var status in Enum.GetValues<BirthStatus>())
        {
            Assert.True(BirthStatuses.TryParse(BirthStatuses.Name(status), out var parsed));
            Assert.Equal(status, parsed);
        }
        Assert.False(BirthStatuses.TryParse("海盜", out _));
    }
}
