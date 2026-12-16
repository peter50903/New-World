namespace NewWorld.Rpg;

/// <summary>New-World 鬥-3、鬥-6：角色窗的競技場與比武大會。</summary>
public sealed partial class LifeSession
{
    /// <summary>鬥-3：角色窗【競技場】（沒上過場＝空）。</summary>
    public IEnumerable<string> ArenaLines()
    {
        var c = Character;
        var wins = c.Counters.GetValueOrDefault("勝場");
        if (c.Flags.Contains("角鬥士") || wins > 0)
            yield return $"{(c.Flags.Contains("角鬥士") ? "角鬥士" : "曾是角鬥士")}・{(c.Titles.Contains("競技場之王") ? "競技場之王" : Arena.RankOf(wins))}（勝場 {wins}）";
        var bouts = c.Counters.GetValueOrDefault("比武勝場");
        if (bouts > 0 || c.Flags.Contains("比武冠軍") || c.Flags.Contains("無名騎士"))
            yield return $"比武大會・{(c.Flags.Contains("比武冠軍") ? "冠軍" : "參賽過")}（勝場 {bouts}）{(c.Flags.Contains("無名騎士") ? "——頂著無名騎士的身分" : "")}";
    }
}
