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
        var tourney = LifeCatalog.Default.Events.Single(e => e.Id == "W1_08"); // 懸賞告示：「懸賞」，沒有身分條件（2026-12-31：〈城裡的比武大會〉改寫成好馬和金幣，不再是平民口吻）
        s.Character.Rank = "男爵";
        Assert.Contains(Coherence.Check(s, tourney), n => n.Kind == "平民處境給了貴族");
        s.Character.Rank = "農民";
        Assert.DoesNotContain(Coherence.Check(s, tourney), n => n.Kind == "平民處境給了貴族");

        // 2026-12-24：流民沒有家。
        var ruins = LifeCatalog.Default.Events.Single(e => e.Id == "J4_04"); // 廢墟裡的家：「你家」
        s.Character.Rank = "流民";
        Assert.Contains(Coherence.Check(s, ruins), n => n.Kind == "處境與身分不合");
        s.Character.Rank = "農民";
        Assert.DoesNotContain(Coherence.Check(s, ruins), n => n.Kind == "處境與身分不合");

        var report = Coherence.Run(new CoherenceOptions { Lives = 2, PrehistoryYears = 20, Transcripts = 1 });
        Assert.Contains("## 可疑的事件", report, StringComparison.Ordinal);
        Assert.Contains("## 人生重心的事件佔多少", report, StringComparison.Ordinal);
        Assert.Contains("### 第 1 生", report, StringComparison.Ordinal);
    }
}
