using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>介-27：Godot 冒煙測試的那條人生（種子 1、小地圖、前史 10 年、第 1 個人生、一律選第一個）選 40 次之內要出現變化標籤。</summary>
public sealed class SmokePathTests
{
    [Fact]
    public void TheSmokeLifeShowsChangeTags()
    {
        var options = new NewLifeOptions { Seed = 1, MapSize = DemoMapSize.Small, PrehistoryYears = 10, StartNumber = 1 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var path = new List<string>();
        var tags = 0;
        for (var i = 0; i < 40 && !s.Ended; i++)
        {
            var before = LifeSnapshot.Of(s);
            var title = s.Prompt.Title;
            var choice = s.Prompt.Choices[0].Text;
            s.Choose(0);
            var changes = before.Changes(s);
            tags += changes.Count;
            path.Add($"{title}→{LifeText.Plain(choice)}（{changes.Count}）");
        }
        Assert.True(tags > 0, $"結束 {s.Ended}、死因 {s.Character.CauseOfDeath}：" + string.Join("；", path));
    }
}
