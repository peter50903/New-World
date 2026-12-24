using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 介-32：選完先看結果——結果和過場分開，童年的近況放在下一件事的標題之前。</summary>
public sealed class InterludeTests
{
    [Fact]
    public void ResultsComeBeforeTheInterludeAndChildhoodNewsLeadTheNextEvent()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var calls = 0;
        s.OnResolved = () => calls++;
        var summaryAfterSplit = false;
        for (var i = 0; i < 400 && !s.Ended; i++)
        {
            if (s.Prompt.Lead is { Count: > 0 } lead && s.Age < LifeSession.TempHearsayAge)
                Assert.DoesNotContain(lead, l => l.Contains("你聽說", StringComparison.Ordinal));
            if (s.Prompt.Lead is { Count: > 0 } shown)
                Assert.DoesNotContain(s.Prompt.Lines, l => shown.Contains(l)); // 近況不再夾在事件裡
            var before = calls;
            var result = s.Choose(0);
            Assert.Equal(before + 1, calls); // 每次選擇剛好一個「結果算完」的時刻
            Assert.InRange(s.OutcomeLines, 0, result.Count);
            Assert.DoesNotContain(result.Take(s.OutcomeLines), l => l.Contains("金幣，開銷", StringComparison.Ordinal));
            summaryAfterSplit |= result.Skip(s.OutcomeLines).Any(l => l.Contains("金幣，開銷", StringComparison.Ordinal));
        }
        Assert.True(summaryAfterSplit, "平靜時光的總結應該在結果之後的過場裡");
    }
}
