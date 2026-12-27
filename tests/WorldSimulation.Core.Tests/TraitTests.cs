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
    public void TraitNamesAreMarkedForColour()
    {
        // 介-8：每一種類別都認得（標記的類別清單和正規式要一致）。
        foreach (var category in LifeText.Categories)
            Assert.Equal("名字", LifeText.Plain(LifeText.Mark(category, "名字")));
        Assert.Equal(new LifeTextSegment("天才", "特質"), LifeText.Parse(LifeText.Mark("特質", "天才")).Single());
    }

    [Fact]
    public void TraitEventsAreNeverClosedByFate()
    {
        // 時-20、生-12：挑了的特質一定有機會用上（不受「這輩子遇不到」影響）。
        var s = Born();
        var events = LifeCatalog.Default.Events.Where(e => e.Conditions.Any(c => c.Key == "特質")).ToList();
        Assert.True(events.Count >= 20);
        Assert.All(events, e => Assert.True(s.Fated(e), e.Id));
        Assert.All(events.SelectMany(e => e.Conditions).Where(c => c.Key == "特質"),
            c => Assert.Contains(c.Value, Traits.Select(g => g.Name)));
    }

    [Fact]
    public void TraitBonusesWorkLikeFeats()
    {
        var s = Born();
        var before = s.MaxHealth;
        s.Character.Traits.Add("不死之身");
        Assert.Equal(before + 9, s.MaxHealth); // 態-2：健康上限約 30，不死之身 +9
        Assert.Equal(3, s.Character.GearBonus("體質", LifeCatalog.Default)); // d20，判-9
        s.Character.Traits.Add("狂血");
        Assert.Equal(before + 6, s.MaxHealth); // 狂血 −3
    }

    [Fact]
    public void TheDrawDependsOnTheLifeNumber()
    {
        Assert.Equal(Born(5).TraitDraft, Born(5).TraitDraft);
        Assert.Contains(Enumerable.Range(6, 5), n => !Born((ulong)n).TraitDraft.SequenceEqual(Born(5).TraitDraft));
    }

    [Fact]
    public void SavesKeepTraits()
    {
        var s = Born();
        for (var i = 0; i < 3; i++)
            s.Choose(i % s.Prompt.Choices.Count);
        var picked = s.Character.Traits.ToArray();
        // 存檔讀回後特質還在。（以子女接續也重新挑，見 HeirTests。）
        for (var i = 0; i < 300 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.CanSave);
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.Equal(picked, back.Character.Traits);
        Assert.False(back.DraftingTraits);
    }
}
