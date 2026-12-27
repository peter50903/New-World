using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;

namespace NewWorld.Rpg;

/// <summary>New-World 生-12：每個人生開頭抽 10 個特質、挑 3 個（參照人生重開模擬器的天賦抽選）。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】生-12：抽幾個、挑幾個；越稀有越難抽到（普通：稀有：傳說的權重）。</summary>
    public const int TempTraitDraw = 10, TempTraitPicks = 3;

    public static int TraitWeight(string rarity) => rarity switch { "傳說" => 2, "稀有" => 5, _ => 10 };

    /// <summary>生-12：特質的稀有度（由常見到稀有）。</summary>
    public static readonly IReadOnlyList<string> TraitRarities = new[] { "普通", "稀有", "傳說" };

    /// <summary>還沒挑的特質（null＝已經挑完）。</summary>
    private List<string>? _traitDraft;

    /// <summary>開場的文字（第一次挑特質時接在後面）。</summary>
    private IReadOnlyList<string> _opening = Array.Empty<string>();

    private string _openingTitle = "";

    /// <summary>生-12：正在挑特質。</summary>
    public bool DraftingTraits => _traitDraft is not null;

    /// <summary>生-12：這次抽到、還沒挑的特質。</summary>
    public IReadOnlyList<string> TraitDraft => _traitDraft ?? (IReadOnlyList<string>)Array.Empty<string>();

    /// <summary>
    /// 生-12：從特質表抽 10 個不重複的（越稀有越難抽到）。用獨立的亂數（同一個人生編號加「#特質」），不影響其他抽選。
    /// </summary>
    private void DrawTraits(int settlementId, NewLifeOptions options)
    {
        var pool = _catalog.Glossary.Values.Where(g => g.Category == "特質").OrderBy(g => g.Name, StringComparer.Ordinal).ToList();
        if (pool.Count == 0)
            return;
        var random = EntityLocalRandom.Create(RngRegistry.Create(options.Seed), EntityId.From(checked((ulong)Math.Max(1, settlementId))),
            RngStreams.Character, $"{RngNamespace}#{options.StartNumber}#特質");
        ulong draws = 0;
        var drawn = new List<string>();
        while (drawn.Count < TempTraitDraw && pool.Count > 0)
        {
            var total = pool.Sum(g => TraitWeight(g.Rarity));
            var roll = (int)(random.GetUInt64(draws++) % (ulong)total);
            var i = 0;
            while (roll >= TraitWeight(pool[i].Rarity))
                roll -= TraitWeight(pool[i++].Rarity);
            drawn.Add(pool[i].Name);
            pool.RemoveAt(i);
        }
        // 傳說在前、普通在後，同一種照抽到的順序。
        _traitDraft = drawn.OrderByDescending(n => TraitRarities.ToList().IndexOf(_catalog.Glossary[("特質", n)].Rarity)).ToList();
    }

    /// <summary>生-12：挑特質的畫面（第一次接在開場後面）。</summary>
    private LifePrompt TraitPrompt()
    {
        var picked = Character.Traits.Count;
        var lines = new List<string>();
        if (picked == 0)
        {
            lines.AddRange(_opening);
            lines.Add("");
            lines.Add("── 特質 ──");
            lines.Add($"命運給了你 {TempTraitDraw} 個可能。挑 {TempTraitPicks} 個，帶著它們過這一生（第 1／{TempTraitPicks} 個）：");
        }
        else
        {
            lines.Add($"你已經挑了{string.Join("、", Character.Traits.Select(t => LifeText.Mark("特質", t)))}。");
            lines.Add($"再挑一個（第 {picked + 1}／{TempTraitPicks} 個）：");
        }
        return new LifePrompt(picked == 0 ? _openingTitle : "特質", lines, TraitDraft.Select(n => new LifeChoice(TraitText(n), null, null)).ToArray());
    }

    /// <summary>選項上的特質：名稱、稀有度、加成（例：「天生神力（稀有）：力量+10、運動+10」）。</summary>
    private string TraitText(string name)
    {
        var g = _catalog.Glossary[("特質", name)];
        var bonus = string.Join("、", g.Bonuses.Select(b => $"{b.Key}{b.Value:+0;-0}"));
        var kind = TraitKinds.KindOf("特質", name);
        var features = string.Join("；", TraitKinds.FeaturesOf("特質", name).Select(f => TraitKinds.Describe(f.Key, f.Value)));
        var parts = new[] { bonus, features }.Where(x => x.Length > 0);
        return $"{LifeText.Mark("特質", name)}（{g.Rarity}・{kind}型）" + (parts.Any() ? $"：{string.Join("；", parts)}" : ""); // 賦-7
    }

    /// <summary>生-12：挑了第 index 個特質；挑滿了就開始這一生。</summary>
    private void PickTrait(int index, List<string> result)
    {
        var draft = _traitDraft!;
        var full = Character.Health >= MaxHealth;
        Character.Traits.Add(draft[index]);
        draft.RemoveAt(index);
        if (Character.Traits.Count < TempTraitPicks && draft.Count > 0)
            return;
        _traitDraft = null;
        // 健康上限跟著特質變：本來是滿的就補滿，超過上限的削掉。
        Character.Health = full ? MaxHealth : Math.Min(Character.Health, MaxHealth);
        var names = string.Join("、", Character.Traits.Select(t => LifeText.Mark("特質", t)));
        result.Add($"你天生{names}。");
        Character.Biography.Add($"{Age} 歲：天生的特質是{string.Join("、", Character.Traits)}。");
    }
}
