namespace NewWorld.Rpg;

/// <summary>New-World 鬥-1～鬥-6：競技場與比武大會。</summary>
public static class Arena
{
    /// <summary>鬥-2、海-3：比試方式（event_targets.csv 的「比試」欄）——生死＝競技場、點到為止＝比武大會、海戰＝船對船。</summary>
    public static readonly IReadOnlyList<string> Matches = new[] { "生死", "點到為止", "海戰" };

    /// <summary>
    /// 鬥-3、職-6：角鬥士的名號與勝場門檻（新手、老手、名角、大師、冠軍；數值在 professions.csv）。
    /// 2026-12-16 試玩（凍結世界 1858 生）：冠軍 10 場時上過競技場的人只有 1% 到得了，競技場之王 0.1%。
    /// </summary>
    public static readonly IReadOnlyList<(string Name, int Wins)> Ranks = Professions.Ladder("競技場").Select(r => (Name: r.Name, Wins: r.Threshold)).ToArray();

    /// <summary>【TEMP】鬥-2：比武大會被打倒時落下殘疾的機會（%）。</summary>
    public const int TempBoutMaimPercent = 30;

    /// <summary>鬥-3：照勝場的名號。</summary>
    public static string RankOf(int wins) => Ranks.Last(r => wins >= r.Wins).Name;
}
