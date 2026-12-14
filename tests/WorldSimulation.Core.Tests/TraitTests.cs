using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 生-12：每個人生開頭抽 10 個特質、挑 3 個。</summary>
public sealed class TraitTests
{
    private static LifeSession Born(ulong start = 5)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        return LifeSession.Start(NewLifeStarter.Start(options), options);
    }

    private static IEnumerable<GlossaryEntry> Traits => LifeCatalog.Default.Glossary.Values.Where(g => g.Category == "特質");

    [Fact]
    public void TheTableHasAllRaritiesAndDoubleEdgedOnes()
    {
        Assert.True(Traits.Count() >= 30);
        Assert.All(LifeSession.TraitRarities, r => Assert.Contains(Traits, g => g.Rarity == r));
        Assert.Contains(Traits, g => g.Bonuses.Values.Any(v => v < 0) && g.Bonuses.Values.Any(v => v > 0));
    }

    [Fact]
    public void ALifeStartsByPickingThreeOfTen()
    {
        var s = Born();
        Assert.True(s.DraftingTraits);
        Assert.Equal("新的一生", s.Prompt.Title);
        Assert.Equal(LifeSession.TempTraitDraw, s.Prompt.Choices.Count);
        Assert.Equal(s.TraitDraft.Count, s.TraitDraft.Distinct().Count());
        Assert.All(s.TraitDraft, n => Assert.Contains(n, Traits.Select(g => g.Name)));

        var first = s.TraitDraft[0];
        s.Choose(0);
        Assert.True(s.DraftingTraits);
        Assert.Equal(LifeSession.TempTraitDraw - 1, s.Prompt.Choices.Count);
        Assert.DoesNotContain(first, s.TraitDraft);
        s.Choose(0);
        s.Choose(0);
        Assert.False(s.DraftingTraits);
        Assert.Equal(LifeSession.TempTraitPicks, s.Character.Traits.Count);
        Assert.Contains(first, s.Character.Traits);
        Assert.Contains(s.Character.Biography, line => line.Contains("天生的特質", StringComparison.Ordinal));
    }

    [Fact]
    public void TraitBonusesWorkLikeFeats()
    {
        var s = Born();
        var before = s.MaxHealth;
        s.Character.Traits.Add("不死之身");
        Assert.Equal(before + 30, s.MaxHealth);
        Assert.Equal(15, s.Character.GearBonus("體質", LifeCatalog.Default));
        s.Character.Traits.Add("狂血");
        Assert.Equal(before + 20, s.MaxHealth);
    }

    [Fact]
    public void TheDrawDependsOnTheLifeNumber()
    {
        Assert.Equal(Born(5).TraitDraft, Born(5).TraitDraft);
        Assert.Contains(Enumerable.Range(6, 5), n => !Born((ulong)n).TraitDraft.SequenceEqual(Born(5).TraitDraft));
    }

    [Fact]
    public void EveryNewLifeDraftsAgainAndSavesKeepTraits()
    {
        var s = Born();
        for (var i = 0; i < 3; i++)
            s.Choose(i % s.Prompt.Choices.Count);
        var picked = s.Character.Traits.ToArray();
        // 生-12：在同一個世界開新局也重新抽。
        var next = LifeSession.NewLifeInSameWorld(s, 99);
        Assert.True(next.DraftingTraits);
        Assert.Equal("新的一生", next.Prompt.Title);

        // 存檔讀回後特質還在。
        for (var i = 0; i < 300 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.CanSave);
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.Equal(picked, back.Character.Traits);
        Assert.False(back.DraftingTraits);
    }
}
