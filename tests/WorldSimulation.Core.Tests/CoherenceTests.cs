using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 參-24：銜接檢查器。</summary>
public sealed class CoherenceTests
{
    [Fact]
    public void FlagsCommonerSituationsForNoblesAndWritesAReport()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var tourney = LifeCatalog.Default.Events.Single(e => e.Id == "G09"); // 比武大會：賞金，沒有身分條件
        s.Character.Rank = "男爵";
        Assert.Contains(Coherence.Check(s, tourney), n => n.Kind == "平民處境給了貴族");
        s.Character.Rank = "農民";
        Assert.DoesNotContain(Coherence.Check(s, tourney), n => n.Kind == "平民處境給了貴族");

        var report = Coherence.Run(new CoherenceOptions { Lives = 2, PrehistoryYears = 20, Transcripts = 1 });
        Assert.Contains("## 可疑的事件", report, StringComparison.Ordinal);
        Assert.Contains("## 人生重心的事件佔多少", report, StringComparison.Ordinal);
        Assert.Contains("### 第 1 生", report, StringComparison.Ordinal);
    }
}
