using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 介-30：場景小圖依事件換圖。</summary>
public sealed class SceneKindTests
{
    [Theory]
    [InlineData("龍巢", "", "龍")]
    [InlineData("酒館裡的新朋友", "", "酒館")]
    [InlineData("神殿的慶典", "市集上擠滿了人。", "神殿")] // 標題先看
    [InlineData("秋收", "今年的麥子結得很好，全家都下田幫忙。", "村莊")]
    [InlineData("意外的訪客", "一艘破船靠了岸。", "港口")] // 標題沒有就看內文
    [InlineData("洞窟的賞金", "", "地城")]
    public void ClassifiesByTitleThenText(string title, string text, string scene)
        => Assert.Equal(scene, SceneKind.Classify(title, text, fight: false));

    [Fact]
    public void FightsAreBattlesUnlessItIsADragon()
    {
        Assert.Equal("戰場", SceneKind.Classify("酒館的骰子", "對方掀了桌子。", fight: true));
        Assert.Equal("龍", SceneKind.Classify("交手", "一頭飛龍俯衝下來。", fight: true));
    }

    [Fact]
    public void TwelveScenes()
    {
        Assert.Equal(12, SceneKind.All.Count);
        Assert.Contains(SceneKind.Default, SceneKind.All);
    }

    [Fact]
    public void EveryEventGetsAScene()
    {
        // 每個事件都分得到一張圖，而且不是全部擠在預設的村莊。
        var events = LifeCatalog.Default.Events;
        var scenes = events.Select(e => SceneKind.Classify(LifeText.Plain(e.Title), LifeText.Plain(e.Text), fight: false)).ToList();
        Assert.All(scenes, s => Assert.Contains(s, SceneKind.All));
        Assert.True(scenes.Count(s => s == SceneKind.Default) < events.Count / 2);
        Assert.True(scenes.Distinct().Count() >= 10);
    }

    [Fact]
    public void ALiveSessionHasAScene()
    {
        var options = new NewLifeOptions { Seed = 4, MapSize = DemoMapSize.Small, PrehistoryYears = 20, StartNumber = 5 };
        var s = LifeSession.Start(NewLifeStarter.Start(options), options);
        for (var i = 0; i < 60 && !s.Ended; i++)
        {
            Assert.Contains(SceneKind.Of(s), SceneKind.All);
            s.Choose(0);
        }
    }
}
