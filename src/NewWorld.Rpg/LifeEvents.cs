using System.Globalization;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>事件條件（企劃書 時-3）：「鍵 比較 值」或「標記:X」「無標記:X」「世界:X」。值可用「|」列出多個（任一相符）。</summary>
public sealed record LifeCondition(string Key, string Op, string Value)
{
    private static readonly string[] Ops = { ">=", "<=", "!=", ">", "<", "=" };
    private static readonly string[] NumberKeys = { "線上戰功", "年齡", "金幣", "健康", "善惡", "善名", "惡名", "超凡", "秩序", "勇敢", "謙遜", "清廉", "地位", "戰況", "臣屬", "子女", "成年子女", "未成年子女", "懂事的子女", "嬰孩", "殘疾", "船級", "騎士團階級", "商會階級", "匠人階級" };
    private static readonly string[] TextKeys = { "出身", "性別", "重心", "身分", "奴隸制", "種族", "外族待遇", "通緝", "所在地", "聚落", "做工", "領地", "陣營", "性格", "在位", "國策", "交戰", "列國", "婚姻", "近親", "邪教", "邪教身分", "邪神", "邪神暗", "當地邪教", "血脈", "血脈名", "港口", "船", "私掠", "航線封鎖", "瘟疫", "騎士團", "當地騎士團", "誓言", "國君", "商會", "貨物", "行情", "國君性格", "宮廷", "陰謀", "匠人", "傳說武具", "時局", "時局類", "民怨", "上級", "出事", "宿敵出事", "組織", "叛逃", "吃住", "探親", "大事線", "大事結局", "知識類", "父親", "母親", "父親落魄", "母親落魄", "配偶" };

    public static IReadOnlyList<LifeCondition> ParseList(string text, string where)
        => Split(text).Select(t => Parse(t, where)).ToArray();

    public static LifeCondition Parse(string text, string where)
    {
        // 人-6：關係:宿敵|對手＝有一個活著的人和你是這種關係；無關係:X＝沒有。
        foreach (var prefix in new[] { "無關係:", "關係:" })
        {
            if (!text.StartsWith(prefix, StringComparison.Ordinal) || text.Length <= prefix.Length)
                continue;
            if (text[prefix.Length..].Split('|').FirstOrDefault(v => !Relations.All.Contains(v)) is { } badRelation)
                throw new InvalidDataException($"{where}：條件「{text}」的關係「{badRelation}」不存在，可用：{string.Join("、", Relations.All)}。");
            return new LifeCondition(prefix.TrimEnd(':'), "", text[prefix.Length..]);
        }
        // 人-8：人物:名字＝那個具名人物還活著（事件會選出他）。
        if (text.StartsWith("人物:", StringComparison.Ordinal))
        {
            if (text.Length <= 3 || text[3..].Contains('|'))
                throw new InvalidDataException($"{where}：條件「{text}」要寫一個名字。");
            return new LifeCondition("人物", "", text[3..]);
        }
        // 人-6a：對方:未婚|已婚|年輕|年長＝事件選出的那個人（關係、人物條件選到的人）要是這樣的人。
        if (text.StartsWith("對方:", StringComparison.Ordinal))
        {
            if (!LifeSession.CounterpartStates.Contains(text[3..]))
                throw new InvalidDataException($"{where}：條件「{text}」的狀態不存在，可用：{string.Join("、", LifeSession.CounterpartStates)}。");
            return new LifeCondition("對方", "", text[3..]);
        }
        // 人-11～人-14：宿敵:歸來|背叛|得勢|弱點不明|弱點已知。
        if (text.StartsWith("宿敵:", StringComparison.Ordinal))
        {
            if (!Nemesis.States.Contains(text[3..]))
                throw new InvalidDataException($"{where}：條件「{text}」的狀態不存在，可用：{string.Join("、", Nemesis.States)}。");
            return new LifeCondition("宿敵", "", text[3..]);
        }
        // 承-16：後宮:任何|怨恨|奴隸|無子女|有子女。
        if (text.StartsWith("後宮:", StringComparison.Ordinal))
        {
            if (!Harem.States.Contains(text[3..]))
                throw new InvalidDataException($"{where}：條件「{text}」的狀態不存在，可用：{string.Join("、", Harem.States)}。");
            return new LifeCondition("後宮", "", text[3..]);
        }
        // 承-17：手足:成年|後宮；承-18：偷情:進行中。
        foreach (var (prefix, states) in new[] { ("手足:", Harem.SiblingStates), ("偷情:", Harem.AffairStates) })
        {
            if (!text.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            if (!states.Contains(text[3..]))
                throw new InvalidDataException($"{where}：條件「{text}」的狀態不存在，可用：{string.Join("、", states)}。");
            return new LifeCondition(prefix.TrimEnd(':'), "", text[3..]);
        }
        // 賦-2：天賦:名稱|名稱（特質、專長的名字，或技能名＝熟練以上；名字在讀事件時查）。
        if (text.StartsWith("天賦:", StringComparison.Ordinal) && text.Length > 3)
            return new LifeCondition("天賦", "", text[3..]);
        foreach (var prefix in new[] { "有殘疾:", "無標記:", "標記:", "多年往事:", "往事:", "近事:", "世界:", "無道具:", "道具:", "無專長:", "專長:", "無特質:", "特質:", "熟練:", "專精:", "無部屬:", "部屬:", "無稱號:", "稱號:" })
        {
            if (!text.StartsWith(prefix, StringComparison.Ordinal) || text.Length <= prefix.Length)
                continue;
            // 參-10：熟練／專精條件只能接技能名稱。
            if (prefix is "熟練:" or "專精:" && Rules.Skill(text[prefix.Length..]) is null)
                throw new InvalidDataException($"{where}：條件「{text}」的技能不存在。");
            return new LifeCondition(prefix.TrimEnd(':'), "", text[prefix.Length..]);
        }
        foreach (var op in Ops)
        {
            var i = text.IndexOf(op, StringComparison.Ordinal);
            if (i <= 0)
                continue;
            var key = text[..i];
            // 參-2：計數（同伴好感、勢力聲望、多段任務進度），例：計數:同伴好感>=5。
            if (key.StartsWith("計數:", StringComparison.Ordinal) && key.Length > 3)
            {
                if (!int.TryParse(text[(i + op.Length)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    throw new InvalidDataException($"{where}：條件「{text}」的值不是整數。");
                return new LifeCondition(key, op, text[(i + op.Length)..]);
            }
            var value = text[(i + op.Length)..];
            // 參-12：機率=5＝排事件時只有 5% 的機會成立。
            if (key == "機率")
            {
                if (op != "=" || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var percent) || percent is < 1 or > 99)
                    throw new InvalidDataException($"{where}：條件「{text}」要寫成 機率=1～99。");
                return new LifeCondition(key, op, value);
            }
            if (NumberKeys.Contains(key) || Rules.ParseAbility(key) is not null)
            {
                if (!int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    throw new InvalidDataException($"{where}：條件「{text}」的值不是整數。");
                return new LifeCondition(key, op, value);
            }
            if (TextKeys.Contains(key) && op is "=" or "!=")
            {
                // 態-13：身分條件只接受身分或群組名稱（平民、上流）。
                if (key == "奴隸制" && value.Split('|').FirstOrDefault(v => !Slavery.Stances.Contains(v)) is { } badStance)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badStance}」不是 合法、受限、禁止。");
                if (key == "婚姻" && value.Split('|').FirstOrDefault(v => !Harem.Norms.Contains(v)) is { } badNorm)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badNorm}」不是 {string.Join("、", Harem.Norms)}。"); // 承-14
                // 教-9：邪教的條件。
                var cultValues = key switch
                {
                    "邪教" or "當地邪教" => Cults.ConditionValues.ToArray(),
                    "邪教身分" => Cults.Roles.ToArray(),
                    "邪神" => new[] { "真", "假", "未知" },
                    "邪神暗" => new[] { "真", "假" },
                    "血脈" => new[] { "吸血鬼", "狼人", "任何", "無" }, // 血-1
                    "血脈名" => Bloodlines.Names.ToArray(),
                    "港口" or "航線封鎖" => new[] { "是", "否" }, // 海-1、海-7
                    "船" => Seafaring.Ships.Keys.Append("任何").Append("無").ToArray(), // 海-2
                    "私掠" => new[] { "本國", "他國", "無" }, // 海-6
                    "瘟疫" => new[] { "此地", "附近", "無" }, // 疫-2
                    "時局" => LifeSession.SituationLevels.ToArray(), // 時-22
                    "時局類" => LifeSession.SituationKinds.ToArray(),
                    "知識類" => WorldNewsText.KnowledgeKinds.ToArray(), // 時-15
                    "民怨" => new[] { "此地", "國內", "無" }, // 怨-2
                    "上級" => new[] { "有", "無" }, // 怨-4
                    "騎士團" => new[] { "任何", "無" }, // 團-1
                    "當地騎士團" => new[] { "有", "無" },
                    "誓言" => Knights.Vows.ToArray(), // 團-2
                    "國君" => new[] { "虔誠", "多疑", "一般" }, // 團-4
                    "商會" => new[] { "任何", "無" }, // 商-1
                    "貨物" => Trade.GoodNames.Append("任何").Append("無").ToArray(), // 商-2
                    "行情" => new[] { "好", "平", "差" },
                    "國君性格" => LifeSession.RulerTraitNames.ToArray(), // 商-7
                    "宮廷" => Court.Posts.Append("任何").Append("無").ToArray(), // 謀-1
                    "陰謀" => Court.Targets.Append("任何").Append("無").ToArray(), // 謀-2
                    "匠人" => Craft.TradeNames.Append("任何").Append("無").ToArray(), // 匠-1
                    "傳說武具" => new[] { "有", "無" }, // 匠-5
                    "出事" or "宿敵出事" => LifeSession.TroubleKinds.ToArray(), // 人-19
                    "組織" or "叛逃" => Orgs.ConditionValues.ToArray(), // 組-1、組-6
                    "吃住" => new[] { "有", "無" }, // 組-8
                    "探親" => new[] { "是", "否" }, // 組-7
                    "配偶" => new[] { "異性", "同性", "無" }, // 承-12
                    "大事線" => Arcs.ConditionValues.ToArray(), // 線-3
                    "大事結局" => Arcs.Results.ToArray(), // 線-7
                    _ => null,
                };
                if (cultValues is not null && value.Split('|').FirstOrDefault(v => !cultValues.Contains(v)) is { } badCult)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badCult}」不是 {string.Join("、", cultValues)}。");
                if (key == "近親" && value.Split('|').FirstOrDefault(v => v is not ("接受" or "禁忌")) is { } badKin)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badKin}」不是 接受、禁忌。"); // 承-17
                if (key == "通緝" && value.Split('|').FirstOrDefault(v => v is not ("此地" or "他國" or "無")) is { } badWanted)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badWanted}」不是 此地、他國、無。");
                if (key == "所在地" && value.Split('|').FirstOrDefault(v => v is not ("家鄉" or "異鄉")) is { } badHere)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badHere}」不是 家鄉、異鄉。");
                if (key == "做工" && value.Split('|').FirstOrDefault(v => !LifeSession.SlaveWorks.Contains(v)) is { } badWork)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badWork}」不是 {string.Join("、", LifeSession.SlaveWorks)}。");
                if (key == "聚落" && value.Split('|').FirstOrDefault(v => !LifeSession.SettlementKinds.Contains(v)) is { } badPlace)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badPlace}」不是 {string.Join("、", LifeSession.SettlementKinds)}。");
                if (key == "外族待遇" && value.Split('|').FirstOrDefault(v => !Treatment.Levels.Contains(v)) is { } badTreat)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badTreat}」不是 同族、歡迎、冷淡、排斥。");
                // 態-19、態-20：陣營與性格。
                if (key is "在位" or "交戰" or "列國" && value is not ("是" or "否"))
                    throw new InvalidDataException($"{where}：條件「{text}」要寫成 在位=是 或 在位=否。");
                if (key == "國策" && value.Split('|').FirstOrDefault(v => DemoPolicies.Choices.Values.All(c => !c.Contains(v))) is { } badPolicy)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badPolicy}」不是任何國策的選項。");
                if (key == "陣營" && value.Split('|').FirstOrDefault(v => !Temperament.Alignments.Contains(v)) is { } badAlign)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badAlign}」不是九種陣營之一。");
                if (key == "性格" && value.Split('|').FirstOrDefault(v => !Temperament.Sides.Contains(v)) is { } badTrait)
                    throw new InvalidDataException($"{where}：條件「{text}」的「{badTrait}」不是 {string.Join("、", Temperament.Sides)}。");
                if (key == "領地" && value.Split('|').FirstOrDefault(v => !RaceProfile.Names.Contains(v)) is { } badLand)
                    throw new InvalidDataException($"{where}：條件「{text}」的種族「{badLand}」不存在，可用：{string.Join("、", RaceProfile.Names)}。");
                if (key == "種族" && value.Split('|').FirstOrDefault(v => !RaceProfile.Names.Contains(v)) is { } badRace)
                    throw new InvalidDataException($"{where}：條件「{text}」的種族「{badRace}」不存在，可用：{string.Join("、", RaceProfile.Names)}。");
                if (key == "身分" && value.Split('|').FirstOrDefault(v => !SocialRank.IsRankOrGroup(v)) is { } bad)
                    throw new InvalidDataException($"{where}：條件「{text}」的身分「{bad}」不存在，可用：{string.Join("、", SocialRank.All)}、{string.Join("、", SocialRank.Groups.Keys)}。");
                return new LifeCondition(key, op, value);
            }
            throw new InvalidDataException($"{where}：不認得的條件「{text}」。");
        }
        throw new InvalidDataException($"{where}：不認得的條件「{text}」。");
    }

    internal static IEnumerable<string> Split(string text)
        => text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>事件效果（企劃書 時-3、態-）。</summary>
public sealed record LifeEffect(string Key, string Target, int Amount)
{
    private static readonly string[] AmountKeys = { "金幣", "健康", "健康上限", "善惡", "善名", "惡名", "暗中惡行", "晉爵", "秩序", "勇敢", "謙遜", "清廉", "好感" };

    public static IReadOnlyList<LifeEffect> ParseList(string text, string where)
        => LifeCondition.Split(text).Select(t => Parse(t, where)).ToArray();

    public static LifeEffect Parse(string text, string where)
    {
        if (text.StartsWith("熟練:", StringComparison.Ordinal))
        {
            var skill = text[3..];
            if (Rules.Skill(skill) is null)
                throw new InvalidDataException($"{where}：「{text}」不是 SRD 技能。");
            return new LifeEffect("熟練", skill, 0);
        }
        foreach (var prefix in new[] { "身分:", "降為:" })
        {
            // 態-12：身分:騎士＝提升到騎士（已經更高就不變）；降為:流民＝跌落到流民（已經更低就不變）。
            if (!text.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            if (!SocialRank.IsRank(text[3..]))
                throw new InvalidDataException($"{where}：「{text}」的身分不存在，可用：{string.Join("、", SocialRank.All)}。");
            return new LifeEffect(prefix.TrimEnd(':'), text[3..], 0);
        }
        // 態-17：通緝／赦免（目前所在的國度）；態-18：遷居:目的地。
        if (text is "通緝" or "赦免" or "昇神" or "建國" or "登基" or "開拓" or "宣戰" or "求和" or "白和平" or "投降" or "勝利議和" or "提拔" or "廢黜" or "大赦" or "生子" or "收養" or "夭折" or "屠龍" or "成婚" or "對方已婚" or "姦情敗露"
            or "奪教" or "叛教" or "揭曉" or "邪教覆滅" or "肅清當地邪教" or "邪神恩賜" or "解除詛咒" or "吸血" or "失控傷人"
            or "沉船" or "私掠許可" or "招安" or "討伐海怪" or "瘟疫爆發" or "散播瘟疫" or "遏止瘟疫" or "染疫" or "治好瘟疫" or "加入騎士團" or "離開騎士團" or "違誓" or "發起聖戰"
            or "加入商會" or "創立商會" or "離開商會" or "出貨" or "跑商" or "失去貨物" or "撤資" or "囤糧" or "開分號" or "借債" or "還債" or "免債" or "抄家"
            or "離開宮廷" or "拉攏同謀" or "放棄陰謀" or "動手" or "陰謀敗露" or "中毒" or "打壞" or "尋得傳說武具" or "民怨" or "安撫" or "鎮壓"
            or "化解" or "叛逃" or "贖罪" or "收起作坊" // 人-19；組-4～組-6
            or "守夜" or "重建" or "賑糧") // 局-6、局-9
            return new LifeEffect(text, "", 0);
        // 人-1、人-2：結識:關係[:名字[:男|女[:種族]]]；關係:類型（找上門的那個人改變關係，關係:無＝結束）；人物死亡:原因。
        if (text.StartsWith("結識:", StringComparison.Ordinal) && text.Length > 3)
        {
            var parts = text[3..].Split(':');
            if (!Relations.All.Contains(parts[0]))
                throw new InvalidDataException($"{where}：「{text}」的關係「{parts[0]}」不存在，可用：{string.Join("、", Relations.All)}。");
            if (parts.Length > 4 || parts.Length >= 3 && parts[2] is not ("男" or "女" or "異性" or "") || parts.Length == 4 && !RaceProfile.Names.Contains(parts[3]))
                throw new InvalidDataException($"{where}：「{text}」要寫成 結識:關係、結識:關係:名字、結識:關係:名字:男|女|異性 或 結識:關係:名字:男|女|異性:種族。");
            return new LifeEffect("結識", text[3..], 0);
        }
        if (text.StartsWith("關係:", StringComparison.Ordinal))
        {
            if (text[3..] != "無" && !Relations.All.Contains(text[3..]))
                throw new InvalidDataException($"{where}：「{text}」的關係不存在，可用：{string.Join("、", Relations.All)}、無。");
            return new LifeEffect("關係", text[3..], 0);
        }
        // 海-2：船:名稱（得到或換船）。
        if (text.StartsWith("船:", StringComparison.Ordinal))
        {
            if (!Seafaring.Ships.ContainsKey(text[2..]))
                throw new InvalidDataException($"{where}：「{text}」的船不存在，可用：{string.Join("、", Seafaring.Ships.Keys)}。");
            return new LifeEffect("船", text[2..], 0);
        }
        // 會-4：刺殺:領主|國君；會-5：落網:竊盜|刺殺|海盜；血-1：轉化:吸血鬼|狼人|頂點；海-5：劫掠:商船|港口。
        foreach (var (prefix, allowed) in new[] { ("刺殺:", Guilds.Targets), ("落網:", Guilds.Crimes), ("轉化:", (IReadOnlyList<string>)new[] { "吸血鬼", "狼人", "頂點" }),
            ("劫掠:", Seafaring.Prey), ("進貨:", Trade.GoodNames), ("投資:", Trade.Ventures.Keys.ToArray()), ("放貸:", new[] { "國王", "貴族" }), ("進宮:", Court.Posts), ("密謀:", Court.Targets), ("學藝:", Craft.TradeNames), ("打造:", Craft.Kinds), ("起義:", new[] { "換主", "獨立" }) })
        {
            if (!text.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            if (!allowed.Contains(text[3..]))
                throw new InvalidDataException($"{where}：「{text}」要寫成 {string.Join("、", allowed.Select(a => prefix + a))}。");
            return new LifeEffect(prefix[..2], text[3..], 0);
        }
        // 教-3：入教:邪教|隨機、創教:邪教|隨機。
        foreach (var prefix in new[] { "入教:", "創教:" })
        {
            if (!text.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            if (text[3..] != "隨機" && !(prefix == "入教:" && text[3..] == "當地") && Cults.Of(text[3..]) is null)
                throw new InvalidDataException($"{where}：「{text}」的邪教不存在，可用：{string.Join("、", Cults.All.Select(c => c.Cult))}、隨機（入教還可以寫 當地）。");
            return new LifeEffect(prefix[..2], text[3..], 0);
        }
        // 承-16：對方身分:奴隸|僕人|護衛|自由民（找上門的那個人）。
        if (text.StartsWith("對方身分:", StringComparison.Ordinal))
        {
            if (!Harem.Roles.Contains(text[5..]))
                throw new InvalidDataException($"{where}：「{text}」的身分不存在，可用：{string.Join("、", Harem.Roles)}。");
            return new LifeEffect("對方身分", text[5..], 0);
        }
        if (text.StartsWith("人物死亡:", StringComparison.Ordinal) && text.Length > 5)
            return new LifeEffect("人物死亡", text[5..], 0);
        // 人-10、人-12、人-13：交手:勝|敗|逃|饒|辱|殺；打探；收服。
        if (text.StartsWith("交手:", StringComparison.Ordinal))
        {
            if (!Nemesis.Bouts.Contains(text[3..]))
                throw new InvalidDataException($"{where}：「{text}」的結果不存在，可用：{string.Join("、", Nemesis.Bouts)}。");
            return new LifeEffect("交手", text[3..], 0);
        }
        if (text is "打探" or "收服")
            return new LifeEffect(text, "", 0);
        // 承-9：配偶:名字（成婚的對象）。
        if (text.StartsWith("配偶:", StringComparison.Ordinal) && text.Length > 3)
            return new LifeEffect("配偶", text[3..], 0);
        // 線-2：投身:大事:陣營；線-6：抽身:逃走|投降|倒戈。
        if (text.StartsWith("投身:", StringComparison.Ordinal))
        {
            var parts = text[3..].Split(':');
            if (parts.Length != 2 || Arcs.Of(parts[0]) is not { } arc || !arc.Sides.Contains(parts[1]))
                throw new InvalidDataException($"{where}：「{text}」要寫成 投身:大事:陣營，可用：{string.Join("、", Arcs.All.SelectMany(a => a.Sides.Select(x => $"投身:{a.Kind}:{x}")))}。");
            return new LifeEffect("投身", text[3..], 0);
        }
        // 市-9：流浪商人:看貨|驗貨|殺價|偷。
        if (text.StartsWith("流浪商人:", StringComparison.Ordinal))
        {
            if (!Wanderer.Actions.Contains(text[5..]))
                throw new InvalidDataException($"{where}：「{text}」要寫成 {string.Join("、", Wanderer.Actions.Select(x => "流浪商人:" + x))}。");
            return new LifeEffect("流浪商人", text[5..], 0);
        }
        if (text.StartsWith("抽身:", StringComparison.Ordinal))
        {
            if (!Arcs.Exits.Contains(text[3..]))
                throw new InvalidDataException($"{where}：「{text}」要寫成 {string.Join("、", Arcs.Exits.Select(x => "抽身:" + x))}。");
            return new LifeEffect("抽身", text[3..], 0);
        }
        if (text.StartsWith("遷居:", StringComparison.Ordinal))
        {
            if (!Places.Destinations.Contains(text[3..]))
                throw new InvalidDataException($"{where}：「{text}」的目的地不存在，可用：{string.Join("、", Places.Destinations)}。");
            return new LifeEffect("遷居", text[3..], 0);
        }
        // 權-10：國策詔令（國策:賦稅=苛徵）。
        if (text.StartsWith("國策:", StringComparison.Ordinal))
        {
            if (DemoPolicies.Parse(text[3..]) is null)
                throw new InvalidDataException($"{where}：「{text}」不是合法的國策，可用：{string.Join("；", DemoPolicies.Choices.Select(kv => kv.Key + "=" + string.Join("|", kv.Value)))}。");
            return new LifeEffect("國策", text[3..], 0);
        }
        // 承-3（2026-12-28）：收養:孩子＝收養一個已經會走路的孩子（只寫「收養」＝嬰孩）。
        if (text == "收養:孩子")
            return new LifeEffect("收養", "孩子", 0);
        // 15-1（2026-12-28）：過世:父親|母親＝事件寫到父母去世，真的記成去世。
        if (text.StartsWith("過世:", StringComparison.Ordinal))
        {
            if (text[3..] is not ("父親" or "母親"))
                throw new InvalidDataException($"{where}：「{text}」要寫成 過世:父親 或 過世:母親。");
            return new LifeEffect("過世", text[3..], 0);
        }
        // 承-26（2026-12-31）：家人落魄＝你帶著家人一起逃難，父母與還住在家裡的弟妹也成了流民。
        if (text == "家人落魄")
            return new LifeEffect("家人落魄", "", 0);
        // 戰-10：治癒＝治好最近得到的一個殘疾。
        if (text == "治癒")
            return new LifeEffect("治癒", "", 0);
        foreach (var prefix in new[] { "殘疾:", "治癒:", "解咒:", "移除標記:", "標記:", "死亡:", "失去道具:", "道具:", "專長:", "失去部屬:", "部屬:", "失去稱號:", "稱號:" })
        {
            if (text.StartsWith(prefix, StringComparison.Ordinal) && text.Length > prefix.Length)
                return new LifeEffect(prefix.TrimEnd(':'), text[prefix.Length..], 0);
        }
        if (text.StartsWith("計數:", StringComparison.Ordinal))
        {
            var (name, amount) = SplitAmount(text[3..], text, where);
            return new LifeEffect("計數", name, amount);
        }
        if (text.StartsWith("屬性:", StringComparison.Ordinal))
        {
            var (name, amount) = SplitAmount(text[3..], text, where);
            if (Rules.ParseAbility(name) is null)
                throw new InvalidDataException($"{where}：「{text}」不是六屬性之一。");
            return new LifeEffect("屬性", name, amount);
        }
        foreach (var key in AmountKeys.OrderByDescending(k => k.Length))
        {
            if (text.StartsWith(key, StringComparison.Ordinal) && text.Length > key.Length && text[key.Length] is '+' or '-')
                return new LifeEffect(key, "", SplitAmount(text, text, where).Amount);
        }
        throw new InvalidDataException($"{where}：不認得的效果「{text}」。");
    }

    private static (string Name, int Amount) SplitAmount(string text, string whole, string where)
    {
        var i = text.IndexOfAny(new[] { '+', '-' });
        if (i <= 0 || !int.TryParse(text[i..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount))
            throw new InvalidDataException($"{where}：效果「{whole}」缺少數量。");
        return (text[..i], amount);
    }
}

public sealed record LifeEventOption(
    int No,
    string Text,
    IReadOnlyList<LifeCondition> Conditions,
    string? Check,
    int Dc,
    IReadOnlyList<LifeEffect> Success,
    string SuccessText,
    IReadOnlyList<LifeEffect> Failure,
    string FailureText)
{
    /// <summary>行-4：這個選項違背的傾向（例：善良、守序）；玩家偏向那一邊越多，成功率越低。</summary>
    public IReadOnlyList<string> Against { get; init; } = Array.Empty<string>();

    /// <summary>行-3、業-6：遭遇產生的選項是哪個通用行為（手寫選項＝null）。</summary>
    public string? Action { get; init; }

    /// <summary>戰-3：這個選項是和誰的戰鬥（不是戰鬥＝null）。</summary>
    public Being? Foe { get; init; }

    /// <summary>鬥-2：比試方式——生死（競技場）、點到為止（比武大會）；空＝一般的戰鬥。</summary>
    public string Match { get; init; } = "";

    /// <summary>賦-3：自動的天賦行為用的是哪個天賦（手寫的選項＝空，從條件看）。</summary>
    public string Talent { get; init; } = "";
}

public sealed record LifeEvent(
    string Id,
    string Stage,
    string? Focus,
    int Weight,
    bool Once,
    IReadOnlyList<LifeCondition> Conditions,
    string Title,
    string Text,
    IReadOnlyList<LifeEventOption> Options)
{
    /// <summary>賦-3：事件裡有什麼（標籤與對象，例：動物／狼群）。</summary>
    public IReadOnlyList<(string Tag, string Object)> Tags { get; init; } = Array.Empty<(string, string)>();

    /// <summary>賦-8：事件的題材（照 themes.csv 的關鍵字自動標：礦、酒館、魔法…）。</summary>
    public IReadOnlyList<string> Themes { get; init; } = Array.Empty<string>();
}

/// <summary>名詞說明（企劃書 介-8、態-11）：類別、名稱、說明，道具可帶技能加成。</summary>
public sealed record GlossaryEntry(string Category, string Name, string Description, IReadOnlyDictionary<string, int> Bonuses)
{
    /// <summary>參-3：消耗品用掉時的效果（例：治療藥水 健康+8）；空＝不是消耗品。</summary>
    public IReadOnlyList<LifeEffect> Consume { get; init; } = Array.Empty<LifeEffect>();

    /// <summary>物-1：欄位（武器、護甲、飾品、工具、消耗；不是道具＝空）。</summary>
    public string Slot { get; init; } = "";

    /// <summary>物-2：稀有度。</summary>
    public string Rarity { get; init; } = "";

    /// <summary>物-3：詛咒裝備（穿上就脫不下來）。</summary>
    public bool Cursed { get; init; }

    /// <summary>物-4：世界道具對應的屬性（不是＝空）。</summary>
    public string World { get; init; } = "";

    /// <summary>市-2：市集會擺出來賣（「市集」欄＝是；傳說、神器、世界道具、詛咒道具不行）。</summary>
    public bool Market { get; init; }

    /// <summary>物-1：穿戴的裝備（武器、護甲、飾品）。</summary>
    public bool Wearable => Slot is "武器" or "護甲" or "飾品";
}

/// <summary>人生重心（企劃書 時-5、時-13）。</summary>
public sealed record LifeFocus(string Name, string Description, int IncomeMin, int IncomeMax, string Ranks = "");

/// <summary>事件牌庫與人生重心（config/rpg/events/系列/events.csv、event_options.csv，focus.csv）。載入時驗證所有條件、效果、技能與檢定。</summary>
public sealed class LifeCatalog
{
    public static readonly string[] Stages = { "幼年", "少年", "成年", "少年起" };

    /// <summary>參-10：事件的階段是否涵蓋目前階段；「少年起」在少年與成年都會出現（讓神童能提早走上路線）。</summary>
    public static bool StageCovers(string eventStage, string current)
        => eventStage == current || (eventStage == "少年起" && current is "少年" or "成年");

    public IReadOnlyList<LifeEvent> Events { get; }

    /// <summary>賦-3：天賦的行為（talent_actions.csv）。</summary>
    public IReadOnlyList<TalentAction> TalentActions { get; init; } = Array.Empty<TalentAction>();
    public IReadOnlyList<LifeFocus> Focuses { get; }
    public IReadOnlyDictionary<(string Category, string Name), GlossaryEntry> Glossary { get; }

    private LifeCatalog(IReadOnlyList<LifeEvent> events, IReadOnlyList<LifeFocus> focuses, IReadOnlyDictionary<(string, string), GlossaryEntry> glossary)
    {
        Events = events;
        Focuses = focuses;
        Glossary = glossary;
        // 時-14：一步一步推進路線的事件——效果加的計數，是別的事件或選項要累積到 2 以上的條件（例：地盤>=3）。
        var gates = events.SelectMany(e => e.Conditions.Concat(e.Options.SelectMany(o => o.Conditions)))
            .Where(c => c.Key.StartsWith("計數:", StringComparison.Ordinal) && int.TryParse(c.Value, out var v)
                && (c.Op == ">=" && v >= 2 || c.Op == ">" && v >= 1))
            .Select(c => c.Key[3..]).ToHashSet(StringComparer.Ordinal);
        ProgressEvents = events.Where(e => !e.Once && e.Conditions.All(c => c.Key != "世界")
                && e.Options.Where(o => !CompanionOption(o)).Any(o => o.Success.Concat(o.Failure).Any(x => x.Key == "計數" && x.Amount > 0 && gates.Contains(x.Target))))
            .Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        VersionPools = events.Where(e => LifeSession.IsVersion(e.Id)).Select(e => e.Id[..e.Id.IndexOf('·', StringComparison.Ordinal)]).ToHashSet(StringComparer.Ordinal);
        Texts = events.GroupBy(e => LifeSession.IsVersion(e.Id) ? e.Id[..e.Id.IndexOf('·', StringComparison.Ordinal)] : e.Id, StringComparer.Ordinal)
            .Where(g => g.Count() > 1).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        RouteEvents = RouteSteps(events, ProgressEvents);
    }

    /// <summary>人-8c：只有旅伴跟著你才有的選項（條件 `標記:名字同行`）——它加的好感不讓事件變成推進路線的事件。</summary>
    private static bool CompanionOption(LifeEventOption o)
        => o.Conditions.Any(c => c.Key == "標記" && c.Value.EndsWith("同行", StringComparison.Ordinal));

    /// <summary>時-14（2026-12-24）：推進路線裡「路線的一步」（不限次數，隔 4 年）；其他推進路線的事件是「累積的日常」。</summary>
    public IReadOnlySet<string> RouteEvents { get; }

    /// <summary>時-24：有好幾個版本的事件，一共有幾段文字（原版也算一個）。</summary>
    public IReadOnlyDictionary<string, int> Texts { get; }

    /// <summary>【TEMP】時-14：計數只靠「一生兩次」累積不到最高門檻的幾倍時，加這個計數的事件算路線的一步。</summary>
    public const double TempRouteMargin = 1.5;

    private static HashSet<string> RouteSteps(IReadOnlyList<LifeEvent> events, IReadOnlySet<string> progress)
    {
        static int Raise(LifeEvent e, string counter) => e.Options.SelectMany(o => o.Success.Concat(o.Failure))
            .Where(x => x.Key == "計數" && x.Target == counter && x.Amount > 0).Select(x => x.Amount).DefaultIfEmpty(0).Max();
        // 沒走到就一直來：條件限制了它自己在推進的計數（計數:地盤<3），或要沒有它自己會給的標記（無標記:勇者同盟）。
        static bool Step(LifeEvent e) => e.Conditions.Any(c => c.Key.StartsWith("計數:", StringComparison.Ordinal) && c.Op is "<" or "<=" && Raise(e, c.Key[3..]) > 0)
            || e.Conditions.Any(c => c.Key == "無標記" && e.Options.Any(o => o.Success.Any(x => x.Key == "標記" && x.Target == c.Value)));
        var steps = events.Where(e => progress.Contains(e.Id) && Step(e)).ToHashSet();
        // 晉升時要付掉的計數（例：跪下受封要 功勞>=6，受封就扣 功勞-6）：每一級都要從頭累積，加它的事件都算路線的一步。
        var spent = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in events)
        {
            var gated = e.Conditions.Where(c => c.Key.StartsWith("計數:", StringComparison.Ordinal) && c.Op is ">=" or ">").Select(c => c.Key[3..]).ToList();
            foreach (var o in e.Options)
            {
                var paid = gated.Concat(o.Conditions.Where(c => c.Key.StartsWith("計數:", StringComparison.Ordinal) && c.Op is ">=" or ">").Select(c => c.Key[3..])).ToHashSet(StringComparer.Ordinal);
                spent.UnionWith(o.Success.Where(x => x.Key == "計數" && x.Amount < 0 && paid.Contains(x.Target)).Select(x => x.Target));
            }
        }
        steps.UnionWith(events.Where(e => !e.Once && progress.Contains(e.Id) && spent.Any(c => Raise(e, c) > 0)));
        // 最高的門檻（>=N 是 N，>N 是 N+1）。
        var highest = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var c in events.SelectMany(e => e.Conditions.Concat(e.Options.SelectMany(o => o.Conditions)))
                     .Where(c => c.Key.StartsWith("計數:", StringComparison.Ordinal) && c.Op is ">=" or ">" && int.TryParse(c.Value, out _)))
            highest[c.Key[3..]] = Math.Max(highest.GetValueOrDefault(c.Key[3..]), int.Parse(c.Value, System.Globalization.CultureInfo.InvariantCulture) + (c.Op == ">" ? 1 : 0));
        // 只靠「一生兩次」累積不到的計數：加它的推進事件都算路線的一步（有路線的一步在加它就不必）。
        foreach (var (counter, top) in highest.Where(x => !spent.Contains(x.Key)))
        {
            var feeders = events.Where(e => !e.Once && progress.Contains(e.Id) && Raise(e, counter) > 0).ToList();
            if (feeders.Count == 0 || feeders.Any(steps.Contains))
                continue;
            var reach = events.Where(e => e.Once).Sum(e => Raise(e, counter)) + feeders.Sum(e => LifeSession.TempTimesPerLife * Raise(e, counter));
            if (reach < TempRouteMargin * top)
                steps.UnionWith(feeders);
        }
        return steps.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>時-14：推進路線的事件（不受「一生最多兩次」限制，冷卻照舊）。</summary>
    public IReadOnlySet<string> ProgressEvents { get; }

    /// <summary>時-24：有好幾個版本的事件（原編號；版本是「原編號·2」「原編號·3」…）。</summary>
    public IReadOnlySet<string> VersionPools { get; }

    /// <summary>測試用：多加幾個事件的牌庫（參-20 的檢查測試）。</summary>
    internal LifeCatalog WithEvents(IEnumerable<LifeEvent> extra) => new(Events.Concat(extra).ToList(), Focuses, Glossary);

    private static readonly Lazy<LifeCatalog> Loaded = new(() => Load(
        BuiltInEvents(), Csv.ReadTree("events", "event_options.csv"), Csv.ReadEmbedded("focus.csv"), Csv.ReadTree("glossary")));

    /// <summary>參-21：內建事件＝各系列資料夾的 events.csv 與 encounters.csv。</summary>
    private static List<Dictionary<string, string>> BuiltInEvents()
        => Csv.ReadTree("events", "events.csv").Concat(Csv.ReadTree("events", "encounters.csv")).ToList();

    /// <summary>介-8：名詞說明；人物、地點等沒有登錄的回傳 null。</summary>
    public string? Describe(string category, string name)
    {
        if (!Glossary.TryGetValue((category, name), out var entry))
            return null;
        var text = entry.Description;
        if (entry.Bonuses.Count > 0)
            text += $"\n{(category is "專長" or "特質" ? "效果" : category == "部屬" ? "跟著你時" : category == "稱號" ? "身為此稱號" : "持有時")}：{string.Join("、", entry.Bonuses.Select(b => b.Key == "超凡"
                ? $"位階提升到{Rules.TierName(b.Value)}（屬性上限 {(b.Value >= 3 ? "無" : Rules.ScoreCap(b.Value).ToString(CultureInfo.InvariantCulture))}）"
                : b.Key == "不老不死" ? "不老不死" : $"{b.Key} {b.Value:+0;-0}"))}";
        if (category is "特質" or "專長")
            text += $"\n{TraitKinds.Summary(category, name)}"; // 賦-7、賦-8
        if (category == "道具")
            text = $"〔{entry.Rarity}・{entry.Slot}{(entry.Cursed ? "・詛咒" : "")}{(entry.World.Length > 0 ? "・世界道具" : "")}〕\n" + text;
        if (entry.World.Length > 0)
            text += $"\n世界道具：持有時{entry.World}真的無限——用{entry.World}的檢定一律成功。持有者死亡就會消失。";
        if (entry.Cursed)
            text += "\n詛咒：一穿上就脫不下來，要解咒才能拿掉。";
        if (entry.Consume.Count > 0)
            text += "\n消耗品：受到致命傷時自動使用。";
        else if (entry.Slot == "消耗" && entry.Bonuses.Count > 0)
            text += "\n消耗品：檢定前可以選擇使用，用掉就沒了。";
        return text;
    }

    public static LifeCatalog Default => Loaded.Value;

    /// <summary>
    /// 參-6：事件匯入檢查。把新寫的事件與選項（CSV 文字，表頭同 events.csv、event_options.csv）併進內建的事件庫一起驗證；
    /// 有錯就丟 <see cref="InvalidDataException"/>，訊息說明哪個檔、哪個事件、哪裡錯。
    /// </summary>
    public static LifeCatalog LoadWithExtra(IEnumerable<(string Name, string Text)> events, IEnumerable<(string Name, string Text)> options,
        IEnumerable<(string Name, string Text)>? glossary = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(options);
        var allEvents = BuiltInEvents().Concat(events.SelectMany(e => Csv.Read(e.Text, e.Name))).ToList();
        var allOptions = Csv.ReadTree("events", "event_options.csv").Concat(options.SelectMany(o => Csv.Read(o.Text, o.Name))).ToList();
        // 參-6：草稿提案的新道具、新專長（glossary_proposal*.csv）一起驗證。
        var allGlossary = Csv.ReadTree("glossary").Concat((glossary ?? Array.Empty<(string, string)>()).SelectMany(g => Csv.Read(g.Text, g.Name))).ToList();
        return Load(allEvents, allOptions, Csv.ReadEmbedded("focus.csv"), allGlossary);
    }

    /// <summary>
    /// 怪-12：對象寫成「魔物:棲地」的遭遇，展開成這個棲地每一種怪物一個事件（編號＝原編號·怪物）；
    /// 標題、內容的 {對象}、{對象說明} 換成怪物；權重不變，條件加上「機率＝這種怪物佔的稀有度」（至少 1%），整池加起來約等於原本一個事件。
    /// </summary>
    public static IEnumerable<Dictionary<string, string>> ExpandMonsterPools(IEnumerable<Dictionary<string, string>> events)
    {
        foreach (var e in events)
        {
            var target = e.GetValueOrDefault("對象", "");
            if (!target.StartsWith("魔物:", StringComparison.Ordinal))
            {
                yield return e;
                continue;
            }
            var habitat = target[3..];
            var pool = Encounters.Beings.Values.Where(b => b.Habitats.Contains(habitat)).OrderBy(b => b.Name, StringComparer.Ordinal).ToArray();
            if (pool.Length == 0)
                throw new InvalidDataException($"events 事件 {e["編號"]}：棲地「{habitat}」沒有怪物，可用：{string.Join("、", Encounters.MonsterHabitats)}。");
            var total = pool.Sum(Encounters.Rarity);
            foreach (var b in pool)
            {
                var copy = new Dictionary<string, string>(e, StringComparer.Ordinal)
                {
                    ["編號"] = $"{e["編號"]}·{b.Name}",
                    ["對象"] = b.Name,
                    ["條件"] = string.Join(";", new[] { e["條件"], $"機率={Math.Max(1, (int)Math.Round(100 * Encounters.Rarity(b) / total)).ToString(System.Globalization.CultureInfo.InvariantCulture)}" }.Where(x => x.Length > 0)),
                    ["標題"] = e["標題"].Replace("{對象}", b.Name, StringComparison.Ordinal),
                    ["內容"] = e["內容"].Replace("{對象}", b.Name, StringComparison.Ordinal).Replace("{對象說明}", b.Description, StringComparison.Ordinal),
                };
                yield return copy;
            }
        }
    }

    public static LifeCatalog Load(IReadOnlyList<Dictionary<string, string>> events, IReadOnlyList<Dictionary<string, string>> options,
        IReadOnlyList<Dictionary<string, string>> focuses, IReadOnlyList<Dictionary<string, string>> glossary)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(focuses);
        ArgumentNullException.ThrowIfNull(glossary);
        var terms = new Dictionary<(string, string), GlossaryEntry>();
        foreach (var g in glossary)
        {
            var where = $"glossary/{g["類別"]}.csv {g["名稱"]}";
            if (!LifeText.Categories.Contains(g["類別"]))
                throw new InvalidDataException($"{where}：類別須是 {string.Join("、", LifeText.Categories)}。");
            var bonuses = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var b in LifeCondition.Split(g["加成"]))
            {
                var i = b.IndexOfAny(new[] { '+', '-' });
                var key = i <= 0 ? "" : b[..i];
                if (i <= 0 || (Rules.Skill(key) is null && Rules.ParseAbility(key) is null && key != "健康上限" && key != "每年回復" && key != "超凡" && key != "不老不死")
                    || !int.TryParse(b[i..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
                    throw new InvalidDataException($"{where}：加成「{b}」須是「技能、屬性、健康上限、每年回復、超凡或不老不死±數字」。");
                bonuses[key] = n;
            }
            var consume = g.TryGetValue("消耗", out var c) ? LifeEffect.ParseList(c, where) : Array.Empty<LifeEffect>();
            // 物-1～物-4：道具的欄位、稀有度、詛咒與世界道具。
            var slot = g.GetValueOrDefault("欄位", "");
            var rarity = g.GetValueOrDefault("稀有度", "");
            var world = g.GetValueOrDefault("世界", "");
            if (g["類別"] == "道具")
            {
                if (slot.Length == 0)
                    slot = "工具";
                if (!Gear.Slots.Contains(slot))
                    throw new InvalidDataException($"{where}：欄位須是 {string.Join("、", Gear.Slots)}。");
                if (rarity.Length == 0)
                    rarity = "普通";
                if (!Gear.Rarities.Contains(rarity))
                    throw new InvalidDataException($"{where}：稀有度須是 {string.Join("、", Gear.Rarities)}。");
                if (world.Length > 0 && Rules.ParseAbility(world) is null)
                    throw new InvalidDataException($"{where}：世界道具要對應六屬性之一。");
                // 市-2：市集賣的道具最多極稀有，不能是世界道具或詛咒道具。
                if (g.GetValueOrDefault("市集", "") is { Length: > 0 } market
                    && (market != "是" || Array.IndexOf(Gear.Rarities.ToArray(), rarity) > 3 || world.Length > 0 || g.GetValueOrDefault("詛咒", "") == "是"))
                    throw new InvalidDataException($"{where}：「市集」欄只能填「是」，而且只給極稀有以下、不是世界道具也沒有詛咒的道具。");
            }
            // 生-12：特質的稀有度。
            if (g["類別"] == "特質")
            {
                if (rarity.Length == 0)
                    rarity = "普通";
                if (!LifeSession.TraitRarities.Contains(rarity))
                    throw new InvalidDataException($"{where}：特質的稀有度須是 {string.Join("、", LifeSession.TraitRarities)}。");
            }
            if (!terms.TryAdd((g["類別"], g["名稱"]), new GlossaryEntry(g["類別"], g["名稱"], g["說明"], bonuses)
                { Consume = consume, Slot = slot, Rarity = rarity, Cursed = g.GetValueOrDefault("詛咒", "") == "是", World = world, Market = g.GetValueOrDefault("市集", "") == "是" }))
                throw new InvalidDataException($"{where}：重複。");
        }
        foreach (var skill in Rules.Skills)
            if (!terms.ContainsKey(("技能", skill.Name)))
                throw new InvalidDataException($"glossary/技能.csv 缺少技能「{skill.Name}」的說明。");
        foreach (var a in Enum.GetValues<Ability>())
            if (!terms.ContainsKey(("屬性", Rules.Name(a))))
                throw new InvalidDataException($"glossary/屬性.csv 缺少屬性「{Rules.Name(a)}」的說明。");
        void CheckTerms(string text, string where)
        {
            foreach (var (category, name) in LifeText.Terms(text))
                if (category is "道具" or "專長" or "技能" or "屬性" or "部屬" or "稱號" or "殘疾" or "特質" && !terms.ContainsKey((category, name)))
                    throw new InvalidDataException($"{where}：標註的{category}「{name}」不在 glossary/{category}.csv。");
        }
        var focusList = focuses.Select(f => new LifeFocus(f["名稱"], f["說明"], Int(f["收入下限"], "focus.csv"), Int(f["收入上限"], "focus.csv"),
            f.GetValueOrDefault("適用身分", ""))).ToArray();
        var focusNames = focusList.Select(f => f.Name).ToHashSet();
        // 選項裡提到的道具、稱號、部屬、專長都要在 glossary/（手寫與遭遇產生的選項都檢查）。
        LifeEventOption Checked(LifeEventOption option, string where)
        {
            foreach (var text in new[] { option.Text, option.SuccessText, option.FailureText })
                CheckTerms(text, where);
            foreach (var item in option.Success.Concat(option.Failure).Where(x => x.Key is "道具" or "失去道具" or "解咒").Select(x => x.Target)
                .Concat(option.Conditions.Where(c => c.Key is "道具" or "無道具").Select(c => c.Value)))
                if (!terms.ContainsKey(("道具", item)))
                    throw new InvalidDataException($"{where}：道具「{item}」不在 glossary/道具.csv。");
            // 職-5：稱號要在 glossary/稱號.csv。
            foreach (var t in option.Success.Concat(option.Failure).Where(x => x.Key is "稱號" or "失去稱號").Select(x => x.Target)
                .Concat(option.Conditions.Where(c => c.Key is "稱號" or "無稱號").Select(c => c.Value)))
                if (!terms.ContainsKey(("稱號", t)))
                    throw new InvalidDataException($"{where}：稱號「{t}」不在 glossary/稱號.csv。");
            // 態-16：部屬要在 glossary/部屬.csv。
            foreach (var follower in option.Success.Concat(option.Failure).Where(x => x.Key is "部屬" or "失去部屬").Select(x => x.Target)
                .Concat(option.Conditions.Where(c => c.Key is "部屬" or "無部屬").Select(c => c.Value)))
                if (!terms.ContainsKey(("部屬", follower)))
                    throw new InvalidDataException($"{where}：部屬「{follower}」不在 glossary/部屬.csv。");
            // 戰-10：殘疾要在 glossary/殘疾.csv。
            foreach (var d in option.Success.Concat(option.Failure).Where(x => x.Key is "殘疾" or "治癒" && x.Target.Length > 0).Select(x => x.Target)
                .Concat(option.Conditions.Where(c => c.Key == "有殘疾").Select(c => c.Value)))
                if (!terms.ContainsKey(("殘疾", d)))
                    throw new InvalidDataException($"{where}：殘疾「{d}」不在 glossary/殘疾.csv。");
            foreach (var feat in option.Success.Concat(option.Failure).Where(x => x.Key == "專長").Select(x => x.Target)
                .Concat(option.Conditions.Where(c => c.Key is "專長" or "無專長").Select(c => c.Value)))
                if (!terms.ContainsKey(("專長", feat)))
                    throw new InvalidDataException($"{where}：專長「{feat}」不在 glossary/專長.csv。");
            // 生-12：特質要在 glossary/特質.csv。
            foreach (var trait in option.Conditions.Where(c => c.Key is "特質" or "無特質").Select(c => c.Value))
                if (!terms.ContainsKey(("特質", trait)))
                    throw new InvalidDataException($"{where}：特質「{trait}」不在 glossary/特質.csv。");
            // 賦-2：天賦的名字要是特質、專長或技能。
            foreach (var talent in option.Conditions.Where(c => c.Key == "天賦").SelectMany(c => c.Value.Split('|')))
                if (!Talents.Known(talent, terms))
                    throw new InvalidDataException($"{where}：天賦「{talent}」不是特質、專長，也不是技能。");
            return option;
        }
        var optionsByEvent = options.GroupBy(o => o["事件"]).ToDictionary(g => g.Key, g => g.Select(o =>
        {
            var where = $"event_options.csv 事件 {o["事件"]} 選項 {o["序號"]}";
            var check = o["檢定"].Length == 0 ? null : o["檢定"];
            if (check is not null && Rules.Skill(check) is null && Rules.ParseAbility(check) is null)
                throw new InvalidDataException($"{where}：檢定「{check}」不是技能也不是屬性。");
            var dc = o["難度"].Length == 0 ? 0 : Int(o["難度"], where);
            if (check is not null && dc is < 1 or > 30)
                throw new InvalidDataException($"{where}：難度須在 1～30。");
            var option = new LifeEventOption(Int(o["序號"], where), o["選項"], LifeCondition.ParseList(o["條件"], where), check, dc,
                LifeEffect.ParseList(o["成功效果"], where), o["成功文字"], LifeEffect.ParseList(o["失敗效果"], where), o["失敗文字"]);
            return Checked(option, where);
        }).OrderBy(x => x.No).ToArray());
        var targets = Csv.ReadTree("events", "event_targets.csv").ToDictionary(r => r["事件"], StringComparer.Ordinal);
        foreach (var id in targets.Keys.Where(id => events.All(e => e["編號"] != id)))
            throw new InvalidDataException($"event_targets.csv：事件「{id}」不存在。");
        // 行-2、行-3：每種對象都要能產生合法的行為選項。
        foreach (var being in Encounters.Beings.Keys)
            Encounters.Options(being, "", "", 1, $"beings.csv {being}");
        // 賦-3：天賦的行為與事件標籤。
        var talentActions = Csv.ReadEmbedded("talent_actions.csv").Select(r =>
        {
            var where = $"talent_actions.csv {r["行為"]}";
            if (!Talents.Tags.Contains(r["標籤"]))
                throw new InvalidDataException($"{where}：標籤「{r["標籤"]}」不是 {string.Join("、", Talents.Tags)}。");
            var names = r["天賦"].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (names.Length == 0 || names.FirstOrDefault(n => !Talents.Known(n, terms)) is { } bad && bad is not null)
                throw new InvalidDataException($"{where}：天賦要寫特質、專長或技能的名字。");
            var check = r["檢定"].Length == 0 ? null : r["檢定"];
            if (check is not null && Rules.Skill(check) is null && Rules.ParseAbility(check) is null)
                throw new InvalidDataException($"{where}：檢定「{check}」不是技能也不是屬性。");
            var action = new TalentAction(r["行為"], r["標籤"], names, r["選項"], check, r["難度"].Length == 0 ? 0 : Int(r["難度"], where),
                LifeEffect.ParseList(r["成功效果"], where), r["成功文字"], LifeEffect.ParseList(r["失敗效果"], where), r["失敗文字"]);
            Checked(new LifeEventOption(0, action.Text, Array.Empty<LifeCondition>(), check, action.Dc, action.Success, action.SuccessText, action.Failure, action.FailureText), where);
            return action;
        }).ToArray();
        IReadOnlyList<Dictionary<string, string>> tagRows;
        try
        {
            tagRows = Csv.ReadTree("events", "event_tags.csv");
        }
        catch (InvalidOperationException)
        {
            tagRows = Array.Empty<Dictionary<string, string>>(); // 還沒有任何標籤
        }
        var tagsByEvent = new Dictionary<string, List<(string, string)>>(StringComparer.Ordinal);
        foreach (var r in tagRows)
        {
            if (!Talents.Tags.Contains(r["標籤"]))
                throw new InvalidDataException($"event_tags.csv {r["事件"]}：標籤「{r["標籤"]}」不是 {string.Join("、", Talents.Tags)}。");
            if (events.All(e => e["編號"] != r["事件"]))
                throw new InvalidDataException($"event_tags.csv：事件「{r["事件"]}」不存在。");
            (tagsByEvent.TryGetValue(r["事件"], out var l) ? l : tagsByEvent[r["事件"]] = new List<(string, string)>()).Add((r["標籤"], r["對象"]));
        }
        var list = new List<LifeEvent>();
        foreach (var e in ExpandMonsterPools(events))
        {
            var id = e["編號"];
            var where = $"events.csv 事件 {id}";
            if (!Stages.Contains(e["階段"]))
                throw new InvalidDataException($"{where}：階段「{e["階段"]}」不是 {string.Join("、", Stages)}。");
            var focus = e["重心"].Length == 0 ? null : e["重心"];
            if (focus is not null && !focusNames.Contains(focus))
                throw new InvalidDataException($"{where}：人生重心「{focus}」不在 focus.csv。");
            var opts = optionsByEvent.GetValueOrDefault(id) ?? Array.Empty<LifeEventOption>();
            // 行-1：遭遇事件（有對象）自動列出通用行為，接在手寫選項後面。
            if (e.GetValueOrDefault("對象", "") is { Length: > 0 } being)
                opts = opts.Concat(Encounters.Options(being, e.GetValueOrDefault("得到", ""), e.GetValueOrDefault("失去", ""),
                    opts.Length == 0 ? 1 : opts.Max(o => o.No) + 1, where).Select(o => Checked(o, where))).ToArray();
            // 行-7：劇情事件掛上對象（event_targets.csv），手寫選項之外也能用通用行為；已有的出路不重複列「離開」。
            else if (targets.TryGetValue(id, out var t))
            {
                // 鬥-2：比試方式只改掛上的戰鬥選項。
                var match = t.GetValueOrDefault("比試", "");
                if (match.Length > 0 && !Arena.Matches.Contains(match))
                    throw new InvalidDataException($"event_targets.csv {id}：比試「{match}」要是 {string.Join("、", Arena.Matches)} 或空白。");
                opts = opts.Concat(Encounters.Options(t["對象"], t["得到"], t["失去"], opts.Max(o => o.No) + 1, $"event_targets.csv {id}",
                    t["不用"].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Append("離開").ToArray())
                    .Select(o => o.Foe is null ? o : o with { Match = match })
                    .Select(o => Checked(o, where))).ToArray();
            }
            if (!opts.Any(o => o.Conditions.Count == 0))
                throw new InvalidDataException($"{where}：至少要有一個沒有條件的選項。");
            CheckTerms(e["內容"], where);
            foreach (var w in LifeCondition.ParseList(e["條件"], where).Where(c => c.Key == "世界"))
                if (!LifeSession.WorldFlags.Contains(w.Value))
                    throw new InvalidDataException($"{where}：世界記號「{w.Value}」不存在，可用的有：{string.Join("、", LifeSession.WorldFlags)}。");
            // 態-14：{爵:鍵} 必須在 rank_text.csv 裡。
            var texts = new[] { e["內容"] }.Concat(opts.SelectMany(o => new[] { o.Text, o.SuccessText, o.FailureText }));
            if (texts.SelectMany(RankText.KeysIn).FirstOrDefault(k => !RankText.Keys.Contains(k)) is { } missingKey)
                throw new InvalidDataException($"{where}：文字用了「{{爵:{missingKey}}}」，但 rank_text.csv 沒有這個鍵。");
            // 族-12：{族:鍵} 必須在 race_text.csv 裡。
            if (texts.SelectMany(RaceText.KeysIn).FirstOrDefault(k => !RaceText.Keys.Contains(k)) is { } missingRaceKey)
                throw new InvalidDataException($"{where}：文字用了「{{族:{missingRaceKey}}}」，但 race_text.csv 沒有這個鍵。");
            // 賦-3：標籤——event_tags.csv 寫的，加上遭遇對象自動帶的（野獸＝動物，其他怪物＝怪物）。
            var tags = (tagsByEvent.GetValueOrDefault(id) ?? new List<(string, string)>()).ToList();
            var tagObject = e.GetValueOrDefault("對象", "") is { Length: > 0 } tb ? tb : targets.TryGetValue(id, out var tt) ? tt["對象"] : "";
            if (tagObject.Length > 0 && Encounters.Beings.TryGetValue(tagObject, out var who))
                foreach (var auto in Talents.TagsOf(who).Where(a => tags.All(x => x.Item1 != a)))
                    tags.Add((auto, tagObject));
            list.Add(new LifeEvent(id, e["階段"], focus, Int(e["權重"], where), e["只發生一次"] == "是",
                LifeCondition.ParseList(e["條件"], where), e["標題"], e["內容"], opts) { Tags = tags, Themes = TraitKinds.ThemesOf(e["標題"], e["內容"]) });
        }
        if (list.Select(x => x.Id).Distinct().Count() != list.Count)
            throw new InvalidDataException("events.csv 有重複的事件編號。");
        var orphan = optionsByEvent.Keys.Except(list.Select(x => x.Id)).FirstOrDefault();
        if (orphan is not null)
            throw new InvalidDataException($"event_options.csv 的事件 {orphan} 不在 events.csv。");
        var catalog = new LifeCatalog(list, focusList, terms) { TalentActions = talentActions };
        TraitKinds.Validate(catalog); // 賦-7
        return catalog;
    }

    /// <summary>怪-12、時-24：展開或版本的事件，標籤跟著原編號。</summary>

    private static int Int(string text, string where)
        => int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v)
            ? v
            : throw new InvalidDataException($"{where}：「{text}」不是整數。");
}
