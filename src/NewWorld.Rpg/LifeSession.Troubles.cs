namespace NewWorld.Rpg;

/// <summary>New-World 人-19：重要的人出了大事——跳出事件讓你選，每段最多一件。</summary>
public sealed partial class LifeSession
{
    /// <summary>人-19：大事的種類。</summary>
    public static readonly IReadOnlyList<string> TroubleKinds = new[] { "落魄", "生病", "受傷", "入獄", "被通緝", "被欺負", "過世" };

    /// <summary>【TEMP】人-19：重要的人每段遇到這些事的機會（‰）；打仗時受傷的機會乘幾倍。</summary>
    public const int TempSickPermille = 8, TempHurtPermille = 5, TempJailPermille = 3, TempOutlawPermille = 2, TempBulliedPermille = 4, TempWarHurtTimes = 3;

    /// <summary>這一段出了大事、要問玩家的那個人（每段最多一個）。</summary>
    private Person? _troubled;

    /// <summary>人-19：這一段的大事已經變成事件找上門了（沒有的話，段落結束時寫成近況）。</summary>
    private bool _troubleShown;

    /// <summary>人-19：重要的人——父母、配偶、手足、戀人、摯友、宿敵。</summary>
    internal static bool Important(Person p) => p.Kin is "父親" or "母親" or "配偶" or "手足" || p.Relation is "戀人" or "摯友" or "宿敵";

    /// <summary>
    /// 人-19：重要的人出了大事——這一段還沒有人出事、也沒問過他這種事，就記下來、加上世界記號「親友出事」（事件像世界大事一樣先排），
    /// 近況那一行不寫（換成事件）；回傳＝成了事件。
    /// </summary>
    private bool Trouble(Person p, string kind)
    {
        if (!Important(p) || _troubled is not null || p.TroublesAsked.Contains(kind) || Age < AdultYears)
            return false;
        p.Trouble = kind;
        p.TroublesAsked.Add(kind);
        _troubled = p;
        _troubleShown = false;
        _worldFlags.Add("親友出事");
        return true;
    }

    /// <summary>人-19：每段替一個人擲一次——生病、受傷、入獄、被通緝、被欺負（落魄、過世照原本的人-5 算）。</summary>
    private void RollTrouble(Person p, List<string> result)
    {
        if (!Important(p) || _troubled is not null)
            return;
        var war = _worldFlags.Contains("國度開戰") ? TempWarHurtTimes : 1;
        var kind = PNext(1000) switch
        {
            var r when r < TempSickPermille => "生病",
            var r when r < TempSickPermille + TempHurtPermille * war => "受傷",
            var r when r < TempSickPermille + TempHurtPermille * war + TempJailPermille => "入獄",
            var r when r < TempSickPermille + TempHurtPermille * war + TempJailPermille + TempOutlawPermille => "被通緝",
            var r when r < TempSickPermille + TempHurtPermille * war + TempJailPermille + TempOutlawPermille + TempBulliedPermille
                && !SocialRank.Expand("上流").Contains(p.Rank) && p.Rank is not ("奴隸" or "流民") => "被欺負", // 人-19：沒有家、沒有錢的人不會被地痞上門要錢
            _ => null,
        };
        if (kind is not null && Trouble(p, kind))
            Character.Biography.Add($"{Age} 歲：{LifeText.Plain(WhoIs(p))}{p.Name}{TroubleText(kind)}。");
    }

    /// <summary>人-19：大事的說法（文字 {出事}）。</summary>
    internal static string TroubleText(string kind) => kind switch
    {
        "落魄" => "家道中落，流落街頭",
        "生病" => "病倒了",
        "受傷" => "受了重傷",
        "入獄" => "被關進了地牢",
        "被通緝" => "上了通緝的告示",
        "被欺負" => "被人欺負",
        _ => "過世了",
    };

    /// <summary>人-19：文字 {稱呼}——你的什麼人（父親、妻子、兄弟、摯友……）。</summary>
    private string Calling(Person p) => p.Kin switch
    {
        "父親" or "母親" => p.Kin,
        "配偶" => p.Sex == WorldSimulation.Core.World.Demo.DemoTempSex.Female ? "妻子" : "丈夫",
        "手足" => p.Sex == WorldSimulation.Core.World.Demo.DemoTempSex.Female ? "姊妹" : "兄弟",
        _ => p.Relation,
    };

    /// <summary>條件「出事」（家人、戀人、摯友）、「宿敵出事」（宿敵）。</summary>
    private bool HoldsTrouble(LifeCondition condition)
    {
        if (_troubled is not { } p || p.Trouble.Length == 0)
            return false;
        var nemesis = p.Relation == "宿敵";
        return (condition.Key == "宿敵出事") == nemesis && condition.Value.Split('|').Contains(p.Trouble);
    }

    /// <summary>人-19：效果「化解」——那個人的大事過去了（落魄的人身分恢復）。</summary>
    private void Resolved(List<string> result)
    {
        if (_bound is not { } p || p.Trouble.Length == 0)
            return;
        if (p.Trouble == "落魄" && p.RankBeforeFall.Length > 0)
            p.Rank = p.RankBeforeFall;
        p.Trouble = "";
    }

    /// <summary>人-19：段落結束，沒問到的大事也就過去了（照舊寫成近況）。</summary>
    private void EndTroublePeriod(List<string> result)
    {
        // 人-19（2026-12-30）：這一段排不上事件（例如同一段已經有別的世界大事），還是要讓你知道——戀人死在地震裡，你卻一句話也沒聽說。
        if (_troubled is { } p && !_troubleShown && p.TroublesAsked.Count > 0 && Age >= TempHearsayAge)
        {
            var kind = p.Alive ? p.Trouble : "過世";
            if (kind.Length > 0)
                result.Add($"你聽說{WhoIs(p)}{LifeText.Mark("人物", p.Name)}{(kind == "過世" ? $"去世了（{p.Death}）" : TroubleText(kind))}。");
        }
        _troubled = null;
        _troubleShown = false;
    }

    internal Person? TroubledForTest => _troubled;

    internal IReadOnlyList<string> EndTroublePeriodForTest()
    {
        var result = new List<string>();
        EndTroublePeriod(result);
        return result;
    }

    internal IReadOnlyList<string> KillForTest(Person p, string cause)
    {
        var result = new List<string>();
        PersonDies(p, cause, result);
        return result;
    }
}
