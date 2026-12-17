using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 參-11：自動試玩。</summary>
public sealed class PlaytestTests
{
    [Fact]
    public void PlaytestRunsManyLivesWithoutCrashingAndIsReproducible()
    {
        var options = new PlaytestOptions { Lives = 24, Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20 };
        var report = Playtest.Run(options);
        Assert.Equal(24, report.Lives);
        Assert.Empty(report.Crashes);
        var md = report.ToMarkdown();
        foreach (var section in new[] { "## 崩潰與卡住", "## 一生", "## 結局", "## 從沒出現的事件", "## 事件出現過、選項卻從沒出現", "## 記號", "## 人物與宿敵", "## 人生有多像", "## 一生的體感" })
            Assert.Contains(section, md, StringComparison.Ordinal);
        Assert.True(report.NeverSeen.Count < LifeCatalog.Default.Events.Count); // 至少有事件出現過
        Assert.Equal(md, Playtest.Run(options).ToMarkdown()); // 同樣的設定＝同樣的報告
    }

    [Fact]
    public void PlaytestContinuesAsChildren()
    {
        // 參-14：一生結束後接續子女——各代都算一個人生，報告有家族一節。
        var report = Playtest.Run(new PlaytestOptions { Lives = 12, Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, Generations = 3 });
        Assert.Empty(report.Crashes);
        Assert.True(report.Lives >= 12);
        var md = report.ToMarkdown();
        Assert.Contains("## 家族", md, StringComparison.Ordinal);
        Assert.Contains("家族延續（最多 3 代）", md, StringComparison.Ordinal);
    }

    [Fact]
    public void LivePlaytestWithRulersWritesBackToTheWorld()
    {
        // 參-13：會動的世界＋君主開局——每個人生自己的世界副本，建國即位寫回世界；跑滿段數收尾不算卡住。
        var report = Playtest.Run(new PlaytestOptions { Lives = 2, Seed = 7, PrehistoryYears = 20, Live = true, Rulers = true, LivePeriods = 3 });
        Assert.Empty(report.Crashes);
        var md = report.ToMarkdown();
        Assert.Contains("會動的世界", md, StringComparison.Ordinal);
        Assert.Contains("即位", md, StringComparison.Ordinal);
        Assert.Contains("卡住 0", report.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void ParallelLivePlaytestMatchesSequential()
    {
        // 參-23：會動的世界同時跑好幾個人生（各自一份世界），報告依人生順序合併，和一個一個跑的逐字相同。
        var options = new PlaytestOptions { Lives = 5, Seed = 5, PrehistoryYears = 30, Live = true, Rulers = true, LivePeriods = 6, Generations = 2 };
        var sequential = Playtest.Run(options);
        var parallel = Playtest.Run(options with { Parallel = 3 });
        Assert.Empty(sequential.Crashes);
        Assert.Equal(sequential.Summary, parallel.Summary);
        Assert.Equal(sequential.ToMarkdown(), parallel.ToMarkdown());
    }
}
