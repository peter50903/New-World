using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 企劃書 權-2～權-5：繼承法。</summary>
public sealed class DemoSuccessionLawTests
{
    [Fact]
    public void GenderLawsFilterAndOrder()
    {
        var maleOnly = new DemoSuccessionLaw(DemoGenderLaw.MaleOnly, DemoSuccessionOrder.Eldest);
        Assert.True(maleOnly.Allows(DemoTempSex.Male));
        Assert.False(maleOnly.Allows(DemoTempSex.Female));
        var femaleFirst = new DemoSuccessionLaw(DemoGenderLaw.FemalePreference, DemoSuccessionOrder.Youngest);
        Assert.True(femaleFirst.Allows(DemoTempSex.Male));
        Assert.True(femaleFirst.SexRank(DemoTempSex.Female) < femaleFirst.SexRank(DemoTempSex.Male));
        Assert.Equal("女性優先幼嗣繼承", femaleFirst.Name);
        Assert.Equal(DemoSuccessionLaw.Default.SexRank(DemoTempSex.Male), DemoSuccessionLaw.Default.SexRank(DemoTempSex.Female));
    }

    [Fact]
    public void EveryCultureHasAFixedLawAndSettlementsUseTheirMainCulture()
    {
        var world = new DemoObserverWorld(DemoScenario.Sample(3), DemoWeeklyTempConfig.LivingForagingSample);
        for (var d = 0; d < 40 * TestCalendar.DaysPerYear; d++)
            world.AdvanceOneDay();
        Assert.NotEmpty(world.Culture.Cultures);
        foreach (var culture in world.Culture.Cultures)
            Assert.Equal(world.CultureSuccessionLaw(culture.Id), world.CultureSuccessionLaw(culture.Id));
        foreach (var s in world.Sites.Settlements)
        {
            var expected = world.Culture.MainCultureOf(s.Id) is { } c ? world.CultureSuccessionLaw(c) : DemoSuccessionLaw.Default;
            Assert.Equal(expected, world.SuccessionLawOf(s.Id));
        }
        var leaders = world.Sites.Settlements.SelectMany(s => world.RepresentativesOf(s.Id)).Where(r => r.Role == DemoRepresentativeRole.Leader).ToList();
        Assert.NotEmpty(leaders);
    }
}
