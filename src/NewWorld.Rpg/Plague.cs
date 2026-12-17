namespace NewWorld.Rpg;

/// <summary>New-World 疫-1～疫-6：染疫、病根、醫者之路。</summary>
public static class Plague
{
    /// <summary>
    /// 【TEMP】疫-3：染疫每段扣多少健康；每段撐過去的機會（%）；撐過去留下病根的機會（%）；同住的家人每段被傳染而死的機會（%）。
    /// 2026-12-18 平衡：每段 −15 時，自然恢復每半年 +10（時-17）抵掉大半，凍結的小地圖 600 生染疫 10.3%、病死 0——調成 −35（淨 −25；休養生息淨 −5）。
    /// </summary>
    public const int TempSickHealth = 35, TempRecoverPercent = 40, TempScarPercent = 30, TempFamilyPercent = 15;

    /// <summary>疫-4、職-6：醫者的名號與救治門檻（學徒、醫者、名醫、大師；數值在 professions.csv）。</summary>
    public static readonly IReadOnlyList<(string Name, int Cured)> Ranks = Professions.Ladder("醫者").Select(r => (Name: r.Name, Cured: r.Threshold)).ToArray();

    /// <summary>
    /// 【TEMP】疫-4：醫者每段治好一個病人的機會（%）與酬勞；疫-2：瘟疫過後多久還算「此地在鬧瘟疫」——
    /// 世界裡染上後幾週、這一生記下的幾天（人生一段是半年，比世界裡鬧的 12 週長；要涵蓋到下一段、不到再下一段，不然後續的事件永遠趕不上）。
    /// 2026-12-17 試玩（凍結世界 1855 生）：記 182 天時下一段剛好過期，此地的瘟疫事件一個都沒出現；醫者每段 30% 時救治中位 30，九成死時是名醫。
    /// </summary>
    public const int TempHealPercent = 15, TempHealGold = 5, TempRecentWeeks = 40, TempLocalDays = 300;

    /// <summary>疫-3：瘟疫留下的殘疾（不是戰鬥的傷，戰鬥不會落下它）。</summary>
    public const string Scar = "病根";

    /// <summary>疫-4：照救治人數的名號。</summary>
    public static string RankOf(int cured) => Ranks.Last(r => cured >= r.Cured).Name;
}
