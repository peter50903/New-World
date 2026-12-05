using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;

namespace WorldSimulation.Core.World.Demo;

/// <summary>New-World 企劃書 權-3：性別法。</summary>
public enum DemoGenderLaw
{
    MaleOnly,
    MalePreference,
    Equal,
    FemalePreference,
    FemaleOnly,
}

/// <summary>New-World 企劃書 權-3：順序法。</summary>
public enum DemoSuccessionOrder
{
    Eldest,
    Youngest,
    Seniority,
}

/// <summary>
/// New-World 企劃書 權-2～權-5：繼承法（參考 CK3）。每個文化一套，文化分化時多半沿用母文化的；
/// 歷史引擎的領袖繼位與玩家出生時的順位都照它。<see cref="Default"/>（男女平等長嗣）與萃取前的世襲規則相同。
/// </summary>
public sealed record DemoSuccessionLaw(DemoGenderLaw Gender, DemoSuccessionOrder Order)
{
    public const string Namespace = "TEMP-SUCCESSION-LAW-v1";

    /// <summary>【TEMP】權-4：文化分化時沿用母文化繼承法的百分比。</summary>
    public const int TempInheritPercent = 70;

    /// <summary>【TEMP】權-4：性別法與順序法的初始權重。</summary>
    private static readonly (DemoGenderLaw Law, int Weight)[] TempGenderWeights =
    {
        (DemoGenderLaw.MaleOnly, 10), (DemoGenderLaw.MalePreference, 40), (DemoGenderLaw.Equal, 30),
        (DemoGenderLaw.FemalePreference, 15), (DemoGenderLaw.FemaleOnly, 5),
    };

    private static readonly (DemoSuccessionOrder Order, int Weight)[] TempOrderWeights =
    {
        (DemoSuccessionOrder.Eldest, 70), (DemoSuccessionOrder.Youngest, 10), (DemoSuccessionOrder.Seniority, 20),
    };

    public static DemoSuccessionLaw Default { get; } = new(DemoGenderLaw.Equal, DemoSuccessionOrder.Eldest);

    public string Name => $"{GenderName(Gender)}{OrderName(Order)}繼承";

    public static string GenderName(DemoGenderLaw law) => law switch
    {
        DemoGenderLaw.MaleOnly => "限男",
        DemoGenderLaw.MalePreference => "男性優先",
        DemoGenderLaw.Equal => "男女平等",
        DemoGenderLaw.FemalePreference => "女性優先",
        DemoGenderLaw.FemaleOnly => "限女",
        _ => throw new ArgumentOutOfRangeException(nameof(law)),
    };

    public static string OrderName(DemoSuccessionOrder order) => order switch
    {
        DemoSuccessionOrder.Eldest => "長嗣",
        DemoSuccessionOrder.Youngest => "幼嗣",
        DemoSuccessionOrder.Seniority => "家族年長",
        _ => throw new ArgumentOutOfRangeException(nameof(order)),
    };

    /// <summary>這個性別有沒有繼承權（限男、限女時另一性別沒有）。</summary>
    public bool Allows(DemoTempSex sex) => Gender switch
    {
        DemoGenderLaw.MaleOnly => sex == DemoTempSex.Male,
        DemoGenderLaw.FemaleOnly => sex == DemoTempSex.Female,
        _ => true,
    };

    /// <summary>同一輩裡性別的先後（小的先）；平等時都一樣。</summary>
    public int SexRank(DemoTempSex sex) => Gender switch
    {
        DemoGenderLaw.MalePreference => sex == DemoTempSex.Male ? 0 : 1,
        DemoGenderLaw.FemalePreference => sex == DemoTempSex.Female ? 0 : 1,
        _ => 0,
    };

    /// <summary>權-4：文化的繼承法。只用實體局部亂數（不推進任何亂數流），同一世界種子＋同一文化結果固定。</summary>
    public static DemoSuccessionLaw Of(DemoCultureState culture, int cultureId, RngRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(registry);
        for (var depth = 0; depth < 64 && cultureId > 0; depth++)
        {
            var c = culture.Culture(cultureId);
            if (c is null)
                break;
            var random = EntityLocalRandom.Create(registry, EntityId.From((ulong)cultureId), RngStreams.Character, Namespace);
            if (c.ParentId > 0 && c.ParentId != cultureId && (int)(random.GetUInt64(0) % 100UL) < TempInheritPercent)
            {
                cultureId = c.ParentId;
                continue;
            }
            return new DemoSuccessionLaw(Pick(TempGenderWeights, random.GetUInt64(1)), Pick(TempOrderWeights, random.GetUInt64(2)));
        }
        return Default;
    }

    private static T Pick<T>((T Item, int Weight)[] table, ulong draw)
    {
        var roll = (int)(draw % (ulong)table.Sum(t => t.Weight));
        foreach (var (item, weight) in table)
        {
            roll -= weight;
            if (roll < 0)
                return item;
        }
        return table[^1].Item;
    }
}
