using System.Collections.Immutable;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 團-1～團-5：騎士團、誓言、聖戰、清算。</summary>
public sealed class KnightTests
{
    /// <summary>信仰要長一點的前史才會出現（20 年的世界裡聚落都還沒有信仰；種子 7 是試玩用的世界）；同一個世界給這幾個測試共用。</summary>
    private static readonly NewLifeOptions Old = new() { Seed = 7, MapSize = DemoMapSize.Small, PrehistoryYears = 150 };

    private static readonly Lazy<NewLife> OldWorld = new(() => NewLifeStarter.Start(Old));

    private static LifeSession Adult(ulong start)
    {
        var options = Old with { StartNumber = start };
        var s = LifeSession.Start(NewLifeStarter.Born(OldWorld.Value.World, options), options);
        var son = new ChildInfo { Name = "成年子·團", Sex = DemoTempSex.Male, BirthWorldDay = s.WorldDay - (s.AdultYears + 8) * 365 };
        s.Character.Children.Add(son);
        s.ApplyForTest("死亡:測試");
        var h = LifeSession.ContinueAs(s, son);
        while (h.DraftingTraits)
            h.Choose(0);
        return h;
    }

    /// <summary>找一個所在地有信仰（有騎士團）、還沒成婚的成年人生。</summary>
    private static LifeSession Squire()
    {
        foreach (var start in new ulong[] { 3, 5, 8, 11, 13, 17, 19, 23, 29, 31 })
        {
            var s = Adult(start);
            if (s.World.Culture.Faith.MainFaithOf(s.Here) is null || s.Character.Flags.Contains("已婚"))
                continue;
            s.ApplyForTest("加入騎士團");
            if (s.HoldsForTest("騎士團=任何"))
                return s;
        }
        throw new InvalidOperationException("找不到所在地有信仰的人生。");
    }

    [Fact]
    public void VowsFollowTheFaith()
    {
        // 團-2：服從人人都要；神職禁婚＝守貞；神職清貧或清貧戒律＝清貧。
        DemoFaith Faith(params string[] doctrines) => new(1, "測試信仰", 1, 0, 1, ImmutableList<string>.Empty, doctrines.ToImmutableList());
        Assert.Equal(new[] { "服從" }, Knights.VowsOf(Faith()));
        Assert.Equal(new[] { "守貞", "服從" }, Knights.VowsOf(Faith("RDC_CLERGY_CELIBATE")));
        Assert.Equal(new[] { "清貧", "服從" }, Knights.VowsOf(Faith("RDF_ASCETIC")));
        Assert.Equal(new[] { "守貞", "清貧", "服從" }, Knights.VowsOf(Faith("RDC_CLERGY_CELIBATE", "RDC_CLERGY_POVERTY")));
        // 團-1：階級照團功；團長另外記。
        Assert.Equal("侍從", Knights.RankOf(0, false));
        Assert.Equal("騎士團騎士", Knights.RankOf(Knights.Ranks[2].Merit, false));
        Assert.Equal(Knights.Master, Knights.RankOf(0, true));
        Assert.Equal(5, Knights.Level(0, true));
        Assert.Equal("大師", Knights.RankOf(Knights.Ranks[4].Merit, false));
    }

    [Fact]
    public void JoiningRisingAndBreakingVows()
    {
        var s = Squire();
        Assert.True(s.HoldsForTest("騎士團階級>=0"));
        Assert.True(s.HoldsForTest("當地騎士團=有"));
        Assert.True(s.HoldsForTest("誓言=服從"));
        Assert.Contains(s.KnightLines(), l => l.Contains("騎士團・", StringComparison.Ordinal));
        s.ApplyForTest($"計數:團功+{Knights.Ranks[2].Merit}");
        Assert.True(s.HoldsForTest("騎士團階級>=2"));
        // 團-1：存檔帶著騎士團。
        var (life, world) = LifeSave.Export(s);
        Assert.True(LifeSave.Import(life, world).HoldsForTest("騎士團階級>=2"));
        s.ApplyForTest("標記:騎士團長");
        Assert.True(s.HoldsForTest("騎士團階級=5"));
        Assert.Contains("大團長", s.Character.Deeds);
        // 團-2：違誓就被逐出，不能再加入。
        s.ApplyForTest("違誓");
        Assert.True(s.HoldsForTest("騎士團=無"));
        Assert.True(s.HoldsForTest("騎士團階級<0"));
        Assert.True(s.HoldsForTest("標記:被逐出騎士團"));
        s.ApplyForTest("加入騎士團");
        Assert.True(s.HoldsForTest("騎士團=無"));
    }

    [Fact]
    public void KnightedPeopleJoinAsKnightsAndRenownRaisesStanding()
    {
        // 團-1（2026-12-28）：已經受封的人加入騎士團，直接是騎士團騎士，不從見習做起。
        foreach (var start in new ulong[] { 3, 5, 8, 11, 13, 17, 19, 23, 29, 31 })
        {
            var s = Adult(start);
            if (s.World.Culture.Faith.MainFaithOf(s.Here) is null || s.Character.Flags.Contains("已婚"))
                continue;
            // 行-5：平民的地位是 1～2；當上傭兵團長，地位至少算騎士那一級。
            if (SocialRank.Expand("平民").Contains(s.Character.Rank))
            {
                Assert.True(s.HoldsForTest("地位<=2"));
                s.ApplyForTest("稱號:傭兵團長");
                Assert.True(s.HoldsForTest("地位>=3"));
            }
            s.ApplyForTest("身分:騎士");
            s.ApplyForTest("加入騎士團");
            if (!s.HoldsForTest("騎士團=任何"))
                continue;
            Assert.True(s.HoldsForTest("騎士團階級>=2"));
            Assert.Contains(s.KnightLines(), l => l.Contains("騎士團騎士", StringComparison.Ordinal));
            return;
        }
        throw new InvalidOperationException("找不到所在地有信仰的人生。");
    }

    [Fact]
    public void KnightedInsideTheOrderBecomesAnOrderKnight()
    {
        // 團-1（2026-12-29）：侍從在騎士團裡受封騎士，騎士團也承認是騎士團騎士，不再遇到〈侍從的日子〉。
        foreach (var start in new ulong[] { 3, 5, 8, 11, 13, 17, 19, 23, 29, 31 })
        {
            var s = Adult(start);
            if (s.World.Culture.Faith.MainFaithOf(s.Here) is null || s.Character.Flags.Contains("已婚") || !SocialRank.Expand("平民").Contains(s.Character.Rank))
                continue;
            s.ApplyForTest("加入騎士團");
            if (!s.HoldsForTest("騎士團=任何"))
                continue;
            Assert.True(s.HoldsForTest("騎士團階級<=1"));
            var lines = s.ApplyForTest("身分:騎士");
            Assert.True(s.HoldsForTest("騎士團階級>=2"), string.Join(" / ", lines));
            Assert.Contains(lines, l => l.Contains("騎士團的騎士", StringComparison.Ordinal));
            return;
        }
        throw new InvalidOperationException("找不到所在地有信仰的人生。");
    }

    [Fact]
    public void ChastityAndPovertyAreKept()
    {
        var s = Squire();
        s.Character.Gold = 5000;
        s.KnightTickForTest();
        if (s.HoldsForTest("誓言=清貧"))
            Assert.Equal(Knights.TempPovertyGold, s.Character.Gold);
        else
            Assert.Equal(5000, s.Character.Gold);
        if (!s.HoldsForTest("誓言=守貞"))
            return;
        s.ApplyForTest("標記:已婚");
        s.KnightTickForTest();
        Assert.True(s.HoldsForTest("騎士團=無"));
        Assert.True(s.HoldsForTest("標記:被逐出騎士團"));
    }

    [Fact]
    public void OnlyTheAnointedCanCallAHolyWar()
    {
        // 團-3：沒有權柄的人號召聖戰，沒有作用。
        var s = Squire();
        s.ApplyForTest("發起聖戰");
        Assert.DoesNotContain(s.World.Decrees, d => d.Policy == DemoDecree.HolyWar);
        Assert.False(s.Character.Counters.ContainsKey("發起聖戰"));
        s.ApplyForTest("標記:神諭;發起聖戰");
        if (s.HoldsForTest("國君=多疑"))
        {
            Assert.DoesNotContain(s.World.Decrees, d => d.Policy == DemoDecree.HolyWar); // 國君不為信仰開戰
            return;
        }
        var decree = Assert.Single(s.World.Decrees, d => d.Policy == DemoDecree.HolyWar);
        Assert.Equal(DemoDecreeKind.War, decree.Kind);
        Assert.Contains("聖戰發起者", s.Character.Deeds);
        // 寫回世界：真的開戰的話，打的是信仰不同的國度。
        for (var i = 0; i < 20 && !s.Ended && s.World.CommittedWeeks < decree.Week; i++)
            s.Choose(0);
        var faith = s.World.Culture.Faith;
        foreach (var e in s.World.SettlementEvents().Where(e => e.Kind == DemoSettlementEventKind.WarDeclared && e.Cause.StartsWith(decree.Cause, StringComparison.Ordinal)))
        {
            Assert.Contains("聖戰", e.Cause, StringComparison.Ordinal);
            Assert.NotEqual(faith.MainFaithOf(e.SettlementId), faith.MainFaithOf((int)e.Count)); // 數目欄＝戰爭目標
        }
    }
}
