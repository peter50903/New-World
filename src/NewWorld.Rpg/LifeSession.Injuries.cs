namespace NewWorld.Rpg;

public sealed partial class LifeSession
{
    /// <summary>
    /// 態-22（2026-12-27 遊玩反饋第 23 條）：一次受的傷夠重就留下傷勢。輕傷、中傷看機率，重傷一定留下；
    /// 傷勢的種類看事件的文字（火→燒傷、摔→骨折、刀劍→刀傷…），戰鬥是刀傷或挫傷。同一種傷不重複，重新受傷就重新算。
    /// </summary>
    private void Injure(int loss, int maxHealth, string context, List<string>? result)
    {
        var level = Injuries.Level(loss, maxHealth);
        if (level == 0 || level == 1 && Next(100) >= Injuries.TempLightChance || level == 2 && Next(100) >= Injuries.TempMediumChance)
            return;
        var kind = Injuries.Pick(level, context);
        var have = Character.Injuries.FirstOrDefault(i => i.Name == kind.Name);
        if (have is not null)
        {
            have.Left = Math.Max(have.Left, kind.Periods);
            return;
        }
        Character.Injuries.Add(new InjuryState { Name = kind.Name, Left = kind.Periods, Fresh = true });
        var blocked = kind.BlockedFocuses.Count > 0 ? $"；好之前不能{string.Join("、", kind.BlockedFocuses)}" : "";
        result?.Add($"你落下了傷勢：{LifeText.Mark("傷勢", kind.Name)}（{Injuries.Remaining(kind.Periods, Race.HalfYearsPerPeriod)}才會好{blocked}）。");
    }

    /// <summary>
    /// 時-17、態-22：成年後每段收支之後的恢復。挨餓、投身大事站在打仗的一邊時只恢復一點點；休養生息恢復得多，傷勢也好得快一倍。
    /// </summary>
    private void Recover(bool resting, bool starving, List<string> result)
    {
        var c = Character;
        var fighting = _arc is { } a && Arcs.Soldier(a.Side);
        var fast = HasRule("好得快") ? 2 : 1; // 賦-8 規則「好得快」
        if (c.Health > 0)
            c.Health = Math.Min(MaxHealth, c.Health + (starving || fighting ? TempHardHeal : TempHealPerHalfYear) * Race.HalfYearsPerPeriod * fast);
        if (c.Health > 0 && resting)
            c.Health = Math.Min(MaxHealth, c.Health + TempRestHeal * Race.HalfYearsPerPeriod);
        var healed = new List<string>();
        foreach (var i in c.Injuries.ToList())
        {
            if (i.Fresh)
            {
                i.Fresh = false; // 這一段才受的傷，下一段才開始好
                continue;
            }
            i.Left -= (resting && !starving ? 2 : 1) * fast;
            if (i.Left > 0)
                continue;
            c.Injuries.Remove(i);
            healed.Add(i.Name);
            if (Injuries.Get(i.Name) is { BlockedFocuses.Count: > 0 })
                _wantFocusChange = true; // 時-5：傷好了，重心可以再選
        }
        if (healed.Count > 0)
            result.Add($"你的{string.Join("、", healed.Select(n => LifeText.Mark("傷勢", n)))}好了。");
    }

    /// <summary>態-22：這個人生重心被還沒好的傷擋住了。</summary>
    private bool InjuryBlocks(string focus)
        => Character.Injuries.Any(i => Injuries.Get(i.Name)?.BlockedFocuses.Contains(focus) ?? false);

    /// <summary>態-22：選人生重心時說明哪些傷擋住了哪些重心（沒有＝空字串）。</summary>
    private string InjuryNote()
    {
        var blocking = Character.Injuries.Select(i => Injuries.Get(i.Name)).Where(k => k is { BlockedFocuses.Count: > 0 }).Select(k => k!).ToList();
        if (blocking.Count == 0)
            return "";
        var focuses = blocking.SelectMany(k => k.BlockedFocuses).Distinct();
        return $"你的{string.Join("、", blocking.Select(k => LifeText.Mark("傷勢", k.Name)))}還沒好，不能{string.Join("、", focuses)}。";
    }

    /// <summary>介-、態-22、態-23：角色窗的傷勢與傷病（還要多久、擋住哪些重心、健康低的減值）。</summary>
    public IEnumerable<string> InjuryLines()
    {
        foreach (var i in Character.Injuries)
        {
            var kind = Injuries.Get(i.Name);
            var blocked = kind is { BlockedFocuses.Count: > 0 } ? $"；不能{string.Join("、", kind.BlockedFocuses)}" : "";
            yield return $"{LifeText.Mark("傷勢", i.Name)}（{Injuries.Remaining(i.Left, Race.HalfYearsPerPeriod)}才會好{blocked}）";
        }
        if (Injuries.HealthPenalty(Character.Health, MaxHealth) is < 0 and var weak)
            yield return $"健康只剩{(weak == -Injuries.TempQuarterHealthPenalty ? "不到四分之一" : "不到一半")}，所有檢定 {weak}。";
    }

    /// <summary>市-6：找醫者治傷時，傷勢一起治好。</summary>
    private void TreatInjuries() => Character.Injuries.Clear();

    /// <summary>測試用：過幾段的恢復（不休養、不挨餓）。</summary>
    internal List<string> RecoverForTest(int periods)
    {
        var result = new List<string>();
        for (var i = 0; i < periods; i++)
            Recover(resting: false, starving: false, result);
        return result;
    }

    /// <summary>測試用：直接受一次傷（照事件的傷害）。</summary>
    internal List<string> HurtForTest(int amount, string context)
    {
        var result = new List<string> { context };
        Hurt(amount, "傷病", result);
        return result;
    }
}
