using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 介-10：人生存檔。</summary>
public sealed class LifeSaveTests
{
    private static int Pick(LifeSession s, ulong n) => (int)((n * 2654435761UL + 7UL) % (ulong)s.Prompt.Choices.Count);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALifeSavedAtAFocusPromptContinuesExactlyTheSame(bool preparedAhead)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var a = LifeSession.Start(NewLifeStarter.Start(options), options);
        Assert.False(a.CanSave); // 開場畫面不能存
        Assert.Throws<InvalidOperationException>(() => LifeSave.Export(a));
        var n = 0UL;
        var focus = 0;
        while (!a.Ended)
        {
            if (a.CanSave && ++focus == 3)
                break;
            a.Choose(Pick(a, n++));
        }
        Assert.True(a.CanSave, "第三次選人生重心前就死了");
        if (preparedAhead)
            a.PrepareWorld(); // 時-10：背景先算下一段的世界，再存檔
        var (life, world) = LifeSave.Export(a);
        var b = LifeSave.Import(life, world);
        Assert.Equal(a.Prompt.Title, b.Prompt.Title);
        Assert.Equal(a.Prompt.Lines, b.Prompt.Lines);
        Assert.Equal(a.Character.Abilities, b.Character.Abilities);
        // 讀回再存，角色的部分一字不差（世界雜湊另外比）。
        static string WithoutHash(string json) => System.Text.RegularExpressions.Regex.Replace(json, "\"WorldSha256\": \"[0-9a-f]*\"", "");
        Assert.Equal(WithoutHash(life), WithoutHash(LifeSave.Export(b).Life));

        var logA = new List<string>();
        var logB = new List<string>();
        for (var i = 0; i < 80 && !a.Ended; i++, n++)
        {
            logA.AddRange(a.Choose(Pick(a, n)));
            logB.AddRange(b.Choose(Pick(b, n)));
            Assert.Equal(a.Prompt.Lines, b.Prompt.Lines);
        }
        Assert.Equal(logA, logB);
        Assert.Equal(a.Character.Biography, b.Character.Biography);
        Assert.Equal(a.World.CommittedWeeks, b.World.CommittedWeeks);
        Assert.Equal(a.Ended, b.Ended);
    }

    [Fact]
    public void SavesGoToAFolderAndCanBeDeleted()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 6 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        for (var n = 0UL; !s.CanSave && !s.Ended; n++)
            s.Choose(Pick(s, n));
        var folder = Path.Combine(Path.GetTempPath(), "nw-life-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(LifeSave.Exists(folder));
            LifeSave.Save(s, folder);
            Assert.True(LifeSave.Exists(folder));
            var back = LifeSave.Load(folder);
            Assert.Equal(s.Character.Name, back.Character.Name);
            Assert.Equal(s.Age, back.Age);
            Assert.Equal(s.Year, back.Year);
            LifeSave.Delete(folder);
            Assert.False(LifeSave.Exists(folder));
            Assert.Throws<InvalidDataException>(() => LifeSave.Import("{\"Version\":99}", "{}"));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
