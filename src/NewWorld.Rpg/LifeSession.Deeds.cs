using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 業-4～業-9：偉業、生平統計、名聲影響行為與惡名震懾、寫進史書。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】業-4：名揚天下、惡名昭彰的門檻；開創家族的子女數；壽終正寢的人類年齡。
    /// 2026-12-14 平衡（時-21 有平靜的時候之後，一生約 160 個選擇；凍結試玩 1700 生）：善名中位 47、前 20% 71；惡名前 20% 48；子女前 20% 2。</summary>
    public const int TempFamousDeed = 65, TempInfamousDeed = 45, TempFamilyChildren = 2, TempGoodEndAge = 75;

    /// <summary>【TEMP】業-10：多子多孫、長命百歲、富可敵國、白手起家、殺人如麻、魔物剋星、百戰之身、地城征服者、浪跡天涯、一代宗師、博學多聞、馴獸大師、傷痕累累的門檻。</summary>
    /// 2026-12-13 平衡（凍結試玩、世界記號照實測頻率 1500 生的分布）：精通中位 7／前 5% 10／前 1% 12；遷居前 5% 8／前 1% 11；最多金幣前 1% 4199；
    /// 之前（一律 40‰）：精通中位 6／前 5% 10；熟練中位 10／前 5% 14；遷居前 5% 12；交手前 5% 29；
    /// 斬殺魔物最多 6；馴服最多 1；最多金幣前 1% 3451、前 5% 2172；殘疾前 1% 2；施法前 20% 10、前 5% 14。
    /// 2026-12-14 平衡（一生約 160 個選擇）：精通前 5% 5；熟練前 5% 10；遷居前 5% 3；交手前 5% 14；殺人前 5% 7；最多金幣前 20% 518、前 1% 2950；子女前 1% 4；施法前 5% 8。
    public const int TempManyChildren = 5, TempCentenarian = 90, TempRichGold = 3000, TempSelfMadeGold = 600, TempManyKills = 7,
        TempMonsterBane = 4, TempManyFights = 14, TempDungeonMaster = 3, TempWanderer = 4, TempGrandMaster = 6, TempPolymath = 11,
        TempBeastMaster = 1, TempScarred = 2, TempArchmageSpells = 8;

    /// <summary>【TEMP】業-10、承-11：後宮之主——曾有幾位伴侶（後宮與配偶），和幾位不同的伴侶生下孩子。
    /// 2026-12-15 試玩（會動的世界 340 生，有後宮之心的 23%）：伴侶前 5% 5、前 1% 7；生了孩子的伴侶前 1% 3（〈好消息〉權重 25 時；之後提高到 40）。</summary>
    public const int TempHaremPartners = 5, TempHaremParents = 3;

    /// <summary>業-10：馴服來的部屬（monsters.csv「馴服」欄）。</summary>
    private static readonly Lazy<IReadOnlySet<string>> TamedFollowers = new(() => Encounters.Beings.Values.Where(b => b.Tame.Length > 0).Select(b => b.Tame).ToHashSet(StringComparer.Ordinal));

    /// <summary>【TEMP】業-6：名聲換檢定加值（判-4 d20）——善名、惡名每 40 點 +1（最多 +3）；惡名每 50 點讓好言相勸 -1（最多 -2）。試玩：死時善名中位 79、前兩成 126 以上。</summary>
    public const int TempFameDivisor = 40, TempFameMax = 3, TempInfamyDivisor = 50, TempInfamyMax = 2;

    /// <summary>【TEMP】業-7：惡名每 2 點，敵意的人找上門的遭遇有 1% 不會發生；最多幾 %。</summary>
    public const int TempDeterInfamyPerPercent = 2, TempDeterMax = 60;

    private sealed record Deed(string Name, bool Chronicle, string Phrase, Func<LifeSession, bool> Done);

    /// <summary>業-4：偉業清單（依序檢查；Chronicle＝業-9 當下寫進史書）。</summary>
    private static readonly Deed[] Deeds =
    {
        new("屠戮古龍", true, "殺死了一頭古龍", s => s.Character.Counters.GetValueOrDefault("屠龍:古龍") > 0),
        new("屠龍", true, "屠龍", s => s.Character.Counters.GetValueOrDefault("屠龍") > 0 || s.Character.Feats.Contains("屠龍者")),
        new("降服飛龍", false, "", s => s.Character.Followers.Any(f => f.Contains("飛龍坐騎", StringComparison.Ordinal))),
        new("開國之君", true, "開創了自己的國度", s => s.Character.Counters.GetValueOrDefault("建國") > 0),
        new("君臨一國", false, "", s => !s.FrozenWorld && s.Character.Alive && s.RealmTop is not null),
        new("打倒魔王", true, "打倒了魔王", s => s.Character.Flags.Contains("打敗魔王")),
        new("攻破地城", false, "", s => s.Character.Counters.GetValueOrDefault("地城通關") > 0),
        new("開拓新城", false, "", s => s.Character.Counters.GetValueOrDefault("建城") > 0),
        new("傳奇之器", true, "得到了傳奇之器", s => s.Character.Items.Any(i => s._catalog.Glossary.TryGetValue(("道具", i), out var g) && g.Rarity is "傳說" or "神器")),
        new("大法師", false, "", s => s.Character.Expertise.Contains("奧秘") && s.Character.Counters.GetValueOrDefault("奧術") >= TempArchmageSpells),
        new("聖者", false, "", s => s.Character.Feats.Contains("聖者") || s.Character.Feats.Contains("大祭司")),
        new("化身為龍", true, "浴火化身為龍", s => s.Character.Feats.Contains("龍身")),
        new("成為真神", true, "登上神座，成為真神", s => s.Character.Feats.Contains("真神")),
        new("超凡入聖", false, "", s => s.Character.GearMax("超凡", s._catalog) >= 2),
        new("開創家族", false, "", s => s.Character.Children.Count >= TempFamilyChildren),
        new("名揚天下", false, "", s => s.Character.GoodFame >= TempFamousDeed),
        new("惡名昭彰", false, "", s => s.Character.BadFame >= TempInfamousDeed),
        new("壽終正寢", false, "", s => !s.Character.Alive && s.Character.CauseOfDeath == "年老" && s.HumanAge >= TempGoodEndAge),
        // 業-10（使用者 2026-12-12：再增加一點偉業）
        new("長命百歲", false, "", s => s.HumanAge >= TempCentenarian),
        new("多子多孫", false, "", s => s.Character.Children.Count >= TempManyChildren),
        new("富可敵國", true, "富可敵國", s => s.Character.Counters.GetValueOrDefault("最多金幣") >= TempRichGold),
        new("白手起家", false, "", s => s.Character.Birth.Status is BirthStatus.Slave or BirthStatus.Vagrant or BirthStatus.Peasant
            && (SocialRank.Peerage.Contains(s.Character.Rank) || s.Character.Rank is "騎士" or "王族" || s.Character.Counters.GetValueOrDefault("最多金幣") >= TempSelfMadeGold)),
        new("位極人臣", false, "", s => s.Character.Rank is "公爵" or "侯爵" && SocialRank.AtBirth(s.Character.Birth) is not ("公爵" or "侯爵")), // 2026-12-13：生來就是的不算
        new("征服者", true, "率軍攻下了敵國的城池", s => s.Character.Counters.GetValueOrDefault("戰勝") > 0),
        new("殺人如麻", false, "", s => s.Character.Counters.GetValueOrDefault("殺人") >= TempManyKills),
        new("魔物剋星", false, "", s => s.Character.Counters.GetValueOrDefault("斬殺魔物") >= TempMonsterBane),
        new("百戰之身", false, "", s => s.Character.Counters.GetValueOrDefault("交手") >= TempManyFights),
        new("九死一生", false, "", s => s.Character.Counters.GetValueOrDefault("死裡逃生") > 0),
        new("地城征服者", false, "", s => s.Character.Counters.GetValueOrDefault("地城通關") >= TempDungeonMaster),
        new("重獲新生", false, "", s => s.Character.Counters.GetValueOrDefault("治癒") > 0),
        new("傷痕累累", false, "", s => s.Character.Disabilities.Count >= TempScarred),
        new("馴獸大師", false, "", s => s.Character.Followers.Count(TamedFollowers.Value.Contains) >= TempBeastMaster),
        new("龍之友", false, "", s => s.Character.Flags.Contains("龍的朋友")),
        new("龍之祭司", false, "", s => s.Character.Titles.Contains("龍之祭司")),
        new("一代宗師", false, "", s => s.Character.Expertise.Count >= TempGrandMaster),
        new("博學多聞", false, "", s => s.Character.Proficiencies.Count >= TempPolymath),
        new("浪跡天涯", false, "", s => s.Character.Counters.GetValueOrDefault("遷居") >= TempWanderer),
        new("血族始祖", false, "", s => s.Character.Bloodline == "吸血鬼始祖"), // 血-1
        new("狼王", false, "", s => s.Character.Bloodline == "狼王"),
        new("血族獵人", false, "", s => s.Character.Counters.GetValueOrDefault("獵殺血族") >= Bloodlines.TempHunter), // 血-7
        new("神醫", true, "成了救人無數的神醫", s => s.Character.Titles.Contains("神醫")), // 疫-6（使用者 2026-12-17：偉人成就）
        new("劫後餘生", false, "", s => s.Character.Counters.GetValueOrDefault("撐過瘟疫") > 0), // 疫-6
        new("大團長", false, "", s => s.Character.Flags.Contains(Knights.MasterFlag)), // 團-5
        new("聖戰發起者", true, "以信仰之名發起了聖戰", s => s.Character.Counters.GetValueOrDefault("發起聖戰") > 0), // 團-5：寫回世界時史書也記下宣戰
        new("教宗", true, "登上了教宗之位", s => s.Character.Titles.Contains("教宗")), // 團-5
        new("商會會長", false, "", s => s.Character.Flags.Contains(Trade.MasterFlag)), // 商-8
        new("王室債主", false, "", s => s.Character.Counters.GetValueOrDefault("王室還款") > 0),
        new("商路開拓者", false, "", s => s.Character.Counters.GetValueOrDefault("分號") >= Trade.TempBranches),
        new("商業之王", true, "成了富可敵國的商業之王", s => s.Character.Titles.Contains("商業之王")),
        new("幕後之手", false, "", s => s.Character.Counters.GetValueOrDefault("扶植傀儡") > 0), // 謀-5
        new("毒師", false, "", s => s.Character.Counters.GetValueOrDefault("毒殺") >= Court.TempPoisoner),
        new("識破陰謀", false, "", s => s.Character.Counters.GetValueOrDefault("揪出主使") > 0),
        new("一代名匠", false, "", s => s.CraftLevel >= Craft.Ranks.Count - 1), // 匠-6
        new("傳說之作", false, "", s => s.Character.Counters.GetValueOrDefault("傳說之作") > 0),
        new("神匠", true, "成了打出神器的神匠", s => s.Character.Titles.Contains(Craft.Divine)),
        new("海盜王", true, "成了七海的海盜王", s => s.Character.Titles.Contains("海盜王")), // 海-4
        new("私掠船長", false, "", s => s.Character.Counters.GetValueOrDefault("私掠") >= Seafaring.TempPrivateer), // 海-6
        new("海怪剋星", false, "", s => s.Character.Counters.GetValueOrDefault("討伐海怪") > 0), // 海-7：寫回世界時史書已經記下
        new("尋得寶藏", false, "", s => s.Character.Counters.GetValueOrDefault("寶藏") > 0), // 海-7
        new("競技場之王", false, "", s => s.Character.Titles.Contains("競技場之王")), // 鬥-3
        new("以劍贖身", false, "", s => s.Character.Flags.Contains("以劍贖身")), // 鬥-4
        new("比武冠軍", false, "", s => s.Character.Flags.Contains("比武冠軍") && s.Character.Counters.GetValueOrDefault("比武勝場") > 0), // 鬥-7：一次檢定的小比武不算
        new("面具騎士", false, "", s => s.Character.Flags.Contains("面具騎士")), // 鬥-6
        new("夜之王", false, "", s => s.Character.Flags.Contains("盜賊首領")), // 會-3
        new("弒君者", false, "", s => s.Character.Counters.GetValueOrDefault("弒君") > 0), // 會-4：寫回世界時史書已經記下「遇刺身亡」
        new("邪教教主", false, "", s => s.Character.CultWritten.Length > 0), // 教-4：寫回世界時史書已經記下
        new("邪教剋星", false, "", s => s.Character.Counters.GetValueOrDefault("剿滅邪教") >= Cults.TempHunter), // 教-6
        new("後宮之主", false, "", s => s.Character.People.Count(p => p.Intimate) >= TempHaremPartners
            && s.Character.Children.Select(k => k.OtherParent).Where(n => n.Length > 0).Distinct().Count() >= TempHaremParents), // 承-11
    };

    /// <summary>業-4：全部偉業的名字（介面、試玩用）。</summary>
    public static IReadOnlyList<string> DeedNames { get; } = Deeds.Select(d => d.Name).ToArray();

    /// <summary>業-4、業-9：檢查新達成的偉業——顯示、寫進傳記；重大的寫回歷史引擎。</summary>
    private void CheckDeeds(List<string>? result)
    {
        CheckCult(result); // 教-4：先看邪教有沒有成了大教派
        var c = Character;
        foreach (var deed in Deeds)
        {
            if (c.Deeds.Contains(deed.Name) || !deed.Done(this))
                continue;
            c.Deeds.Add(deed.Name);
            result?.Add($"【偉業】{deed.Name}");
            c.Biography.Add($"{Age} 歲：達成偉業「{deed.Name}」。");
            if (deed.Chronicle && !FrozenWorld && Places.Living(World, Here))
                World.IssueDecree(DemoDecreeKind.Legend, Here, $"{c.Name}{deed.Phrase}", c.Name, c.Sex);
        }
    }

    /// <summary>業-9：死後，有偉業的人另記一篇生平。</summary>
    private void WriteLegend()
    {
        var c = Character;
        if (c.Deeds.Count == 0 || FrozenWorld)
            return;
        var at = Places.Living(World, Here) ? Here : World.Sites.Settlements.Where(s => !s.IsRuin).Select(s => s.Id).DefaultIfEmpty(Here).First();
        World.IssueDecree(DemoDecreeKind.Legend, at, $"{c.Name}（{c.Birth.Race}）{c.CauseOfDeath ?? "辭世"}，享年 {Age} 歲。一生的偉業：{string.Join("、", c.Deeds)}", c.Name, c.Sex);
    }

    /// <summary>業-5：加一筆統計。</summary>
    private void Tally(string key, int amount = 1) => Character.Counters[key] = checked(Character.Counters.GetValueOrDefault(key) + amount);

    /// <summary>業-6：名聲對某個通用行為的成功率加成（正＝更容易）。</summary>
    public int FameBonus(string? action)
    {
        var c = Character;
        int Fame(int fame) => Math.Min(TempFameMax, Math.Max(0, fame) / TempFameDivisor);
        return action switch
        {
            "說服" or "利益交換" or "魅惑" => Fame(c.GoodFame) - Math.Min(TempInfamyMax, Math.Max(0, c.BadFame) / TempInfamyDivisor),
            "求饒" => Fame(c.GoodFame),
            "恐嚇" or "威脅" or "命令" => Fame(c.BadFame),
            _ => 0,
        };
    }

    /// <summary>行-4、業-6：選項的成功率修正（違背本性扣、名聲加減）。</summary>
    private int Bias(LifeEventOption option) => Temperament.Penalty(Character, option.Against) - FameBonus(option.Action)
        - (option.Foe is null && Helper(option.Check) is not null ? TempCompanionHelp : 0); // 人-8b：旅伴幫忙

    /// <summary>業-7：惡名震懾——敵意的人（不含怪物）找上門的遭遇，有一定機率不會發生。</summary>
    private bool Deterred(LifeEvent e)
    {
        var infamy = Character.BadFame;
        if (infamy <= 0 || !e.Options.Any(o => o.Foe is { Hostile: true, Kind.Length: 0 }))
            return false;
        return Next(100) < Math.Min(TempDeterMax, infamy / TempDeterInfamyPerPercent);
    }

    /// <summary>【TEMP】承-24：結算畫面「身邊的人」最多幾行。</summary>
    internal const int TempEpilogueLines = 8;

    /// <summary>承-24：結算畫面的「身邊的人」——這一生最重要的人後來怎麼了。</summary>
    private IEnumerable<string> PeopleEpilogue()
    {
        var companions = new[] { "莉恩", "霍爾特", "妮薇", "卡絲" };
        int Order(Person p) => p.Kin == "配偶" ? 0 : companions.Contains(p.Name) ? 1 : p.Relation switch
        {
            "摯友" => 2, "戀人" => 3, "後宮" => 4, "宿敵" => 5, "對手" => 6, "恩人" => 7, "學生" => 8, _ => 9,
        };
        var people = Character.People.Where(p => p.EngineId == 0 && Order(p) < 9).OrderBy(Order).ThenBy(p => p.BirthWorldDay)
            .Take(TempEpilogueLines).ToList();
        if (people.Count == 0)
            yield break;
        yield return "";
        yield return "── 身邊的人 ──";
        foreach (var p in people)
        {
            var who = p.Kin == "配偶" ? "配偶" : companions.Contains(p.Name) ? "旅伴" : p.Relation;
            var fate = !p.Alive ? $"比你先走了（{p.Death}）。"
                : companions.Contains(p.Name) ? CompanionEnding(p.Name, Character.Flags.Contains(p.Name + "同行"))
                : p.Kin == "配偶" ? "為你守了靈。"
                : p.Relation switch
                {
                    "摯友" => "在你的墓前喝了一杯。",
                    "戀人" => "在你的葬禮上哭了很久。",
                    "宿敵" => "聽說你死了，沉默了很久。",
                    "對手" => "說，這世上少了一個值得一比的人。",
                    "恩人" => "還記得當年幫過你的事。",
                    "後宮" => "在你的葬禮上站在最後一排，一直沒有走。",
                    "學生" => "把你教的本事傳了下去。",
                    _ => "還活著。",
                };
            yield return $"{LifeText.Mark("人物", p.Name)}（{who}）：{fate}";
        }
    }

    /// <summary>【TEMP】承-24a：旅伴好感到幾以上，結局多一句（參考柏德之門 3 同伴的結局看好感）。</summary>
    public const int TempEpilogueFondness = 6;

    internal string CompanionEndingForTest(string name, bool withYou) => CompanionEnding(name, withYou);

    /// <summary>承-24a（2026-12-30）：四位旅伴的結局（人-8g 卡絲）——還跟著你、各走各的路，好感夠高的再多一句他們後來怎麼記得你。</summary>
    private string CompanionEnding(string name, bool withYou)
    {
        var counter = name switch { "莉恩" => "旅伴好感", "霍爾特" => "霍爾特好感", "卡絲" => "卡絲好感", _ => "妮薇好感" };
        var fond = Character.Counters.GetValueOrDefault(counter) >= TempEpilogueFondness;
        var head = withYou ? "一直陪你走到了最後。" : "後來各走各的路。";
        if (!fond)
            return head;
        return head + (name, withYou) switch
        {
            ("莉恩", true) => "她把你的故事寫成一首歌，在南方的港口唱了很多年。",
            ("莉恩", false) => "聽說她每到一個地方，都會唱一首關於你的歌。",
            ("霍爾特", true) => "他在你的墓前插了一把刀，說這是傭兵送老戰友的規矩。",
            ("霍爾特", false) => "聽說他在北方開了一間小酒館，誰提起你，那一桌的酒就不收錢。",
            ("卡絲", true) => "她在你的墓碑下埋了一枚偷來的金幣，說你在那邊用得到。",
            ("卡絲", false) => "聽說她在港口收留了一群小扒手，教他們第一條規矩：不偷窮人。",
            (_, true) => "她在你的墓前點了一朵不會熄的藍色火焰。",
            _ => "聽說她在一座沒人知道的塔裡，教孩子們點起第一朵火。",
        };
    }

    /// <summary>承-29（2027-01-02）：結算畫面的「你留下的」——家鄉、領地、邪教、通緝令，沒有就不寫。</summary>
    private IEnumerable<string> LegacyLines()
    {
        var c = Character;
        var lines = new List<string>();
        var home = c.Birth.SettlementId;
        if (home != 0 && World.Sites.Settlements.Any(s => s.Id == home) && !Places.Living(World, home))
            lines.Add($"你出生的{Places.NameOf(World, home)}已經成了一片廢墟，只剩老人還記得那裡的名字。");
        var ruled = (_ruledAtDeath.Count > 0 ? _ruledAtDeath : RuledSettlements).Where(id => Places.Living(World, id)).ToList();
        if (ruled.Count > 0)
            lines.Add($"你到死都還是{string.Join("、", ruled.Take(3).Select(id => Places.NameOf(World, id)))}的主人。{(LawHeir is { } heir ? $"{LifeText.Mark("人物", heir.Name)}會接下你的位子。" : "")}");
        if (c.Cult is { Role: "教主" } cult)
        {
            var god = LifeText.Mark("邪神", cult.God.God);
            var followers = c.Counters.GetValueOrDefault("信徒");
            lines.Add($"你帶領的「{cult.Name}」{(followers > 0 ? $"還有 {followers} 個信徒" : "只剩你一個人")}。" + (cult.Real ? $"你到死都不知道，{god}一直在聽。" : $"他們等了很多年，{god}始終沒有回應。"));
        }
        var wanted = c.Wanted.Where(w => Places.RulerOf(World, w.Realm) == w.Ruler).Select(w => w.Realm).Distinct().Where(id => World.Sites.Settlements.Any(s => s.Id == id)).Take(2).Select(id => Places.NameOf(World, id)).ToList();
        if (wanted.Count > 0)
            lines.Add($"你死的時候，{string.Join("、", wanted)}還貼著通緝你的告示。");
        if (lines.Count == 0)
            yield break;
        yield return "";
        yield return "── 你留下的 ──";
        foreach (var line in lines)
            yield return line;
    }

    internal IEnumerable<string> LegacyLinesForTest() => LegacyLines();

    /// <summary>業-4、業-5：結算畫面的偉業與生平統計。</summary>
    private IEnumerable<string> DeedLines()
    {
        var c = Character;
        int N(string key) => c.Counters.GetValueOrDefault(key);
        yield return "";
        yield return "── 偉業 ──";
        yield return c.Deeds.Count == 0 ? "（沒有）" : string.Join("、", c.Deeds);
        yield return "";
        yield return "── 生平統計 ──";
        yield return $"交手 {N("交手")} 場、打贏 {N("打贏")} 場；殺了 {N("殺人")} 個人、斬殺 {N("斬殺魔物")} 隻魔物、屠龍 {N("屠龍")} 次";
        yield return $"施展法術 {N("施法")} 次；遷居 {N("遷居")} 次";
        yield return $"一生賺了 {N("收入")} 金幣，最多時有 {N("最多金幣")} 金幣";
        yield return $"子女 {c.Children.Count} 人、部屬 {c.Followers.Count} 人、殘疾 {c.Disabilities.Count} 處";
    }
}
