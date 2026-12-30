namespace NewWorld.Rpg;

/// <summary>New-World 態-21：換行業與組織帶來的身分；介-31：狀態窗的名號。</summary>
public sealed partial class LifeSession
{
    /// <summary>態-21：平民的行業（不分高低，可以互換）。</summary>
    internal static readonly string[] CommonTrades = { "農民", "工匠", "士兵", "商人", "奴隸商人", "神職" };

    /// <summary>態-21：自由的平民（流民或平民行業）——換行業、加入組織時身分會跟著換。</summary>
    internal static bool FreeCommoner(string rank) => rank == "流民" || CommonTrades.Contains(rank, StringComparer.Ordinal);

    /// <summary>態-21：`身分:` 指定另一個平民行業，而且目前是自由的平民——平行換行業。</summary>
    internal static bool SwitchesTrade(string current, string target)
        => current != target && FreeCommoner(current) && CommonTrades.Contains(target, StringComparer.Ordinal);

    /// <summary>態-21：加入組織後的身分。</summary>
    internal static string RankOfOrg(string org) => org switch
    {
        "商會" => "商人",
        "匠人" => "工匠",
        "神殿" => "神職",
        _ => "士兵", // 騎士團、軍隊、傭兵
    };

    /// <summary>態-21：記號代表的組織（從軍、傭兵、祭司）。</summary>
    internal static string? OrgOfFlag(string flag) => flag switch
    {
        "從軍" => "軍隊",
        "傭兵" => "傭兵",
        "祭司" => "神殿",
        _ => null,
    };

    /// <summary>態-21：加入組織——自由的平民換成組織的身分，記下原本的身分。</summary>
    private void JoinOrg(string org, List<string> result)
    {
        var c = Character;
        // 組-13：奴隸被組織收留（騎士團收容逃奴…）就不再是誰的奴隸；離開時回到流民，不會回去當奴隸。
        if (c.Rank == "奴隸" && !c.RankBefore.ContainsKey(org))
        {
            c.Rank = "流民";
            c.Biography.Add($"{Age} 歲：被收留，不再是奴隸。");
            result.Add("從今天起，你不再是誰的奴隸了。");
            if (c.Flags.Remove("角鬥士")) // 鬥-4：也離開了鬥技場
                c.Biography.Add($"{Age} 歲：離開了鬥技場。");
        }
        if (!FreeCommoner(c.Rank) || c.RankBefore.ContainsKey(org))
            return;
        c.RankBefore[org] = c.Rank;
        var rank = RankOfOrg(org);
        if (c.Rank == rank)
            return;
        c.Rank = rank;
        c.Biography.Add($"{Age} 歲：身分成為{rank}。");
        result.Add($"你的身分成了{rank}。");
    }

    /// <summary>組-12（2026-12-31 讀完整人生：士兵家的女兒一輩子「士兵」，卻從沒進過軍營，四十多歲還「下了值回到營房」等軍餉）：
    /// 士兵家的孩子成年就進了軍營——身分「士兵」就是在軍中當兵；之後離開軍隊、沒有別的本行，就成了流民。</summary>
    private void ComeOfAge(List<string> result)
    {
        var c = Character;
        if (c.Rank != "士兵" || c.Flags.Contains("從軍") || c.Flags.Contains("傭兵") || c.KnightOrder != 0 || c.Loyalty.Length > 0)
            return;
        c.RankBefore["軍隊"] = "流民";
        NoteMark("從軍");
        c.Flags.Add("從軍");
        c.Biography.Add($"{Age} 歲：進了軍營。");
        result.Add("你成年了。士兵家的孩子都要當兵，你也進了軍營。");
        SyncOrgs(result);
    }

    internal void ComeOfAgeForTest() => ComeOfAge(new List<string>());

    /// <summary>態-21：離開組織——身分還是組織給的，就變回加入前的身分。</summary>
    private void LeaveOrg(string org, List<string> result)
    {
        var c = Character;
        if (!c.RankBefore.Remove(org, out var before))
            return;
        if (c.Rank != RankOfOrg(org) || c.Rank == before)
            return;
        c.Rank = before;
        if (org == "軍隊" && before == "流民" && BirthStatuses.Name(c.Birth.Status) == "士兵") // 組-12：士兵家的孩子離開軍隊
        {
            c.Biography.Add($"{Age} 歲：不再當兵，成了流民。");
            result.Add("你不再是士兵了。除了當兵，你沒有別的本行，成了四處找活的流民。");
            return;
        }
        c.Biography.Add($"{Age} 歲：身分變回{before}。");
        result.Add($"你的身分變回了{before}。");
    }

    /// <summary>【TEMP】介-31：狀態窗最多顯示幾個名號。</summary>
    public const int TempShownCareers = 2;

    /// <summary>介-31：通用的階名，前面要加上組織或行當。</summary>
    private static readonly HashSet<string> PlainRanks = new(StringComparer.Ordinal)
        { "學徒", "大師", "首領", "侍從", "隊長", "書記", "代理人", "會長", "水手", "大副", "新血" };

    private static string Titled(string org, string rank) => PlainRanks.Contains(rank) ? org + rank : rank;

    /// <summary>介-31：目前的職業名號（騎士團、商會、匠人、醫者、地下公會、海盜、角鬥士的順序）。</summary>
    public IReadOnlyList<string> Careers()
    {
        var c = Character;
        var list = new List<string>();
        if (OrderFaith is not null)
            list.Add(OrderMaster ? "騎士團長" : Titled("騎士團", Knights.RankOf(Merit, OrderMaster)));
        if (c.House.Length > 0)
            list.Add(Titled("商會", Trade.RankOf(TradeFame, HouseMaster)));
        if (c.Craft.Length > 0)
        {
            var rank = Craft.RankOf(Works, DivineSmith);
            list.Add(rank == "工匠" ? c.Craft : Titled(c.Craft, rank));
        }
        if (c.Flags.Contains("醫者"))
        {
            var rank = c.Titles.Contains("神醫") ? "神醫" : Plague.RankOf(c.Counters.GetValueOrDefault("救治"));
            list.Add(Titled("醫者", rank));
        }
        foreach (var g in Guilds.All)
        {
            if (c.Flags.Contains(g.LeaderFlag))
                list.Add(g.LeaderTitle);
            else if (c.Flags.Contains(g.Flag))
                list.Add(Titled(g.Name, Guilds.RankOf(g, c.Counters.GetValueOrDefault(g.Fame))));
        }
        if (c.Flags.Contains("海盜"))
            list.Add(Titled("海盜", Seafaring.RankOf(c.Titles.Contains("海盜王"), c.Ship.Length > 0, c.Counters.GetValueOrDefault("海盜聲望"))));
        if (c.Flags.Contains("角鬥士"))
            list.Add("角鬥士");
        return list.Take(TempShownCareers).ToList();
    }

    /// <summary>介-24、介-31：狀態窗的身分（後面接名號）。</summary>
    public string RankLine => Careers() is { Count: > 0 } careers ? $"{Character.Rank}（{string.Join("、", careers)}）" : Character.Rank;
}
