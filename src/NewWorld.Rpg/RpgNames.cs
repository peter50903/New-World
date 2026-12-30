using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>
/// New-World 人-1b（2026-12-31）：人生裡新出現的人（朋友、戀人、配偶、子女……）用的名字——世界的命名詞素，
/// 再加上 config/rpg/names.csv 的【TEMP】名字（一生遇到的人多，各二十個名字常常撞名；使用者可以換掉）。
/// 主角與出生時的父母照舊用世界的命名詞素。
/// </summary>
public static class RpgNames
{
    private static readonly Lazy<(string[] Female, string[] Male, string[] Family)> Loaded = new(() =>
    {
        var world = DemoNameTempSettings.Current;
        var rows = Csv.ReadEmbedded("names.csv");
        string[] Of(string kind, IEnumerable<string> base_) => base_.Concat(rows.Where(r => r["類別"] == kind).Select(r => r["名字"])).Distinct().ToArray();
        return (Of("女名", world.FemaleGiven), Of("男名", world.MaleGiven), Of("姓", world.Family));
    });

    public static IReadOnlyList<string> Female => Loaded.Value.Female;

    public static IReadOnlyList<string> Male => Loaded.Value.Male;

    public static IReadOnlyList<string> Family => Loaded.Value.Family;

    public static IReadOnlyList<string> Given(DemoTempSex sex) => sex == DemoTempSex.Female ? Female : Male;
}
