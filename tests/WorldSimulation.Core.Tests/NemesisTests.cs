using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 人-9～人-15：宿敵系統（參照《中土世界：戰爭之影》）。</summary>
public sealed class NemesisTests
{
    private static LifeSession Born(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.NemesisFateForTest = true; // 人-17：命中有宿敵
        return s;
    }

    private static LifeEventOption Option(int no, string check, string success, string failure = "")
        => new(no, $"選項{no}", Array.Empty<LifeCondition>(), check, 10, LifeEffect.ParseList(success, "測試"), "", LifeEffect.ParseList(failure, "測試"), "");

    private static LifeEvent Duel(string condition, params LifeEventOption[] options)
        => new("測試宿敵", "成年", null, 1, false, LifeCondition.ParseList(condition, "測試"), "冤家路窄", "{人物}來了。{上次交手}。", options);

    [Fact]
    public void RivalsGetPowerStrengthAndWeaknessAndRememberEveryBout()
    {
        var s = Born();
        s.ApplyForTest("結識:對手:葛雷:男");
        var g = Assert.Single(s.Character.People, p => p.Name == "葛雷");
        Assert.Equal(1, g.Power);
        Assert.Contains(Nemesis.Strengths, x => x.Name == g.Strength);
        Assert.Contains(Nemesis.Weaknesses, x => x.Name == g.Weakness);
        Assert.NotEqual(Nemesis.SkillOf(g.Strength), Nemesis.SkillOf(g.Weakness));
        Assert.Equal("你們還沒真正交過手", Nemesis.LastBout(g, "他"));

        // 他贏了就變強；你贏了他就弱下去。
        s.ApplyForTest("交手:敗");
        Assert.Equal(2, g.Power);
        s.ApplyForTest("交手:逃");
        Assert.Equal(3, g.Power);
        s.ApplyForTest("交手:勝");
        Assert.Equal(2, g.Power);
        Assert.Equal("你上次打敗了他", Nemesis.LastBout(g, "他"));
        Assert.Equal(new[] { "敗", "逃", "勝" }, g.Bouts);
        Assert.Contains(s.FamilyTree(), l => l.Contains("葛雷", StringComparison.Ordinal) && l.Contains("強項：" + g.Strength, StringComparison.Ordinal) && l.Contains("弱點：？", StringComparison.Ordinal));

        s.ApplyForTest("打探");
        Assert.True(g.WeaknessKnown);
        Assert.Contains(s.FamilyTree(), l => l.Contains("弱點：" + g.Weakness, StringComparison.Ordinal));
    }

    [Fact]
    public void DuelChecksAddPowerAndStrengthAndSubtractAKnownWeakness()
    {
        var s = Born();
        s.ApplyForTest("結識:宿敵:葛雷:男");
        var g = Assert.Single(s.Character.People, p => p.Name == "葛雷");
        var strong = Nemesis.SkillOf(g.Strength);
        var weak = Nemesis.SkillOf(g.Weakness);
        var e = Duel("關係:宿敵", Option(1, strong, "交手:勝", "交手:敗"), Option(2, weak, "交手:勝"), Option(3, weak, "金幣+1"));

        s.PresentForTest(e);
        Assert.Contains("冤家路窄", s.Prompt.Title, StringComparison.Ordinal);
        Assert.Contains(s.Prompt.Lines, l => l.Contains("葛雷", StringComparison.Ordinal) && l.Contains("你們還沒真正交過手", StringComparison.Ordinal));
        Assert.EndsWith($"難度 13（小有名氣）（強項：{g.Strength}）", s.Prompt.Choices[0].Check, StringComparison.Ordinal);
        Assert.EndsWith("難度 11（小有名氣）", s.Prompt.Choices[1].Check, StringComparison.Ordinal);
        Assert.EndsWith("難度 10", s.Prompt.Choices[2].Check, StringComparison.Ordinal); // 不是和他較量

        s.ApplyForTest("打探");
        s.PresentForTest(e);
        Assert.EndsWith($"難度 8（小有名氣）（弱點：{g.Weakness}）", s.Prompt.Choices[1].Check, StringComparison.Ordinal);
    }

    [Fact]
    public void KilledRivalsMayComeBackScarredAndAngrier()
    {
        var s = Born();
        var foes = new List<Person>();
        for (var i = 0; i < 16; i++)
        {
            s.ApplyForTest($"結識:宿敵:仇人{i}:男;交手:殺");
            foes.Add(Assert.Single(s.Character.People, p => p.Name == $"仇人{i}"));
        }
        Assert.All(foes, f => Assert.False(f.Alive));
        Assert.All(foes, f => Assert.Equal("死在你手裡", f.Death));
        Assert.Contains(foes, f => f.Hidden); // 人-11：有人其實沒死
        Assert.Contains(foes, f => !f.Hidden);
        Assert.False(s.HoldsForTest("關係:宿敵"));

        for (var i = 0; i < 400 && foes.Any(f => f.Hidden) && !s.Ended; i++)
            s.Choose(0);
        var back = foes.Where(f => f.Alive || f.Death != "死在你手裡").ToList();
        Assert.NotEmpty(back);
        Assert.All(back, f => Assert.True(Relations.Hostile(f.Relation))); // 人-17：只有一個能是宿敵，其他回來的是對手
        Assert.True(back.Count(f => f.Relation == "宿敵") <= 1);
        Assert.All(back, f => Assert.NotEmpty(f.Scars));
        Assert.All(back, f => Assert.True(f.Power >= 2));
        Assert.Contains(s.Character.Biography, l => l.Contains("沒有死", StringComparison.Ordinal));
        Assert.All(foes.Where(f => !back.Contains(f)), f => Assert.False(f.Alive)); // 真的死了的不會回來

        // 「人物死亡」一定會死。
        s.ApplyForTest("結識:宿敵:必死:男;人物死亡:當眾處決");
        var dead = Assert.Single(s.Character.People, p => p.Name == "必死");
        Assert.False(dead.Hidden);
    }

    [Fact]
    public void ReturnedNemesisIsFoundByTheReturnCondition()
    {
        var s = Born();
        s.ApplyForTest("結識:宿敵:葛雷:男");
        var g = Assert.Single(s.Character.People, p => p.Name == "葛雷");
        Assert.False(s.HoldsForTest("宿敵:歸來"));
        g.Returned = true;
        g.Scars.Add(Nemesis.Scars[0]);
        Assert.True(s.HoldsForTest("宿敵:歸來"));
        s.PresentForTest(new LifeEvent("測試歸來", "成年", null, 1, false, LifeCondition.ParseList("宿敵:歸來", "測試"), "他回來了", "{他}{傷疤}。", new[] { Option(1, "運動", "交手:勝") }));
        Assert.Contains(s.Prompt.Lines, l => l.Contains("他" + Nemesis.Scars[0], StringComparison.Ordinal));
        Assert.False(g.Returned); // 找上門一次就用掉
        Assert.False(s.HoldsForTest("宿敵:歸來"));
    }

    [Fact]
    public void SwornRivalsHelpYouButMayBetrayYou()
    {
        var s = Born();
        var sworn = new List<Person>();
        for (var i = 0; i < 6; i++)
        {
            s.ApplyForTest($"結識:宿敵:降將{i}:男;收服");
            sworn.Add(Assert.Single(s.Character.People, p => p.Name == $"降將{i}"));
        }
        Assert.All(sworn, p => Assert.Equal("效忠", p.Relation));
        Assert.True(s.HoldsForTest("關係:效忠"));
        var skill = Nemesis.SkillOf(sworn[0].Strength);
        var helped = s.Character.GearBonus(skill, LifeCatalog.Default);
        Assert.True(helped >= Nemesis.TempSwornBonus);

        for (var i = 0; i < 600 && sworn.All(p => p.Relation == "效忠") && !s.Ended; i++)
            s.Choose(0);
        var traitor = Assert.Single(sworn.Where(p => Relations.Hostile(p.Relation)).Take(1));
        Assert.Contains(traitor.Memories, m => m.Contains("背叛了你", StringComparison.Ordinal));
        Assert.Contains(s.Character.Biography, l => l.Contains("背叛了你", StringComparison.Ordinal));
    }

    [Fact]
    public void YourChildInheritsTheNemesisWhoKilledYou()
    {
        var s = Born();
        for (var i = 0; i < 400 && s.Age < s.AdultYears + 2 && !s.Ended; i++)
            s.Choose(0);
        Assert.False(s.Ended);
        var day = s.WorldDay;
        s.Character.Children.Add(new ChildInfo { Name = "遺孤·測", Sex = DemoTempSex.Female, BirthWorldDay = day - 3 * 365 });
        s.ApplyForTest("結識:宿敵:葛雷:男");
        var g = Assert.Single(s.Character.People, p => p.Name == "葛雷");
        var power = g.Power;
        s.PresentForTest(Duel("關係:宿敵", new LifeEventOption(1, "迎戰", Array.Empty<LifeCondition>(), null, 0, LifeEffect.ParseList("死亡:死在宿敵劍下", "測試"), "", Array.Empty<LifeEffect>(), "")));
        s.Choose(0);
        Assert.False(s.Character.Alive);
        Assert.Equal(power + 1, g.Power); // 他殺了你，威勢升一級
        Assert.Equal("弒", g.Bouts.Last());

        var child = LifeSession.ContinueAs(s, s.Character.Children.Single(k => k.Name == "遺孤·測"));
        var foe = Assert.Single(child.Character.People, p => p.Name == "葛雷");
        Assert.Equal("宿敵", foe.Relation);
        Assert.EndsWith("之仇", foe.Reason, StringComparison.Ordinal);
        Assert.StartsWith("他害死了你的", Nemesis.LastBout(foe, "他"), StringComparison.Ordinal);
        Assert.Equal(g.Strength, foe.Strength);
        Assert.True(child.HoldsForTest("關係:宿敵"));
    }

    [Fact]
    public void FightsWithPeopleCanMakeANemesis()
    {
        // 人-16：和盜匪打了很多場（撤退、落敗、打贏），總有一個記住了你。
        var s = Born();
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        var bandit = new LifeEvent("測試遭遇", "成年", null, 1, false, Array.Empty<LifeCondition>(), "路上的衝突", "有人擋住了你的去路。",
            Encounters.Options("盜匪", "", "", 1, "測試"));
        for (var fight = 0; fight < 200 && !s.Ended && !s.Character.People.Any(p => p.Reason.Contains("那個盜匪", StringComparison.Ordinal)); fight++)
        {
            s.Character.Health = s.MaxHealth;
            s.PresentForTest(bandit);
            s.Choose(s.Prompt.Choices.Select((c, n) => (c, n)).First(x => x.c.Text.StartsWith("和盜匪打一場", StringComparison.Ordinal)).n);
            for (var round = 0; round < 20 && s.InFight; round++)
                s.Choose(s.Prompt.Choices.Select((c, n) => (c, n)).First(x => x.c.Text is "撤退" or "猛攻" or "爬起來再拚一次" or "拚死一搏").n);
        }
        var foe = Assert.Single(s.Character.People.Where(p => p.Reason.Contains("那個盜匪", StringComparison.Ordinal)).Take(1));
        Assert.Equal(foe.Bouts.Single() == "弒" ? "宿敵" : "對手", foe.Relation); // 人-17：打鬥生出的先是對手
        Assert.Contains(foe.Bouts.Single(), new[] { "敗", "逃", "勝", "弒" });
        Assert.NotEmpty(foe.Strength);
        Assert.Contains(s.Character.Biography, l => l.Contains("結下了仇", StringComparison.Ordinal));
        Assert.True(s.Character.People.Count(p => p.Alive && Relations.Hostile(p.Relation)) <= LifeSession.TempGrudgeMaxNemeses);
    }

    [Fact]
    public void NemesisFieldsSurviveASave()
    {
        var s = Born();
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.CanSave);
        s.ApplyForTest("結識:宿敵:葛雷:男;交手:敗;打探");
        var g = Assert.Single(s.Character.People, p => p.Name == "葛雷");
        g.Scars.Add(Nemesis.Scars[1]);
        var folder = Path.Combine(Path.GetTempPath(), "nw-nemesis-" + Guid.NewGuid().ToString("N"));
        try
        {
            LifeSave.Save(s, folder);
            var back = Assert.Single(LifeSave.Load(folder).Character.People, p => p.Name == "葛雷");
            Assert.Equal(g.Power, back.Power);
            Assert.Equal(g.Strength, back.Strength);
            Assert.Equal(g.Weakness, back.Weakness);
            Assert.True(back.WeaknessKnown);
            Assert.Equal(g.Scars, back.Scars);
            Assert.Equal(g.Bouts, back.Bouts);
            Assert.True(back.IsNemesis);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ALifeHasOnlyOneNemesis()
    {
        // 人-17：一生只有一個宿敵；其他結仇的人只會是對手，就算宿敵死了也一樣。
        var s = Born();
        s.ApplyForTest("結識:宿敵:甲:男");
        s.ApplyForTest("結識:宿敵:乙:男");
        Assert.Equal("宿敵", s.Character.People.Single(p => p.Name == "甲").Relation);
        Assert.Equal("對手", s.Character.People.Single(p => p.Name == "乙").Relation);
        s.ApplyForTest("好感-100"); // 乙恨你入骨也升不上去
        Assert.Equal("對手", s.Character.People.Single(p => p.Name == "乙").Relation);
        s.ApplyForTest("關係:宿敵");
        Assert.Equal("對手", s.Character.People.Single(p => p.Name == "乙").Relation);

        s.ApplyForTest("結識:宿敵:甲:男;人物死亡:測試");
        s.ApplyForTest("結識:宿敵:丙:男");
        Assert.Equal("對手", s.Character.People.Single(p => p.Name == "丙").Relation);
        Assert.Single(s.Character.People, p => p.IsNemesis);

        // 對手一樣適用宿敵的條件（回來的、背叛的可能只是對手）。
        var c = s.Character.People.Single(p => p.Name == "丙");
        c.Returned = true;
        Assert.True(s.HoldsForTest("宿敵:歸來"));
    }

    [Fact]
    public void WithoutANemesisTheRivalWhoKilledYouBecomesYourChildsNemesis()
    {
        var s = Born();
        for (var i = 0; i < 400 && s.Age < s.AdultYears + 2 && !s.Ended; i++)
            s.Choose(0);
        var day = s.WorldDay;
        s.Character.Children.Add(new ChildInfo { Name = "遺孤·乙", Sex = DemoTempSex.Male, BirthWorldDay = day - 3 * 365 });
        s.ApplyForTest("結識:對手:葛雷:男");
        s.PresentForTest(Duel("關係:對手", new LifeEventOption(1, "迎戰", Array.Empty<LifeCondition>(), null, 0, LifeEffect.ParseList("死亡:死在對手劍下", "測試"), "", Array.Empty<LifeEffect>(), "")));
        s.Choose(0);
        Assert.Equal("弒", s.Character.People.Single(p => p.Name == "葛雷").Bouts.Last());
        var child = LifeSession.ContinueAs(s, s.Character.Children.Single(k => k.Name == "遺孤·乙"));
        var foe = Assert.Single(child.Character.People, p => p.Name == "葛雷");
        Assert.Equal("宿敵", foe.Relation);
        Assert.True(foe.IsNemesis);
    }

    [Fact]
    public void ALifeWithoutANemesisInItsFateOnlyMakesRivals()
    {
        // 人-17：命中沒有宿敵的人生，結下的仇都只會是對手；大約 60% 的人生命中可能有宿敵。
        var s = Born();
        s.NemesisFateForTest = false;
        s.ApplyForTest("結識:宿敵:甲:男");
        Assert.Equal("對手", s.Character.People.Single(p => p.Name == "甲").Relation);
        s.ApplyForTest("好感-100");
        Assert.Equal("對手", s.Character.People.Single(p => p.Name == "甲").Relation);
        Assert.DoesNotContain(s.Character.People, p => p.IsNemesis);

        var rolls = Enumerable.Range(0, 1000).Count(n => s.FateRoll($"宿敵{n}") < LifeSession.TempNemesisFatedPercent);
        Assert.InRange(rolls, 520, 680); // 機緣大致均勻：約六成
    }

    [Fact]
    public void BadNemesisSyntaxIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("交手:跑", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("宿敵:發瘋", "測試"));
        Assert.Equal("交手", LifeEffect.Parse("交手:殺", "測試").Key);
        Assert.Equal("打探", LifeEffect.Parse("打探", "測試").Key);
        Assert.Equal("收服", LifeEffect.Parse("收服", "測試").Key);
        Assert.Equal("宿敵", LifeCondition.Parse("宿敵:歸來", "測試").Key);
        Assert.Equal("關係", LifeCondition.Parse("關係:效忠", "測試").Key);
    }
}
