namespace NewWorld.Rpg;

/// <summary>New-World 晉-1～晉-3：人生重心「爭取晉升」。</summary>
public sealed partial class LifeSession
{
    /// <summary>晉-1：人生重心的名字。</summary>
    public const string ClimbFocus = "爭取晉升";

    /// <summary>【TEMP】晉-2：晉升事件的權重加幾倍；晉-3：每段先排一個爭取晉升事件的機率（%）。</summary>
    public const int TempClimbBoost = 3, TempClimbPercent = 15;

    /// <summary>目前的人生重心（還沒選＝null）。</summary>
    internal string? Focus => _focus;

    internal void FocusForTest(string name) => _focus = name;

    /// <summary>晉-2、承-20：這個事件的權重要加幾倍（重心加權；沒有＝1）。</summary>
    internal int Boost(LifeEvent e) => _focus == ClimbFocus && Raises(e) ? TempClimbBoost : Searching && Courts(e) ? TempCourtBoost : 1;

    /// <summary>晉-2：這個事件有沒有讓身分往上升的選項（`晉爵`，或比目前高的上流身分；流民安頓下來也算）。</summary>
    internal bool Raises(LifeEvent e)
    {
        var rank = Character.Rank;
        foreach (var option in e.Options)
        {
            foreach (var effect in option.Success)
            {
                if (effect.Key == "晉爵" && SocialRank.Promote(rank, effect.Amount) != rank)
                    return true;
                if (effect.Key == "身分" && SocialRank.Level(effect.Target) > SocialRank.Level(rank)
                    && (SocialRank.Groups["上流"].Contains(effect.Target, StringComparer.Ordinal) || rank == "流民"))
                    return true;
            }
        }
        return false;
    }

    /// <summary>晉-3：爭取晉升時，這一段要不要先排一個這個重心的事件（不受機緣影響）。</summary>
    private LifeEvent? FocusChance(IReadOnlyList<LifeEvent> possible)
    {
        if (_focus != ClimbFocus || Next(100) >= TempClimbPercent)
            return null;
        var pool = possible.Where(e => e.Focus == ClimbFocus && !_pending.Contains(e)).ToList();
        return pool.Count == 0 ? null : Weighted(pool);
    }
}
