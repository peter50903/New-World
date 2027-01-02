using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 時-15、時-25、時-26（2026-12-27 遊玩反饋第 24、25 條）：世界事件一段一件、挑有關的；故事線與重心先排。</summary>
public sealed class StoryPriorityTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·線", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        h.FrozenWorld = true;
        return h;
    }

    [Fact]
    public void AtMostOneWorldEventEachPeriod()
    {
        var s = Adult();
        for (var i = 0; i < 30; i++)
        {
            var queued = s.QueueWithFlagsForTest(2, "國度開戰", "魔物來襲", "篡位", "新知識", "天災");
            Assert.True(queued.Count(e => e.Conditions.Any(c => c.Key == "世界") && !LifeSession.MonsterPooled(e.Id)) <= LifeSession.TempWorldEventsPerPeriod,
                string.Join("、", queued.Select(e => e.Id)));
        }
    }

    [Fact]
    public void QueuedEventsAreCheckedAgainWhenTheirTurnComes()
    {
        // 態-25（2026-12-31 讀完整人生）：同一段裡先被賣進鬥技場，排好的〈缺個拉風箱的〉輪到時就不出現。
        var s = Adult();
        var forge = LifeCatalog.Default.Events.First(e => e.Id == "CR1_A");
        Assert.False(s.DroppedWhenDueForTest(forge));
        s.ApplyForTest("標記:角鬥士");
        Assert.True(s.DroppedWhenDueForTest(forge));
        s.ApplyForTest("移除標記:角鬥士");
        Assert.False(s.DroppedWhenDueForTest(forge));
        // 2027-01-02：奴隸版〈買下你的鐵匠〉只給奴隸。
        Assert.True(s.DroppedWhenDueForTest(LifeCatalog.Default.Events.First(e => e.Id == "CR1_A·2")));
        // 同一段裡先認識了戀人，排好的〈異族的戀人〉（無關係:戀人）就不出現。
        var lover = LifeCatalog.Default.Events.First(e => e.Id == "R1_X6");
        Assert.False(s.DroppedWhenDueForTest(lover));
        s.ApplyForTest("結識:戀人");
        Assert.True(s.DroppedWhenDueForTest(lover));
        // 2027-01-02：同一段裡守城立功撤銷了通緝令，排好的〈追捕〉就不出現。
        var manhunt = LifeCatalog.Default.Events.First(e => e.Id == "W1_07");
        s.ApplyForTest("通緝");
        Assert.False(s.DroppedWhenDueForTest(manhunt));
        s.ApplyForTest("赦免");
        Assert.True(s.DroppedWhenDueForTest(manhunt));
    }

    [Fact]
    public void FreshMarksMakeThreadsAndNearbyTroubleIsAlwaysYours()
    {
        var s = Adult();
        var wolf = LifeCatalog.Default.Events.First(e => e.Id == "TL1_02");
        Assert.False(s.ThreadForTest(LifeCatalog.Default.Events.First(e => e.Id == "J5_07")));
        s.ApplyForTest("標記:養著幼狼");
        var cub = LifeCatalog.Default.Events.Where(e => e.Conditions.Any(c => c is { Key: "標記", Value: "養著幼狼" }) && e.Weight < LifeSession.RouteWeight).ToList();
        Assert.All(cub, e => Assert.True(s.ThreadForTest(e), e.Id));
        Assert.False(s.ThreadForTest(wolf)); // 路線事件另外排（時-18）
        var siege = LifeCatalog.Default.Events.First(e => e.Id == "S3_034"); // 世界:魔物來襲
        Assert.True(s.WorldRelevantForTest(siege));
        var news = LifeCatalog.Default.Events.First(e => e.Id == "J5_31"); // 新的規矩：誰都一樣的消息
        Assert.False(s.WorldRelevantForTest(news));
        // 時-25（2026-12-31）：在這裡被通緝，追捕的事是進行中的故事線——只算通緝令貼出來的頭 10 年。
        var hunt = LifeCatalog.Default.Events.First(e => e.Id == "W1_07");
        s.ApplyForTest("通緝");
        Assert.True(s.ThreadForTest(hunt));
        s.PassYearsForTest(s.Race.Years(LifeSession.TempThreadYears) + 1);
        Assert.True(s.WantedHere);
        Assert.False(s.ThreadForTest(hunt));
        // 時-27b（2026-12-31）：寫 `近事:` 的事件也是進行中的故事線；搬家的 `近事:剛遷居` 除外。
        var camp = LifeCatalog.Default.Events.First(e => e.Id == "EC256");
        var winter = LifeCatalog.Default.Events.First(e => e.Id == "W1_03");
        var r = Adult();
        r.ApplyForTest("標記:叛軍");
        Assert.True(r.ThreadForTest(camp));
        r.ApplyForTest("遷居:鄰近");
        Assert.False(r.ThreadForTest(winter));
    }
    [Fact]
    public void PastMattersComeBackYearsLater()
    {
        // 時-27：往事:名稱＝記號拿到滿 3 年；回聲事件都有人給記號。
        var s = Adult();
        s.ApplyForTest("標記:神殿之友");
        Assert.False(s.HoldsForTest("往事:神殿之友"));
        s.PassYearsForTest(LifeSession.TempEchoYears * 2);
        Assert.True(s.HoldsForTest("往事:神殿之友"));
        Assert.False(s.HoldsForTest("往事:沒拿過的記號"));
        // 時-27a：多年往事＝滿 10 年（當年的孩子長大了）。
        Assert.False(s.HoldsForTest("多年往事:神殿之友"));
        s.PassYearsForTest(LifeSession.TempLongEchoYears);
        Assert.True(s.HoldsForTest("多年往事:神殿之友"));
        var echoes = LifeCatalog.Default.Events.Where(e => e.Id.StartsWith("EC", StringComparison.Ordinal)).ToList();
        Assert.True(echoes.Count >= 20);
        Assert.All(echoes, e => Assert.True(s.Fated(e), e.Id));
        // 時-27：逃兵、叛徒、告密者的往事都有回聲事件，也都有選項會給這個記號。
        foreach (var mark in new[] { "逃兵", "叛徒", "告密者" })
        {
            Assert.Contains(echoes, e => e.Conditions.Any(c => c.Key == "往事" && c.Value == mark));
            Assert.Contains(LifeCatalog.Default.Events.SelectMany(e => e.Options), o => o.Success.Concat(o.Failure).Any(f => f.Key == "標記" && f.Target == mark));
        }
    }

    [Fact]
    public void ParentsAliveConditionAndDeathEffect()
    {
        // 15-1（2026-12-28）：父親=在世|過世、母親=在世|過世；過世:父親 真的記成去世、寫進生平。
        LifeSession? s = null;
        for (ulong start = 1; start <= 8 && s is null; start++)
        {
            var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
            var t = LifeSession.Start(NewLifeStarter.Start(options), options);
            if (t.Character.People.Any(p => p.Alive && p.Kin == "父親"))
                s = t;
        }
        Assert.NotNull(s);
        Assert.True(s!.HoldsForTest("父親=在世"));
        Assert.False(s.HoldsForTest("父親=過世"));
        s.ApplyForTest("過世:父親");
        Assert.True(s.HoldsForTest("父親=過世"));
        Assert.DoesNotContain(s.Character.People, p => p.Alive && p.Kin == "父親");
        Assert.Contains(s.Character.Biography, line => line.Contains("父親", StringComparison.Ordinal) && line.Contains("過世", StringComparison.Ordinal));
        s.ApplyForTest("過世:父親"); // 已經過世：沒有作用
    }
}
