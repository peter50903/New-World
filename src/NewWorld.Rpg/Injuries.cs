namespace NewWorld.Rpg;

/// <summary>態-22（2026-12-27 遊玩反饋第 23 條）：一種傷勢——多嚴重、要幾段才好、好之前不能選的人生重心、看哪些字判斷是這種傷。</summary>
public sealed record InjuryKind(string Name, string Severity, int Periods, IReadOnlyList<string> BlockedFocuses, IReadOnlyList<string> Keywords, bool Default);

/// <summary>態-22：身上的一處傷勢（還要幾段才好）。</summary>
public sealed class InjuryState
{
    public required string Name { get; init; }

    public int Left { get; set; }

    /// <summary>這一段才受的傷：這一段結束時先不算好轉（不然「約 6 個月才會好」的傷，同一段就寫「好了」）。不存檔。</summary>
    public bool Fresh { get; set; }
}

/// <summary>
/// 態-2、態-22、態-23（2026-12-27 遊玩反饋第 23 條：「魯莽的行為導致了受傷，但實際上對我的影響微乎其微」）：
/// 健康上限約 30、受傷夠重就留下傷勢、健康低時檢定減值。清單在 <c>config/rpg/injuries.csv</c>，說明與減值在 <c>glossary/傷勢.csv</c>。
/// </summary>
public static class Injuries
{
    /// <summary>【TEMP】態-2：人類成年的健康上限基本值（種族特長、特質、專長再加減）。</summary>
    public const int TempBaseMaxHealth = 30;

    /// <summary>【TEMP】態-22：一次損失佔健康上限多少（%）算輕傷、中傷、重傷；輕傷、中傷留下傷勢的機率（%）。重傷一定留下。</summary>
    public const int TempLightLossPercent = 9, TempMediumLossPercent = 18, TempHeavyLossPercent = 30, TempLightChance = 40, TempMediumChance = 75;

    /// <summary>【TEMP】態-23：健康低於一半、四分之一時所有檢定的減值。</summary>
    public const int TempHalfHealthPenalty = 2, TempQuarterHealthPenalty = 4;

    public static readonly IReadOnlyList<string> Severities = new[] { "輕", "中", "重" };

    private static readonly Lazy<IReadOnlyList<InjuryKind>> Loaded = new(() => Csv.ReadEmbedded("injuries.csv").Select(r => new InjuryKind(
        r["傷勢"], r["嚴重"], int.Parse(r["段數"], System.Globalization.CultureInfo.InvariantCulture),
        Split(r["不能選"]), Split(r["關鍵字"]), r["預設"] == "是")).ToArray());

    public static IReadOnlyList<InjuryKind> All => Loaded.Value;

    public static InjuryKind? Get(string name) => All.FirstOrDefault(k => k.Name == name);

    private static string[] Split(string text) => text.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>一次損失多少點算哪一級（0＝不夠重，1 輕、2 中、3 重）。</summary>
    public static int Level(int loss, int maxHealth)
    {
        var percent = loss * 100 / Math.Max(1, maxHealth);
        return percent >= TempHeavyLossPercent ? 3 : percent >= TempMediumLossPercent ? 2 : percent >= TempLightLossPercent ? 1 : 0;
    }

    /// <summary>這一級的傷看事件的文字挑一種（「火」→燒傷、「摔」→骨折…），都沒有就用這一級的預設。</summary>
    public static InjuryKind Pick(int level, string context)
    {
        var severity = Severities[Math.Clamp(level, 1, 3) - 1];
        var kinds = All.Where(k => k.Severity == severity).ToList();
        return kinds.FirstOrDefault(k => k.Keywords.Any(w => context.Contains(w, StringComparison.Ordinal)))
            ?? kinds.First(k => k.Default);
    }

    /// <summary>健康低時所有檢定的減值（0、−2、−4）。</summary>
    public static int HealthPenalty(int health, int maxHealth)
        => health * 4 <= maxHealth ? -TempQuarterHealthPenalty : health * 2 <= maxHealth ? -TempHalfHealthPenalty : 0;

    /// <summary>還要幾段的說法（給角色窗與結果）。</summary>
    public static string Remaining(int periods, int halfYearsPerPeriod)
    {
        var months = periods * halfYearsPerPeriod * 6;
        return months < 12 ? $"約 {months} 個月" : months % 12 == 0 ? $"約 {months / 12} 年" : $"約 {months / 12} 年半";
    }
}
