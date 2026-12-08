namespace WorldSimulation.Core.World.Demo;

/// <summary>New-World 權-10～權-12：玩家的國策（記在王座所在的聚落，對整個國度生效，直到再改）。</summary>
public static class DemoPolicies
{
    public const string Tax = "賦稅", Faith = "宗教", Levy = "兵役";

    /// <summary>每種國策可選的值（第一個是預設）。</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Choices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        [Tax] = new[] { "平常", "苛徵", "輕徭" },
        [Faith] = new[] { "不干涉", "信仰自由", "立國教", "迫害異教" },
        [Levy] = new[] { "募兵", "徵兵", "裁軍" },
    };

    /// <summary>【TEMP】權-11：糧稅比例（%）與忠誠；權-12：宗教國策的忠誠。</summary>
    public const long TempHeavyTaxPercent = 20, TempLightTaxPercent = 5;
    public const int TempConscriptionPercent = 150, TempDisarmPercent = 70, TempConscriptionLoyalty = -10, TempDisarmLoyalty = 5;
    public const int TempHeavyTaxLoyalty = -15, TempLightTaxLoyalty = 10, TempToleranceLoyalty = 10, TempStateFaithLoyalty = 5, TempPersecutionLoyalty = -20;

    public static bool IsValid(string key, string value) => Choices.TryGetValue(key, out var values) && values.Contains(value);

    /// <summary>「賦稅=苛徵」→（賦稅, 苛徵）；格式不對回傳 null。</summary>
    public static (string Key, string Value)? Parse(string text)
    {
        var i = text.IndexOf('=', StringComparison.Ordinal);
        if (i <= 0)
            return null;
        var (key, value) = (text[..i], text[(i + 1)..]);
        return IsValid(key, value) ? (key, value) : null;
    }

    /// <summary>
    /// 某週（含）以前、某國度（頂層 <paramref name="top"/>）的國策：王座所在聚落（或頂層）下過的最後一道國策詔令；沒有＝預設。
    /// </summary>
    public static string Of(IReadOnlyList<DemoDecree> decrees, int week, DemoRealms.Fold fold, int top, string key)
    {
        ArgumentNullException.ThrowIfNull(decrees);
        ArgumentNullException.ThrowIfNull(fold);
        var seat = fold.Seat(top);
        for (var i = decrees.Count - 1; i >= 0; i--)
        {
            var d = decrees[i];
            if (d.Kind == DemoDecreeKind.Policy && d.Week <= week && (d.SettlementId == seat || d.SettlementId == top)
                && Parse(d.Policy) is { } p && p.Key == key)
                return p.Value;
        }
        return Choices[key][0];
    }

    /// <summary>權-11：國策下的糧稅比例。</summary>
    public static long TaxPercent(string tax) => tax switch
    {
        "苛徵" => TempHeavyTaxPercent,
        "輕徭" => TempLightTaxPercent,
        _ => DemoFoodTax.TempTaxPercent,
    };

    /// <summary>權-13：國策下王軍的兵力（%）。</summary>
    public static int LevyPercent(string levy) => levy switch
    {
        "徵兵" => TempConscriptionPercent,
        "裁軍" => TempDisarmPercent,
        _ => 100,
    };

    /// <summary>權-11～權-13：國策對某個臣屬忠誠的影響。</summary>
    public static IEnumerable<DemoLoyaltyFactor> Loyalty(string tax, string faith, bool sameFaith, string levy = "募兵")
    {
        if (levy == "徵兵")
            yield return new("強徵兵丁", TempConscriptionLoyalty);
        else if (levy == "裁軍")
            yield return new("解甲歸田", TempDisarmLoyalty);
        if (tax == "苛徵")
            yield return new("苛捐雜稅", TempHeavyTaxLoyalty);
        else if (tax == "輕徭")
            yield return new("輕徭薄賦", TempLightTaxLoyalty);
        switch (faith)
        {
            case "信仰自由" when !sameFaith:
                yield return new("信仰自由", TempToleranceLoyalty);
                break;
            case "立國教" or "迫害異教" when sameFaith:
                yield return new("同奉國教", TempStateFaithLoyalty);
                break;
            case "迫害異教":
                yield return new("迫害異教", TempPersecutionLoyalty);
                break;
        }
    }
}
