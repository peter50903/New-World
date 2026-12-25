namespace NewWorld.Rpg;

/// <summary>New-World 介-35：上色的字停留時的說明——人物、地點、技能、屬性看得到和你的關係；其他名詞照名詞表。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】介-35：人物說明列出最近幾件你們之間的事。</summary>
    public const int TempExplainMemories = 3;

    /// <summary>介-35：這個上色的詞要顯示的說明（沒有特別的說明時回傳 null，照名詞表）。</summary>
    public string? Explain(string category, string name) => category switch
    {
        "人物" => ExplainPerson(name),
        "地點" => ExplainPlace(name),
        "技能" => ExplainSkill(name),
        "屬性" => ExplainAbility(name),
        _ => null,
    };

    private string? ExplainPerson(string name)
    {
        var c = Character;
        var p = c.People.FirstOrDefault(x => x.Name == name);
        if (p is null)
        {
            if (c.Birth.Father.Name == name)
                return $"{name}——你的父親。{c.Birth.Father.Description}";
            if (c.Birth.Mother.Name == name)
                return $"{name}——你的母親。{c.Birth.Mother.Description}";
            return LivingChildren.FirstOrDefault(k => k.Name == name) is { } kid ? $"{name}——你的{(kid.Sex == WorldSimulation.Core.World.Demo.DemoTempSex.Female ? "女兒" : "兒子")}，{AgeOf(kid)} 歲。" : null;
        }
        var lines = new List<string>();
        var who = WhoIs(p);
        lines.Add(who.Length > 0 ? $"{name}——你的{who}" : name);
        var facts = new List<string>();
        if (p.Rank.Length > 0)
            facts.Add(p.Rank);
        facts.Add(p.Race);
        if (p.Alive)
            facts.Add($"{p.AgeAt(WorldDay)} 歲");
        else
            facts.Add($"已故（{p.Death}）");
        if (p.Spouse.Length > 0 && p.Kin != "配偶")
            facts.Add($"配偶：{p.Spouse}");
        lines.Add(string.Join("，", facts) + "。");
        if (p.Alive)
            lines.Add($"對你：{Relations.Attitude(p.Opinion)}。");
        if (p.Memories.Count > 0)
            lines.Add("你們之間：" + string.Join("；", p.Memories.Take(TempExplainMemories)) + "。");
        return string.Join("\n", lines);
    }

    private string? ExplainPlace(string name)
    {
        var place = World.Sites.Settlements.FirstOrDefault(s => s.Name == name);
        if (place is null)
            return null;
        var lines = new List<string> { name };
        var realm = Places.RealmOf(World, place.Id);
        lines.Add(realm == place.Id ? "一國之都。" : $"屬於{Places.NameOf(World, realm)}。");
        if (World.RulerLine(place.Id) is { Length: > 0 } ruler)
            lines.Add(ruler);
        var you = new List<string>();
        if (place.Id == Here)
            you.Add("你現在在這裡");
        if (place.Id == Character.Birth.SettlementId)
            you.Add("你出生的地方");
        if (place.Id != Here)
            you.Add($"離你所在的地方約 {PlaceCells(Here, place.Id)} 格");
        if (Character.Wanted.Any(w => w.Realm == realm))
            you.Add("你在這個國度被通緝");
        lines.Add(string.Join("；", you) + "。");
        if (place.Id == Here && SituationText(Situations()) is { } situation && situation != "無")
            lines.Add($"時局：{situation}。");
        return string.Join("\n", lines);
    }

    private string? ExplainSkill(string name)
    {
        if (Rules.Skill(name) is not { } skill)
            return null;
        var c = Character;
        var level = c.Expertise.Contains(name) ? "專精" : c.Proficiencies.Contains(name) ? "熟練" : "不熟練";
        var about = _catalog.Describe("技能", name);
        return $"{about}\n你：{level}，檢定加值 {Rules.Signed(c.Target(name, _catalog))}（{Rules.Name(skill.Ability)}）。";
    }

    private string? ExplainAbility(string name)
    {
        if (Rules.ParseAbility(name) is not { } ability)
            return null;
        var score = Character.EffectiveScore(ability, _catalog);
        return $"{_catalog.Describe("屬性", name)}\n你：{score}（加值 {Rules.Signed(Rules.Modifier(score))}，天賦 {Character.Talent[(int)ability]}）。";
    }

    /// <summary>介-35：兩個聚落之間的格距（取橫縱較大者）。</summary>
    private int PlaceCells(int a, int b)
    {
        var settlements = World.Sites.Settlements;
        if (settlements.FirstOrDefault(s => s.Id == a) is not { } x || settlements.FirstOrDefault(s => s.Id == b) is not { } y)
            return 0;
        return Math.Max(Math.Abs(x.Column - y.Column), Math.Abs(x.Row - y.Row));
    }
}
