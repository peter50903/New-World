using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 承-3～承-6：子女、繼承人與接續。</summary>
public sealed class HeirTests
{
    private static LifeSession Ruler()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        s.ApplyForTest("身分:男爵;建國");
        return s;
    }

    [Fact]
    public void BirthsAndLossesAreNamedChildren()
    {
        var s = Ruler();
        Assert.False(s.HoldsForTest("子女>=1"));
        s.ApplyForTest("生子;生子");
        Assert.Equal(2, s.LivingChildren.Count);
        Assert.True(s.HoldsForTest("子女>=2"));
        Assert.False(s.HoldsForTest("成年子女>=1"));
        Assert.All(s.LivingChildren, k => Assert.EndsWith("·" + DemoNames.FamilyOf(s.Character.Name), k.Name, StringComparison.Ordinal));
        Assert.Equal(2, s.LivingChildren.Select(k => k.Name).Distinct().Count());
        s.ApplyForTest("夭折");
        Assert.Single(s.LivingChildren);
        Assert.Equal(2, s.Character.Children.Count);
    }

    [Fact]
    public void HeirInheritsEstateRankAndThrone()
    {
        var s = Ruler();
        var day = s.WorldDay;
        s.Character.Children.Add(new ChildInfo { Name = "長子·測", Sex = DemoTempSex.Male, BirthWorldDay = day - (s.AdultYears + 4) * 365 });
        s.Character.Children.Add(new ChildInfo { Name = "長女·測", Sex = DemoTempSex.Female, BirthWorldDay = day - (s.AdultYears + 6) * 365 });
        s.Character.Gold = 900;
        s.Character.BadFame = 8;
        s.ApplyForTest("道具:父親的舊劍");
        Assert.True(s.HoldsForTest("成年子女>=2"));
        var heir = Assert.IsType<ChildInfo>(s.LawHeir);
        var here = s.Here;
        var rank = s.Character.Rank;
        s.ApplyForTest("死亡:測試");

        var h = LifeSession.ContinueAs(s, heir);
        Assert.Equal(heir.Name, h.Character.Name);
        Assert.Equal(heir.AgeAt(day), h.Age);
        Assert.Equal(900, h.Character.Gold);
        Assert.Equal(rank, h.Character.Rank);
        Assert.Contains("父親的舊劍", h.Character.Items);
        Assert.Equal(4, h.Character.BadFame);
        Assert.True(h.HoldsForTest("標記:家族仇敵"));
        Assert.True(h.HoldsForTest("標記:繼承者"));
        Assert.Contains(h.World.Decrees, d => d.Kind == DemoDecreeKind.Crown && d.Person == heir.Name && d.SettlementId == here);
        Assert.Contains(here, h.RuledSettlements);
        Assert.Equal("接續", h.Prompt.Title);
        Assert.True(h.DraftingTraits); // 生-12：接續的子女也重新挑特質
        while (h.DraftingTraits)
            h.Choose(0);
        Assert.True(h.CanSave); // 已經成年：直接選人生重心
        Assert.Equal(heir.AgeAt(day), h.Age);

        // 承-6：存檔帶著子女。
        h.ApplyForTest("生子");
        var (life, world) = LifeSave.Export(h);
        Assert.Single(LifeSave.Import(life, world).LivingChildren);
    }

    [Fact]
    public void OtherChildGetsAShareAndPlaysOnFromTheirAge()
    {
        var s = Ruler();
        var day = s.WorldDay;
        // 兩個 5 歲的雙胞胎（一男一女）：不論繼承法是什麼，總有一個不是繼承人。
        s.Character.Children.Add(new ChildInfo { Name = "兄·測", Sex = DemoTempSex.Male, BirthWorldDay = day - 5 * 365 });
        s.Character.Children.Add(new ChildInfo { Name = "妹·測", Sex = DemoTempSex.Female, BirthWorldDay = day - 5 * 365 });
        s.Character.Gold = 900;
        s.ApplyForTest("道具:父親的舊劍");
        var other = s.LivingChildren.First(k => k != s.LawHeir);
        s.ApplyForTest("死亡:測試");
        var y = LifeSession.ContinueAs(s, other);
        Assert.Equal(5, y.Age);
        Assert.Equal(450, y.Character.Gold);
        Assert.Empty(y.Character.Items);
        Assert.Equal("騎士", y.Character.Rank);
        Assert.False(y.HoldsForTest("標記:家族仇敵"));
        Assert.DoesNotContain(y.World.Decrees, d => d.Kind == DemoDecreeKind.Crown && d.Person == other.Name);
        while (y.DraftingTraits) // 生-12
            y.Choose(0);
        Assert.True(y.Age > 5); // 從 5 歲接著過童年
        Assert.Throws<ArgumentException>(() => LifeSession.ContinueAs(s, new ChildInfo { Name = "陌生人·測", Sex = DemoTempSex.Male, BirthWorldDay = day }));
    }

    [Fact]
    public void NewLifeInTheSameWorldKeepsWhatTheLastOneLeft()
    {
        var s = Ruler();
        Assert.Throws<InvalidOperationException>(() => LifeSession.NewLifeInSameWorld(s, 9));
        s.ApplyForTest("死亡:測試");
        var n = LifeSession.NewLifeInSameWorld(s, 9);
        Assert.Same(s.World, n.World);
        Assert.Equal(0, n.Age);
        Assert.Contains(n.World.Decrees, d => d.Kind == DemoDecreeKind.Independence && d.Cause.Contains(s.Character.Name, StringComparison.Ordinal));
        Assert.Contains(n.World.Decrees, d => d.Kind == DemoDecreeKind.Passing && d.Person == s.Character.Name);
        Assert.Equal("新的一生", n.Prompt.Title);
    }

    [Fact]
    public void OnlyAnOppositeSexSpouseBearsYourChildren()
    {
        // 承-12（2026-12-30）：和配偶生孩子的事件看配偶的性別；同性的配偶可以收養。
        var s = Ruler();
        Assert.True(s.HoldsForTest("配偶=無"));
        s.ApplyForTest("標記:已婚");
        var mate = s.Character.People.Single(p => p.Name == s.Character.Spouse);
        Assert.True(s.HoldsForTest(mate.Sex == s.Character.Sex ? "配偶=同性" : "配偶=異性"));
        s.Character.People.Remove(mate);
        s.Character.People.Add(new Person { Name = mate.Name, Sex = s.Character.Sex, Race = mate.Race, Kin = "配偶", BirthWorldDay = mate.BirthWorldDay });
        Assert.True(s.HoldsForTest("配偶=同性"));
        Assert.False(s.HoldsForTest("配偶=異性"));
        Assert.Contains(LifeCatalog.Default.Events.First(e => e.Id == "H1_02").Conditions, c => c.Key == "配偶" && c.Value == "異性");
    }

    [Fact]
    public void AMotherDoesNotGiveBirthTwiceInAYear()
    {
        // 承-28（2027-01-01）：夫妻之間生孩子的事件要等最小的孩子滿一歲。
        var s = Ruler();
        Assert.True(s.HoldsForTest("嬰孩<1"));
        s.ApplyForTest("生子");
        Assert.False(s.HoldsForTest("嬰孩<1"));
        foreach (var id in new[] { "A_F02", "A_F02·2", "H1_01", "H1_02" })
            Assert.Contains(LifeCatalog.Default.Events.First(e => e.Id == id).Conditions, c => c.Key == "嬰孩" && c.Op == "<" && c.Value == "1");
    }

    [Fact]
    public void TownFolkDoNotElectAVillageHead()
    {
        // 時-29（2027-01-02）：住在城裡的人不選村長、不護送村裡的糧車；鄉下與城裡各有各的版本。
        var s = Ruler();
        var town = s.HoldsForTest("聚落=城裡");
        Assert.NotEqual(town, s.HoldsForTest("聚落=鄉下"));
        Assert.Equal(town, s.HoldsForTest("聚落=城鎮|城市|首都"));
        Assert.Contains(LifeCatalog.Default.Events.First(e => e.Id == "SC3_01").Conditions, c => c.Key == "聚落" && c.Value == "鄉下");
        Assert.Contains(LifeCatalog.Default.Events.First(e => e.Id == "SC3_01·2").Conditions, c => c.Key == "聚落" && c.Value == "城裡");
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("聚落=小鎮", "測試"));
    }

    [Fact]
    public void ARulerHoldsCourt()
    {
        // 權-10（2027-01-02 讀完整人生：在位五十年只遇到一件國事）：朝會事件一定遇得到，在位時大約每年先排一件。
        var s = Ruler();
        Assert.True(s.HoldsForTest("在位=是"));
        var court = LifeCatalog.Default.Events.Where(LifeSession.StateAffair).ToList();
        Assert.True(court.Count >= 30);
        Assert.All(court, e => Assert.True(s.Fated(e), e.Id));
        Assert.False(LifeSession.StateAffair(LifeCatalog.Default.Events.First(e => e.Id == "CL3_01"))); // 掌璽大臣的缺：在國王底下當差的人才有
        Assert.Contains(LifeCatalog.Default.Events.First(e => e.Id == "CL3_01").Conditions, c => c.Key == "在位" && c.Value == "否");
    }

    [Fact]
    public void ASlaveWorksWhereTheyAre()
    {
        // 態-28（2027-01-02）：奴隸在哪裡做工看所在聚落附近，同一個地方一直是同一種活。
        var s = Ruler();
        var work = s.SlaveWork();
        Assert.Contains(work, LifeSession.SlaveWorks);
        Assert.True(s.HoldsForTest("做工=" + work));
        Assert.Equal(1, LifeSession.SlaveWorks.Count(w => s.HoldsForTest("做工=" + w)));
        Assert.Equal(work, s.SlaveWork());
        foreach (var (id, where) in new[] { ("J2_08", "礦坑"), ("J2_07", "田莊"), ("J2_06·5", "碼頭"), ("S4_006", "田莊|宅邸") })
            Assert.Contains(LifeCatalog.Default.Events.First(e => e.Id == id).Conditions, c => c.Key == "做工" && c.Value == where);
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("做工=牧場", "測試"));
    }

    [Fact]
    public void AnEngagementIsBrokenWhenYouFall()
    {
        // 承-25（2026-12-30）：落魄成流民，婚約就被退了。
        var s = Ruler();
        s.ApplyForTest("標記:有婚約");
        var lines = s.ApplyForTest("降為:流民");
        Assert.DoesNotContain("有婚約", s.Character.Flags);
        Assert.Contains(lines, l => l.Contains("退了婚約", StringComparison.Ordinal));
    }

    [Fact]
    public void AWantedLordDoesNotRunTheEstate()
    {
        // 態-26（2026-12-30）：在自己的地方被通緝的貴族，城堡與宮廷的日子先停下來。
        var s = Ruler();
        var estate = LifeCatalog.Default.Events.First(e => e.Id == "WK2_17"); // 王室的帳：身分=王族
        var anyone = LifeCatalog.Default.Events.First(e => e.Id == "A_F03"); // 老友的債：誰都會遇到
        Assert.False(s.FugitiveLordForTest(estate));
        s.ApplyForTest("通緝");
        if (!s.WantedHere)
            return;
        Assert.True(s.FugitiveLordForTest(estate));
        Assert.False(s.FugitiveLordForTest(anyone));
        Assert.True(s.FugitiveLordForTest(LifeCatalog.Default.Events.First(e => e.Id == "CT1_06"))); // 試毒者：地位>=4，也是城堡裡的日子
        var manhunt = LifeCatalog.Default.Events.First(e => e.Id == "W1_07·4"); // 2027-01-01：追捕·4 寫給通緝中的貴族，不擋
        Assert.False(s.FugitiveLordForTest(manhunt));
        Assert.True(LifeSession.AboutWanted(manhunt));
        Assert.True(LifeSession.AboutWanted(LifeCatalog.Default.Events.First(e => e.Id == "W1_11"))); // 通緝=此地|他國
        Assert.False(LifeSession.AboutWanted(anyone));
        Assert.True(s.Relevance(LifeCatalog.Default.Events.First(e => e.Id == "W1_08")) >= LifeSession.TempWantedWeight); // 懸賞告示：通緝中多遇
    }

    [Fact]
    public void ALordAwayFromHomeDoesNotRunTheEstate()
    {
        // 態-27（2026-12-31 讀完整人生：逃離龍火的男爵，三十年後還在管領地的歉收）：生在貴族家的人離開了家鄉，城堡與領地的事先停下來。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3, Status = BirthStatus.Noble };
        LifeSession s;
        try
        {
            s = LifeSession.Start(NewLifeStarter.Start(options), options);
        }
        catch (InvalidOperationException)
        {
            return; // 這個世界沒有貴族可以出生的地方
        }
        s.ApplyForTest("身分:男爵");
        var harvest = LifeCatalog.Default.Events.First(e => e.Id == "CL3_10"); // 管家拿著帳本來問：講領地
        var feast = LifeCatalog.Default.Events.First(e => e.Id == "TR2_05"); // 異國的宴會：上流，可是不講領地
        var birth = s.Here;
        Assert.False(s.AwayLordForTest(harvest));
        s.ApplyForTest("遷居:鄰近");
        if (s.Here == birth)
            return;
        Assert.True(s.AwayLordForTest(harvest));
        Assert.False(s.AwayLordForTest(feast));
        foreach (var id in new[] { "RS5_02", "WT3_06", "SC4_03" }) // 2027-01-01：馴犬人、牆上的劍、你辦的宴會也是自己家的事
            Assert.True(s.AwayLordForTest(LifeCatalog.Default.Events.First(e => e.Id == id)), id);
        Assert.True(s.DroppedWhenDueForTest(harvest));
        Assert.False(s.AwayLordForTest(LifeCatalog.Default.Events.First(e => e.Id == "NB3_01"))); // 管家的信：寫給離鄉的貴族 // 同一段裡搬走了，排好的也不出現
        s.ApplyForTest("遷居:家鄉");
        Assert.False(s.AwayLordForTest(harvest));
    }

    [Fact]
    public void TheEpilogueSaysHowFarYouCame()
    {
        // 承-27（2026-12-31）：結算時一句話說完這一生的起落。
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var start = s.Character.Rank;
        Assert.EndsWith($"一輩子都是{start}。", s.TrajectoryForTest());
        s.Character.Biography.Add("30 歲：身分成為流民。");
        s.Character.Biography.Add("35 歲：母親測試·母親在戰場上立了功，受封為男爵。"); // 家人的消息不算自己的起落
        s.Character.Biography.Add("40 歲：受封為騎士。");
        s.Character.Rank = "騎士";
        var line = s.TrajectoryForTest();
        Assert.Contains("做過流民", line);
        Assert.DoesNotContain("男爵", line);
        Assert.EndsWith(SocialRank.Level(start) < SocialRank.Level("騎士") ? "最後做到了騎士。" : "最後是騎士。", line);
    }

    [Fact]
    public void YearsOfMarriageAreCounted()
    {
        // 時-25（2026-12-31）：剛辦完婚禮不會又「補辦一場喜宴」——`往事:已婚` 看成婚的日子。
        var s = Ruler();
        s.ApplyForTest("配偶:測試·伴侶;標記:已婚");
        Assert.False(s.HoldsForTest("往事:已婚"));
        s.PassYearsForTest(LifeSession.TempEchoYears * 2);
        Assert.True(s.HoldsForTest("往事:已婚"));
    }

    [Fact]
    public void MarriageNamesTheSpouseAndTheFamilyTreeShowsTheLine()
    {
        var s = Ruler();
        s.ApplyForTest("標記:已婚");
        var spouse = Assert.IsType<string>(s.Character.Spouse);
        Assert.Contains('·', spouse);
        Assert.Contains(s.Character.Biography, l => l.Contains($"與{spouse}成婚", StringComparison.Ordinal));
        // 承-14：一夫一妻的地方，已婚就不能再成婚；喪偶之後才可以。
        s.MarriageNormForTest = "一夫一妻";
        s.ApplyForTest("配偶:莉恩");
        Assert.Equal(spouse, s.Character.Spouse);
        s.ApplyForTest("移除標記:已婚;標記:喪偶;配偶:莉恩");
        Assert.False(s.Character.People.Single(p => p.Name == spouse).Alive);
        Assert.Equal("莉恩", s.Character.Spouse);
        Assert.True(s.HoldsForTest("標記:已婚"));

        var day = s.WorldDay;
        s.Character.Children.Add(new ChildInfo { Name = "長子·測", Sex = DemoTempSex.Male, BirthWorldDay = day - (s.AdultYears + 4) * 365 });
        s.ApplyForTest("死亡:測試");
        var parentName = s.Character.Name;
        var h = LifeSession.ContinueAs(s, s.LivingChildren[0]);
        var ancestor = Assert.Single(h.Character.Ancestors);
        Assert.Equal(parentName, ancestor.Name);
        Assert.Equal("測試", ancestor.Cause);
        Assert.Contains("莉恩", new[] { h.Character.Birth.Father.Name, h.Character.Birth.Mother.Name });
        var tree = h.FamilyTree();
        Assert.Contains("── 先祖 ──", tree);
        Assert.Contains(tree, l => l.Contains(parentName, StringComparison.Ordinal) && l.StartsWith("第 1 代", StringComparison.Ordinal));
        Assert.Contains("── 子女 ──", tree);
        Assert.NotEmpty(h.Timeline());

        // 承-10：再接一代，先祖累積。
        h.ApplyForTest("生子");
        h.ApplyForTest("死亡:測試二");
        var g = LifeSession.ContinueAs(h, h.LivingChildren[0]);
        Assert.Equal(new[] { parentName, h.Character.Name }, g.Character.Ancestors.Select(a => a.Name));
    }

    [Fact]
    public void SpouseAndAncestorsSurviveASave()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.CanSave);
        s.ApplyForTest("配偶:莉恩");
        s.Character.Ancestors.Add(new AncestorInfo("老祖·測", DemoTempSex.Male, "人類", "農民", 70, "年老", new[] { "壽終正寢" }));
        var folder = Path.Combine(Path.GetTempPath(), "nw-family-" + Guid.NewGuid().ToString("N"));
        try
        {
            LifeSave.Save(s, folder);
            var back = LifeSave.Load(folder);
            Assert.Equal("莉恩", back.Character.Spouse);
            var a = Assert.Single(back.Character.Ancestors);
            Assert.Equal("老祖·測", a.Name);
            Assert.Equal(new[] { "壽終正寢" }, a.Deeds);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
