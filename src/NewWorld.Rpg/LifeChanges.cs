namespace NewWorld.Rpg;

/// <summary>介-27：變化標籤的語氣（決定顏色：變好、變壞、大事、其他）。</summary>
public enum ChangeTone
{
    Plain,
    Good,
    Bad,
    Notable,
}

/// <summary>介-27：一個變化標籤（例：「金幣 +80」「洛塔爾成了宿敵」）。</summary>
public sealed record ChangeTag(string Text, ChangeTone Tone);

/// <summary>
/// 介-27：選擇前拍一張角色狀態的快照，選完再拍一張，比對出這段時間的變化。
/// 只有金幣與健康給數字；善惡、名聲、好感的數字不顯示（態-9、人-3），好感只在跨過一種說法時用文字寫出來。
/// </summary>
public sealed class LifeSnapshot
{
    /// <summary>【TEMP】介-27：一次最多列幾個標籤（多的寫「等 N 項」）。</summary>
    public const int TempMaxTags = 10;

    private sealed record PersonState(string Relation, bool Alive, bool Hidden, int Opinion);

    private long _gold;
    private int _health;
    private string _rank = "";
    private int _here;
    private string _hereName = "";
    private bool _wanted;
    private string? _spouse;
    private Dictionary<string, int> _items = new(StringComparer.Ordinal);
    private Dictionary<string, int> _followers = new(StringComparer.Ordinal);
    private HashSet<string> _proficiencies = new(StringComparer.Ordinal);
    private HashSet<string> _expertise = new(StringComparer.Ordinal);
    private HashSet<string> _feats = new(StringComparer.Ordinal);
    private HashSet<string> _titles = new(StringComparer.Ordinal);
    private HashSet<string> _disabilities = new(StringComparer.Ordinal);
    private HashSet<string> _deeds = new(StringComparer.Ordinal);
    private Dictionary<Person, PersonState> _people = new(ReferenceEqualityComparer.Instance);
    private Dictionary<ChildInfo, bool> _children = new(ReferenceEqualityComparer.Instance);

    public static LifeSnapshot Of(LifeSession session)
    {
        var c = session.Character;
        return new LifeSnapshot
        {
            _gold = c.Gold,
            _health = c.Health,
            _rank = c.Rank,
            _here = session.Here,
            _hereName = session.HereName,
            _wanted = session.WantedHere,
            _spouse = c.Spouse,
            _items = Count(c.Items),
            _followers = Count(c.Followers),
            _proficiencies = c.Proficiencies.ToHashSet(StringComparer.Ordinal),
            _expertise = c.Expertise.ToHashSet(StringComparer.Ordinal),
            _feats = c.Feats.ToHashSet(StringComparer.Ordinal),
            _titles = c.Titles.ToHashSet(StringComparer.Ordinal),
            _disabilities = c.Disabilities.ToHashSet(StringComparer.Ordinal),
            _deeds = c.Deeds.ToHashSet(StringComparer.Ordinal),
            _people = c.People.ToDictionary<Person, Person, PersonState>(p => p, p => new PersonState(p.Relation, p.Alive, p.Hidden, p.Opinion), ReferenceEqualityComparer.Instance),
            _children = c.Children.ToDictionary<ChildInfo, ChildInfo, bool>(k => k, k => k.Alive, ReferenceEqualityComparer.Instance),
        };
    }

    /// <summary>介-27：從這張快照到現在，角色有哪些變化。</summary>
    public IReadOnlyList<ChangeTag> Changes(LifeSession session) => Changes(this, Of(session));

    public static IReadOnlyList<ChangeTag> Changes(LifeSnapshot a, LifeSnapshot b)
    {
        var tags = new List<ChangeTag>();
        void Add(string text, ChangeTone tone) => tags.Add(new ChangeTag(text, tone));

        if (b._gold != a._gold)
            Add($"金幣 {Signed(b._gold - a._gold)}", b._gold > a._gold ? ChangeTone.Good : ChangeTone.Bad);
        if (b._health != a._health)
            Add($"健康 {Signed(b._health - a._health)}", b._health > a._health ? ChangeTone.Good : ChangeTone.Bad);
        foreach (var item in a._items.Keys.Union(b._items.Keys, StringComparer.Ordinal))
        {
            var diff = b._items.GetValueOrDefault(item) - a._items.GetValueOrDefault(item);
            if (diff != 0)
                Add($"{(diff > 0 ? "得到" : "失去")} {item}{(Math.Abs(diff) > 1 ? $"×{Math.Abs(diff)}" : "")}", diff > 0 ? ChangeTone.Good : ChangeTone.Bad);
        }
        foreach (var skill in b._proficiencies.Except(a._proficiencies).Order(StringComparer.Ordinal))
            Add($"熟練 {skill}", ChangeTone.Good);
        foreach (var skill in b._expertise.Except(a._expertise).Order(StringComparer.Ordinal))
            Add($"專精 {skill}", ChangeTone.Good);
        foreach (var feat in b._feats.Except(a._feats).Order(StringComparer.Ordinal))
            Add($"專長 {feat}", ChangeTone.Good);
        foreach (var title in b._titles.Except(a._titles).Order(StringComparer.Ordinal))
            Add($"稱號 {title}", ChangeTone.Notable);
        foreach (var title in a._titles.Except(b._titles).Order(StringComparer.Ordinal))
            Add($"失去稱號 {title}", ChangeTone.Bad);
        foreach (var deed in b._deeds.Except(a._deeds).Order(StringComparer.Ordinal))
            Add($"偉業 {deed}", ChangeTone.Notable);
        if (b._rank != a._rank && b._rank.Length > 0)
            Add(a._rank.Length > 0 ? $"身分 {a._rank}→{b._rank}" : $"身分 {b._rank}", ChangeTone.Notable);
        foreach (var name in a._followers.Keys.Union(b._followers.Keys, StringComparer.Ordinal))
        {
            var diff = b._followers.GetValueOrDefault(name) - a._followers.GetValueOrDefault(name);
            if (diff != 0)
                Add($"{name}{(Math.Abs(diff) > 1 ? $"×{Math.Abs(diff)}" : "")} {(diff > 0 ? "加入" : "離開")}", diff > 0 ? ChangeTone.Good : ChangeTone.Bad);
        }
        foreach (var hurt in b._disabilities.Except(a._disabilities).Order(StringComparer.Ordinal))
            Add($"殘疾 {hurt}", ChangeTone.Bad);
        if (b._spouse is { Length: > 0 } spouse && spouse != a._spouse)
            Add($"與{spouse}成婚", ChangeTone.Notable);
        foreach (var (kid, alive) in b._children)
        {
            if (!a._children.TryGetValue(kid, out var was))
                Add($"{kid.Name}出生", ChangeTone.Notable);
            else if (was && !alive)
                Add($"{kid.Name}過世", ChangeTone.Bad);
        }
        foreach (var (person, now) in b._people)
        {
            var known = a._people.TryGetValue(person, out var was);
            if (now.Hidden)
                continue; // 人-11：躲起來的宿敵不顯示
            if (!known)
            {
                if (now.Relation.Length > 0)
                    Add($"結識{person.Name}（{Relations.Label(now.Relation)}）", Relations.Hostile(now.Relation) ? ChangeTone.Bad : ChangeTone.Good);
                continue;
            }
            if (was!.Alive && !now.Alive)
            {
                if (now.Relation.Length > 0 || person.Kin.Length > 0)
                    Add($"{person.Name}{(person.Kin.Length > 0 ? $"（{person.Kin}）" : "")}過世", ChangeTone.Plain);
                continue;
            }
            if (!now.Alive)
                continue;
            if (was.Hidden)
                Add($"{person.Name}回來了", Relations.Hostile(now.Relation) ? ChangeTone.Bad : ChangeTone.Plain);
            if (now.Relation != was.Relation)
            {
                if (now.Relation.Length == 0)
                    Add($"{person.Name}不再是{Relations.Label(was.Relation)}", ChangeTone.Plain);
                else
                    Add($"{person.Name}成了{Relations.Label(now.Relation)}", Relations.Hostile(now.Relation) ? ChangeTone.Bad : ChangeTone.Good);
            }
            else if (now.Relation.Length > 0 && Relations.Attitude(now.Opinion) != Relations.Attitude(was.Opinion))
            {
                Add($"{person.Name}{Relations.Attitude(now.Opinion)}", now.Opinion > was.Opinion ? ChangeTone.Good : ChangeTone.Bad);
            }
        }
        if (b._here != a._here)
            Add($"來到{b._hereName}", ChangeTone.Plain);
        if (b._wanted && !a._wanted)
            Add("在這裡被通緝", ChangeTone.Bad);
        return tags;
    }

    private static Dictionary<string, int> Count(IEnumerable<string> names)
        => names.GroupBy(x => x, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

    /// <summary>正數加「+」，負數用減號「−」。</summary>
    private static string Signed(long value) => value > 0 ? $"+{value}" : $"−{-value}";
}
