namespace NewWorld.Rpg;

/// <summary>New-World 時-23：遇到的事合現在的自己——重心、身分、職業對上的事件加權。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】時-23：重心對上 ×4、身分對上 ×2、職業與組織對上 ×2（相乘）。</summary>
    public const int TempFocusWeight = 5, TempRankWeight = 3, TempCareerWeight = 2;

    /// <summary>時-23：算職業的記號（從軍、傭兵、角鬥士、醫者、祭司、海盜與地下公會的成員）。</summary>
    private static readonly HashSet<string> CareerFlags = new(new[] { "從軍", "傭兵", "角鬥士", "醫者", "祭司", "海盜" }
        .Concat(Guilds.All.SelectMany(g => new[] { g.Flag, g.LeaderFlag })), StringComparer.Ordinal);

    /// <summary>時-23：這個事件寫的是不是現在的身分。</summary>
    internal bool FitsRank(LifeEvent e)
        => e.Conditions.Any(c => c.Key == "身分" && c.Op == "=" && SocialRank.Expand(c.Value).Contains(Character.Rank));

    /// <summary>時-23：這個事件寫的是不是職業與組織（條件本身就保證人在裡面）。</summary>
    internal static bool AboutCareer(LifeEvent e)
        => e.Conditions.Any(c => c.Key is "騎士團" or "商會" or "匠人" or "邪教" or "宮廷" or "船" && c.Value != "無" && c.Op != "!="
            || c.Key is "騎士團階級" or "商會階級" or "匠人階級" or "邪教身分" or "船級" or "誓言" or "私掠"
            || c.Key == "標記" && CareerFlags.Contains(c.Value));

    /// <summary>時-23：這個事件的權重要加幾倍（重心、身分、職業對上就加，相乘）。</summary>
    internal int Relevance(LifeEvent e)
        => (e.Focus is not null && e.Focus == _focus ? TempFocusWeight : 1) * (FitsRank(e) ? TempRankWeight : 1) * (AboutCareer(e) ? TempCareerWeight : 1);

    /// <summary>時-23：只看重心、身分、職業對上的事件（銜接檢查器用）。</summary>
    internal bool Relevant(LifeEvent e) => e.Focus is not null && e.Focus == _focus || FitsRank(e) || AboutCareer(e);
}
