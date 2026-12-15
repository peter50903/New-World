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

    [Fact]
    public void BadHaremTextIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("後宮:亂寫", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("婚姻=多妻", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("對方身分:國王", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("結識:後宮:某人:同性", "測試"));
    }
}
