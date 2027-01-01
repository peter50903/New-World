namespace NewWorld.Rpg;

/// <summary>New-World 時-23：遇到的事合現在的自己——重心、身分、職業對上的事件加權。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】時-23：重心對上 ×5、身分對上 ×3、職業與組織對上 ×2、家庭（已婚、有子女）對上 ×3（相乘）。</summary>
    public const int TempFocusWeight = 5, TempRankWeight = 3, TempCareerWeight = 2, TempFamilyWeight = 3;

    /// <summary>【TEMP】時-23（2027-01-01）：寫給在這裡被通緝的人的事件（追捕、懸賞告示）×3。</summary>
    public const int TempWantedWeight = 3;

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

    /// <summary>時-23（2026-12-24）：這個事件寫的是不是自己的家庭（條件要已婚，或要有子女）。</summary>
    internal static bool AboutFamily(LifeEvent e)
        => e.Conditions.Any(c => c.Key == "標記" && c.Value == "已婚"
            || c.Key is "子女" or "成年子女" or "未成年子女" or "懂事的子女" && (c.Op == ">=" && c.Value != "0" || c.Op == ">"));

    /// <summary>時-23（2027-01-01 讀完整人生：殺了騎士被通緝，在家鄉又住了十二年，一次也沒遇到追捕）：這個事件是不是寫給在這裡被通緝的人。</summary>
    internal static bool AboutWanted(LifeEvent e)
        => e.Conditions.Any(c => c.Key == "通緝" && c.Op == "=" && c.Value.Split('|').Contains("此地"));

    /// <summary>時-23：這個事件的權重要加幾倍（重心、身分、職業、家庭對上就加，相乘）。</summary>
    internal int Relevance(LifeEvent e)
        => (OnFocus(e) ? TempFocusWeight : 1) * (FitsRank(e) ? TempRankWeight : 1) * (AboutCareer(e) ? TempCareerWeight : 1) // 組-3：效忠的重心也算
            * (AboutFamily(e) ? TempFamilyWeight : 1) * (AboutTalent(e) ? Talents.TempTalentWeight : 1) // 賦-4
            * (DrawnTo(e) ? TraitKinds.TempThemeWeight : 1) // 賦-8：多遇
            * (AboutWanted(e) ? TempWantedWeight : 1);

    /// <summary>時-23：只看重心、身分、職業、家庭對上的事件（銜接檢查器用）。</summary>
    internal bool Relevant(LifeEvent e) => OnFocus(e) || FitsRank(e) || AboutCareer(e) || AboutFamily(e);
}
