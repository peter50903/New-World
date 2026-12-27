namespace NewWorld.Rpg;

/// <summary>New-World 晉-1～晉-3：人生重心「爭取晉升」。</summary>
public sealed partial class LifeSession
{
    /// <summary>晉-1：人生重心的名字。</summary>
    public const string ClimbFocus = "爭取晉升";

    /// <summary>【TEMP】晉-2：晉升事件的權重加幾倍；晉-3：每段先排一個爭取晉升事件的機率（%）。</summary>
    public const int TempClimbBoost = 3, TempClimbPercent = 15;

    /// <summary>【TEMP】時-26：其他人生重心每段先排一件自己的事的機率（%）。</summary>
    public const int TempFocusFirstPercent = 75;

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
        // 時-26（2026-12-27 遊玩反饋第 25 條：選了鑽研學問五年，遇到的卻是守城、黑市、宵禁）：每個重心都有機會先排一件自己的事。
        if (_focus is null || Next(100) >= (_focus == ClimbFocus ? TempClimbPercent : TempFocusFirstPercent))
            return null;
        var pool = possible.Where(e => OnFocus(e) && !WorldDriven(e) && !_pending.Contains(e) && (Fated(e) || Boost(e) > 1)).ToList();
        return pool.Count == 0 ? null : Weighted(pool);
    }
}
