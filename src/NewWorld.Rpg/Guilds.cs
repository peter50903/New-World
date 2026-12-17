namespace NewWorld.Rpg;

/// <summary>New-World 會-1～會-7：盜賊公會與刺客公會。</summary>
public static class Guilds
{
    /// <summary>會-1：一個公會——成員標記、聲望計數、首領標記、各階級名（照聲望門檻）、首領的稱號。</summary>
    public sealed record Guild(string Name, string Flag, string Fame, string LeaderFlag, IReadOnlyList<string> Ranks, string LeaderTitle, int Income);

    /// <summary>
    /// 【TEMP】會-2：階級門檻（聲望 0、4、12、24）。
    /// 2026-12-16 試玩（凍結世界 1905 生）：門檻 5、15、30 時入過盜賊公會的人死時七成還是學徒，夜之王、弒君者各 0.2%。
    /// </summary>
    public static readonly IReadOnlyList<int> TempRankFame = new[] { 0, 4, 12, 24, 40 };

    /// <summary>【TEMP】會-3：首領每段的收入（盜賊收保護費、刺客收委託抽成）。</summary>
    public const int TempThiefIncome = 20, TempAssassinIncome = 15;

    /// <summary>
    /// 【TEMP】會-2：還不是首領的成員，每段替公會跑腿、聲望 +1 的機會（%）。
    /// 2026-12-16 試玩（凍結世界 1884 生）：只靠委託事件時入過盜賊公會的人只有 2% 到 24 聲望，夜之王 0.1%、弒君者 0%。
    /// </summary>
    public const int TempErrandPercent = 20;

    public static readonly IReadOnlyList<Guild> All = new[]
    {
        new Guild("盜賊公會", "盜賊公會", "盜賊聲望", "盜賊首領", new[] { "學徒", "扒手", "夜行者", "大盜", "大師" }, "夜之王", TempThiefIncome),
        new Guild("刺客公會", "刺客公會", "刺客聲望", "刺客首領", new[] { "新血", "影刃", "無聲者", "黑刃", "大師" }, "黑手", TempAssassinIncome),
    };

    /// <summary>會-2：照聲望的階級（首領另計）。</summary>
    public static string RankOf(Guild guild, int fame) => guild.Ranks[Math.Max(1, TempRankFame.Count(t => fame >= t)) - 1];

    /// <summary>【TEMP】會-5：竊盜初犯的罰金；付不出就坐牢，健康扣這麼多。</summary>
    public const int TempFine = 30, TempJailHealth = 15;

    /// <summary>會-5：落網的罪名。</summary>
    public static readonly IReadOnlyList<string> Crimes = new[] { "竊盜", "刺殺", "海盜" }; // 海-4：海盜是死罪

    /// <summary>會-4：刺殺的對象。</summary>
    public static readonly IReadOnlyList<string> Targets = new[] { "領主", "國君" };
}
