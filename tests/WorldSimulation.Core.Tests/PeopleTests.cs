using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 人-1～人-7：具名人物與關係（參照 CK3）。</summary>
public sealed class PeopleTests
{
    private static LifeSession Born(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.NemesisFateForTest = true; // 人-17：命中有宿敵
        return s;
    }

    [Fact]
    public void ParentsAndSiblingsAreNamedPeople()
    {
        var siblings = 0;
        for (var start = 1UL; start <= 8; start++)
        {
            var s = Born(start);
            var c = s.Character;
            Assert.Contains(c.People, p => p.Kin == "父親" && p.Name == c.Birth.Father.Name);
            Assert.Contains(c.People, p => p.Kin == "母親" && p.Name == c.Birth.Mother.Name);
            var kids = c.People.Where(p => p.Kin == "手足").ToList();
            Assert.InRange(kids.Count, 0, 4);
            Assert.All(kids, k => Assert.EndsWith("·" + DemoNames.FamilyOf(c.Name), k.Name, StringComparison.Ordinal));
            Assert.Equal(kids.Count, kids.Select(k => k.Name).Distinct().Count());
            siblings += kids.Count;
        }
        Assert.True(siblings > 0);
    }

    [Fact]
    public void NewAcquaintancesNeverShareANameWithPeopleYouKnow()
    {
        // 人-1（2026-12-27 遊玩反饋第 25 條：戀人和母親同名同姓）：新結識的人不和你或你認識的人同名同姓。
        var s = Born();
        for (var i = 0; i < 40; i++)
            s.ApplyForTest(i % 2 == 0 ? "結識:朋友" : "結識:對手");
        var names = s.Character.People.Select(p => p.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.DoesNotContain(s.Character.Name, names);
    }

    [Fact]
    public void MeetingSomeoneMakesARelationThatGrowsWithOpinion()
    {
        var s = Born();
        s.ApplyForTest("結識:朋友:莉恩:女");
        var lien = Assert.Single(s.Character.People, p => p.Name == "莉恩");
        Assert.Equal("朋友", lien.Relation);
        Assert.Equal(DemoTempSex.Female, lien.Sex);
        Assert.Equal(Relations.BaseOpinion("朋友"), lien.Opinion);
        Assert.True(s.HoldsForTest("關係:朋友"));
        Assert.True(s.HoldsForTest("無關係:宿敵"));

        s.ApplyForTest("好感+50");
        Assert.Equal("摯友", lien.Relation); // 人-3：好感夠高，朋友變摯友
        Assert.True(s.HoldsForTest("關係:摯友"));
        Assert.Contains(lien.Memories, m => m.Contains("最好的朋友", StringComparison.Ordinal));

        // 同名的人再結識一次＝改關係，不會多一個人。
        s.ApplyForTest("結識:對手:莉恩");
        Assert.Single(s.Character.People, p => p.Name == "莉恩");
        Assert.Equal("對手", lien.Relation);
        s.ApplyForTest("好感-60");
        Assert.Equal("宿敵", lien.Relation);
        s.ApplyForTest("人物死亡:決鬥");
        Assert.False(lien.Alive);
        Assert.False(s.HoldsForTest("關係:宿敵"));
    }

    [Fact]
    public void MarryingSomeoneYouKnowMakesThemYourSpouse()
    {
        var s = Born();
        s.ApplyForTest("結識:朋友:莉恩:女");
        s.ApplyForTest("配偶:莉恩");
        var lien = Assert.Single(s.Character.People, p => p.Name == "莉恩");
        Assert.Equal("配偶", lien.Kin);
        Assert.Equal("", lien.Relation);
        Assert.Contains(s.FamilyTree(), l => l.Contains("莉恩", StringComparison.Ordinal));

        var u = Born(5);
        u.ApplyForTest("結識:戀人:艾拉:女;成婚");
        Assert.Equal("艾拉", u.Character.Spouse);
        Assert.Contains(u.Character.People, p => p.Name == "艾拉" && p.Kin == "配偶");

        var t = Born(4);
        t.ApplyForTest("標記:已婚");
        Assert.Contains(t.Character.People, p => p.Kin == "配偶" && p.Name == t.Character.Spouse);
    }

    [Fact]
    public void PeopleGrowOldAndDie()
    {
        var s = Born();
        var elder = new Person { Name = "老人·測", Sex = DemoTempSex.Male, Race = s.Character.Birth.Race, BirthWorldDay = s.WorldDay - RaceProfile.Of(s.Character.Birth.Race).Years(95) * 365, Relation = "朋友", Opinion = 40 };
        s.Character.People.Add(elder);
        for (var i = 0; i < 600 && elder.Alive && !s.Ended; i++)
            s.Choose(0);
        Assert.False(elder.Alive);
        Assert.Contains(s.Character.Biography, l => l.Contains("老人·測", StringComparison.Ordinal) && l.Contains("去世", StringComparison.Ordinal));
        Assert.Contains(s.FamilyTree(), l => l.Contains("老人·測", StringComparison.Ordinal) && l.Contains("已故", StringComparison.Ordinal));
    }

    [Fact]
    public void ACompanionOnTheRoadDoesNotMarrySomeoneElse()
    {
        // 人-8：正跟著你走的旅伴（記號「名字同行」）不會自己另外成婚、升遷或落魄。
        var s = Born();
        var friend = new Person { Name = "妮薇", Sex = DemoTempSex.Female, Race = s.Character.Birth.Race, BirthWorldDay = s.WorldDay - RaceProfile.Of(s.Character.Birth.Race).Years(20) * 365, Relation = "朋友", Opinion = 40, Rank = "平民" };
        s.Character.People.Add(friend);
        s.Character.Flags.Add("妮薇同行");
        for (var i = 0; i < 300 && friend.Alive && !s.Ended; i++)
            s.Choose(0);
        Assert.Equal("", friend.Spouse);
        var bad = s.Character.Biography.Where(l => l.Contains("妮薇成婚了", StringComparison.Ordinal) || l.Contains("妮薇家道中落", StringComparison.Ordinal)).ToList();
        Assert.True(bad.Count == 0, string.Join(" / ", bad));
    }

    [Fact]
    public void CompanionsSaySomethingAboutTheBigDaysOfYourLife()
    {
        // 人-8e（2026-12-31）：成婚、生子、受封、被通緝時，正跟著你走的旅伴說一句話（不動好感）；和她成婚時她不另外說。
        var s = Born();
        s.Character.People.Add(new Person { Name = "莉恩", Sex = DemoTempSex.Female, Race = s.Character.Birth.Race, BirthWorldDay = s.WorldDay - RaceProfile.Of(s.Character.Birth.Race).Years(20) * 365, Relation = "朋友", Opinion = 40 });
        s.Character.Flags.Add("莉恩同行");
        s.Character.Counters["旅伴好感"] = 3;
        Assert.Contains(s.CompanionsReactForTest("通緝"), l => l.Contains("被通緝的人在歌裡", StringComparison.Ordinal));
        Assert.Contains(s.CompanionsReactForTest("生子"), l => l.Contains("搖籃曲", StringComparison.Ordinal));
        Assert.Equal(3, s.Character.Counters["旅伴好感"]);
        Assert.DoesNotContain(s.CompanionsReactForTest("配偶:莉恩"), l => l.Contains("婚禮", StringComparison.Ordinal));
    }

    [Fact]
    public void TheFourthCompanionIsAThiefWhoHelpsYouSneak()
    {
        // 人-8g（2027-01-02）：第四位旅伴卡絲——幫隱匿、巧手、欺瞞；欣賞不守規矩、討厭告密與欺負窮人；有自己的結局。
        var s = Born();
        s.Character.People.Add(new Person { Name = "卡絲", Sex = DemoTempSex.Female, Race = s.Character.Birth.Race, BirthWorldDay = s.WorldDay - RaceProfile.Of(s.Character.Birth.Race).Years(20) * 365, Relation = "朋友", Opinion = 40 });
        s.Character.Flags.Add("卡絲同行");
        s.Character.Counters["卡絲好感"] = 3;
        Assert.Contains("同行：卡絲（還在觀望）", s.TravelingWithForTest()); // 人-8b：狀態列看得到她怎麼看你
        Assert.Equal("很在乎你", LifeSession.Fondness(8));
        Assert.Equal("想走了", LifeSession.Fondness(0));
        Assert.Equal("卡絲", s.HelperForTest("隱匿"));
        Assert.Equal("卡絲", s.HelperForTest("欺瞞"));
        Assert.Contains(s.CompanionsReactForTest("秩序-2"), l => l.Contains("眨了眨眼", StringComparison.Ordinal));
        Assert.Equal(4, s.Character.Counters["卡絲好感"]);
        Assert.Contains(s.CompanionsReactForTest("標記:告密者"), l => l.Contains("告密的人", StringComparison.Ordinal));
        Assert.Equal(2, s.Character.Counters["卡絲好感"]);
        Assert.Contains(s.CompanionsReactForTest("通緝"), l => l.Contains("歡迎入行", StringComparison.Ordinal));
        s.Character.Counters["卡絲好感"] = LifeSession.TempEpilogueFondness;
        Assert.Contains("偷來的金幣", s.CompanionEndingForTest("卡絲", true));
        // 四個入口事件互相排除：卡絲跟著你時，另外三位不會來。
        Assert.False(s.HoldsForTest("無標記:卡絲同行"));
        foreach (var id in new[] { "B01", "BC1_01", "BC2_01" })
            Assert.Contains(LifeCatalog.Default.Events.First(e => e.Id == id).Conditions, c => c is { Key: "無標記", Value: "卡絲同行" });
    }

    [Fact]
    public void CompanionsReactToWhatYouChoose()
    {
        // 人-8a：旅伴看你在別的事件裡怎麼選，好感跟著動；同一位旅伴一年最多兩次。
        var s = Born();
        s.Character.People.Add(new Person { Name = "妮薇", Sex = DemoTempSex.Female, Race = s.Character.Birth.Race, BirthWorldDay = s.WorldDay - RaceProfile.Of(s.Character.Birth.Race).Years(20) * 365, Relation = "朋友", Opinion = 40 });
        s.Character.Flags.Add("妮薇同行");
        s.Character.Counters["妮薇好感"] = 3;
        // 人-8：選一位熟人的事件（關係:朋友）不會選到正跟著你走的旅伴。
        if (!s.Character.People.Any(p => p.Alive && p.Relation == "朋友" && p.Name != "妮薇"))
            Assert.False(s.HoldsForTest("關係:朋友"));
        var lines = s.CompanionsReactForTest("善惡-5");
        Assert.Equal(2, s.Character.Counters["妮薇好感"]);
        Assert.Contains(lines, l => l.Contains("妮薇別過頭去", StringComparison.Ordinal));
        s.CompanionsReactForTest("熟練:奧秘");
        Assert.Equal(3, s.Character.Counters["妮薇好感"]);
        s.CompanionsReactForTest("善惡+5");
        Assert.Equal(3, s.Character.Counters["妮薇好感"]); // 一年最多兩次
        // 旅伴自己的事件（選項本身就動了好感）不另外反應。
        s.Character.Counters["霍爾特好感"] = 3;
        s.Character.Flags.Add("霍爾特同行");
        s.Character.People.Add(new Person { Name = "霍爾特", Sex = DemoTempSex.Male, Race = s.Character.Birth.Race, BirthWorldDay = s.WorldDay - RaceProfile.Of(s.Character.Birth.Race).Years(50) * 365, Relation = "朋友", Opinion = 40 });
        s.CompanionsReactForTest("標記:告密者;計數:霍爾特好感+1");
        Assert.Equal(3, s.Character.Counters["霍爾特好感"]);
        s.CompanionsReactForTest("標記:告密者");
        Assert.Equal(1, s.Character.Counters["霍爾特好感"]);
        // 人-8b：旅伴幫忙拿手的檢定。
        Assert.Equal("妮薇", s.HelperForTest("奧秘"));
        Assert.Equal("霍爾特", s.HelperForTest("威嚇"));
        Assert.Null(s.HelperForTest("巧手"));
        // 2026-12-31：幫忙的那一句照旅伴與拿手的事換著寫，不是每次都「在一旁幫你」。
        var helpLines = new[] { "A1", "B22", "C333", "D4444", "E55555", "F6" }.Select(id => LifeText.Plain(s.HelpLineForTest("霍爾特", "威嚇", id))).Distinct().ToList();
        Assert.True(helpLines.Count > 1);
        Assert.All(helpLines, l => Assert.Contains("霍爾特", l));
        Assert.DoesNotContain(helpLines, l => l.Contains("在一旁幫你"));
        s.Character.Flags.Remove("妮薇同行");
        Assert.Null(s.HelperForTest("奧秘"));
        // 2027-01-02：旅伴不在場的地方不幫——面具舞會（上流的權謀）、宮廷的事、當了角鬥士。
        var ball = LifeCatalog.Default.Events.First(e => e.Id == "SC5_03");
        var court = LifeCatalog.Default.Events.First(e => e.Id == "K3_01");
        var road = LifeCatalog.Default.Events.First(e => e.Id == "W1_02");
        Assert.True(s.CompanionAwayForTest(ball));
        Assert.True(s.CompanionAwayForTest(court));
        Assert.True(s.CompanionAwayForTest(LifeCatalog.Default.Events.First(e => e.Id == "S2_023"))); // 宮廷的禮儀課
        Assert.False(s.CompanionAwayForTest(road));
        s.Character.Flags.Add("角鬥士");
        Assert.True(s.CompanionAwayForTest(road));
        Assert.Null(s.HelperForTest("威嚇"));
    }

    [Fact]
    public void AFallenParentIsKnownToEvents()
    {
        // 15-1（2026-12-30）：父母家道中落之後，寫家裡的田、生意、分家的事件用 `父親落魄=否` 排除。
        var s = Born();
        var father = s.Character.People.FirstOrDefault(p => p.Kin == "父親" && p.Alive);
        if (father is null)
            return;
        Assert.True(s.HoldsForTest("父親落魄=否"));
        father.RankBeforeFall = father.Rank;
        father.Rank = "流民";
        Assert.True(s.HoldsForTest("父親落魄=是"));
        father.Rank = father.RankBeforeFall; // 接回家、恢復了身分
        Assert.True(s.HoldsForTest("父親落魄=否"));
        father.Rank = "流民";
        father.Alive = false;
        Assert.True(s.HoldsForTest("父親落魄=否"));
    }

    [Fact]
    public void YourSpouseSharesYourHouseholdAndNotYourFathersName()
    {
        // 人-5、人-1（2026-12-31）：伯爵夫人「聽說丈夫家道中落，睡在橋洞底下」，丈夫和父親同名。
        var s = Born();
        s.ApplyForTest("標記:已婚");
        var spouse = s.Character.People.First(p => p.Kin == "配偶" && p.Name == s.Character.Spouse);
        Assert.True(s.LivesWithYouForTest(spouse));
        var given = (string name) => name.Split('·')[0];
        foreach (var kin in s.Character.People.Where(p => p.Alive && p.Kin is "父親" or "手足"))
            Assert.NotEqual(given(kin.Name), given(spouse.Name));
    }

    [Fact]
    public void FleeingWithYourFamilyMakesThemVagrantsToo()
    {
        // 承-26（2026-12-31）：帶著家人逃難，父母也成了流民，之後不會再「為了田地、房子」分家產。
        var s = Born();
        var father = s.Character.People.FirstOrDefault(p => p.Kin == "父親" && p.Alive);
        if (father is null || father.Rank is "流民" or "奴隸" or "")
            return;
        var before = father.Rank;
        s.FamilyFallsForTest();
        Assert.Equal("流民", father.Rank);
        Assert.Equal(before, father.RankBeforeFall);
        Assert.True(s.HoldsForTest("父親落魄=是"));
    }

    [Fact]
    public void NewPeopleAvoidTheGivenNamesOfYourFamily()
    {
        // 人-1（2026-12-30）：配偶和姊妹都叫希雅——新的人名字盡量不和家人、戀人、後宮重複。
        var s = Born();
        var family = s.Character.People.Where(p => p.Alive && p.Kin.Length > 0).ToList();
        foreach (var p in family)
            Assert.True(s.GivenTaken(p.Name.Split('·')[0] + "·某某"));
        Assert.True(s.GivenTaken(s.Character.Name));
        Assert.False(s.GivenTaken("（沒人用的名字）·某某"));
        var mother = family.FirstOrDefault(p => p.Kin == "母親");
        if (mother is null || family.Count(p => p.Name.Split('·')[0] == mother.Name.Split('·')[0]) > 1
            || s.Character.Name.Split('·')[0] == mother.Name.Split('·')[0])
            return;
        mother.Alive = false;
        Assert.False(s.GivenTaken(mother.Name.Split('·')[0] + "·某某"));
    }

    [Fact]
    public void SomeoneOfAnotherRaceAgesLikeTheirOwnKind()
    {
        // 人-1（2026-12-30）：精靈小時候的人類玩伴寫成人類、照人類的歲數算（之前記成精靈，一百歲還在辦婚禮）。
        var s = Born();
        s.ApplyForTest("結識:朋友:測試玩伴:男:矮人");
        var friend = Assert.Single(s.Character.People, p => p.Name == "測試玩伴");
        Assert.Equal("矮人", friend.Race);
        Assert.Equal(DemoTempSex.Male, friend.Sex);
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("結識:朋友::男:半獸人", "測試"));
        Assert.Equal(new LifeEffect("結識", "朋友::男:人類", 0), LifeEffect.Parse("結識:朋友::男:人類", "測試"));
    }

    [Fact]
    public void TheCounterpartMustFitTheEvent()
    {
        // 人-6a（2026-12-30）：已經成婚的朋友不會又「要成婚了」。
        var s = Born();
        for (var i = 0; i < 400 && s.Age < s.AdultYears + 2 && !s.Ended; i++)
            s.Choose(0);
        s.ApplyForTest("結識:朋友:測試新郎:男");
        var groom = Assert.Single(s.Character.People, p => p.Name == "測試新郎");
        var wedding = LifeCatalog.Default.Events.First(e => e.Id == "KF3_04");
        Assert.Contains(wedding.Conditions, c => c.Key == "對方" && c.Value == "未婚");
        Assert.True(s.CounterpartFitsForTest(wedding));
        foreach (var other in s.Character.People.Where(p => p.Relation is "朋友" or "摯友"))
            other.Spouse = "某某·測試";
        Assert.False(s.CounterpartFitsForTest(wedding));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("對方:有錢", "測試"));
    }

    [Fact]
    public void FondCompanionsRememberYouInTheEpilogue()
    {
        // 承-24a（2026-12-30）：旅伴的結局看好感（柏德之門 3）。
        var s = Born();
        Assert.Equal("後來各走各的路。", s.CompanionEndingForTest("莉恩", false));
        s.ApplyForTest($"計數:旅伴好感+{LifeSession.TempEpilogueFondness}");
        Assert.Contains("歌", s.CompanionEndingForTest("莉恩", false), StringComparison.Ordinal);
        Assert.StartsWith("一直陪你走到了最後。", s.CompanionEndingForTest("莉恩", true), StringComparison.Ordinal);
        Assert.Equal("一直陪你走到了最後。", s.CompanionEndingForTest("霍爾特", true));
    }

    [Fact]
    public void PeopleSurviveASave()
    {
        var s = Born();
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.CanSave);
        s.ApplyForTest("結識:導師:布蘭:男");
        var folder = Path.Combine(Path.GetTempPath(), "nw-people-" + Guid.NewGuid().ToString("N"));
        try
        {
            LifeSave.Save(s, folder);
            var back = LifeSave.Load(folder);
            Assert.Equal(s.Character.People.Count, back.Character.People.Count);
            var brann = Assert.Single(back.Character.People, p => p.Name == "布蘭");
            Assert.Equal("導師", brann.Relation);
            Assert.Equal(DemoTempSex.Male, brann.Sex);
            Assert.Contains(back.FamilyTree(), l => l.Contains("布蘭", StringComparison.Ordinal));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void StoryChainsFindANamedPersonUntilHeDies()
    {
        // 人-8：人物:名字。
        var s = Born();
        Assert.False(s.HoldsForTest("人物:艾德溫"));
        s.ApplyForTest("結識:朋友:路人:男;結識:朋友:艾德溫:男");
        Assert.True(s.HoldsForTest("人物:艾德溫"));
        s.PresentForTest(new LifeEvent("測試鏈", "成年", null, 1, false, LifeCondition.ParseList("人物:艾德溫", "測試"), "兄弟", "{人物}來了。",
            new[] { new LifeEventOption(1, "好", Array.Empty<LifeCondition>(), null, 0, LifeEffect.ParseList("好感+30", "測試"), "", Array.Empty<LifeEffect>(), "") }));
        Assert.Contains(s.Prompt.Lines, l => l.Contains("艾德溫來了", StringComparison.Ordinal) || l.Contains("[[人物:艾德溫]]來了", StringComparison.Ordinal));
        var edwin = Assert.Single(s.Character.People, p => p.Name == "艾德溫");
        s.Choose(0);
        Assert.Contains(edwin.Memories, m => m.Contains("〈兄弟〉", StringComparison.Ordinal)); // 選出的是他，不是路人
        Assert.DoesNotContain(s.Character.People.Single(p => p.Name == "路人").Memories, m => m.Contains("〈兄弟〉", StringComparison.Ordinal));
        s.ApplyForTest("結識:朋友:艾德溫:男;人物死亡:測試");
        Assert.False(s.HoldsForTest("人物:艾德溫"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("人物:", "測試"));
    }

    [Fact]
    public void BadPeopleSyntaxIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("結識:師父", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("結識:朋友:某人:狗", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.Parse("關係:路人", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("關係:路人", "測試"));
        Assert.Equal("好感", LifeEffect.Parse("好感+10", "測試").Key);
        Assert.Equal("關係", LifeCondition.Parse("關係:宿敵|對手", "測試").Key);
    }
}
