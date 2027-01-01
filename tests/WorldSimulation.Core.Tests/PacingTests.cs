using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 時-14、時-15：不要作業感太強——同一個事件一生最多兩次，同一種世界局勢隔幾年才再帶出事件。</summary>
public sealed class PacingTests
{
    private static LifeSession Born(ulong start = 5)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        return LifeSession.Start(NewLifeStarter.Start(options), options);
    }

    [Fact]
    public void NoEventComesUpMoreThanTwiceInALife()
    {
        var s = Born();
        for (var i = 0; i < 500 && !s.Ended; i++)
            s.Choose(0);
        Assert.NotEmpty(s.Character.SeenEvents);
        Assert.All(s.Character.SeenEvents.Where(id => !LifeCatalog.Default.ProgressEvents.Contains(id) && !LifeCatalog.Default.Texts.ContainsKey(id)),
            id => Assert.InRange(s.TimesSeen(id), 1, LifeSession.TempTimesPerLife));
        // 時-14（2026-12-24）：累積的日常每個版本平均最多 2 次（各版本合起來 2 × 版本數）。
        Assert.All(s.Character.SeenEvents.Where(id => LifeCatalog.Default.ProgressEvents.Contains(id) && !LifeCatalog.Default.RouteEvents.Contains(id) && !id.Contains('·')),
            id => Assert.InRange(s.TimesSeen(id), 1, LifeSession.TempTimesPerLife * LifeCatalog.Default.Texts.GetValueOrDefault(id, 1)));
    }

    [Fact]
    public void AOnceInALifeEventIsOnceForAllItsVersions()
    {
        // 時-24（2026-12-30）：初遇莉恩時各走各的，之後不會又在別的人生重心「初遇」她一次。
        var s = Born();
        var first = LifeCatalog.Default.Events.First(e => e.Id == "B01");
        var other = LifeCatalog.Default.Events.First(e => e.Id == "B01·3");
        Assert.True(first.Once && other.Once);
        Assert.False(s.OnceUsedUp(other));
        s.PresentForTest(first);
        Assert.True(s.OnceUsedUp(first));
        Assert.True(s.OnceUsedUp(other));
    }

    [Fact]
    public void ChoresThatAddUpWaitSixYearsAndRunOut()
    {
        // 時-14（2026-12-24）：累積計數的日常（不是路線的一步）各版本合起來隔 6 年，一生最多 2 × 版本數次。
        var catalog = LifeCatalog.Default;
        string Pool(string id) => LifeSession.IsVersion(id) ? id[..id.IndexOf('·')] : id;
        var chores = 0;
        foreach (var start in new ulong[] { 5, 6, 7 })
        {
            var s = Born(start);
            var days = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            s.OnPresent = (e, _) =>
            {
                if (!catalog.ProgressEvents.Contains(e.Id) || catalog.RouteEvents.Contains(e.Id) || e.Id.Contains('·') && !LifeSession.IsVersion(e.Id))
                    return;
                if (!days.TryGetValue(Pool(e.Id), out var list))
                    days[Pool(e.Id)] = list = new List<int>();
                list.Add(s.WorldDay);
            };
            for (var i = 0; i < 1500 && !s.Ended; i++)
                s.Choose(0);
            var gap = LifeSession.TempChoreAgainDays * s.Race.HalfYearsPerPeriod;
            foreach (var (pool, seen) in days)
            {
                chores++;
                Assert.True(seen.Count <= LifeSession.TempTimesPerLife * catalog.Texts.GetValueOrDefault(pool, 1), $"{pool} 出現了 {seen.Count} 次");
                for (var k = 1; k < seen.Count; k++)
                    Assert.True(seen[k] - seen[k - 1] >= gap, $"{pool} 隔了 {seen[k] - seen[k - 1]} 天就又出現");
            }
        }
        Assert.True(chores > 0, "三生都沒有遇到累積的日常");
    }

    [Fact]
    public void TheSameEventWaitsFifteenYearsBeforeComingBack()
    {
        // 時-14（2026-12-23）：同一個事件第二次出現至少隔 15 年；世界事件一生一次；魔物池整池一生最多 4 次。
        foreach (var start in new ulong[] { 5, 6, 7 })
        {
            var s = Born(start);
            var days = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            s.OnPresent = (e, _) =>
            {
                if (!days.TryGetValue(e.Id, out var list))
                    days[e.Id] = list = new List<int>();
                list.Add(s.WorldDay);
            };
            for (var i = 0; i < 1500 && !s.Ended; i++)
                s.Choose(0);
            var gap = LifeSession.TempAgainDays * s.Race.HalfYearsPerPeriod;
            foreach (var (id, seen) in days.Where(x => x.Value.Count > 1 && !x.Key.Contains('·') && !LifeCatalog.Default.VersionPools.Contains(x.Key) && !LifeCatalog.Default.ProgressEvents.Contains(x.Key)))
            {
                Assert.True(seen[1] - seen[0] >= gap, $"{id} 隔了 {seen[1] - seen[0]} 天就又出現");
                Assert.True(seen[1] - seen[0] <= LifeSession.TempAgainMaxDays, $"{id} 隔了 {seen[1] - seen[0]} 天才又出現"); // 時-14（2027-01-02）：最多隔 40 年
            }
            // 世界事件一生只出現一次。
            foreach (var (id, seen) in days.Where(x => !x.Key.Contains('·') && LifeCatalog.Default.Events.First(e => e.Id == x.Key).Conditions.Any(c => c.Key == "世界")))
                Assert.True(seen.Count <= LifeSession.TempWorldTimesPerLife, $"世界事件 {id} 出現了 {seen.Count} 次");
            foreach (var pool in days.Keys.Where(id => id.Contains('·') && !LifeSession.IsVersion(id)).GroupBy(id => id[..id.IndexOf('·')]))
                Assert.True(pool.Sum(id => days[id].Count) <= LifeSession.TempPoolTimesPerLife, $"{pool.Key} 整池出現太多次");
            // 時-24：同一件事的各版本合起來算（推進路線的不限次數）。
            string Pool(string id) => LifeSession.IsVersion(id) ? id[..id.IndexOf('·')] : id;
            foreach (var same in days.Keys.GroupBy(Pool).Where(g => g.Any(LifeSession.IsVersion) && !g.Any(LifeCatalog.Default.ProgressEvents.Contains)))
            {
                var all = same.SelectMany(id => days[id]).OrderBy(d => d).ToList();
                Assert.True(all.Count <= LifeSession.TempTimesPerLife, $"{same.Key} 各版本合起來出現了 {all.Count} 次");
                if (all.Count > 1)
                    Assert.True(all[1] - all[0] >= gap, $"{same.Key} 的版本隔了 {all[1] - all[0]} 天就又出現");
            }
        }
    }

    [Fact]
    public void StepsOnARouteCanRepeat()
    {
        // 時-14：搶地盤直到地盤>=3 才能割據一方（開國之君）——推進路線的事件不受一生兩次的限制。
        var progress = LifeCatalog.Default.ProgressEvents;
        Assert.Contains("D1_B3", progress);
        // 2026-12-24：沒走到就一直來的是路線的一步（不限次數）；其他累積計數的日常有間隔與上限。
        var steps = LifeCatalog.Default.RouteEvents;
        Assert.Contains("D1_B3", steps);   // 計數:地盤<3
        Assert.Contains("D1_B3·2", steps);
        Assert.Contains("U1_01", steps);   // 計數:勝場<3
        Assert.Contains("S3_009", steps);  // 無標記:勇者同盟
        Assert.Contains("CL2_01", steps);  // 晉升時要付掉的功勞（賜封領地要 功勞>=12，受封扣掉）
        Assert.Contains("PF1_06", progress);
        Assert.DoesNotContain("PF1_06", steps); // 求子的婦人：累積信仰的日常
        Assert.True(steps.IsSubsetOf(progress));
        Assert.DoesNotContain(progress, id => LifeCatalog.Default.Events.First(e => e.Id == id).Once);
        Assert.DoesNotContain(progress, id => LifeCatalog.Default.Events.First(e => e.Id == id).Conditions.Any(c => c.Key == "世界"));
        // 人-8c：只有旅伴選項（標記:名字同行）會加好感的世界事件，不算推進路線（〈假幣〉不再一生來好幾次）。
        Assert.DoesNotContain("SJ1_04", progress);
        Assert.Contains("BC1_02", progress); // 旅伴自己的事件照舊累積好感
    }

    [Fact]
    public void TheSameWorldSituationRestsAfterBringingAnEvent()
    {
        var s = Born();
        var war = LifeCatalog.Default.Events.Where(e => e.Conditions.Any(c => c.Key == "世界" && c.Value == "國度開戰")).ToList();
        Assert.True(war.Count >= 2);
        Assert.False(s.Resting(war[1]));
        s.PresentForTest(war[0]);
        Assert.True(s.Resting(war[1])); // 剛打過仗的消息，五年內不會再來一個
        var other = LifeCatalog.Default.Events.First(e => e.Conditions.Any(c => c.Key == "世界") && e.Conditions.All(c => c.Key != "世界" || c.Value != "國度開戰"));
        Assert.False(s.Resting(other));
    }

    [Fact]
    public void TheFocusIsKeptUntilYouWantToChangeIt()
    {
        // 時-5：人生重心選了就沿用，每 5 年提醒一次；介-22：按了「換人生重心」，下一段開始時重選。
        var s = Born();
        for (var i = 0; i < 200 && s.Prompt.Title != "人生重心" && !s.Ended; i++)
            s.Choose(0);
        Assert.Equal("人生重心", s.Prompt.Title);
        s.Choose(1);
        var startAge = s.Age;
        var focusPrompts = 0;
        var log = new List<string>();
        for (var i = 0; i < 150 && !s.Ended && s.Age < startAge + 12; i++)
        {
            if (s.Prompt.Title == "人生重心")
            {
                focusPrompts++;
                Assert.StartsWith("照舊・", s.Prompt.Choices[0].Text, StringComparison.Ordinal);
            }
            log.AddRange(s.Choose(0));
        }
        Assert.InRange(focusPrompts, 1, 3); // 12 年裡大約提醒兩次，不是每半年一次
        // 時-21：收支合成一句，平靜的時光不會每半年一句（12 年 24 段，句子少於段數）。
        var summaries = log.Count(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^這.{1,8}你.*收入")); // 這半年／這一年半／這 2 年……（看種族）
        Assert.InRange(summaries, 1, 23);

        for (var i = 0; i < 100 && (s.Prompt.Title == "人生重心" || s.CanSave == false) && !s.Ended; i++)
            s.Choose(0);
        if (s.Ended)
            return;
        s.RequestFocusChange();
        Assert.True(s.FocusChangeRequested);
        for (var i = 0; i < 20 && s.Prompt.Title != "人生重心" && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.Ended || s.Prompt.Title == "人生重心");
        Assert.False(s.FocusChangeRequested);
    }

    [Fact]
    public void ALifeSavedOnAnEventScreenContinuesExactlyTheSame()
    {
        // 介-10：事件畫面也能存，讀回一字不差、之後的發展一樣。
        var a = Born(7);
        for (var i = 0; i < 400 && !(a.CanSave && a.Prompt.Title != "人生重心") && !a.Ended; i++)
            a.Choose(0);
        Assert.True(a.CanSave);
        Assert.NotEqual("人生重心", a.Prompt.Title);
        var (life, world) = LifeSave.Export(a);
        var b = LifeSave.Import(life, world);
        Assert.Equal(a.Prompt.Title, b.Prompt.Title);
        Assert.Equal(a.Prompt.Lines, b.Prompt.Lines);
        Assert.Equal(a.Prompt.Choices, b.Prompt.Choices);
        var logA = new List<string>();
        var logB = new List<string>();
        for (var i = 0; i < 60 && !a.Ended; i++)
        {
            logA.AddRange(a.Choose(i % a.Prompt.Choices.Count));
            logB.AddRange(b.Choose(i % b.Prompt.Choices.Count));
            Assert.Equal(a.Prompt.Lines, b.Prompt.Lines);
        }
        Assert.Equal(logA, logB);
        Assert.Equal(a.Character.Biography, b.Character.Biography);
    }

    [Fact]
    public void CountsSurviveASave()
    {
        var s = Born();
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.CanSave);
        var war = LifeCatalog.Default.Events.First(e => e.Conditions.Any(c => c.Key == "世界" && c.Value == "國度開戰"));
        s.PresentForTest(war);
        var folder = Path.Combine(Path.GetTempPath(), "nw-pacing-" + Guid.NewGuid().ToString("N"));
        try
        {
            // PresentForTest 之後畫面是事件，存檔要在可以存的時候：先選掉它。
            for (var i = 0; i < 50 && !s.CanSave && !s.Ended; i++)
                s.Choose(0);
            Assert.True(s.CanSave);
            LifeSave.Save(s, folder);
            var back = LifeSave.Load(folder);
            Assert.Equal(s.TimesSeen(war.Id), back.TimesSeen(war.Id));
            Assert.Equal(s.Character.SeenEvents.Select(s.TimesSeen).ToArray(), s.Character.SeenEvents.Select(back.TimesSeen).ToArray());
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
