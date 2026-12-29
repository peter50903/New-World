namespace NewWorld.Rpg;

/// <summary>New-World 行-2：可對話的存在（config/rpg/beings.csv）。</summary>
public sealed record Being(string Name, string Description, int Might, int Will, int Wariness, int Wealth, int Standing,
    bool Lawful, bool Villain, bool Hostile, bool Trades, IReadOnlyList<string> Excluded, string Gain, string Loss)
{
    /// <summary>怪-8：怪物的類型（野獸、魔物、不死、魔族、構裝、龍；beings.csv 的人物＝空）。</summary>
    public string Kind { get; init; } = "";

    /// <summary>怪-1、怪-13：龍等級（龍種、亞龍、飛龍、真龍、古龍；不是龍＝空）。</summary>
    public string DragonTier { get; init; } = "";

    /// <summary>怪-8：棲地（荒野、地城、魔境、龍巢）。</summary>
    public IReadOnlyList<string> Habitats { get; init; } = Array.Empty<string>();

    /// <summary>怪-8：SRD 的挑戰等級（數值，¼＝0.25）。</summary>
    public double Challenge { get; init; }

    /// <summary>怪-10：會不會說話（不會＝只能用少數幾個行為）。</summary>
    public bool Speaks { get; init; } = true;

    /// <summary>怪-11：馴服後成為哪個部屬（空＝不能馴服）。</summary>
    public string Tame { get; init; } = "";
}

/// <summary>New-World 行-3：通用行為（config/rpg/actions.csv）。</summary>
public sealed record EncounterAction(string Name, string Text, string Occasion, string? Check, int Dc, string Versus, string Conditions,
    IReadOnlyList<string> Against, string Success, string SuccessText, string Failure, string FailureText, bool UseGain, bool UseLoss)
{
    /// <summary>戰-3：這個行為是一場戰鬥（戰鬥、殺害、搶奪、防禦）。</summary>
    public bool Fight { get; init; }
}

/// <summary>
/// New-World 行-1～行-6：遭遇事件。事件寫上對象，遊戲依對象列出能用的通用行為，
/// 文字與效果裡的 {對象}、{財富}、{半財富}、{地位}、{地位二}、{犯罪}、{殺生}、{可殺} 換成這個對象的值。
/// </summary>
public static class Encounters
{
    public static readonly IReadOnlyList<string> Occasions = new[] { "全部", "敵意", "和平" };
    public static readonly IReadOnlyList<string> VersusStats = new[] { "戰力", "意志", "警覺", "" };

    private static readonly Lazy<IReadOnlyDictionary<string, Being>> LoadedBeings = new(() => LoadBeings(Csv.ReadEmbedded("beings.csv").Concat(Csv.ReadEmbedded("monsters.csv"))));

    /// <summary>怪-8：怪物的類型、棲地與龍等級。</summary>
    public static readonly IReadOnlyList<string> MonsterKinds = new[] { "野獸", "魔物", "不死", "魔族", "構裝", "龍" };
    public static readonly IReadOnlyList<string> MonsterHabitats = new[] { "荒野", "地城", "魔境", "龍巢" };
    public static readonly IReadOnlyList<string> DragonTiers = new[] { "龍種", "亞龍", "飛龍", "真龍", "古龍" };

    /// <summary>怪-10：不會說話的怪物只能用的行為。</summary>
    public static readonly IReadOnlySet<string> MuteActions = new HashSet<string>(StringComparer.Ordinal) { "恐嚇", "搶奪", "殺害", "戰鬥", "防禦", "逃跑", "離開", "馴服" };

    /// <summary>怪-12【TEMP】：怪物的稀有度＝100÷(1＋挑戰等級)。</summary>
    public static double Rarity(Being b) => 100.0 / (1 + b.Challenge);

    /// <summary>怪-8：挑戰等級的文字（1/4、1/2、整數）。</summary>
    public static double ParseChallenge(string text, string where)
        => text switch
        {
            "" => 0,
            "1/8" => 0.125,
            "1/4" => 0.25,
            "1/2" => 0.5,
            _ => int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 30
                ? n : throw new InvalidDataException($"{where}：挑戰等級「{text}」要是 1/8、1/4、1/2 或 0～30。"),
        };
    private static readonly Lazy<IReadOnlyList<EncounterAction>> LoadedActions = new(() => LoadActions(Csv.ReadEmbedded("actions.csv")));

    public static IReadOnlyDictionary<string, Being> Beings => LoadedBeings.Value;
    public static IReadOnlyList<EncounterAction> Actions => LoadedActions.Value;

    private static int Int(string text, string where)
        => int.TryParse(text.Length == 0 ? "0" : text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var n)
            ? n : throw new InvalidDataException($"{where}：「{text}」不是整數。");

    private static IReadOnlyList<string> List(string text)
        => text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static IReadOnlyDictionary<string, Being> LoadBeings(IEnumerable<Dictionary<string, string>> rows)
    {
        var result = new Dictionary<string, Being>(StringComparer.Ordinal);
        foreach (var r in rows)
        {
            var where = $"beings.csv {r["名稱"]}";
            var b = new Being(r["名稱"], r["說明"], Int(r["戰力"], where), Int(r["意志"], where), Int(r["警覺"], where), Int(r["財富"], where),
                Int(r["地位"], where), r["執法"] == "是", r["惡人"] == "是", r["敵意"] == "是", r["交易"] == "是", List(r["不可"]), r["得到"], r["失去"])
            {
                Kind = r.GetValueOrDefault("類型", ""),
                DragonTier = r.GetValueOrDefault("龍等級", ""),
                Habitats = r.GetValueOrDefault("棲地", "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                Challenge = ParseChallenge(r.GetValueOrDefault("挑戰", ""), where),
                Speaks = r.GetValueOrDefault("會說話", "是") != "否",
                Tame = r.GetValueOrDefault("馴服", ""),
            };
            if (b.Kind.Length > 0 && !MonsterKinds.Contains(b.Kind) || b.DragonTier.Length > 0 && (b.Kind != "龍" || !DragonTiers.Contains(b.DragonTier))
                || b.Habitats.Any(h => !MonsterHabitats.Contains(h)) || b.Kind.Length > 0 && b.Habitats.Count == 0)
                throw new InvalidDataException($"{where}：類型要是 {string.Join("、", MonsterKinds)}；龍等級只給龍、要是 {string.Join("、", DragonTiers)}；怪物要有棲地（{string.Join("、", MonsterHabitats)}）。");
            if (b.Wealth < 0 || b.Standing is < 0 or > 9)
                throw new InvalidDataException($"{where}：財富不能是負的，地位要在 0～9。");
            if (!result.TryAdd(b.Name, b))
                throw new InvalidDataException($"{where}：重複。");
        }
        return result;
    }

    public static IReadOnlyList<EncounterAction> LoadActions(IEnumerable<Dictionary<string, string>> rows)
    {
        var list = new List<EncounterAction>();
        foreach (var r in rows)
        {
            var where = $"actions.csv {r["行為"]}";
            var check = r["檢定"].Length == 0 ? null : r["檢定"];
            if (check is not null && Rules.Skill(check) is null && Rules.ParseAbility(check) is null)
                throw new InvalidDataException($"{where}：檢定「{check}」不是技能也不是屬性。");
            if (!Occasions.Contains(r["場合"]) || !VersusStats.Contains(r["對抗"]))
                throw new InvalidDataException($"{where}：場合要是 {string.Join("、", Occasions)}；對抗要是 戰力、意志、警覺或空白。");
            var against = List(r["違背"]);
            if (against.FirstOrDefault(s => !Temperament.Sides.Contains(s)) is { } bad)
                throw new InvalidDataException($"{where}：違背的「{bad}」不是 {string.Join("、", Temperament.Sides)}。");
            list.Add(new EncounterAction(r["行為"], r["選項"], r["場合"], check, Int(r["難度"], where), r["對抗"], r["條件"], against,
                r["成功效果"], r["成功文字"], r["失敗效果"], r["失敗文字"], r["得到"] == "是", r["失去"] == "是")
            {
                Fight = r.GetValueOrDefault("戰鬥", "") == "是",
            });
        }
        if (list.Select(a => a.Name).Distinct().Count() != list.Count)
            throw new InvalidDataException("actions.csv：行為重複。");
        return list;
    }

    /// <summary>玩家能有的最高地位（王族）。</summary>
    public static readonly int MaxStanding = SocialRank.Standing("王族");

    private static bool Compare(int n, string op, int v) => op switch
    {
        ">=" => n >= v, "<=" => n <= v, ">" => n > v, "<" => n < v, "=" => n == v, "!=" => n != v, _ => false,
    };

    private static string Join(params string[] parts) => string.Join(";", parts.SelectMany(p => p.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));

    /// <summary>行-1：依對象產生這次遭遇的選項（從 <paramref name="firstNo"/> 開始編號）。</summary>
    public static IReadOnlyList<LifeEventOption> Options(string beingName, string gain, string loss, int firstNo, string where,
        IReadOnlyCollection<string>? skip = null)
    {
        skip ??= Array.Empty<string>();
        if (skip.FirstOrDefault(n => Actions.All(a => a.Name != n)) is { } unknown)
            throw new InvalidDataException($"{where}：不用的行為「{unknown}」不在 actions.csv。");
        if (!Beings.TryGetValue(beingName, out var b))
            throw new InvalidDataException($"{where}：對象「{beingName}」不在 beings.csv，可用：{string.Join("、", Beings.Keys)}。");
        gain = gain.Length > 0 ? gain : b.Gain;
        loss = loss.Length > 0 ? loss : b.Loss;
        string T(string s) => s.Replace("{對象}", b.Name, StringComparison.Ordinal)
            .Replace("{財富}", b.Wealth.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{半財富}", Math.Max(1, b.Wealth / 2).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{地位}", b.Standing.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{地位二}", (b.Standing + 2).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            // 行-6：對執法的對象犯罪會被通緝；對惡人不算犯罪。
            .Replace("{犯罪}", b.Villain ? "" : b.Lawful ? "通緝" : "惡名+1", StringComparison.Ordinal)
            .Replace("{殺生}", b.Villain ? "善名+1" : "善惡-10;惡名+1", StringComparison.Ordinal)
            .Replace("{可殺}", b.Villain ? "" : "善惡<60", StringComparison.Ordinal)
            .Replace("{馴服}", b.Tame, StringComparison.Ordinal);
        var options = new List<LifeEventOption>();
        var no = firstNo;
        foreach (var a in Actions)
        {
            if (a.Occasion == "敵意" && !b.Hostile || a.Occasion == "和平" && b.Hostile || b.Excluded.Contains(a.Name) || a.Name == "購買" && !b.Trades
                || skip.Contains(a.Name)
                || !b.Speaks && !MuteActions.Contains(a.Name) // 怪-10
                || a.Name == "馴服" && b.Tame.Length == 0 // 怪-11
                || a.Name is "搶奪" or "偷竊" && b.Wealth == 0) // 行-8：身上沒有錢的對象，沒有東西可以搶、偷
                continue;
            var at = $"{where} 行為「{a.Name}」";
            var conditions = LifeCondition.ParseList(Join(T(a.Conditions)), at);
            // 行-5：地位條件沒有任何身分達得到（例：命令巨龍）就不列出來。
            if (conditions.Any(c => c.Key == "地位" && !Enumerable.Range(0, MaxStanding + 1).Any(v => Compare(v, c.Op, int.Parse(c.Value, System.Globalization.CultureInfo.InvariantCulture)))))
                continue;
            var versus = a.Versus switch { "戰力" => b.Might, "意志" => b.Will, "警覺" => b.Wariness, _ => 0 };
            options.Add(new LifeEventOption(no++, T(a.Text), conditions, a.Check,
                a.Check is null ? 0 : Math.Clamp(a.Dc + versus, 1, 30),
                LifeEffect.ParseList(Join(T(a.Success), a.UseGain ? gain : ""), at), T(a.SuccessText),
                LifeEffect.ParseList(Join(T(a.Failure), a.UseLoss ? loss : ""), at), T(a.FailureText))
            {
                // 行-4：傷害惡人不違背善良。
                Against = b.Villain ? a.Against.Where(s => s != "善良").ToArray() : a.Against,
                Foe = a.Fight && a.Check is not null ? b : null, // 戰-3
                Action = a.Name, // 業-6
            });
        }
        return options;
    }
}
