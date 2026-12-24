using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 態-19、態-20 陣營與性格；行-1～行-6 遭遇與通用行為。</summary>
public sealed class ActionsTests
{
    private static LifeSession Start(LifeCatalog? catalog = null)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        return LifeSession.Start(NewLifeStarter.Start(options), options, catalog);
    }

    [Fact]
    public void AlignmentAndTraitsAreWords()
    {
        Assert.Equal("絕對中立", Temperament.Alignment(0, 0));
        Assert.Equal("混亂善良", Temperament.Alignment(30, -30));
        Assert.Equal("守序邪惡", Temperament.Alignment(-60, 20));
        var s = Start();
        var c = s.Character;
        c.Morality = 0; c.Order = 0; c.Courage = 85; c.Humility = -55; c.Integrity = 25;
        Assert.Equal("絕對中立・無畏・傲慢・有點清廉", Temperament.Describe(c));
        Assert.True(s.HoldsForTest("性格=勇敢"));
        Assert.True(s.HoldsForTest("性格=膽怯|傲慢"));
        Assert.False(s.HoldsForTest("性格=貪婪"));
        Assert.True(s.HoldsForTest("陣營=絕對中立"));
        s.ApplyForTest("秩序+30;勇敢-200;清廉-30");
        Assert.Equal(30, c.Order);
        Assert.Equal(-100, c.Courage);
        Assert.True(s.HoldsForTest("陣營=守序中立"));
        Assert.True(s.HoldsForTest("性格=膽怯"));
        // 行-4：違背本性，偏過 20 的部分每 10 點少 1（d20，判-4）。
        Assert.Equal(1, Temperament.Penalty(c, new[] { "守序" }));
        Assert.Equal(8 + 0, Temperament.Penalty(c, new[] { "膽怯", "勇敢" }));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("性格=暴躁", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("陣營=守序", "測試"));
    }

    [Fact]
    public void TemperamentIsInbornAndDeterministic()
    {
        var a = Start().Character;
        var b = Start().Character;
        Assert.Equal((a.Order, a.Courage, a.Humility, a.Integrity), (b.Order, b.Courage, b.Humility, b.Integrity));
        foreach (var k in new[] { "秩序", "勇敢", "謙遜", "清廉" })
            Assert.InRange(Temperament.Value(a, k), -100, 100);
        // 一、兩條刻度天生就偏向某一邊（≥20）。
        Assert.Contains(new[] { a.Order, a.Courage, a.Humility, a.Integrity }, v => Math.Abs(v) >= 10);
        Assert.Equal(15, RaceProfile.Of("獸人").Leans["勇敢"]);
    }

    [Fact]
    public void EncountersListActionsByBeing()
    {
        const string Events = "編號,階段,重心,權重,只發生一次,條件,對象,標題,內容,得到,失去\n"
            + "T_E1,成年,,1,否,,盜匪,攔路,盜匪跳了出來。,,\n"
            + "T_E2,成年,,1,否,,商人,市集,商人在叫賣。,道具:治療藥水,\n";
        var catalog = LifeCatalog.LoadWithExtra(new[] { ("encounters_t.csv", Events) }, Array.Empty<(string, string)>());
        var bandit = catalog.Events.Single(e => e.Id == "T_E1");
        var names = bandit.Options.Select(o => o.Text).ToList();
        Assert.Contains("和盜匪打一場", names);
        Assert.Contains("轉身逃跑", names);
        Assert.DoesNotContain("轉身離開", names);
        Assert.DoesNotContain(names, n => n.StartsWith("向盜匪買下", StringComparison.Ordinal));
        var kill = bandit.Options.Single(o => o.Text == "殺了盜匪");
        Assert.DoesNotContain("善良", kill.Against);                  // 傷害惡人不違背善良
        Assert.Contains(kill.Success, x => x.Key == "善名");
        Assert.Contains(bandit.Options.Single(o => o.Text == "轉身逃跑").Failure, x => x.Key == "金幣" && x.Amount == -20); // 盜匪預設的失去
        Assert.Equal(15 + 2, kill.Dc);

        var merchant = catalog.Events.Single(e => e.Id == "T_E2");
        var buy = merchant.Options.Single(o => o.Text == "向商人買下（40 金幣）");
        Assert.Contains(buy.Success, x => x.Key == "道具" && x.Target == "治療藥水");
        Assert.Contains(merchant.Options, o => o.Text == "轉身離開" && o.Conditions.Count == 0);
        var steal = merchant.Options.Single(o => o.Text == "趁商人不注意下手偷");
        Assert.Contains("守序", steal.Against);
        Assert.Contains(steal.Failure, x => x.Key == "惡名");          // 商人不執法：惡名
        var guard = Encounters.Options("衛兵", "", "", 1, "測試");
        Assert.Contains(guard.Single(o => o.Text == "趁衛兵不注意下手偷").Failure, x => x.Key == "通緝");

        Assert.Throws<InvalidDataException>(() => LifeCatalog.LoadWithExtra(
            new[] { ("encounters_bad.csv", "編號,階段,重心,權重,只發生一次,條件,對象,標題,內容,得到,失去\nT_B,成年,,1,否,,獨角獸,牠,牠。,,\n") },
            Array.Empty<(string, string)>()));
    }

    [Fact]
    public void StandingGatesCommandAndPrivilege()
    {
        Assert.Equal(0, SocialRank.Standing("奴隸"));
        Assert.Equal(3, SocialRank.Standing("騎士"));
        Assert.Equal(6, SocialRank.Standing("王族"));
        var s = Start();
        s.Character.Rank = "伯爵";
        Assert.True(s.HoldsForTest("地位>4"));
        var farmer = Encounters.Options("農民", "", "", 1, "測試");
        var privilege = farmer.Single(o => o.Text == "亮出你的身分，要農民讓步");
        Assert.All(privilege.Conditions, c => Assert.True(s.HoldsForTest($"{c.Key}{c.Op}{c.Value}")));
        // 沒有任何身分達得到的命令與特權不列出來。
        var dragon = Encounters.Options("巨龍", "", "", 1, "測試");
        Assert.DoesNotContain(dragon, o => o.Text.StartsWith("命令", StringComparison.Ordinal) || o.Text.StartsWith("亮出你的身分", StringComparison.Ordinal));
        var count = Encounters.Options("高階貴族", "", "", 1, "測試");
        Assert.Contains(count, o => o.Text == "命令高階貴族照你的話做");
        Assert.DoesNotContain(count, o => o.Text.StartsWith("亮出你的身分", StringComparison.Ordinal));
    }

    [Fact]
    public void StoryEventsCanUseGenericActions()
    {
        // 行-7：攔路強盜（A_A02）掛上盜匪：手寫的拔刀、說服之外多了欺騙、逃跑……，但不重複列戰鬥、說服，也不列離開。
        var robbers = LifeCatalog.Default.Events.Single(e => e.Id == "A_A02");
        var texts = robbers.Options.Select(o => o.Text).ToList();
        Assert.Contains("拔刀應戰", texts);
        Assert.Contains("編個謊騙過盜匪", texts);
        Assert.Contains("轉身逃跑", texts);
        Assert.DoesNotContain("和盜匪打一場", texts);
        Assert.DoesNotContain("說服盜匪", texts);
        Assert.Equal(texts.Count, robbers.Options.Select(o => o.No).Distinct().Count());
        Assert.Throws<InvalidDataException>(() => Encounters.Options("盜匪", "", "", 1, "測試", new[] { "跳舞" }));
    }
}
