namespace NewWorld.Rpg;

/// <summary>New-World 鬥-1～鬥-6：競技場與比武大會。</summary>
public static class Arena
{
    /// <summary>鬥-2：比試方式（event_targets.csv 的「比試」欄）——生死＝競技場、點到為止＝比武大會。</summary>
    public static readonly IReadOnlyList<string> Matches = new[] { "生死", "點到為止" };

    /// <summary>【TEMP】鬥-3：角鬥士的名號與勝場門檻（新手、老手、名角、冠軍）。</summary>
    public static readonly IReadOnlyList<(string Name, int Wins)> Ranks = new[] { ("新手", 0), ("老手", 3), ("名角", 6), ("冠軍", 10) };

    /// <summary>【TEMP】鬥-2：比武大會被打倒時落下殘疾的機會（%）。</summary>
    public const int TempBoutMaimPercent = 30;

    /// <summary>鬥-3：照勝場的名號。</summary>
    public static string RankOf(int wins) => Ranks.Last(r => wins >= r.Wins).Name;
}
