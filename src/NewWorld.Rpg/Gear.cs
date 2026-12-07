namespace NewWorld.Rpg;

/// <summary>物-1～物-5：道具的欄位、稀有度與穿戴。</summary>
public static class Gear
{
    public static readonly IReadOnlyList<string> Slots = new[] { "武器", "護甲", "飾品", "工具", "消耗" };
    public static readonly IReadOnlyList<string> Rarities = new[] { "普通", "非凡", "稀有", "極稀有", "傳說", "神器" };

    /// <summary>物-1：每一欄能穿幾件（飾品兩格）。</summary>
    public static int Capacity(string slot) => slot == "飾品" ? 2 : 1;

    /// <summary>物-1【TEMP】：比較裝備好壞＝加成總和（位階、每年回復另外加重）。</summary>
    public static int Score(GlossaryEntry e)
        => e.Bonuses.Sum(b => b.Key switch { "超凡" => b.Value * 100, "每年回復" => b.Value * 3, _ => b.Value });
}
