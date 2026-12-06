using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 第 03 步：人生時鐘、事件、角色狀態、判定（企劃書 時-、態-、判-）。</summary>
public sealed class LifeSessionTests
{
    [Fact]
    public void CatalogLoadsAndEveryFocusHasEvents()
    {
        var catalog = LifeCatalog.Default;
        Assert.True(catalog.Events.Count >= 30);
        Assert.Equal(8, catalog.Focuses.Count);
        foreach (var focus in catalog.Focuses)
            Assert.True(catalog.Events.Count(e => e.Focus == focus.Name) >= 2, focus.Name);
        Assert.All(new[] { "幼年", "少年" }, stage => Assert.True(catalog.Events.Count(e => e.Stage == stage) >= 4));
    }

    [Fact]
    public void ChanceFollowsTheD20Rule()
    {
        Assert.Equal(0.45, Rules.Chance(3, 15), 6);   // 需要擲 12 以上：9 面
        Assert.Equal(1.0, Rules.Chance(0, 1), 6);
        Assert.Equal(0.05, Rules.Chance(0, 20), 6);    // 技能檢定擲 20 不自動成功，但 20 正好達標
        Assert.Equal(0.0, Rules.Chance(0, 25), 6);
        Assert.Equal(1 - 0.55 * 0.55, Rules.Chance(3, 15, 1), 6);
        Assert.Equal(0.45 * 0.45, Rules.Chance(3, 15, -1), 6);
        Assert.Equal(-1, Rules.Modifier(9));
        Assert.Equal(2, Rules.Modifier(15));
    }

    [Fact]
    public void BadDataIsRejectedWithAClearMessage()
    {
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("魔力+3", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("熟練:飛行", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("身高>=3", "測試"));
        Assert.Equal(new LifeEffect("健康上限", "", -5), LifeEffect.Parse("健康上限-5", "測試"));
        Assert.Equal(new LifeEffect("屬性", "力量", 1), LifeEffect.Parse("屬性:力量+1", "測試"));
    }

    private static (LifeSession Session, List<string> Log) PlayWholeLife(ulong start, bool prepare = false)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var session = LifeSession.Start(NewLifeStarter.Start(options), options);
        var log = new List<string>();
        var n = 0UL;
        while (!session.Ended && session.ChoicesMade < 3000)
        {
            if (prepare && session.CanPrepareWorld)
                session.PrepareWorld();
            var pick = (int)((n++ * 2654435761UL + 7UL) % (ulong)session.Prompt.Choices.Count);
            log.AddRange(session.Choose(pick));
        }
        return (session, log);
    }

    [Fact]
    public void AWholeLifeRunsFromBirthToDeathAndIsReproducible()
    {
        var (life, log) = PlayWholeLife(1);
        Assert.True(life.Ended);
        Assert.Empty(life.Prompt.Choices);
        Assert.False(life.Character.Alive);
        Assert.NotNull(life.Character.CauseOfDeath);
        Assert.True(life.ChoicesMade > 10);
        Assert.StartsWith("0 歲：出生於", life.Character.Biography[0], StringComparison.Ordinal);
        Assert.Contains(life.Prompt.Lines, l => l.Contains("享年", StringComparison.Ordinal));
        Assert.All(life.Character.Abilities, a => Assert.InRange(a, 1, 20));

        var (again, logAgain) = PlayWholeLife(1);
        Assert.Equal(life.Character.Biography, again.Character.Biography);
        Assert.Equal(log, logAgain);
    }

    [Fact]
    public void PreparingTheWorldAheadGivesTheSameLife()
    {
        // 時-10：背景先算下一段世界，結果與當場算完全相同（人生與世界都一樣）。
        var (plain, plainLog) = PlayWholeLife(2);
        var (ahead, aheadLog) = PlayWholeLife(2, prepare: true);
        Assert.Equal(plain.Character.Biography, ahead.Character.Biography);
        Assert.Equal(plainLog, aheadLog);
    }
}
