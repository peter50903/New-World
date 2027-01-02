using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 教-1～教-10：邪教。</summary>
public sealed class CultTests
{
    private static LifeSession Adult()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·測", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void TheEndingSaysWhatYouLeftBehind()
    {
        // 承-29（2027-01-02）：結算畫面的「你留下的」——邪教、通緝令；沒留下什麼就不寫這一節。
        var s = Adult();
        Assert.Empty(s.LegacyLinesForTest());
        s.ApplyForTest("創教:殺戮;計數:信徒+7;通緝");
        var lines = s.LegacyLinesForTest().Select(LifeText.Plain).ToList();
        Assert.Equal("── 你留下的 ──", lines[1]);
        var cult = Assert.Single(lines, l => l.Contains(s.Character.Cult!.Name, StringComparison.Ordinal));
        Assert.Contains("還有 7 個信徒", cult);
        Assert.Contains(s.Character.Cult!.Real ? "一直在聽" : "始終沒有回應", cult);
        Assert.Contains(lines, l => l.Contains("還貼著通緝你的告示", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryCultHasItsGodFeatAndRealFaithDoctrines()
    {
        Assert.Equal(new[] { "淫邪", "貪婪", "殺戮", "腐朽", "死亡", "謊言", "暴食" }, Cults.All.Select(c => c.Cult));
        foreach (var c in Cults.All)
        {
            Assert.NotNull(LifeCatalog.Default.Describe("邪神", c.God));
            Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("專長", c.Feat)), c.Feat);
            if (c.Tenet.Length > 0)
                Assert.NotEqual(c.Tenet, DemoFaiths.EntryName(c.Tenet));
            Assert.All(c.Doctrines, d => Assert.NotEqual(d, DemoFaiths.EntryName(d)));
        }
        Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("稱號", "邪教教主")));
        Assert.True(LifeCatalog.Default.Glossary.ContainsKey(("稱號", "審判官")));
    }

    [Fact]
    public void JoinTakeOverRevealAndLeave()
    {
        var s = Adult();
        Assert.True(s.HoldsForTest("邪教=無"));
        Assert.False(s.HoldsForTest("邪教=任何"));
        s.ApplyForTest("入教:淫邪");
        var cult = s.Character.Cult!;
        Assert.Equal(("淫邪", "信徒"), (cult.Cult, cult.Role));
        Assert.EndsWith("紅帳會", cult.Name, StringComparison.Ordinal);
        Assert.True(s.HoldsForTest("邪教=淫邪"));
        Assert.True(s.HoldsForTest("邪教=任何"));
        Assert.True(s.HoldsForTest("邪教身分=信徒"));
        Assert.True(s.HoldsForTest("邪神=未知"));
        Assert.True(s.HoldsForTest(cult.Real ? "邪神暗=真" : "邪神暗=假"));
        Assert.Contains("真假未明", s.CultLine(), StringComparison.Ordinal);

        s.ApplyForTest("揭曉");
        Assert.True(s.HoldsForTest(cult.Real ? "邪神=真" : "邪神=假"));
        s.ApplyForTest("奪教;計數:信徒+12");
        Assert.True(s.HoldsForTest("邪教身分=教主"));
        Assert.Contains("信徒 12", s.CultLine(), StringComparison.Ordinal);

        // 教-3、教-6：存檔帶著邪教；叛教之後不在任何邪教裡。
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.Equal((cult.Cult, "教主", cult.Name, cult.Real, true), (back.Character.Cult!.Cult, back.Character.Cult.Role, back.Character.Cult.Name, back.Character.Cult.Real, back.Character.Cult.Revealed));

        s.ApplyForTest("叛教");
        Assert.Null(s.Character.Cult);
        Assert.True(s.HoldsForTest("邪教=無"));
        Assert.True(s.HoldsForTest("標記:叛教者"));
        Assert.Equal(0, s.Character.Counters.GetValueOrDefault("信徒"));

        s.ApplyForTest("計數:剿滅邪教+3");
        Assert.Contains("邪教剋星", s.Character.Deeds);
    }

    [Fact]
    public void TheRealityOfTheGodIsSometimesTrueSometimesFalse()
    {
        var s = Adult();
        var seen = new HashSet<bool>();
        for (var i = 0; i < 40 && seen.Count < 2; i++)
        {
            s.ApplyForTest("創教:隨機");
            var cult = s.Character.Cult!;
            seen.Add(cult.Real);
            // 教-12：真的邪神才賜下專長。
            var had = s.Character.Feats.Contains(cult.God.Feat);
            s.ApplyForTest("邪神恩賜");
            Assert.Equal(had || cult.Real, s.Character.Feats.Contains(cult.God.Feat));
        }
        Assert.Equal(2, seen.Count);
        Assert.Equal("教主", s.Character.Cult!.Role);
    }

    [Fact]
    public void AGreatCultIsWrittenIntoTheWorldAndCanBePurged()
    {
        // 教-4：成了大教派就寫回世界，成為真的異端信仰；教-8：之後可以肅清。
        var tried = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 8 })
        {
            var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
            var s = LifeSession.Start(NewLifeStarter.Start(options), options);
            for (var i = 0; i < 300 && !s.Ended && (s.DraftingTraits || s.Age < s.AdultYears); i++)
                s.Choose(0);
            if (s.Ended)
                continue;
            s.ApplyForTest($"創教:殺戮;計數:信徒+{Cults.Scale}");
            var name = s.Character.Cult!.Name;
            Assert.Equal(name, s.Character.CultWritten);
            Assert.Contains("邪教教主", s.Character.Deeds);
            var decree = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Cult);
            Assert.Equal($"{name}|DOC_WAR|RDW_WARRIOR_FAITH|殺戮", decree.Policy);
            s.ApplyForTest("計數:信徒+10");
            Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Cult); // 一生一次

            var home = s.Here;
            for (var i = 0; i < 20 && !s.Ended && s.World.Culture.Faith.Faiths.All(f => f.Name != name); i++)
                s.Choose(0);
            var faith = s.World.Culture.Faith.Faiths.FirstOrDefault(f => f.Name == name);
            tried.Add($"人生 {start}：信仰 {(faith is null ? "沒有" : faith.Id)}、從 {home} 到 {s.Here}、結束 {s.Ended}");
            if (faith is null || s.Ended || s.Here != home)
                continue;
            Assert.Contains("RDW_WARRIOR_FAITH", faith.Doctrines);
            Assert.Contains("DOC_WAR", faith.Tenets);
            Assert.Equal(home, faith.FounderSettlementId);
            if (!s.HoldsForTest("當地邪教=殺戮"))
                continue;
            Assert.True(s.HoldsForTest("當地邪教=任何"));
            // 教-8：之後的人可以加入當地的邪教（同一個名字），也可以肅清它。
            s.ApplyForTest("叛教;入教:當地");
            Assert.Equal((name, "殺戮", "信徒"), (s.Character.Cult!.Name, s.Character.Cult.Cult, s.Character.Cult.Role));
            s.ApplyForTest("肅清當地邪教");
            var purge = Assert.Single(s.World.Decrees, d => d.Kind == DemoDecreeKind.Purge && d.Policy == name);
            for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < purge.Week; i++)
                s.Choose(0);
            if (s.Here != home || s.Ended)
                continue;
            Assert.True(s.HoldsForTest("當地邪教=無"));
            return;
        }
        Assert.Fail(string.Join("；", tried));
    }

    [Fact]
    public void FollowersRecruitOnTheirOwnAndABigCultIsHardToHide()
    {
        // 教-4：每段照信徒數增加 3%（越接近 300 越慢），越大長得越快，也越容易曝光；信徒不是教主的就不長。
        var s = Adult();
        s.ApplyForTest("入教:淫邪;計數:信徒+40");
        s.GrowCultForTest();
        Assert.Equal(40, s.Character.Counters["信徒"]);
        s.ApplyForTest("奪教");
        for (var i = 0; i < 40; i++)
            s.GrowCultForTest();
        Assert.InRange(s.Character.Counters["信徒"], 90, 160); // 40 段 × 3%（越近 300 越慢）≈ 100
        Assert.True(s.Character.Counters.GetValueOrDefault("曝光") > 0);
        Assert.Contains(s.Character.Counters["信徒"] >= Cults.Scale ? "（大教派）" : "（教團）", s.CultLine(), StringComparison.Ordinal);
        s.Character.Counters["信徒"] = Cults.TempGrowthCap;
        s.GrowCultForTest();
        Assert.Equal(Cults.TempGrowthCap, s.Character.Counters["信徒"]); // 到上限就不再自己長
        Assert.Contains("（大教派）", s.CultLine(), StringComparison.Ordinal);
    }

    [Fact]
    public void BadCultTextIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("邪教=色慾", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeCondition.Parse("邪神=也許", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("入教:色慾", "測試"));
        Assert.Throws<InvalidDataException>(() => LifeEffect.ParseList("創教:", "測試"));
    }
}
