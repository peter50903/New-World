namespace NewWorld.Rpg;

/// <summary>
/// 參-20：內容的可達性。事件、能力、道具不需要每個人都遇得到（使用者 2026-12-15：要用大量的內容填充遊戲，創造多樣化的人生），
/// 所以稀有不是問題；這裡只找「結構上到不了」的內容——不論怎麼玩都不可能成立的條件：
/// <list type="bullet">
/// <item>條件要的記號、道具、專長、稱號、部屬、計數，沒有任何事件（或程式）給；</item>
/// <item>只發生一次的事件裡，選項要的記號只有同一個事件的其他選項給（選了那個選項，事件就結束了）；</item>
/// <item>事件條件要的記號只有它自己給。</item>
/// </list>
/// 單元測試要求這張清單是空的；試玩報告把「從沒出現」分成結構上到不了（要修）與只是稀有（保留）。
/// </summary>
public static class ContentReach
{
    /// <summary>程式直接給的記號（不在事件的效果裡）。</summary>
    public static readonly IReadOnlySet<string> CodeFlags = new HashSet<string>(StringComparer.Ordinal)
    {
        "已婚", "冊封受阻", "開拓中", "通緝令作廢", "繼承者", "有子女", "家族仇敵", "叛教者", "死囚", "月圓將至", "染疫", "被逐出騎士團", "騎士團遭清算", "商會會長", "國王賴帳", "貴族賴帳", "破產", "遭抄家", "陰謀就緒", "陰謀敗露", "有人要毒你", "幕後掌權", "流浪商人在此", // 市-9
        "剛遷居", // 時-27b
    };

    /// <summary>程式直接累加的計數（戰鬥、偉業、生平統計）。</summary>
    public static readonly IReadOnlySet<string> CodeCounters = new HashSet<string>(StringComparer.Ordinal)
    {
        "交手", "出兵", "出兵未成", "地城通關", "屠龍", "屠龍:古龍", "建國", "建城", "打贏", "收入", "斬殺魔物", "施法", "最多金幣", "死裡逃生", "殺人",
        "治癒", "苦戰得勝", "遷居", "戰勝", "戰敗", "白和平", "前科", "刺殺", "弒君", "血渴", "勝場", "比武勝場", "海盜聲望", "劫掠", "劫掠港口", "私掠", "討伐海怪", "救治", "撐過瘟疫", "遏止瘟疫", "散播瘟疫", "團功", "發起聖戰", "商譽", "商利", "呆帳", "分號", "債務", "王室還款", "囤糧", "投資", "陰謀進度", "同謀", "毒殺", "扶植傀儡", "作品", "傳說之作",
    };

    /// <summary>結構上到不了的內容（事件或選項，問題）。</summary>
    public static IReadOnlyList<(string Where, string Problem)> Problems(LifeCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        // 每一種東西是誰給的（事件編號）。
        var givers = new Dictionary<(string Kind, string Name), HashSet<string>>();
        void Give(string kind, string name, string by)
        {
            if (!givers.TryGetValue((kind, name), out var set))
                givers[(kind, name)] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(by);
        }
        void Effects(IEnumerable<LifeEffect> effects, string by)
        {
            foreach (var x in effects)
            {
                if (x.Key is "標記" or "道具" or "專長" or "稱號" or "部屬")
                    Give(x.Key, x.Target, by);
                else if (x.Key == "計數" && x.Amount > 0)
                    Give("計數", x.Target, by);
            }
        }
        foreach (var e in catalog.Events)
        {
            foreach (var o in e.Options)
            {
                Effects(o.Success, e.Id);
                Effects(o.Failure, e.Id);
            }
        }
        foreach (var g in catalog.Glossary.Values)
            Effects(g.Consume, "消耗:" + g.Name);
        foreach (var race in RaceProfile.Names)
        {
            if (RaceProfile.Of(race).Feat is { Length: > 0 } feat)
                Give("專長", feat, "種族:" + race);
        }
        foreach (var being in Encounters.Beings.Values.Where(b => b.Tame.Length > 0))
            Give("部屬", being.Tame, "馴服:" + being.Name);

        bool InCode(string kind, string name) => kind switch
        {
            "標記" => CodeFlags.Contains(name),
            "計數" => CodeCounters.Contains(name),
            _ => false,
        };

        (string Kind, string Name)? Needs(LifeCondition c)
        {
            if (c.Key is "標記" or "道具" or "專長" or "稱號" or "部屬")
                return (c.Key, c.Value);
            if (c.Key.StartsWith("計數:", StringComparison.Ordinal) && c.Op is ">=" or ">" or "=" && int.TryParse(c.Value, out var n) && n > 0)
                return ("計數", c.Key[3..]);
            return null;
        }

        var problems = new List<(string, string)>();
        foreach (var e in catalog.Events)
        {
            foreach (var c in e.Conditions)
            {
                if (Needs(c) is not { } need || InCode(need.Kind, need.Name))
                    continue;
                var by = givers.GetValueOrDefault(need);
                if (by is null || by.Count == 0)
                    problems.Add((e.Id, $"沒有任何事件給「{need.Kind}:{need.Name}」"));
                else if (need.Kind == "標記" && by.Count == 1 && by.Contains(e.Id))
                    problems.Add((e.Id, $"事件要的「標記:{need.Name}」只有它自己給"));
            }
            foreach (var o in e.Options)
            {
                foreach (var c in o.Conditions)
                {
                    if (Needs(c) is not { } need || InCode(need.Kind, need.Name))
                        continue;
                    var by = givers.GetValueOrDefault(need);
                    if (by is null || by.Count == 0)
                        problems.Add(($"{e.Id}#{o.No}", $"沒有任何事件給「{need.Kind}:{need.Name}」"));
                    else if (need.Kind == "標記" && e.Once && by.Count == 1 && by.Contains(e.Id))
                        problems.Add(($"{e.Id}#{o.No}", $"只發生一次的事件裡，「標記:{need.Name}」只有同一個事件的其他選項給"));
                }
            }
        }
        return problems;
    }
}
