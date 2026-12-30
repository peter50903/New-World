using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 時-20：人生的機緣——每個事件只是「有機會遇到」。</summary>
public sealed class FateTests
{
    private static LifeSession Born(ulong start)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        return LifeSession.Start(NewLifeStarter.Start(options), options);
    }

    private static bool Exempt(LifeEvent e)
        => e.Weight >= LifeSession.RouteWeight && e.Conditions.All(c => c.Key != "世界")
            || e.Conditions.Any(c => c.Key is "標記" or "往事" or "多年往事" or "人物" || c.Op == "=" && c.Key is "種族" or "出身" || c.Key == "宿敵" && c.Value is "歸來" or "背叛");

    [Fact]
    public void AboutFortyPercentOfEventsAreClosedForALife()
    {
        var s = Born(3);
        var events = LifeCatalog.Default.Events.Where(e => !Exempt(e)).ToList();
        var closed = events.Count(e => !s.Fated(e));
        var share = 100.0 * closed / events.Count;
        Assert.InRange(share, LifeSession.TempFateClosedPercent - 8, LifeSession.TempFateClosedPercent + 8);
    }

    [Fact]
    public void ChainFollowUpsNamedPeopleAndRoutesAreNeverClosed()
    {
        var s = Born(3);
        Assert.All(LifeCatalog.Default.Events.Where(Exempt), e => Assert.True(s.Fated(e), e.Id));
    }

    [Fact]
    public void DifferentLivesHaveDifferentFatesButOneLifeKeepsItsOwn()
    {
        var a = Born(3);
        var b = Born(11);
        var events = LifeCatalog.Default.Events.Where(e => !Exempt(e)).ToList();
        Assert.NotEqual(events.Select(a.Fated).ToArray(), events.Select(b.Fated).ToArray());
        Assert.Equal(events.Select(a.Fated).ToArray(), events.Select(a.Fated).ToArray());

        for (var i = 0; i < 400 && !a.CanSave && !a.Ended; i++)
            a.Choose(0);
        Assert.True(a.CanSave);
        var folder = Path.Combine(Path.GetTempPath(), "nw-fate-" + Guid.NewGuid().ToString("N"));
        try
        {
            LifeSave.Save(a, folder);
            var back = LifeSave.Load(folder);
            Assert.Equal(events.Select(a.Fated).ToArray(), events.Select(back.Fated).ToArray()); // 存檔讀檔不變
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ALifeStillGetsItsEventsEveryPeriod()
    {
        // 排不滿時，遇不到的事件補上：一生還是有很多選擇。
        var s = Born(5);
        for (var i = 0; i < 300 && !s.Ended; i++)
            s.Choose(0);
        Assert.True(s.ChoicesMade >= 100 || s.Ended);
    }
}
