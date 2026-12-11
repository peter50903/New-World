using NewWorld.Rpg;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 怪-8～怪-13：怪物圖鑑、不會說話的怪物、馴服、抽怪物的遭遇。</summary>
public sealed class BestiaryTests
{
    [Fact]
    public void BestiaryHasAllFiveDragonTiersAndEveryHabitat()
    {
        var monsters = Encounters.Beings.Values.Where(b => b.Kind.Length > 0).ToArray();
        Assert.True(monsters.Length >= 40);
        foreach (var tier in Encounters.DragonTiers)
            Assert.Contains(monsters, b => b.DragonTier == tier);
        foreach (var habitat in Encounters.MonsterHabitats)
            Assert.Contains(monsters, b => b.Habitats.Contains(habitat));
        // 怪-1：越高等的龍越強。
        var might = Encounters.DragonTiers.Select(t => monsters.Where(b => b.DragonTier == t).Max(b => b.Might)).ToArray();
        Assert.Equal(might.OrderBy(m => m), might);
        Assert.Equal(0.25, Encounters.Beings["狼"].Challenge);
    }

    [Fact]
    public void MuteMonstersOnlyFightFleeOrTame()
    {
        var wolf = Encounters.Options("狼", "", "", 1, "測試");
        Assert.DoesNotContain(wolf, o => o.Text.StartsWith("說服", StringComparison.Ordinal));
        Assert.DoesNotContain(wolf, o => o.Text.StartsWith("編個謊", StringComparison.Ordinal));
        var tame = Assert.Single(wolf, o => o.Text == "馴服狼");
        Assert.Equal("馴獸", tame.Check);
        Assert.Contains(tame.Success, x => x.Key == "部屬" && x.Target == "獵狼");
        // 怪-10、怪-11：飛龍會說話、能馴服；真龍會說話、不能馴服。
        Assert.Contains(Encounters.Options("赤飛龍", "", "", 1, "測試"), o => o.Text == "說服赤飛龍");
        Assert.Contains(Encounters.Options("赤飛龍", "", "", 1, "測試"), o => o.Text == "馴服赤飛龍");
        Assert.DoesNotContain(Encounters.Options("赤龍", "", "", 1, "測試"), o => o.Text == "馴服赤龍");
        Assert.DoesNotContain(Encounters.Options("雙足飛龍", "", "", 1, "測試"), o => o.Text == "說服雙足飛龍");
    }

    [Fact]
    public void MonsterPoolsExpandIntoOneEventPerMonster()
    {
        var wild = LifeCatalog.Default.Events.Where(e => e.Id.StartsWith("M0_01·", StringComparison.Ordinal)).ToArray();
        Assert.Equal(Encounters.Beings.Values.Count(b => b.Habitats.Contains("荒野")), wild.Length);
        var wolf = Assert.Single(wild, e => e.Id == "M0_01·狼");
        Assert.Equal("荒野裡的狼", wolf.Title);
        Assert.Contains("灰狼", wolf.Text, StringComparison.Ordinal);
        Assert.Contains(wolf.Options, o => o.Foe?.Name == "狼");
        var chances = wild.Select(e => int.Parse(e.Conditions.Single(c => c.Key == "機率").Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert.InRange(chances.Sum(), 95, 130);
        Assert.True(chances[Array.FindIndex(wild, e => e.Id == "M0_01·狼")] > chances[Array.FindIndex(wild, e => e.Id == "M0_01·紫蟲")]);
    }

    [Fact]
    public void DragonLairFlagsReachLife()
    {
        // 怪-20：世界記號與「魔物:龍巢」的遭遇。
        Assert.Contains("附近有龍巢", LifeSession.WorldFlags);
        Assert.Contains("龍患", LifeSession.WorldFlags);
        Assert.Contains("屠龍", LifeSession.WorldFlags);
        Assert.Contains(LifeCatalog.Default.Events, e => e.Id == "M0_06·遠古赤龍");
    }
}
