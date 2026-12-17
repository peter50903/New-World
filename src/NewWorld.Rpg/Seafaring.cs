namespace NewWorld.Rpg;

/// <summary>New-World 海-2～海-8：船、海戰、海盜、劫掠、私掠許可。</summary>
public static class Seafaring
{
    /// <summary>海-2：glossary「船」類的船與船級（同一時間只有一艘）。</summary>
    public static readonly IReadOnlyDictionary<string, int> Ships = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["小帆船"] = 1, ["快船"] = 2, ["大帆船"] = 3, ["戰艦"] = 4, ["幽靈船"] = 4,
    };

    /// <summary>海-2：船級（沒有船＝0）。</summary>
    public static int Tier(string ship) => Ships.GetValueOrDefault(ship);

    /// <summary>海-3：跑得快的船（揚帆逃走有加成）。</summary>
    public static bool Swift(string ship) => ship is "快船" or "幽靈船";

    /// <summary>海-5：劫掠的對象。</summary>
    public static readonly IReadOnlyList<string> Prey = new[] { "商船", "港口" };

    /// <summary>【TEMP】海-3：船級每級加多少成功率；快船揚帆逃走再加多少；打輸時沉船的機會（%）。</summary>
    public const int TempTierBonus = 5, TempSwiftBonus = 15, TempSinkPercent = 50;

    /// <summary>
    /// 【TEMP】海-4：大副、大師的海盜聲望門檻（大師在最後）；海-8：私掠船長要拿著許可劫掠幾次；
    /// 海盜每段（半年）出海跑一趟、聲望 +1 的機會（%）；有自己的船時每段的分紅＝船級 × 這麼多金幣。
    /// 2026-12-17 試玩（凍結的大地圖 1904 生）：只靠事件時當過海盜的人劫掠最多 2 次，海盜王、私掠船長都是 0。
    /// </summary>
    public const int TempMateFame = 4, TempPrivateer = 3, TempVoyagePercent = 25, TempShareGold = 5, TempMasterFame = 10;

    /// <summary>海-4：海盜的名號。</summary>
    public static string RankOf(bool king, bool captain, int fame)
        => king ? "海盜王" : captain ? "船長" : fame >= TempMasterFame ? "大師" : fame >= TempMateFame ? "大副" : "水手"; // 使用者 2026-12-17：大師是所有職業都要經過的一階（船上的大師＝領航的老手）
}
