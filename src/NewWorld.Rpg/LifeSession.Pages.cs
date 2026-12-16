using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 介-11：右側分頁的資料（偉業、生平統計、世界大勢）。介面只負責畫出來。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】介-11：史書分頁列幾個國度、幾條近年大事、看幾年內的事。</summary>
    public const int TempDigestRealms = 6, TempDigestEvents = 15, TempDigestYears = 40;

    /// <summary>介-11：偉業分頁——全部偉業與是否達成（依清單順序）。</summary>
    public IReadOnlyList<(string Name, bool Done)> DeedBoard
        => DeedNames.Select(n => (n, Character.Deeds.Contains(n))).ToArray();

    /// <summary>介-19：年表——這一生的大事（照時間）。</summary>
    public IReadOnlyList<string> Timeline() => Character.Biography.ToArray();

    /// <summary>介-20：家族——先祖、父母、自己、配偶、子女。名字已上人物色。</summary>
    public IReadOnlyList<string> FamilyTree()
    {
        var c = Character;
        string Person(string name) => LifeText.Mark("人物", name);
        string Sex(DemoTempSex sex, string male, string female) => sex == DemoTempSex.Female ? female : male;
        var lines = new List<string>();
        if (c.Ancestors.Count > 0)
        {
            lines.Add("── 先祖 ──");
            for (var i = 0; i < c.Ancestors.Count; i++)
            {
                var a = c.Ancestors[i];
                lines.Add($"第 {i + 1} 代　{Person(a.Name)}（{a.Race}・{a.Rank}，享年 {a.Age}{(a.Cause.Length == 0 ? "" : $"，{a.Cause}")}）"
                    + (a.Deeds.Length == 0 ? "" : $"｜偉業：{string.Join("、", a.Deeds)}"));
            }
            lines.Add("");
        }
        lines.Add("── 父母 ──");
        foreach (var (role, parent) in new[] { ("父親", c.Birth.Father), ("母親", c.Birth.Mother) })
            lines.Add(KinLine(role, parent.Name, parent.Description.Length == 0 ? "" : $"（{parent.Description}）"));
        lines.Add("");
        lines.Add("── 你 ──");
        lines.Add($"{Person(c.Name)}（{c.Birth.Race}・{c.Rank}，{Age} 歲{(c.Alive ? "" : $"，{c.CauseOfDeath}")}）");
        lines.Add("");
        lines.Add("── 配偶 ──");
        var spouses = c.People.Where(p => p.Kin == "配偶").ToList();
        if (spouses.Count > 0)
            lines.AddRange(spouses.Select(p => KinLine(p.Alive ? "" : "（前）", p.Name, "").TrimStart('　')));
        else
            lines.Add(c.Spouse is { } spouse ? Person(spouse) : c.Flags.Contains("已婚") ? "已婚" : "（未婚）");
        lines.Add("");
        lines.Add("── 子女 ──");
        if (c.Children.Count == 0)
            lines.Add("（沒有）");
        foreach (var kid in c.Children)
        {
            var notes = new List<string> { Sex(kid.Sex, "兒子", "女兒") };
            notes.Add(kid.Alive ? $"{AgeOf(kid)} 歲" : "已故");
            // 承-12：另一位父母；後宮所生註明庶出。
            if (kid.OtherParent.Length > 0 && (kid.OtherParent != c.Spouse || c.Children.Any(k => k.OtherParent.Length > 0 && k.OtherParent != kid.OtherParent)))
                notes.Add($"{(c.Sex == DemoTempSex.Male ? "母親" : "父親")}：{LifeText.Mark("人物", kid.OtherParent)}");
            if (kid.Standing == Harem.Baseborn)
                notes.Add("庶出");
            if (kid.Bloodline.Length > 0)
                notes.Add(LifeText.Mark("血脈", kid.Bloodline)); // 血-6
            if (kid.Alive && kid == LawHeir)
                notes.Add("繼承人");
            lines.Add($"{Person(kid.Name)}（{string.Join("，", notes)}）");
        }
        lines.AddRange(PeopleLines()); // 人-7
        return lines;
    }

    /// <summary>業-5、介-11：生平統計的幾行字。</summary>
    public IReadOnlyList<string> LifeStats() => DeedLines().SkipWhile(l => l != "── 生平統計 ──").Skip(1).ToArray();

    /// <summary>
    /// 介-11：史書分頁——精簡的世界大勢：現況、最大的幾個國度、近年的重大事件（只到玩家所在的這一週）。
    /// 很花時間（要讀整部史書），介面在背景執行緒呼叫。
    /// </summary>
    public IReadOnlyList<string> WorldDigest()
    {
        var w = World;
        var week = WorldDay / 7;
        var year = DemoSettlementHistory.YearOfDay(WorldDay);
        var lines = new List<string>
        {
            $"第 {year} 年｜{DemoAges.Name(w.AgeAtWeek(Math.Min(week, w.CommittedWeeks)))}",
            $"世界人口約 {w.WorldPopulation:N0} 人，有人居住的聚落 {w.Sites.Settlements.Count(s => !s.IsRuin && w.SettlementPopulation(s.Id) > 0)} 個",
        };
        var lairs = new List<DemoDragonLair>();
        DemoDragons.Collect(w.SettlementEvents().Where(e => e.Week <= week && DemoDragons.IsDragonEvent(e.Kind)), w.Map, lairs);
        if (lairs.Count > 0)
            lines.Add($"世上的龍巢 {lairs.Count} 個：{string.Join("、", lairs.Select(l => l.Name))}");

        lines.Add("");
        lines.Add("── 列國 ──");
        var mine = Places.RealmOf(w, Here);
        var realms = w.Sites.Settlements.Where(s => !s.IsRuin && w.SettlementPopulation(s.Id) > 0)
            .GroupBy(s => Places.RealmOf(w, s.Id))
            .Select(g => (Top: g.Key, Count: g.Count(), People: g.Sum(s => w.SettlementPopulation(s.Id))))
            .Where(r => r.Count > 1 || r.Top == mine)
            .OrderByDescending(r => r.Count).ThenByDescending(r => r.People).ThenBy(r => r.Top).ToList();
        foreach (var r in realms.Take(TempDigestRealms).Concat(realms.Where(r => r.Top == mine)).Distinct())
        {
            var ruler = w.RepresentativesOf(r.Top).Where(p => p.Role == DemoRepresentativeRole.Leader).OrderBy(p => p.Id).FirstOrDefault();
            lines.Add($"{(r.Top == mine ? "▶ " : "")}{LifeText.Mark("地點", Places.NameOf(w, r.Top))}：{r.Count} 座聚落、約 {r.People:N0} 人"
                + (ruler is null ? "" : $"，統治者 {LifeText.Mark("人物", ruler.Name)}"));
        }
        if (realms.Count == 0)
            lines.Add("（還沒有國度）");

        lines.Add("");
        lines.Add("── 近年大事 ──");
        var told = DemoWorldChronicle.Build(w).Where(y => y.Year > year - TempDigestYears && y.Year <= year)
            .SelectMany(y => y.Entries.Where(e => e.Level == DemoChronicleLevel.Major && e.Week <= week).Select(e => (y.Year, Entry: e)))
            .OrderByDescending(x => x.Entry.Week).ThenByDescending(x => x.Entry.EventId).Take(TempDigestEvents).ToList();
        foreach (var (y, entry) in told)
        {
            var text = DemoSaga.Plain(DemoSaga.Sentence(entry));
            var legend = text.Contains(Character.Name, StringComparison.Ordinal);
            lines.Add($"{(legend ? "★ " : "")}第 {y} 年：{text}");
        }
        if (told.Count == 0)
            lines.Add("（近年天下太平）");
        return lines;
    }
}
