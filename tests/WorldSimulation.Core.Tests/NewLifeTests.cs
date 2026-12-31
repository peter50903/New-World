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
        Assert.True(place.RaceOdds.GetValueOrDefault(life.Player.Race) > 0); // 族-10：生為當地有的種族
        Assert.Equal(NewLifeStarter.CurrentYear(life.World), life.Player.BirthYear);
        Assert.StartsWith($"第 {life.Player.BirthYear} 年", life.Opening[0], StringComparison.Ordinal);
        // 生-8（2026-12-25）：開場只講你是誰、生在什麼樣的家；地名、國度與世界近況之後再慢慢認識。
        Assert.DoesNotContain("── 世界近況 ──", life.Opening);
        Assert.DoesNotContain(life.Opening, l => l.StartsWith("出生地", StringComparison.Ordinal));
        Assert.True(life.Opening.Count <= 6, string.Join("\n", life.Opening));
    }

    [Fact]
    public void YouDoNotShareAParentsName()
    {
        // 人-1（2027-01-01 讀完整人生：「艾琳·賽斯，埃里克·賽斯與艾琳·賽斯的女兒」）
        var world = Shared.Value.World;
        for (ulong n = 1; n <= 80; n++)
        {
            NewLife life;
            try
            {
                life = NewLifeStarter.Born(world, Small with { StartNumber = n });
            }
            catch (InvalidOperationException)
            {
                continue;
            }
            Assert.NotEqual(life.Player.Father.Name, life.Player.Name);
            Assert.NotEqual(life.Player.Mother.Name, life.Player.Name);
        }
    }

    [Fact]
    public void ChosenRaceIsBornWhereThatRaceLives()
    {
        var world = Shared.Value.World;
        var places = NewLifeStarter.BirthPlaces(world);
        foreach (var race in RaceProfile.Names)
        {
            if (!places.Any(p => p.RaceOdds.GetValueOrDefault(race) > 0))
            {
                Assert.Throws<InvalidOperationException>(() => NewLifeStarter.Born(world, Small with { Race = race }));
                continue;
            }
            var life = NewLifeStarter.Born(world, Small with { Race = race });
            Assert.Equal(race, life.Player.Race);
            Assert.True(places.Single(p => p.SettlementId == life.Player.SettlementId).RaceOdds[race] > 0);
            Assert.Contains(life.Opening, l => l.Contains($"，{race}，", StringComparison.Ordinal));
        }
        // 族-10：主要種族的比例＋外族比例＝千分之一千；只有城鎮以上才有外族。
        foreach (var p in places)
        {
            Assert.Equal(1000, p.RaceOdds.Values.Sum());
            if (p.Tier < DemoSettlementTier.Town)
                Assert.Equal(p.Race, Assert.Single(p.RaceOdds).Key);
        }
        Assert.Throws<InvalidOperationException>(() => NewLifeStarter.Born(world, Small with { Race = "半身人" }));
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
    public void NobleAndRoyalBirthsCarryTheRulingBloodAndASuccessionRank()
    {
        var world = Shared.Value.World;
        var places = NewLifeStarter.BirthPlaces(world);
        foreach (var status in new[] { BirthStatus.Noble, BirthStatus.Royal })
        {
            var allowed = places.Where(p => NewLifeStarter.Allows(status, p)).ToList();
            // 生-5：只要有統治家族就能出生為王族／貴族，不看統治者年齡。
            Assert.Equal(places.Count(p => p.Leader is not null && p.RealmHead == (status == BirthStatus.Royal)), allowed.Count);
            if (allowed.Count == 0)
            {
                var ex = Assert.Throws<InvalidOperationException>(() => NewLifeStarter.Born(world, Small with { Status = status }));
                Assert.Contains(BirthStatuses.Name(status), ex.Message, StringComparison.Ordinal);
                continue;
            }
            foreach (var place in allowed)
            {
                var life = NewLifeStarter.Born(world, Small with { Status = status, SettlementId = place.SettlementId });
                var leader = place.Leader!;
                var player = life.Player;
                // 生-6：孩子跟著統治家族的姓。
                Assert.Equal(DemoNames.FamilyOf(leader.Name), DemoNames.FamilyOf(player.Name));
                var blood = new[] { player.Father, player.Mother }.Single(p => !NewLifeStarter.MarriedIn(p));
                Assert.Contains(new[] { player.Father, player.Mother }, p => p.Description == $"{(p.Sex == DemoTempSex.Female ? "嫁進" : "入贅")}{DemoNames.FamilyOf(leader.Name)}家");
                // 族-4、族-10：王族、貴族是統治家族的種族，當父母的年齡照種族換算。
                var race = RaceProfile.Of(place.Race);
                Assert.Equal(place.Race, player.Race);
                if (place.LeaderAge >= NewLifeStarter.ParentMinAgeOf(race) && place.LeaderAge <= NewLifeStarter.ParentMaxAgeOf(race, leader.Sex))
                    Assert.Equal(leader.Id, blood.PersonId);
                else
                    Assert.Contains(leader.Name, blood.Description, StringComparison.Ordinal);
                Assert.InRange(blood.Age, NewLifeStarter.ParentMinAgeOf(race), NewLifeStarter.ParentMaxAgeOf(race, blood.Sex));
                // 生-10、生-11：依領地的繼承法有（或沒有）繼承權，開場會說出來。
                var law = world.SuccessionLawOf(place.SettlementId);
                Assert.Equal(law.Name, player.SuccessionLaw);
                Assert.NotNull(player.Claim);
                if (!law.Allows(player.Sex))
                    Assert.Null(player.SuccessionRank);
                if (player.SuccessionRank is { } rank)
                {
                    Assert.True(rank >= 1);
                    Assert.Contains(life.Opening, l => l.Contains($"第 {rank} 順位", StringComparison.Ordinal));
                }
                else
                {
                    Assert.Contains(life.Opening, l => l.Contains("沒有", StringComparison.Ordinal) && l.Contains(law.Name, StringComparison.Ordinal));
                }
            }
        }
    }

    [Fact]
    public void CommonersHaveNoClaim()
    {
        var life = NewLifeStarter.Born(Shared.Value.World, Small with { Status = BirthStatus.Peasant });
        Assert.Null(life.Player.Claim);
        Assert.Null(life.Player.SuccessionRank);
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
    public void VagrantsAreBornInVillagesAndStartWithNothing()
    {
        var world = Shared.Value.World;
        foreach (var place in NewLifeStarter.BirthPlaces(world))
            Assert.Equal(place.Tier >= DemoSettlementTier.Village, NewLifeStarter.Allows(BirthStatus.Vagrant, place));
        if (NewLifeStarter.BirthPlaces(world).Any(p => p.Tier >= DemoSettlementTier.Village))
        {
            var life = NewLifeStarter.Born(world, Small with { Status = BirthStatus.Vagrant });
            Assert.Equal(BirthStatus.Vagrant, life.Player.Status);
            Assert.Equal("流民", BirthStatuses.Name(life.Player.Status));
        }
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
