using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 承-11～承-16：後宮。</summary>
public sealed class HaremTests
{
    private static LifeSession Ruler()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.ApplyForTest("身分:男爵;建國");
        // 從未婚、沒有伴侶開始，測試才不受開局影響。
        s.Character.Spouse = null;
        s.Character.Flags.Remove("已婚");
        s.Character.People.RemoveAll(p => p.Kin == "配偶" || p.Intimate);
        s.Character.Children.Clear();
        return s;
    }

    private static LifeEventOption Option(string effects) =>
        new(1, "好", Array.Empty<LifeCondition>(), null, 0, LifeEffect.ParseList(effects, "測試"), "", Array.Empty<LifeEffect>(), "");

    [Fact]
    public void ChildrenRememberTheOtherParentAndThePrimarySpousesComeFirst()
    {
        var s = Ruler();
        s.MarriageNormForTest = "一夫一妻";
        s.ApplyForTest("配偶:正室·測;生子");
        var legit = Assert.Single(s.Character.Children);
        Assert.Equal("正室·測", legit.OtherParent);
        Assert.Equal(Harem.Primary, legit.Standing);

        s.ApplyForTest("結識:後宮:側室·測:異性");
        Assert.True(s.HoldsForTest("後宮:無子女"));
        s.ApplyForTest("生子");
        var baseborn = s.Character.Children[1];
        Assert.Equal("側室·測", baseborn.OtherParent);
        Assert.Equal(Harem.Baseborn, baseborn.Standing);
        Assert.True(s.HoldsForTest("後宮:有子女"));
        Assert.False(s.HoldsForTest("後宮:無子女"));
        Assert.Contains(s.Character.People.Single(p => p.Name == "側室·測").Memories, m => m.Contains("為你生下了", StringComparison.Ordinal));

        // 承-13：年長的庶子排在年幼的正室之子後面（同性別，不受繼承法的性別影響）。
        var day = s.WorldDay;
        s.Character.Children.Clear();
        s.Character.Children.Add(new ChildInfo { Name = "庶長子·測", Sex = DemoTempSex.Male, BirthWorldDay = day - 20 * 365, OtherParent = "側室·測", Standing = Harem.Baseborn });
        s.Character.Children.Add(new ChildInfo { Name = "次妻之子·測", Sex = DemoTempSex.Male, BirthWorldDay = day - 15 * 365, OtherParent = "次妻·測", Standing = Harem.OtherSpouse });
        s.Character.Children.Add(new ChildInfo { Name = "嫡幼子·測", Sex = DemoTempSex.Male, BirthWorldDay = day - 10 * 365, OtherParent = "正室·測", Standing = Harem.Primary });
        Assert.Equal("嫡幼子·測", s.LawHeir?.Name);
        s.Character.Children.RemoveAt(2);
        Assert.Equal("次妻之子·測", s.LawHeir?.Name);
        Assert.Contains(s.FamilyTree(), l => l.Contains("庶出", StringComparison.Ordinal));
    }

    [Fact]
    public void HowManySpousesFollowsTheLocalFaith()
    {
        var s = Ruler();
        s.MarriageNormForTest = "一夫一妻";
        Assert.True(s.HoldsForTest("婚姻=一夫一妻"));
        s.ApplyForTest("配偶:甲·測");
        s.ApplyForTest("結識:後宮:乙·測:異性;成婚");
        Assert.Single(s.Character.People, p => p.Kin == "配偶");
        Assert.Equal("後宮", s.Character.People.Single(p => p.Name == "乙·測").Relation);

        s.MarriageNormForTest = "複數婚姻";
        Assert.True(s.HoldsForTest("婚姻=複數婚姻|婚姻自由"));
        s.ApplyForTest("結識:後宮:丙·測:異性;成婚");
        Assert.Equal(2, s.Character.People.Count(p => p.Kin == "配偶" && p.Alive));
        Assert.Equal("甲·測", s.Character.Spouse);
        Assert.Equal("", s.Character.People.Single(p => p.Name == "丙·測").Relation);

        // 正室去世：其他配偶接任，仍然已婚。
        s.ApplyForTest("移除標記:已婚;標記:喪偶");
        Assert.False(s.Character.People.Single(p => p.Name == "甲·測").Alive);
        Assert.Equal("丙·測", s.Character.Spouse);
        Assert.True(s.HoldsForTest("標記:已婚"));
    }

    [Fact]
    public void ASlaveTakenByForceResentsAndCanBeFreed()
    {
        var s = Ruler();
        s.ApplyForTest("結識:後宮:奴·測:異性;對方身分:奴隸;好感-100");
        var slave = s.Character.People.Single(p => p.Name == "奴·測");
        Assert.Equal("奴隸", slave.Rank);
        Assert.True(s.HoldsForTest("後宮:怨恨"));
        Assert.True(s.HoldsForTest("後宮:奴隸"));
        // 承-15：時間過去，奴隸的怨恨不會自己消失。
        for (var i = 0; i < 40; i++)
            s.FadeForTest(slave);
        Assert.True(slave.Opinion <= Harem.TempResentOpinion);
        slave.Opinion = 30;
        for (var i = 0; i < 40; i++)
            s.FadeForTest(slave);
        Assert.Equal(Harem.TempSlaveOpinion, slave.Opinion); // 從上面往下淡到 −20
        slave.Opinion = -60;

        s.PresentForTest(new LifeEvent("測試後宮", "成年", null, 1, false, LifeCondition.ParseList("後宮:怨恨", "測試"), "怨恨", "{人物}看著你。",
            new[] { Option("對方身分:自由民;好感+40") }));
        s.Choose(0);
        Assert.Equal("平民", slave.Rank);
        Assert.False(s.HoldsForTest("後宮:奴隸"));
        Assert.False(s.HoldsForTest("後宮:怨恨"));
        Assert.Contains(slave.Memories, m => m.Contains("還了自由", StringComparison.Ordinal));
    }

    [Fact]
    public void TheHaremDeedNeedsManyPartnersAndChildrenWithSeveral()
    {
        var s = Ruler();
        s.ApplyForTest("結識:後宮:一·測:異性;生子;結識:後宮:二·測:異性;生子;結識:後宮:三·測:異性;結識:後宮:四·測:異性");
        Assert.DoesNotContain("後宮之主", s.Character.Deeds);
        s.ApplyForTest("結識:後宮:五·測:異性");
        Assert.DoesNotContain("後宮之主", s.Character.Deeds); // 五位伴侶，但只和兩位生了孩子
        s.ApplyForTest("結識:後宮:三·測:異性;生子");
        Assert.Contains("後宮之主", s.Character.Deeds);

        // 承-12：接續後宮所生的成年孩子——另一位父母是生他的那個人；存檔帶著另一位父母、嫡庶與伴侶。
        var day = s.WorldDay;
        var son = new ChildInfo { Name = "庶子·測", Sex = DemoTempSex.Male, BirthWorldDay = day - (s.AdultYears + 2) * 365, OtherParent = "一·測", Standing = Harem.Baseborn };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        Assert.Contains("一·測", new[] { h.Character.Birth.Father.Name, h.Character.Birth.Mother.Name });
        while (h.DraftingTraits)
            h.Choose(0);
        h.ApplyForTest("結識:後宮:甲·測:異性;生子");
        var (life, world) = LifeSave.Export(h);
        var back = LifeSave.Import(life, world);
        var kid = Assert.Single(back.Character.Children);
        Assert.Equal(("甲·測", Harem.Baseborn), (kid.OtherParent, kid.Standing));
        Assert.Contains(back.Character.People, p => p.Name == "甲·測" && p.Intimate && p.Relation == "後宮");
    }

    /// <summary>接續一位成年的子女（相當人類 18 歲以上），從未婚開始。</summary>
    private static LifeSession Adult()
    {
        var s = Ruler();
        var son = new ChildInfo { Name = "成年子·測", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.Character.People.RemoveAll(p => p.Kin == "手足");
        return h;
    }

    private static void Present(LifeSession s, string conditions, string effects)
    {
        s.PresentForTest(new LifeEvent("測試近親", "成年", null, 1, false, LifeCondition.ParseList(conditions, "測試"), "測試", "{人物}。", new[] { Option(effects) }));
        s.Choose(0);
    }

    [Fact]
    public void CloseKinOnlyBetweenAdultSiblingsAndMarriageFollowsTheFaith()
    {
        var s = Adult();
        Assert.True(s.HumanAge >= Harem.AdultHumanYears);
        var other = s.Character.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male;
        s.Character.People.Add(new Person { Name = "幼·測", Sex = other, Race = s.Character.Birth.Race, Kin = "手足", BirthWorldDay = s.WorldDay - 365 * 3 });
        Assert.False(s.HoldsForTest("手足:成年")); // 未成年的手足不算
        var sibling = new Person { Name = "長·測", Sex = other, Race = s.Character.Birth.Race, Kin = "手足", BirthWorldDay = s.WorldDay - s.Age * 365 - 200 };
        s.Character.People.Add(sibling);
        Assert.True(s.HoldsForTest("手足:成年"));

        s.MarriageNormForTest = "一夫一妻";
        Assert.True(s.HoldsForTest("近親=禁忌"));
        Present(s, "手足:成年", "關係:後宮");
        Assert.Equal("後宮", sibling.Relation);
        Assert.True(sibling.Intimate);
        Assert.True(s.HoldsForTest("手足:後宮"));
        Assert.False(s.HoldsForTest("手足:成年"));
        Present(s, "手足:後宮", "成婚");
        Assert.Equal("手足", sibling.Kin); // 禁忌：不能成婚

        s.MarriageNormForTest = "婚姻自由";
        Assert.True(s.HoldsForTest("近親=接受"));
        Present(s, "手足:後宮", "成婚");
        Assert.Equal("配偶", sibling.Kin);
        Assert.Equal(sibling.Name, s.Character.Spouse);
    }

    [Fact]
    public void AnAffairComesOutAndTheSpouseIsCowedOrBecomesARival()
    {
        var s = Adult();
        s.ApplyForTest("結識:戀人:情甲·測:異性;對方已婚");
        var lover = s.Character.People.Single(p => p.Name == "情甲·測");
        Assert.NotEqual("", lover.Spouse);
        Assert.True(s.HoldsForTest("偷情:進行中"));

        s.DeterForTest = true;
        Present(s, "偷情:進行中", "姦情敗露");
        var cowed = s.Character.People.Single(p => p.Name == lover.Spouse);
        Assert.Equal("", cowed.Relation);
        Assert.True(cowed.Opinion <= Harem.TempCuckoldOpinion);

        s.ApplyForTest("結識:後宮:情乙·測:異性;對方已婚");
        var second = s.Character.People.Single(p => p.Name == "情乙·測");
        s.DeterForTest = false;
        s.PresentForTest(new LifeEvent("測試偷情", "成年", null, 1, false, LifeCondition.ParseList("人物:情乙·測;偷情:進行中", "測試"), "測試", "{人物}。", new[] { Option("姦情敗露") }));
        s.Choose(0);
        var rival = s.Character.People.Single(p => p.Name == second.Spouse);
        Assert.True(Relations.Hostile(rival.Relation));
        Assert.Contains("私情", rival.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void BadHaremTextIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("手足:年幼", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("近親=可以", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("後宮:亂寫", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("婚姻=多妻", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("對方身分:國王", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("結識:後宮:某人:同性", "測試"));
    }
}
