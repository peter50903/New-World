using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 時-15（2026-12-25 遊玩反饋第 8、12 條；2026-12-27 第 25、27 條）：{世界事件} 是給玩家看的一句話，{天災} 是天災的種類。</summary>
public sealed class WorldNewsTextTests
{
    private static DemoSettlementEvent E(DemoSettlementEventKind kind, string cause) => new(1, TimeSpan.FromDays(7), 1, "萊恩森", kind, 1, cause);

    [Fact]
    public void EngineNotesAndTempMarksAreGone()
    {
        Assert.Equal("弓箭", WorldNewsText.For(E(DemoSettlementEventKind.KnowledgeLearned, "學會弓箭：鄰近 1 個已習得弓箭的聚落傳來做法，加上 2 人的經驗，學者帶領研究【TEMP】")));
        Assert.Equal("雅瑟林向黛恩林宣戰，要把異族納入版圖，要征服整個黛恩林",
            WorldNewsText.For(E(DemoSettlementEventKind.WarDeclared, "雅瑟林向黛恩林宣戰，要把異族納入版圖，要征服整個黛恩林（兵力 21 對 10）【TEMP】")));
        Assert.Equal("雅瑟林征服了黛恩林與它的整個勢力",
            WorldNewsText.For(E(DemoSettlementEventKind.Conquered, "雅瑟林征服了黛恩林與它的整個勢力（戰爭分數 100；攻方死 13、守方死 25）【TEMP】")));
        Assert.Equal("艾登洞窟", WorldNewsText.For(E(DemoSettlementEventKind.DungeonAppeared, "附近的森林裂開了一道入口：艾登洞窟（2 層地下城）出現在 (4,5)【TEMP】")));
        Assert.Equal("艾登洞窟的獸潮來襲，村民死守，3 人罹難", WorldNewsText.For(E(DemoSettlementEventKind.MonsterSwarm, "艾登洞窟的獸潮（16 隻 2 級怪物）來襲，村民死守，擊殺 0 隻，3 人罹難")));
        Assert.Equal("艾登洞窟的怪物來襲，村民擊殺 1 隻，1 人罹難", WorldNewsText.For(E(DemoSettlementEventKind.MonsterRaid, "艾登洞窟的 2 級怪物來襲，村民擊殺 1 隻，1 人罹難")));
        Assert.Equal("港口", WorldNewsText.For(E(DemoSettlementEventKind.BuildingCompleted, "建成港口")));
        Assert.DoesNotContain("需求", WorldNewsText.For(E(DemoSettlementEventKind.Hunger, "飢餓：缺糧 131（需求 1230，可取得 1099，飢餓債 2→133）")));
        Assert.Equal("地震", WorldNewsText.Disaster(E(DemoSettlementEventKind.Earthquake, "大地震動，房舍倒塌，2 人罹難")));
        Assert.Equal("洪水", WorldNewsText.Disaster(E(DemoSettlementEventKind.Flood, "河水暴漲")));
        Assert.Equal("災難", WorldNewsText.Disaster(null));
        // 2026-12-29：「佔」統一成「占」；國度和城同名時不寫兩次。
        Assert.Equal("托爾菲爾的軍隊占領了澤恩丘",
            WorldNewsText.For(E(DemoSettlementEventKind.Occupied, "托爾菲爾的軍隊佔領了澤恩丘的澤恩丘（圍城 6 週）")));
        // 2026-12-31 讀完整人生：「在 迎擊馬洛灣的大軍」——座標拿掉後要補上說法。
        Assert.Equal("野戰：北瑞文的守軍出城，在城外迎擊馬洛灣的大軍", WorldNewsText.Clean("野戰：北瑞文的守軍出城，在 (3,4) 迎擊馬洛灣的大軍"));
        Assert.Equal("馬洛灣的大軍行至城外，遭守軍迎擊", WorldNewsText.Clean("馬洛灣的大軍行至 (3,4)，遭守軍迎擊"));
        Assert.Equal("開始在附近的礦脈採礦", WorldNewsText.Clean("開始在 (12,-3) 的礦脈採礦"));
    }

    [Fact]
    public void RealWorldEventsReadLikeNews()
    {
        // 真的跑一段歷史：會變成世界記號的事件，給玩家看的文字都不能有【TEMP】、帶數字的括號或座標。
        var life = NewLifeStarter.Start(new NewLifeOptions { Seed = 7, MapSize = DemoMapSize.Small, PrehistoryYears = 120, StartNumber = 1 });
        var kinds = LifeSession.WorldNewsKinds.ToHashSet();
        var checkedCount = 0;
        foreach (var e in life.World.WeekReports().SelectMany(w => w.Events).Where(e => kinds.Contains(e.Kind)))
        {
            var text = WorldNewsText.For(e);
            Assert.DoesNotContain("TEMP", text);
            Assert.False(System.Text.RegularExpressions.Regex.IsMatch(text, @"（[^（）]*\d[^（）]*）|\(\s*\d+\s*,\s*\d+\s*\)"), text);
            Assert.False(string.IsNullOrWhiteSpace(text), e.Describe());
            checkedCount++;
        }
        Assert.True(checkedCount > 20, $"只檢查到 {checkedCount} 件世界事件");
    }
    [Fact]
    public void NewKnowledgeIsToldByItsKind()
    {
        // 時-15（2026-12-27 遊玩反饋第 27 條）：新知識分類，信仰、社會類換成一句說法；每一類都有自己的事件。
        var religion = DemoTechCatalog.All.First(n => n.Name == "組織宗教");
        var e = new DemoSettlementEvent(1, TimeSpan.FromDays(7), 1, "萊恩森", DemoSettlementEventKind.KnowledgeLearned, religion.Index, "學會組織宗教：學者帶領研究");
        Assert.Equal("信仰", WorldNewsText.KnowledgeKind(e));
        Assert.Equal("蓋起了第一座神殿，從此有了專門侍奉神的祭司", WorldNewsText.For(e));
        var forge = DemoTechCatalog.All.First(n => n.Domain == "10C");
        Assert.Equal("工藝", WorldNewsText.KnowledgeKind(e with { Count = forge.Index, Cause = "學會" + forge.Name }));
        Assert.Null(WorldNewsText.KnowledgeKind(E(DemoSettlementEventKind.Flood, "河水暴漲")));
        foreach (var kind in WorldNewsText.KnowledgeKinds)
            Assert.Contains(LifeCatalog.Default.Events, ev => ev.Conditions.Any(c => c.Key == "知識類" && c.Value.Split('|').Contains(kind)));
        // 2026-12-27 遊玩反饋第 25 條：清完什麼都不剩時照種類補一句（不再出現「魔物來了：。」）。
        Assert.Equal("一大群魔物從荒野裡湧了出來", WorldNewsText.For(E(DemoSettlementEventKind.MonsterRaid, "（16 隻 2 級怪物）")));
        Assert.Equal("一大群魔物從荒野裡湧了出來", WorldNewsText.FlagFallback("魔物來襲"));
    }
}
