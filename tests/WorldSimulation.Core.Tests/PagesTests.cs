using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 介-11、介-13：分頁資料與存檔欄位摘要。</summary>
public sealed class PagesTests
{
    private static LifeSession Adult()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 60, StartNumber = 3 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        for (var i = 0; i < 400 && !s.CanSave && !s.Ended; i++)
            s.Choose(0);
        return s;
    }

    [Fact]
    public void DeedBoardListsEveryDeedAndMarksTheDoneOnes()
    {
        var s = Adult();
        s.ApplyForTest("道具:真龍之心");
        var board = s.DeedBoard;
        Assert.Equal(LifeSession.DeedNames, board.Select(d => d.Name));
        Assert.Contains(("傳奇之器", true), board);
        Assert.Contains(("成為真神", false), board);
        Assert.Contains(s.LifeStats(), l => l.StartsWith("交手", StringComparison.Ordinal));
    }

    [Fact]
    public void WorldDigestIsShortAndShowsTheRealms()
    {
        var s = Adult();
        var digest = s.WorldDigest();
        Assert.StartsWith("第 ", digest[0], StringComparison.Ordinal);
        Assert.Contains("── 列國 ──", digest);
        Assert.Contains("── 近年大事 ──", digest);
        Assert.True(digest.Count <= 4 + 2 + LifeSession.TempDigestRealms + 1 + 2 + LifeSession.TempDigestEvents);
    }

    [Fact]
    public void PeekReadsTheSlotWithoutTheWorld()
    {
        var s = Adult();
        var folder = Path.Combine(Path.GetTempPath(), "nw-peek-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.Null(LifeSave.Peek(folder));
            LifeSave.Save(s, folder);
            var peek = Assert.IsType<SaveSummary>(LifeSave.Peek(folder));
            Assert.Equal(s.Character.Name, peek.Name);
            Assert.Equal(s.Age, peek.Age);
            Assert.Equal(s.Character.Rank, peek.Rank);
            LifeSave.Delete(folder);
            Assert.Null(LifeSave.Peek(folder));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
