using NewWorld.Rpg;
using Xunit;

namespace WorldSimulation.Core.Tests;

/// <summary>New-World 職-6：各職業的名號與門檻讀 config/rpg/professions.csv。</summary>
public sealed class ProfessionTests
{
    [Fact]
    public void EveryProfessionStartsAtZeroAndHasAMasterRank()
    {
        Assert.Equal(new[] { "醫者", "騎士團", "商會", "匠人", "競技場", "海盜", "盜賊公會", "刺客公會" }, Professions.Names);
        foreach (var p in Professions.Names)
        {
            var ladder = Professions.Ladder(p);
            Assert.Equal(0, ladder[0].Threshold);
            Assert.Contains("大師", ladder.Select(r => r.Name));
            Assert.Equal(ladder[0].Name, Professions.RankOf(p, -5));
            Assert.Equal(ladder[^1].Name, Professions.RankOf(p, ladder[^1].Threshold + 100));
        }
    }

    [Fact]
    public void TheCodeReadsTheTable()
    {
        Assert.Equal(Professions.Ladder("醫者").Select(r => r.Name), Plague.Ranks.Select(r => r.Name));
        Assert.Equal(Professions.Ladder("騎士團").Select(r => r.Threshold), Knights.Ranks.Select(r => r.Merit));
        Assert.Equal(Professions.Ladder("商會").Select(r => r.Threshold), Trade.Ranks.Select(r => r.Fame));
        Assert.Equal(Professions.Ladder("匠人").Select(r => r.Threshold), Craft.Ranks.Select(r => r.Works));
        Assert.Equal(Professions.Ladder("競技場").Select(r => r.Threshold), Arena.Ranks.Select(r => r.Wins));
        foreach (var g in Guilds.All)
            Assert.Equal(Professions.Ladder(g.Name).Select(r => r.Name), g.Ranks);
        Assert.Equal("大副", Seafaring.RankOf(false, false, Professions.Ladder("海盜")[1].Threshold));
        Assert.Equal("船長", Seafaring.RankOf(false, true, 0));
        // 特別名號寫在程式裡（有自己的規則），表裡的要一致。
        Assert.Equal(new[] { Knights.Master }, Professions.Specials("騎士團"));
        Assert.Equal(new[] { Trade.Master }, Professions.Specials("商會"));
        Assert.Equal(new[] { Craft.Divine }, Professions.Specials("匠人"));
        Assert.Equal(new[] { "船長", "海盜王" }, Professions.Specials("海盜"));
        // 「計數」欄是說明用的：程式與事件用的計數名稱就是這些，改名要一起改程式與事件。
        var counters = new Dictionary<string, string> { ["醫者"] = "救治", ["騎士團"] = "團功", ["商會"] = "商譽", ["匠人"] = "作品", ["競技場"] = "勝場", ["海盜"] = "海盜聲望" };
        foreach (var g in Guilds.All)
            counters[g.Name] = g.Fame;
        foreach (var p in Professions.Names)
            Assert.All(Professions.All.Where(r => r.Profession == p && r.Threshold is not null), r => Assert.Equal(counters[p], r.Counter));
        // 匠-4：每一階都有做得出的最高品質；加了匠人的階就要加品質上限。
        Assert.Equal(Craft.Ranks.Count, Craft.RankCaps.Count);
    }

    [Fact]
    public void BadTablesAreRejected()
    {
        static Dictionary<string, string> Row(string level, string name, string threshold)
            => new(StringComparer.Ordinal) { ["職業"] = "測試", ["階"] = level, ["名號"] = name, ["門檻"] = threshold, ["計數"] = threshold.Length > 0 ? "測試" : "", ["取得"] = "" };
        Professions.Load(new[] { Row("0", "學徒", "0"), Row("1", "大師", "5"), Row("2", "宗師", "") });
        Assert.Throws<InvalidDataException>(() => Professions.Load(new[] { Row("0", "學徒", "0"), Row("1", "老手", "5") }));   // 沒有大師
        Assert.Throws<InvalidDataException>(() => Professions.Load(new[] { Row("0", "學徒", "0"), Row("1", "大師", "0") }));   // 沒有往上
        Assert.Throws<InvalidDataException>(() => Professions.Load(new[] { Row("0", "學徒", "2"), Row("1", "大師", "5") }));   // 第一階不是 0
        Assert.Throws<InvalidDataException>(() => Professions.Load(new[] { Row("0", "學徒", "0"), Row("2", "大師", "5") }));   // 階沒有連號
        Assert.Throws<InvalidDataException>(() => Professions.Load(new[] { Row("0", "學徒", "0"), Row("1", "宗師", ""), Row("2", "大師", "5") })); // 特別名號要在最後
    }
}
