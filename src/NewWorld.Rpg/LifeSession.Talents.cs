namespace NewWorld.Rpg;

/// <summary>New-World 賦-1～賦-4：天賦選項、自動的天賦行為、天賦改變遇到的事。</summary>
public sealed partial class LifeSession
{
    /// <summary>賦-1：有沒有這個天賦（特質、專長，或技能熟練以上）。</summary>
    internal bool HasTalent(string name)
        => Character.Traits.Contains(name) || Character.Feats.Contains(name) || Rules.Skill(name) is not null && Character.Proficiencies.Contains(name);

    /// <summary>賦-2：條件「天賦:名稱|名稱」——有其中一個就成立。</summary>
    private bool HoldsTalent(LifeCondition condition) => condition.Value.Split('|').Any(HasTalent);

    /// <summary>賦-2：這個選項靠的是哪個天賦（畫面上標〔天賦〕；不是天賦選項＝null）。</summary>
    internal string? TalentOf(LifeEventOption o)
    {
        if (o.Talent.Length > 0)
            return o.Talent;
        foreach (var c in o.Conditions)
        {
            if (c.Key == "天賦" && c.Value.Split('|').FirstOrDefault(HasTalent) is { } hit)
                return hit;
            if (c.Key is "特質" or "專長" or "熟練" or "專精")
                return c.Value;
            // 賦-2（2026-12-28，參考柏德之門 3 的種族對話選項）：寫著種族的選項標〔矮人〕。
            if (c is { Key: "種族", Op: "=" } && c.Value.Split('|').Contains(Character.Birth.Race))
                return Character.Birth.Race;
        }
        return null;
    }

    /// <summary>賦-2：選項前的〔天賦〕（種族選項標〔種族名〕）。</summary>
    private string TalentLabel(LifeEventOption o) => TalentOf(o) is not { } t ? ""
        : RaceProfile.Names.Contains(t) ? $"〔{t}〕" : $"〔{LifeText.Mark(TalentCategory(t), t)}〕";

    private string TalentCategory(string name)
        => _catalog.Glossary.ContainsKey(("特質", name)) ? "特質" : _catalog.Glossary.ContainsKey(("專長", name)) ? "專長" : "技能";

    /// <summary>
    /// 賦-3：事件的標籤有你派得上用場的天賦行為，就多出這些選項：手寫的天賦選項已經用了同一種檢定就不再多出，
    /// 最多 Talents.TempMaxActions 個（照 talent_actions.csv 的順序）。
    /// </summary>
    private IEnumerable<LifeEventOption> TalentOptions(LifeEvent e, IReadOnlyList<LifeEventOption> shown)
    {
        if (e.Tags.Count == 0)
            yield break;
        var used = shown.Where(o => TalentOf(o) is not null).Select(o => o.Check).ToHashSet();
        var given = 0;
        for (var i = 0; i < _catalog.TalentActions.Count && given < Talents.TempMaxActions; i++)
        {
            var a = _catalog.TalentActions[i];
            var tag = e.Tags.FirstOrDefault(t => t.Tag == a.Tag);
            if (tag.Tag is null || used.Contains(a.Check) || a.Talents.FirstOrDefault(HasTalent) is not { } talent)
                continue;
            given++;
            yield return TalentOption(a, i, tag.Object, talent);
        }
    }

    private static LifeEventOption TalentOption(TalentAction a, int index, string target, string talent)
        => new(Talents.ActionNo + index, a.Text.Replace("{對象}", target, StringComparison.Ordinal), Array.Empty<LifeCondition>(), a.Check, a.Dc,
            a.Success, a.SuccessText.Replace("{對象}", target, StringComparison.Ordinal), a.Failure, a.FailureText.Replace("{對象}", target, StringComparison.Ordinal))
        {
            Talent = talent,
        };

    /// <summary>賦-3：存檔讀回時照序號重建天賦行為的選項（沒有了＝null）。</summary>
    private LifeEventOption? RestoreTalentOption(LifeEvent e, int no)
        => TalentOptions(e, e.Options.Where(o => o.Conditions.All(Holds)).ToArray()).FirstOrDefault(o => o.No == no);

    /// <summary>
    /// 賦-4：這個事件和你的天賦有關（條件寫著你有的天賦，或標籤有你派得上用場的天賦行為）。
    /// 種族特長不算標籤這一條：整個種族都有，加權會讓整族的人都多遇到怪物；種族特長要多遇到什麼，照賦-8 的「多遇」。
    /// </summary>
    internal bool AboutTalent(LifeEvent e)
        => e.Conditions.Any(c => c.Key is "特質" or "專長" or "熟練" or "專精" || c.Key == "天賦" && HoldsTalent(c))
            || e.Tags.Count > 0 && _catalog.TalentActions.Any(a => e.Tags.Any(t => t.Tag == a.Tag) && a.Talents.Any(t => t != Race.Feat && HasTalent(t)));
}
