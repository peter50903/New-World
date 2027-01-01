using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 時-24：同一件事的不同版本——共用冷卻與次數，輪著出現。</summary>
public sealed class VersionTests
{
    private const string Events = """
        編號,階段,重心,權重,只發生一次,條件,標題,內容
        TV_01,成年,休養生息,400,否,,院子裡的柴,你劈了一下午的柴。
        TV_01·2,成年,休養生息,400,否,,院子裡的柴,柴堆倒了，你重新堆了一遍。
        TV_01·3,成年,休養生息,400,否,,院子裡的柴,鄰家的孩子來幫你搬柴。
        TV_G,成年,休養生息,1,否,計數:測試柴>=99,堆滿的柴房,柴房堆滿了。
        """;

    private const string Options = """
        事件,序號,選項,條件,檢定,難度,成功效果,成功文字,失敗效果,失敗文字
        TV_01,1,劈柴,,,,計數:測試柴+1,你劈完了。,,
        TV_01·2,1,堆柴,,,,計數:測試柴+1,你堆好了。,,
        TV_01·3,1,一起搬,,,,計數:測試柴+1,你們搬完了。,,
        TV_G,1,看著柴房,,,,,你很滿意。,,
        """;

    [Fact]
    public void VersionsTakeTurnsAndShareTheCooldown()
    {
        Assert.True(LifeSession.IsVersion("TV_01·2"));
        Assert.False(LifeSession.IsVersion("M0_01·哥布林"));
        Assert.False(LifeSession.IsVersion("TV_01"));
        var catalog = LifeCatalog.LoadWithExtra(new[] { ("events_TV.csv", Events) }, new[] { ("event_options_TV.csv", Options) });
        Assert.Contains("TV_01", catalog.VersionPools);
        // 這一生是照「選第一個」走完的：事件內容變了，路就會不同（2027-01-01：繼承人淪為奴隸、重心變成做苦工，就遇不到休養生息）。
        // 所以試幾個開局，找到一生遇到三次以上的，再看輪替與冷卻。
        var notes = new List<string>();
        foreach (var start in new ulong[] { 3, 5, 7, 9, 11 })
        {
            var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
            var s = LifeSession.Start(NewLifeStarter.Start(options), options, catalog);
            var son = new ChildInfo { Name = "成年子·柴", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 2) * 365 };
            s.Character.Children.Add(son);
            s.ApplyForTest("死亡:測試");
            var h = LifeSession.ContinueAs(s, son);
            var seen = new List<(string Id, int Day)>();
            h.OnPresent = (e, _) =>
            {
                if (e.Id.StartsWith("TV_01", StringComparison.Ordinal))
                    seen.Add((e.Id, h.WorldDay));
            };
            for (var i = 0; i < 600 && !h.Ended && seen.Count < 6; i++)
            {
                var rest = h.Prompt.Title == "人生重心" ? h.Prompt.Choices.ToList().FindIndex(c => c.Text.Contains("休養生息", StringComparison.Ordinal)) : -1;
                if (rest < 0 && h.Prompt.Title == "人生重心")
                    rest = h.Prompt.Choices.ToList().FindIndex(c => c.Text.Contains("脫離組織", StringComparison.Ordinal) || c.Text.Contains("抽身而退", StringComparison.Ordinal)); // 加入了組織、投身大事就先離開
                h.Choose(rest >= 0 ? rest : 0);
            }
            if (seen.Count < 3)
            {
                notes.Add($"開局 {start}：只出現了 {seen.Count} 次（{h.Age} 歲，{(h.Ended ? "已死" : "還活著")}，重心 {h.Focus}，{h.Character.Rank}）");
                continue;
            }
            // 前三次是三個不同的版本，之後也不會連續兩次是同一個版本。
            Assert.Equal(3, seen.Take(3).Select(x => x.Id).Distinct().Count());
            for (var i = 1; i < seen.Count; i++)
            {
                Assert.NotEqual(seen[i - 1].Id, seen[i].Id);
                Assert.True(seen[i].Day - seen[i - 1].Day >= LifeSession.TempRepeatCooldownDays * h.Race.HalfYearsPerPeriod, "版本共用冷卻");
            }
            return;
        }
        Assert.True(false, string.Join("；", notes));
    }
}
