namespace NewWorld.Rpg;

/// <summary>New-World 教-1：一個邪教——邪神、教派名、寫回世界時換上的核心信條與教義、真神賜的專長（config/rpg/cults.csv）。</summary>
public sealed record CultGod(string Cult, string God, string Text, string Sect, string Tenet, IReadOnlyList<string> Doctrines, string Feat);

/// <summary>New-World 教-1～教-10：邪教。</summary>
public static class Cults
{
    private static readonly Lazy<IReadOnlyList<CultGod>> Loaded = new(() => Csv.ReadEmbedded("cults.csv")
        .Select(r => new CultGod(r["邪教"], r["邪神"], r["說明"], r["教派名"], r["信條"],
            r["教義"].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), r["專長"]))
        .ToList());

    /// <summary>教-1：七個邪教（淫邪、貪婪、殺戮、腐朽、死亡、謊言、暴食）。</summary>
    public static IReadOnlyList<CultGod> All => Loaded.Value;

    public static CultGod? Of(string cult) => All.FirstOrDefault(c => c.Cult == cult);

    /// <summary>教-9：條件裡邪教可以寫的值（七個邪教、任何、無）。</summary>
    public static IEnumerable<string> ConditionValues => All.Select(c => c.Cult).Append("任何").Append("無");

    public static readonly IReadOnlyList<string> Roles = new[] { "信徒", "教主" };

    /// <summary>
    /// 【TEMP】教-2：邪神是真的機率（%）；教-4：信徒多少算教團、算大教派（寫回世界；使用者 2026-12-16 定 100）；教-8：當地有多少‰的人信才算「當地邪教」。
    /// </summary>
    public const int TempRealPercent = 50, TempOrder = 30, TempLocalPermille = 50;

    /// <summary>教-4：信徒 100 以上算大教派、寫回世界（使用者 2026-12-16：要 100 人才值得被記錄）。</summary>
    public const int Scale = 100;

    /// <summary>
    /// 【TEMP】教-4：教主的邪教每段自己增加信徒數的幾 %（改信機率），越接近 TempGrowthCap 長得越慢；每段曝光的機會＝信徒數 ÷ TempExposureDivisor（%），最多 TempExposureCap%。
    /// 2026-12-16 試玩（凍結世界約 1950 生）：6% 不設上限時邪教教主 4.8%、最多 34224 名信徒，太容易；2%、上限 300 時 0.3%（教主死時信徒前 1% 127），偏難；3% 時 1.2%（教主死時信徒中位 22、前 5% 132、最多 247）。
    /// </summary>
    public const int TempGrowthPercent = 3, TempGrowthCap = 300, TempExposureDivisor = 2, TempExposureCap = 50;

    /// <summary>【TEMP】業-10、教-6：剿滅幾個邪教算「邪教剋星」。</summary>
    public const int TempHunter = 3;
}

/// <summary>New-World 教-3：你現在所在的邪教（一次只能在一個）。</summary>
public sealed class CultState
{
    /// <summary>邪教（淫邪…）。</summary>
    public required string Cult { get; init; }

    /// <summary>信徒或教主。</summary>
    public required string Role { get; set; }

    /// <summary>教派名（例：灰石鎮紅帳會）。</summary>
    public required string Name { get; init; }

    /// <summary>教-2：邪神是不是真的（暗中決定；<see cref="Revealed"/> 之前玩家不知道）。</summary>
    public bool Real { get; init; }

    public bool Revealed { get; set; }

    public CultGod God => Cults.Of(Cult)!;
}
