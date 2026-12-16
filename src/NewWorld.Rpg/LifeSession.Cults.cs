using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 教-1～教-10：邪教——入教、創教、真假、規模寫回世界、肅清。</summary>
public sealed partial class LifeSession
{
    /// <summary>教-9：條件 邪教／邪教身分／邪神／邪神暗／當地邪教 的值（不是這幾個＝null）。</summary>
    private string? CultText(string key)
    {
        var cult = Character.Cult;
        return key switch
        {
            "邪教" => cult?.Cult ?? "無",
            "邪教身分" => cult?.Role ?? "",
            "邪神" => cult is null ? "" : !cult.Revealed ? "未知" : cult.Real ? "真" : "假",
            "邪神暗" => cult is null ? "" : cult.Real ? "真" : "假",
            "當地邪教" => LocalCult()?.Cult ?? "無",
            _ => null,
        };
    }

    /// <summary>
    /// 教-8：所在聚落有寫回過的邪教信仰（這個世界裡玩家下過「邪教」詔令、還沒失傳，信的人有【TEMP】5% 以上），取信的人最多的那一個。
    /// </summary>
    private (string Faith, string Cult)? LocalCult()
    {
        var faith = World.Culture.Faith;
        var shares = faith.SharesOf(Here);
        return World.Decrees.Where(d => d.Kind == DemoDecreeKind.Cult)
            .Select(d => d.Policy.Split('|'))
            .Where(p => p.Length >= 4 && Cults.Of(p[3]) is not null)
            .Select(p => (Name: p[0], Cult: p[3], Id: faith.Faiths.FirstOrDefault(f => f.Name == p[0] && f.ExtinctWeek == 0)?.Id))
            .Where(x => x.Id is not null)
            .Select(x => (x.Name, x.Cult, Permille: shares.FirstOrDefault(s => s.CultureId == x.Id)?.Permille ?? 0))
            .Where(x => x.Permille >= Cults.TempLocalPermille)
            .OrderByDescending(x => x.Permille).ThenBy(x => x.Name, StringComparer.Ordinal)
            .Select(x => ((string, string)?)(x.Name, x.Cult)).FirstOrDefault();
    }

    /// <summary>教-3、教-8：邪教的效果。</summary>
    private void ApplyCult(LifeEffect effect, List<string> result)
    {
        var c = Character;
        var cult = c.Cult;
        switch (effect.Key)
        {
            case "入教" or "創教":
            {
                // 教-8：入教:當地＝加入所在聚落的邪教信仰（沒有就什麼也不發生）。
                var local = effect.Target == "當地" ? LocalCult() : null;
                if (effect.Target == "當地" && local is null)
                    break;
                var key = local?.Cult ?? (effect.Target == "隨機" ? Cults.All[Next(Cults.All.Count)].Cult : effect.Target);
                var god = Cults.Of(key)!;
                var lead = effect.Key == "創教";
                if (cult is not null)
                    c.Flags.Add("叛教者"); // 教-3：離開了原本的邪教
                c.Cult = new CultState
                {
                    Cult = key, Role = lead ? "教主" : "信徒", Name = local?.Faith ?? $"{HereName}{god.Sect}",
                    Real = Roll(Cults.TempRealPercent / 100.0), // 教-2：暗中決定真假，連教主自己都不知道
                };
                c.Counters["信徒"] = 0;
                var name = c.Cult.Name;
                c.Biography.Add(lead ? $"{Age} 歲：創立了邪教「{name}」，供奉{god.God}。" : $"{Age} 歲：加入了邪教「{name}」。");
                result.Add(lead ? $"你創立了「{name}」，奉{LifeText.Mark("邪神", god.God)}為神。" : $"你加入了「{name}」——他們供奉的是{LifeText.Mark("邪神", god.God)}。");
                break;
            }
            case "奪教" when cult is { Role: "信徒" }:
                cult.Role = "教主";
                c.Biography.Add($"{Age} 歲：推翻了教主，成為「{cult.Name}」的教主。");
                result.Add($"你成了「{cult.Name}」的教主。");
                break;
            case "叛教" when cult is not null:
                c.Cult = null;
                c.Counters["信徒"] = 0;
                c.Flags.Add("叛教者");
                c.Biography.Add($"{Age} 歲：背棄了「{cult.Name}」。");
                result.Add($"你背棄了「{cult.Name}」。");
                break;
            case "揭曉" when cult is { Revealed: false }:
                cult.Revealed = true;
                c.Biography.Add(cult.Real ? $"{Age} 歲：確信{cult.God.God}真的存在。" : $"{Age} 歲：發現根本沒有{cult.God.God}。");
                result.Add(cult.Real ? $"{LifeText.Mark("邪神", cult.God.God)}是真的。" : $"根本沒有{LifeText.Mark("邪神", cult.God.God)}——從頭到尾都是人編出來的。");
                break;
            case "邪教覆滅" when cult is not null:
                c.Cult = null;
                c.Counters["信徒"] = 0;
                c.Biography.Add($"{Age} 歲：「{cult.Name}」被剿滅了。");
                result.Add($"「{cult.Name}」覆滅了。");
                break;
            case "邪神恩賜" when cult is { Real: true } && !c.Feats.Contains(cult.God.Feat):
                // 教-2：真的邪神賜下祂的專長（假的邪神什麼也不給）。
                c.Feats.Add(cult.God.Feat);
                result.Add($"{LifeText.Mark("邪神", cult.God.God)}賜給你專長{LifeText.Mark("專長", cult.God.Feat)}。");
                break;
            case "肅清當地邪教" when LocalCult() is { } local:
                // 教-8：下詔令「肅清」——這個聚落信這個邪教的人改回母信仰。
                if (!FrozenWorld && Places.Living(World, Here))
                    World.IssueDecree(DemoDecreeKind.Purge, Here, $"{c.Name}肅清邪教", c.Name, c.Sex, policy: local.Faith);
                c.Biography.Add($"{Age} 歲：在{HereName}肅清了邪教「{local.Faith}」。");
                result.Add($"{LifeText.Mark("地點", HereName)}信「{local.Faith}」的人，被迫改回了原本的信仰。");
                break;
        }
    }

    /// <summary>
    /// 教-4：教主的信徒到了大教派的規模，就下詔令「邪教」寫回世界（一生一次）；凍結的世界只記下來不寫回。
    /// </summary>
    private void CheckCult(List<string>? result)
    {
        var c = Character;
        if (c.Cult is not { Role: "教主" } cult || c.CultWritten.Length > 0 || c.Counters.GetValueOrDefault("信徒") < Cults.Scale)
            return;
        c.CultWritten = cult.Name;
        c.Biography.Add($"{Age} 歲：「{cult.Name}」成了大教派。");
        result?.Add($"「{cult.Name}」成了大教派，再也沒有人能裝作看不見。");
        if (!FrozenWorld && Places.Living(World, Here))
            World.IssueDecree(DemoDecreeKind.Cult, Here, $"{c.Name}創立的教派", c.Name, c.Sex,
                policy: $"{cult.Name}|{cult.God.Tenet}|{string.Join(",", cult.God.Doctrines)}|{cult.Cult}");
    }

    /// <summary>
    /// 教-4：信徒自己拉人入教——教主的邪教每段照信徒數增加 <see cref="Cults.TempGrowthPercent"/>%（不足一人照機率進位；越接近上限 <see cref="Cults.TempGrowthCap"/> 越慢）；
    /// 越大越藏不住，每段有「信徒數 ÷ <see cref="Cults.TempExposureDivisor"/>」%（最多 <see cref="Cults.TempExposureCap"/>%）的機會曝光 +1。
    /// </summary>
    private void GrowCult(List<string> result)
    {
        var c = Character;
        if (c.Cult is not { Role: "教主" } cult)
            return;
        var before = c.Counters.GetValueOrDefault("信徒");
        if (before <= 0)
            return;
        var hundredths = before * Cults.TempGrowthPercent * Math.Max(0, Cults.TempGrowthCap - before) / Cults.TempGrowthCap;
        var gain = hundredths / 100 + (Next(100) < hundredths % 100 ? 1 : 0);
        if (gain > 0)
        {
            c.Counters["信徒"] = before + gain;
            if (before < Cults.TempOrder && before + gain >= Cults.TempOrder)
                result.Add($"「{cult.Name}」的信徒越來越多，已經是一個教團了。");
        }
        if (Next(100) < Math.Min(Cults.TempExposureCap, before / Cults.TempExposureDivisor))
            c.Counters["曝光"] = c.Counters.GetValueOrDefault("曝光") + 1;
    }

    /// <summary>測試用：過一段，信徒自己拉人入教（教-4）。</summary>
    internal void GrowCultForTest() => GrowCult(new List<string>());

    /// <summary>教-2、教-3：角色窗的邪教一行（不在邪教裡＝null）。</summary>
    public string? CultLine()
    {
        if (Character.Cult is not { } cult)
            return null;
        var size = Character.Counters.GetValueOrDefault("信徒");
        var scale = cult.Role == "教主" ? $"，信徒 {size}{(size >= Cults.Scale ? "（大教派）" : size >= Cults.TempOrder ? "（教團）" : "")}" : "";
        var truth = !cult.Revealed ? "真假未明" : cult.Real ? "真有其神" : "一場騙局";
        return $"「{cult.Name}」的{cult.Role}——供奉{LifeText.Mark("邪神", cult.God.God)}（{truth}）{scale}";
    }
}
