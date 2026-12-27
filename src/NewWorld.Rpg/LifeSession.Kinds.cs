namespace NewWorld.Rpg;

/// <summary>賦-7、賦-8：特質、專長、種族特長帶的特性——多遇、專長於、成長、規則。</summary>
public sealed partial class LifeSession
{
    /// <summary>規則「重擲」「不倒」這一年用過了沒（年份）。</summary>
    private int _rerollYear = -1, _standYear = -1;

    /// <summary>你身上所有的特性（特質、專長、種族特長；同一個特性只算一次）。</summary>
    private IEnumerable<(string Key, string Value)> Features
        => Character.Traits.SelectMany(t => TraitKinds.FeaturesOf("特質", t))
            .Concat(Character.Feats.SelectMany(f => TraitKinds.FeaturesOf("專長", f))).Distinct();

    internal bool HasRule(string rule) => Features.Contains(("規則", rule));

    /// <summary>賦-8：多遇——這個事件的題材你比較常遇到。</summary>
    internal bool DrawnTo(LifeEvent e) => e.Themes.Count > 0 && Features.Any(f => f.Key == "多遇" && e.Themes.Contains(f.Value));

    /// <summary>賦-8：專長於——這個事件的題材你拿手（檢定 +3）。</summary>
    internal bool AdeptAt(LifeEvent? e) => e is { Themes.Count: > 0 } && Features.Any(f => f.Key == "專長於" && e.Themes.Contains(f.Value));

    /// <summary>賦-8：成長——這個計數累積得快一半（零頭看機率）。</summary>
    private int Grown(string counter, int amount)
    {
        if (amount <= 0 || !Features.Contains(("成長", counter)))
            return amount;
        var extra = amount * TraitKinds.TempGrowthPercent;
        return amount + extra / 100 + (Next(100) < extra % 100 ? 1 : 0);
    }

    /// <summary>規則「重擲」：一年一次，失敗的檢定自動重擲（戰鬥也算）。</summary>
    private bool TakeReroll()
    {
        if (!HasRule("重擲") || _rerollYear == Year)
            return false;
        _rerollYear = Year;
        return true;
    }

    /// <summary>規則「不倒」：一年一次，致命的傷只讓你倒下。</summary>
    private bool TakeStand()
    {
        if (!HasRule("不倒") || _standYear == Year)
            return false;
        _standYear = Year;
        return true;
    }

    /// <summary>介-、賦-8：角色窗的「特性」（從哪個特質、專長來的）。</summary>
    public IEnumerable<string> FeatureLines()
    {
        foreach (var (category, names) in new[] { ("特質", (IEnumerable<string>)Character.Traits), ("專長", Character.Feats) })
            foreach (var name in names.Distinct())
                if (TraitKinds.FeaturesOf(category, name) is { Count: > 0 } features)
                    yield return $"{LifeText.Mark(category, name)}（{TraitKinds.KindOf(category, name)}型）：{string.Join("；", features.Select(f => TraitKinds.Describe(f.Key, f.Value)))}";
    }

    /// <summary>測試用。</summary>
    internal int GrownForTest(string counter, int amount) => Grown(counter, amount);
}
