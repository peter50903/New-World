using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 賦-1～賦-5：天賦選項、自動的天賦行為、天賦改變遇到的事、天賦打開的路線。</summary>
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
        Assert.Equal(21, LifeCatalog.Default.TalentActions.Count);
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
    public void RaceOptionsAreMarkedWithTheRace()
    {
        // 賦-2（2026-12-28，參考柏德之門 3）：寫著種族的選項標〔矮人〕，別的種族看不到。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3, Race = "矮人" };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        foreach (var (id, mark, sees) in new[] { ("I1_WS2", "〔矮人〕", true), ("I1_WW2", "〔精靈〕", false) })
        {
            s.PresentForTest(LifeCatalog.Default.Events.First(x => x.Id == id));
            Assert.Equal(sees, s.Prompt.Choices.Any(c => LifeText.Plain(c.Text).StartsWith(mark, StringComparison.Ordinal)));
        }
    }

    [Fact]
    public void UndeadAndDemonsAreEvilThingsTheFaithfulCanDriveAway()
    {
        // 賦-3（2026-12-28）：不死與魔族自動也是「邪物」；有信仰天賦的人多出「驅散」。
        var e = LifeCatalog.Default.Events.First(x => x.Tags.Any(t => t.Tag == "邪物") && x.Tags.Any(t => t.Tag == "怪物"));
        var s = Adult();
        s.Character.Feats.Add("虔誠");
        s.PresentForTest(e);
        Assert.Contains(s.Prompt.Choices, c => LifeText.Plain(c.Text).StartsWith("〔虔誠〕唸起禱文", StringComparison.Ordinal));
    }

    [Fact]
    public void AtMostTwoTalentActionsPerEvent()
    {
        // 賦-3（2026-12-28）：天賦再多，一個事件最多多出 2 個自動的天賦行為。
        var e = LifeCatalog.Default.Events.First(x => x.Tags.Any(t => t.Tag == "動物")
            && x.Options.All(o => o.Conditions.All(c => c.Key is not ("天賦" or "特質" or "專長" or "熟練" or "專精"))));
        var s = Adult();
        foreach (var t in new[] { "動物緣", "林中長大", "大嗓門", "腳步輕" })
            s.Character.Traits.Add(t);
        s.PresentForTest(e);
        Assert.Equal(Talents.TempMaxActions, s.Prompt.Choices.Count(c => LifeText.Plain(c.Text).StartsWith("〔", StringComparison.Ordinal)));
    }

    [Fact]
    public void TalentsChangeWhatYouMeet()
    {
        // 賦-4：標籤有你派得上用場的天賦行為，權重 ×2。
        var e = BeastEvent();
        var plain = Adult();
        var s = Adult();
        s.Character.Traits.Add("林中長大");
        var themed = s.DrawnTo(e) ? TraitKinds.TempThemeWeight : 1; // 賦-8：林中長大也多遇森林
        Assert.Equal(plain.Relevance(e) * Talents.TempTalentWeight * themed, s.Relevance(e));
        Assert.True(s.AboutTalent(e));
        Assert.False(plain.AboutTalent(e));
    }
    private static LifeEvent Event(string id) => LifeCatalog.Default.Events.First(e => e.Id == id);

    private static void ChooseUntil(LifeSession s, string id, int option, Func<bool> done)
    {
        for (var i = 0; i < 60 && !done(); i++)
        {
            s.PresentForTest(Event(id));
            s.Choose(option);
        }
        Assert.True(done(), id);
    }

    [Fact]
    public void HandWrittenTalentOptionsAreMarked()
    {
        // 賦-2：手寫的天賦選項只給有那個天賦的人，選項前標出天賦。
        var plain = Adult();
        plain.PresentForTest(Event("WW08"));
        Assert.DoesNotContain(plain.Prompt.Choices, c => LifeText.Plain(c.Text).Contains("搶先發現", StringComparison.Ordinal));
        var s = Adult();
        s.Character.Proficiencies.Add("察覺");
        s.PresentForTest(Event("WW08"));
        Assert.Contains(s.Prompt.Choices, c => LifeText.Plain(c.Text).StartsWith("〔", StringComparison.Ordinal) && LifeText.Plain(c.Text).Contains("搶先發現", StringComparison.Ordinal));
    }

    [Fact]
    public void BeastTalentsLeadToABeastCompanion()
    {
        // 賦-5 獸伴線：收養幼狼 → 教牠聽口令（獵狼）→ 馴養兩次以上才會遇到馴獸團。
        var s = Adult();
        s.Character.Traits.Add("動物緣");
        s.Character.Expertise.Add("馴獸");
        Assert.True(s.HoldsForTest("天賦:動物緣|林中長大|馴獸師|馴獸"));
        Assert.False(s.HoldsForTest("計數:馴養>=2"));
        ChooseUntil(s, "TL1_01", 0, () => s.HoldsForTest("標記:養著幼狼"));
        ChooseUntil(s, "TL1_02", 0, () => s.HoldsForTest("部屬:獵狼"));
        Assert.False(s.HoldsForTest("標記:養著幼狼"));
        Assert.True(s.HoldsForTest("計數:馴養>=2"));
    }

    [Fact]
    public void HealersNeedNoApprenticeship()
    {
        // 賦-5 天生的醫者：治好鄰居的孩子 → 掛起招牌，不必拜師就成了醫者。
        var s = Adult();
        Assert.False(s.HoldsForTest("天賦:治癒之手|草藥師"));
        s.Character.Traits.Add("治癒之手");
        s.Character.Expertise.Add("醫藥");
        ChooseUntil(s, "TL2_01", 0, () => s.HoldsForTest("計數:救治>=1"));
        ChooseUntil(s, "TL2_02", 0, () => s.HoldsForTest("標記:醫者"));
    }
}
