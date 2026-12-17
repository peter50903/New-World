namespace NewWorld.Rpg;

/// <summary>New-World 謀-1～謀-5：宮廷的職位、陰謀的目標與進度、被下毒。</summary>
public static class Court
{
    /// <summary>謀-1：宮廷的職位。</summary>
    public static readonly IReadOnlyList<string> Posts = new[] { "侍從", "書記", "御醫", "寵臣", "朝臣" };

    /// <summary>謀-2：陰謀的目標（前六種寫回世界；後兩種只在這一生）。</summary>
    public static readonly IReadOnlyList<string> Targets = new[] { "毒殺國君", "毒殺領主", "毒殺王后", "毒殺王儲", "挑撥叛變", "扶植傀儡", "毒殺配偶", "毒殺繼承人" };

    /// <summary>
    /// 【TEMP】謀-2：陰謀進度到多少就能動手；每段被發現的機會（%）＝底 + 每個同謀；每兩個同謀進度多 +1。
    /// 謀-4：有權有勢的人每段被盯上的機會（%）；中毒扣多少健康。謀-5：「毒師」要毒殺幾個人。
    /// </summary>
    public const int TempReady = 6, TempLeakPercent = 5, TempLeakPerAccomplice = 4, TempTargetedPercent = 4, TempPoisonHealth = 40, TempPoisoner = 3;

    /// <summary>謀-4：試毒者（部屬）讓被盯上的機會減半。</summary>
    public const string Taster = "試毒者";

    /// <summary>謀-2：這種陰謀是不是下毒（計數「毒殺」）。</summary>
    public static bool IsPoison(string target) => target.StartsWith("毒殺", StringComparison.Ordinal);
}
