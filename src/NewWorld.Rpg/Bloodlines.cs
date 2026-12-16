namespace NewWorld.Rpg;

/// <summary>New-World 血-1～血-9：吸血鬼與狼人的血脈。</summary>
public static class Bloodlines
{
    /// <summary>血-1：一種血脈——被咬或受詛咒、天生、頂點（glossary「血脈」類的名字）。</summary>
    public sealed record Kind(string Name, string Turned, string Born, string Apex);

    public static readonly IReadOnlyList<Kind> All = new[]
    {
        new Kind("吸血鬼", "吸血鬼", "純血吸血鬼", "吸血鬼始祖"),
        new Kind("狼人", "狼人", "天生狼人", "狼王"),
    };

    /// <summary>血-1：glossary 裡的六個血脈名。</summary>
    public static IEnumerable<string> Names => All.SelectMany(k => new[] { k.Turned, k.Born, k.Apex });

    /// <summary>這個血脈名屬於哪一種（不是血脈＝null）。</summary>
    public static Kind? KindOf(string name) => All.FirstOrDefault(k => name == k.Turned || name == k.Born || name == k.Apex);

    /// <summary>血-2：不老、只有特別的死法殺得死（純血吸血鬼、吸血鬼始祖）。</summary>
    public static bool Ageless(string name) => name is "純血吸血鬼" or "吸血鬼始祖";

    /// <summary>血-2：殺得死不老血脈的死因（死因文字含其中一個；「永眠」＝自己選擇長眠，像真神的昇神）。</summary>
    public static readonly IReadOnlyList<string> SlayWords = new[] { "木樁", "陽光", "聖火", "斬首", "銀", "永眠" };

    public static bool Slays(string cause) => SlayWords.Any(w => cause.Contains(w, StringComparison.Ordinal));

    /// <summary>
    /// 【TEMP】血-2、血-3、血-4、血-6、血-7：被咬的吸血鬼老死機會的除數；血渴到幾開始傷身、每段扣多少健康；吸血回多少健康；
    /// 狼人每段月圓將至的機會（%）；孩子天生帶著的機會（%）；血族獵人要獵殺幾個。
    /// </summary>
    public const int TempTurnedAgingDivisor = 4, TempThirstLimit = 3, TempThirstHealth = 10, TempFeedHealth = 10, TempMoonPercent = 25,
        TempInheritPercent = 50, TempHunter = 3;
}
