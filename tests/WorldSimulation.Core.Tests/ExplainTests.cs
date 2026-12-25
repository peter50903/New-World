using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 介-35：上色的字停留時寫出和你的關係。</summary>
public sealed class ExplainTests
{
    [Fact]
    public void PeoplePlacesAndSkillsAreExplainedRelativeToYou()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var father = s.Character.Birth.Father.Name;
        Assert.Contains("父親", s.Explain("人物", father), StringComparison.Ordinal);
        var home = s.Character.Birth.SettlementName;
        var place = s.Explain("地點", home)!;
        Assert.Contains("出生的地方", place, StringComparison.Ordinal);
        Assert.Contains("你：不熟練", s.Explain("技能", "運動"), StringComparison.Ordinal);
        s.Character.Proficiencies.Add("運動");
        Assert.Contains("你：熟練", s.Explain("技能", "運動"), StringComparison.Ordinal);
        Assert.Contains("加值", s.Explain("屬性", "力量"), StringComparison.Ordinal);
        Assert.Null(s.Explain("道具", "治療藥水")); // 其他名詞照名詞表
        Assert.Null(s.Explain("人物", "根本沒有這個人"));
    }
}
