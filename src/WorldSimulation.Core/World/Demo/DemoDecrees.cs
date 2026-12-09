namespace WorldSimulation.Core.World.Demo;

/// <summary>New-World 權-7、權-8：玩家寫回世界的詔令種類。</summary>
public enum DemoDecreeKind
{
    /// <summary>建國：玩家所在的聚落脫離上級獨立（記「獨立」）。</summary>
    Independence = 1,

    /// <summary>篡位：玩家接管所在國度的王座（記「篡位」；國家、首都、王座所在與隸屬都不變）。</summary>
    Usurp = 2,

    /// <summary>即位：玩家成為那個聚落的具名領袖（原本的領袖讓位）；活著時不會被歷史引擎安排老死。</summary>
    Crown = 3,

    /// <summary>辭世：玩家死了，他的領袖位子照當地繼承法傳下去。</summary>
    Passing = 4,

    /// <summary>開拓：玩家帶著追隨者離開所在聚落，到附近的空地建新聚落（照開拓隊的規則走，抵達後新聚落本來就不屬於任何國度）。</summary>
    Found = 5,

    /// <summary>國策：玩家在朝會上定下的國策（<see cref="DemoDecree.Policy"/>＝「鍵=值」），記在王座所在的聚落。</summary>
    Policy = 6,

    /// <summary>宣戰：玩家的國度向最近的鄰國出兵（不看兵力與停戰，玩家自己決定）。</summary>
    War = 7,

    /// <summary>求和：玩家的國度是攻方就收兵白和平；是守方就把戰爭目標割讓給對方。</summary>
    Peace = 8,
}

/// <summary>
/// New-World 權-8：玩家的詔令。<see cref="Week"/>＝套用它的週結算（下達時還沒結算的第一週）；
/// 存在世界狀態裡，讀檔重播週報時一起重播，存檔驗證照樣成立。
/// </summary>
public sealed record DemoDecree(int Week, DemoDecreeKind Kind, int SettlementId, string Cause,
    string Person = "", DemoTempSex Sex = DemoTempSex.Male, int BirthYear = 0, string Policy = "")
{
    /// <summary>【TEMP】權-7：開拓詔令最多帶走幾個人（也不超過聚落倖存者的一半）。</summary>
    public const long TempFoundingParty = 30;

    /// <summary>
    /// 權-8：玩家本人在歷史引擎裡的代表人物（在某週時）——即位過、還沒辭世的那一位：同一個聚落、同名的領袖。
    /// </summary>
    public static Func<DemoRepresentative, bool> PlayerAt(IReadOnlyList<DemoDecree> decrees, int week)
    {
        var crowned = new HashSet<(int, string)>();
        foreach (var d in decrees.Where(d => d.Week <= week))
        {
            if (d.Kind == DemoDecreeKind.Crown)
                crowned.Add((d.SettlementId, d.Person));
            else if (d.Kind == DemoDecreeKind.Passing && d.Week < week)
                crowned.Remove((d.SettlementId, d.Person));
        }
        return r => r.Role == DemoRepresentativeRole.Leader && crowned.Contains((r.SettlementId, r.Name));
    }
}
