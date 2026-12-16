namespace NewWorld.Rpg;

/// <summary>New-World 疫-1～疫-6：染疫、病根、醫者之路。</summary>
public static class Plague
{
    /// <summary>【TEMP】疫-3：染疫每段扣多少健康；每段撐過去的機會（%）；撐過去留下病根的機會（%）；同住的家人每段被傳染而死的機會（%）。</summary>
    public const int TempSickHealth = 15, TempRecoverPercent = 40, TempScarPercent = 30, TempFamilyPercent = 15;

    /// <summary>【TEMP】疫-4：醫者的名號與救治門檻（學徒、醫者、名醫）。</summary>
    public static readonly IReadOnlyList<(string Name, int Cured)> Ranks = new[] { ("學徒", 0), ("醫者", 5), ("名醫", 15) };

    /// <summary>
    /// 【TEMP】疫-4：醫者每段治好一個病人的機會（%）與酬勞；疫-2：瘟疫過後多久還算「此地在鬧瘟疫」——
    /// 世界裡染上後幾週、這一生記下的幾天（人生一段是半年，比世界裡鬧的 12 週長，不然後續的事件永遠趕不上）。
    /// </summary>
    public const int TempHealPercent = 30, TempHealGold = 5, TempRecentWeeks = 26, TempLocalDays = 182;

    /// <summary>疫-3：瘟疫留下的殘疾（不是戰鬥的傷，戰鬥不會落下它）。</summary>
    public const string Scar = "病根";

    /// <summary>疫-4：照救治人數的名號。</summary>
    public static string RankOf(int cured) => Ranks.Last(r => cured >= r.Cured).Name;
}
