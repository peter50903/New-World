using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 賦-1～賦-4：天賦選項、自動的天賦行為、天賦改變遇到的事。</summary>
public sealed class TalentTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·賦", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.Character.Traits.Clear();
        h.Character.Proficiencies.Clear();
        h.Character.Expertise.Clear();
        h.Character.Feats.Clear();
        return h;
    }

    private static LifeEvent BeastEvent()
        => LifeCatalog.Default.Events.First(e => e.Tags.Any(t => t.Tag == "動物"));

    [Fact]
    public void TalentConditionsMatchAnyListedTalent()
    {
        // 賦-2：天賦:名稱|名稱——特質、專長，或技能熟練以上。
        var s = Adult();
        Assert.False(s.HoldsForTest("天賦:動物緣|馴獸"));
        s.Character.Proficiencies.Add("馴獸");
        Assert.True(s.HoldsForTest("天賦:動物緣|馴獸"));
        s.Character.Proficiencies.Clear();
        s.Character.Traits.Add("動物緣");
        Assert.True(s.HoldsForTest("天賦:動物緣|馴獸"));
        Assert.Equal(10, LifeCatalog.Default.TalentActions.Count);
    }

    [Fact]
    public void BeastsGiveTalentedPeopleAnotherWay()
    {
        // 賦-3：有動物的事件，有動物緣的人多出「安撫」，選項前標〔動物緣〕；沒有天賦的人看不到。
        var e = BeastEvent();
        var plain = Adult();
        plain.PresentForTest(e);
        Assert.DoesNotContain(plain.Prompt.Choices, c => c.Text.Contains("〔", StringComparison.Ordinal));
        var s = Adult();
        s.Character.Traits.Add("動物緣");
        s.PresentForTest(e);
        var calm = s.Prompt.Choices.ToList().FindIndex(c => LifeText.Plain(c.Text).StartsWith("〔動物緣〕慢慢靠近", StringComparison.Ordinal));
        Assert.True(calm >= 0, string.Join(" / ", s.Prompt.Choices.Select(c => c.Text)));
        // 存檔讀回後選項照樣在（照序號重建）。
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.Contains(back.Prompt.Choices, c => LifeText.Plain(c.Text).StartsWith("〔動物緣〕", StringComparison.Ordinal));
        back.Choose(calm);
        Assert.True(back.Character.Alive);
    }

    [Fact]
    public void TalentsChangeWhatYouMeet()
    {
        // 賦-4：標籤有你派得上用場的天賦行為，權重 ×2。
        var e = BeastEvent();
        var plain = Adult();
        var s = Adult();
        s.Character.Traits.Add("林中長大");
        Assert.Equal(plain.Relevance(e) * Talents.TempTalentWeight, s.Relevance(e));
        Assert.True(s.AboutTalent(e));
        Assert.False(plain.AboutTalent(e));
    }
}
