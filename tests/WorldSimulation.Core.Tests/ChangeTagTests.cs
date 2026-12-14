using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 介-27：每次選擇後的結果變化標籤。</summary>
public sealed class ChangeTagTests
{
    private static LifeSession Born(ulong start = 5)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        return LifeSession.Start(NewLifeStarter.Start(options), options);
    }

    private static Person Someone(string name, string relation, int opinion)
        => new() { Name = name, Sex = DemoTempSex.Male, Race = "人類", BirthWorldDay = 0, Relation = relation, Opinion = opinion };

    [Fact]
    public void NothingChangedMeansNoTags()
    {
        var s = Born();
        Assert.Empty(LifeSnapshot.Of(s).Changes(s));
    }

    [Fact]
    public void GoldHealthAndItemsShowAsTags()
    {
        var s = Born();
        var c = s.Character;
        c.Gold = 100;
        c.Health = 50;
        var before = LifeSnapshot.Of(s);
        c.Gold += 80;
        c.Health -= 15;
        c.Items.Add("治療藥水");
        c.Items.Add("治療藥水");
        c.Titles.Add("傭兵王");
        var tags = before.Changes(s);
        Assert.Contains(new ChangeTag("金幣 +80", ChangeTone.Good), tags);
        Assert.Contains(new ChangeTag("健康 −15", ChangeTone.Bad), tags);
        Assert.Contains(new ChangeTag("得到 治療藥水×2", ChangeTone.Good), tags);
        Assert.Contains(new ChangeTag("稱號 傭兵王", ChangeTone.Notable), tags);

        var again = LifeSnapshot.Of(s);
        c.Items.Remove("治療藥水");
        Assert.Contains(new ChangeTag("失去 治療藥水", ChangeTone.Bad), again.Changes(s));
    }

    [Fact]
    public void PeopleChangesAreWordsNotNumbers()
    {
        var s = Born();
        var c = s.Character;
        var lothar = Someone("洛塔爾", "對手", -40);
        c.People.Add(lothar);
        var before = LifeSnapshot.Of(s);
        var lien = Someone("莉恩", "朋友", 40);
        c.People.Add(lien);
        lothar.Opinion = -85;
        var tags = before.Changes(s);
        Assert.Contains(new ChangeTag("結識莉恩（朋友）", ChangeTone.Good), tags);
        Assert.Contains(new ChangeTag("洛塔爾恨你入骨", ChangeTone.Bad), tags);
        Assert.DoesNotContain(tags, t => t.Text.Any(char.IsAsciiDigit));

        var later = LifeSnapshot.Of(s);
        lothar.Relation = "宿敵";
        lien.Alive = false;
        tags = later.Changes(s);
        Assert.Contains(new ChangeTag("洛塔爾成了宿敵", ChangeTone.Bad), tags);
        Assert.Contains(new ChangeTag("莉恩過世", ChangeTone.Plain), tags);
    }

    [Fact]
    public void AHiddenNemesisStaysHidden()
    {
        var s = Born();
        var foe = Someone("黑手", "宿敵", -90);
        s.Character.People.Add(foe);
        var before = LifeSnapshot.Of(s);
        foe.Hidden = true;
        foe.Opinion = -20;
        Assert.Empty(before.Changes(s));
        var hidden = LifeSnapshot.Of(s);
        foe.Hidden = false;
        Assert.Contains(new ChangeTag("黑手回來了", ChangeTone.Bad), hidden.Changes(s));
    }

    [Fact]
    public void ALifeProducesTags()
    {
        // 一路選第一個選項，大多數選擇都看得到至少一個變化，標籤文字都不是空的。
        var s = Born();
        var withTags = 0;
        var choices = 0;
        for (var i = 0; i < 120 && !s.Ended; i++)
        {
            var before = LifeSnapshot.Of(s);
            s.Choose(0);
            var tags = before.Changes(s);
            Assert.All(tags, t => Assert.False(string.IsNullOrWhiteSpace(t.Text)));
            choices++;
            if (tags.Count > 0)
                withTags++;
        }
        Assert.True(withTags > choices / 4, $"{withTags}/{choices} 次選擇有變化標籤");
    }
}
