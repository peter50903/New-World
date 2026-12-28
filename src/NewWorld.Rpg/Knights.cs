using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 團-1～團-5：騎士團的階級、誓言與聖戰。</summary>
public static class Knights
{
    /// <summary>
    /// 團-1、職-6：騎士團的階級與團功門檻（侍從、見習騎士、騎士團騎士、隊長、大師；團長由事件奪得；數值在 professions.csv）。
    /// 2026-12-17 試玩（凍結小地圖、史前 150 年，1839 生；門檻 3／8／15、每段任務 20%）：入團的人中位團功 25，死時多半是隊長，大團長 4.6%——升得太快。
    /// </summary>
    public static readonly IReadOnlyList<(string Name, int Merit)> Ranks = Professions.Ladder("騎士團").Select(r => (Name: r.Name, Merit: r.Threshold)).ToArray();

    /// <summary>團-1：團長（標記「騎士團長」，階級 4）。</summary>
    public const string Master = "團長", MasterFlag = "騎士團長";

    /// <summary>
    /// 【TEMP】團-1：上流出身的人加入時直接從幾點團功起算（已經受封的人從 <see cref="TempKnightedMerit"/> 起算，直接是騎士團騎士）；團員每段出任務的機會（%）。
    /// 團-2：清貧的誓言每段身上最多留幾枚金幣。團-4：坐大的團功門檻、國君多疑時每段起疑的機會（%）。
    /// </summary>
    public const int TempNobleMerit = 3, TempKnightedMerit = 10, TempMissionPercent = 10, TempPovertyGold = 200, TempPowerMerit = 30, TempPurgePercent = 15;

    /// <summary>團-2：誓言（每個騎士團都要服從；其他依信仰而定）。</summary>
    public static readonly IReadOnlyList<string> Vows = new[] { "守貞", "清貧", "服從" };

    /// <summary>團-2：某信仰的騎士團要立的誓言。</summary>
    public static IReadOnlyList<string> VowsOf(DemoFaith? faith)
    {
        var vows = new List<string>();
        if (faith?.Doctrines.Contains("RDC_CLERGY_CELIBATE") == true)
            vows.Add("守貞");
        if (faith is not null && (faith.Doctrines.Contains("RDC_CLERGY_POVERTY") || faith.Doctrines.Contains("RDF_ASCETIC")))
            vows.Add("清貧");
        vows.Add("服從");
        return vows;
    }

    /// <summary>團-1：照團功的階級（0 侍從～3 隊長；團長＝4）。</summary>
    public static int Level(int merit, bool master)
        => master ? Ranks.Count : Ranks.Select((r, i) => (r, i)).Last(x => Math.Max(0, merit) >= x.r.Merit).i;

    /// <summary>團-1：階級的名稱。</summary>
    public static string RankOf(int merit, bool master) => master ? Master : Ranks[Level(merit, false)].Name;

    /// <summary>團-1：騎士團的名稱。</summary>
    public static string OrderName(string faith) => $"{faith}騎士團";
}
