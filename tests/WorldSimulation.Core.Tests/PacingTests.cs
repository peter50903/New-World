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
        Assert.All(s.Character.SeenEvents.Where(id => !LifeCatalog.Default.ProgressEvents.Contains(id)),
            id => Assert.InRange(s.TimesSeen(id), 1, LifeSession.TempTimesPerLife));
    }

    [Fact]
    public void StepsOnARouteCanRepeat()
    {
        // 時-14：搶地盤直到地盤>=3 才能割據一方（開國之君）——推進路線的事件不受一生兩次的限制。
        var progress = LifeCatalog.Default.ProgressEvents;
        Assert.Contains("D1_B3", progress);
        Assert.DoesNotContain(progress, id => LifeCatalog.Default.Events.First(e => e.Id == id).Once);
        Assert.DoesNotContain(progress, id => LifeCatalog.Default.Events.First(e => e.Id == id).Conditions.Any(c => c.Key == "世界"));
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
