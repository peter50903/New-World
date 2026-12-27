using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 市-9（2026-12-27 遊玩反饋第 26 條）：流浪商人——稀有、極稀有，有時傳說；驗貨、殺價、贗品。</summary>
public sealed class WandererTests
{
    private static LifeSession Adult(ulong start = 3)
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        var son = new ChildInfo { Name = "成年子·商", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    [Fact]
    public void StockIsRareAndSometimesLegendaryButNeverAnArtifact()
    {
        var legend = 0;
        for (var i = 0; i < 200; i++)
        {
            var stock = Wanderer.Stock(LifeCatalog.Default, $"測試|{i}");
            Assert.Equal(3, stock.Count);
            Assert.All(stock, g => Assert.Contains(LifeCatalog.Default.Glossary[("道具", g.Name)].Rarity, new[] { "稀有", "極稀有", "傳說" }));
            if (stock.Any(g => LifeCatalog.Default.Glossary[("道具", g.Name)].Rarity == "傳說"))
                legend++;
        }
        Assert.InRange(legend, 40, 110);
        Assert.Equal(Wanderer.Stock(LifeCatalog.Default, "同一次"), Wanderer.Stock(LifeCatalog.Default, "同一次"));
    }

    [Fact]
    public void VerifyThenBuy()
    {
        var s = Adult();
        s.Character.Gold = 10000;
        s.DieForTest = 20;
        s.PresentForTest(LifeCatalog.Default.Events.First(e => e.Id == Wanderer.MeetEvent));
        s.Choose(0); // 仔細驗貨
        while (s.Prompt.Title != "篷車裡的貨")
            s.Choose(0);
        var buy = s.Prompt.Choices.ToList().FindIndex(c => LifeText.Plain(c.Text).StartsWith("買下", StringComparison.Ordinal));
        Assert.True(buy >= 0, string.Join(" / ", s.Prompt.Choices.Select(c => c.Text)));
        // 存檔讀回時，買貨的選項照樣在。
        var (life, world) = LifeSave.Export(s);
        var back = LifeSave.Import(life, world);
        Assert.Equal(s.Prompt.Choices.Count, back.Prompt.Choices.Count);
        var name = LifeText.Plain(back.Prompt.Choices[buy].Text);
        var before = back.Character.Gold;
        back.Choose(buy);
        Assert.True(back.Character.Gold < before);
        Assert.Contains(back.Character.Items, i => name.Contains(i, StringComparison.Ordinal)); // 驗過貨，買到的是真貨
        Assert.DoesNotContain(Wanderer.HereMark, back.Character.Flags);
    }
}
