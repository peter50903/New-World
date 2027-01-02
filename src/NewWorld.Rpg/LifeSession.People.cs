using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>New-World 人-1～人-8：具名人物與關係（參照 CK3）。</summary>
public sealed partial class LifeSession
{
    /// <summary>【TEMP】人-1：兄弟姊妹人數的權重（0～4 個）；手足和你相差幾歲以內。</summary>
    private static readonly int[] TempSiblingWeights = { 25, 30, 25, 15, 5 };

    public const int TempSiblingGapYears = 8;

    /// <summary>【TEMP】人-3、人-4、人-5：好感每段淡回去多少；共同記憶最多幾筆；每段死於世界大事、成婚、升遷、落魄的機率（千分比）。</summary>
    public const int TempOpinionFade = 2, TempMemories = 5, TempPeopleDisasterPermille = 10, TempPeopleMarryPermille = 20,
        TempPeopleRisePermille = 10, TempPeopleFallPermille = 3; // 2026-12-30：落魄 10→3‰（讀完整人生：兄弟姊妹一個個流落街頭）

    /// <summary>人-3：好感到多少，朋友變摯友、對手變宿敵；到多少，朋友疏遠、對手和解、戀人分手。</summary>
    public const int TempBondUp = 80, TempBondBreak = 0;

    /// <summary>【TEMP】人-3、人-17：對手的好感掉到多少才會升成宿敵。</summary>
    public const int TempNemesisBond = 80;

    /// <summary>【TEMP】人-10、人-11：打敗他留下傷疤的機率；死裡逃生的機率；過幾段回來（最少、最多）；饒他、羞辱他的好感變化。</summary>
    public const int TempScarOnWinPercent = 25, TempCheatDeathPercent = 40, TempReturnMinPeriods = 2, TempReturnMaxPeriods = 6,
        TempSpareOpinion = 30, TempShameOpinion = 20;

    /// <summary>【TEMP】人-13、人-14：效忠的人（好感 50 以下）、朋友與學生（好感不到 20）每段背叛的機率（千分比）；宿敵每段做一件事的機率與權重（壯大、壞你的事、害死你身邊的人）。</summary>
    public const int TempSwornBetrayPermille = 20, TempSwornLoyalOpinion = 50, TempFriendBetrayPermille = 5, TempFriendBetrayOpinion = 20,
        TempNemesisActPermille = 40, TempNemesisGrowWeight = 5, TempNemesisRuinWeight = 3, TempNemesisKillWeight = 1;

    // 人物用自己的亂數，不影響原本的事件、檢定（舊的試玩與測試結果不變）。
    private EntityLocalRandom? _peopleRandom;
    private ulong _peopleDraws;

    /// <summary>人-5：人物的日子過到哪一天（角色的 _days）。</summary>
    private int _peopleLastDay;

    private EntityLocalRandom PeopleRandom => _peopleRandom ??= EntityLocalRandom.Create(RngRegistry.Create(_seed),
        EntityId.From(checked((ulong)Math.Max(1, Character.Birth.SettlementId))), RngStreams.Character, $"{RngNamespace}#{_startNumber}#人物");

    private int PNext(int count) => (int)(PeopleRandom.GetUInt64(_peopleDraws++) % (ulong)count);

    /// <summary>人-5：童年時聽到的家裡的消息（下一個事件畫面最上面顯示）。</summary>
    private readonly List<string> _news = new();

    /// <summary>人-6：這個事件找上門的那個人（事件條件寫了 關係:X，或選項裡剛結識的人）。</summary>
    private Person? _bound;

    /// <summary>【TEMP】人-16、人-17：和人的戰鬥結束時，對手記住你的機率（你落敗或脫身、你打贏、你戰死）；活著的對手、宿敵到幾個就不再生出新的；打鬥生出的對手的好感。</summary>
    public const int TempGrudgeLostPercent = 6, TempGrudgeWonPercent = 2, TempGrudgeSlainPercent = 50, TempGrudgeMaxNemeses = 3, TempGrudgeOpinion = -60;

    /// <summary>人-15：正在套用選項的效果（這時死去＝死在找上門的那個人手裡）。</summary>
    private bool _resolving;

    /// <summary>人-1：活著、已經出生的人物。</summary>
    public IEnumerable<Person> LivingPeople => Character.People.Where(p => p.Alive && p.BornBy(WorldDay));

    /// <summary>人-1：新的名字，不和你、你認識的人與他們的配偶同名同姓（2026-12-27 遊玩反饋第 25 條：戀人和母親同名）。</summary>
    private string RandomName(DemoTempSex sex, string? family = null)
    {
        var given = RpgNames.Given(sex); // 人-1b
        var name = "";
        for (var attempt = 0; attempt < TempNameAttempts; attempt++)
        {
            name = $"{given[PNext(given.Count)]}·{family ?? RpgNames.Family[PNext(RpgNames.Family.Count)]}";
            if (!NameTaken(name) && !GivenTaken(name))
                break;
        }
        return name;
    }

    /// <summary>【TEMP】換名字最多試幾次。</summary>
    private const int TempNameAttempts = 12;

    private bool NameTaken(string name)
        => Character is { } c && (c.Name == name || c.People.Any(p => p.Name == name || p.Spouse == name));

    /// <summary>人-1a：名字（間隔號前）和你、你的子女、在世的家人與戀人、後宮撞名（2026-12-30：配偶和姊妹都叫希雅）。</summary>
    internal bool GivenTaken(string name)
    {
        if (Character is not { } c)
            return false;
        var given = GivenOf(name);
        return GivenOf(c.Name) == given
            || c.Children.Any(k => GivenOf(k.Name) == given)
            || c.People.Any(p => p.Alive && (p.Kin.Length > 0 || p.Relation is "戀人" or "後宮") && GivenOf(p.Name) == given);
    }

    private static string GivenOf(string name) => name.Split('·')[0];

    private DemoTempSex RandomSex() => PNext(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male;

    /// <summary>人-1：出生時的家人——父母、兄弟姊妹（弟妹之後才出生）。</summary>
    private void SetUpFamily()
    {
        _peopleLastDay = _days;
        var c = Character;
        foreach (var (parent, kin) in new[] { (c.Birth.Father, "父親"), (c.Birth.Mother, "母親") })
        {
            if (parent.Name.StartsWith('（'))
                continue;
            c.People.Add(new Person
            {
                Name = parent.Name, Sex = parent.Sex, Race = c.Birth.Race, Kin = kin, Opinion = 40 + PNext(41),
                BirthWorldDay = _birthWorldDay - parent.Age * DemoSettlementHistory.DaysPerYear,
                Rank = parent.Description is "已故" or "配偶" || NewLifeStarter.MarriedIn(parent) ? "" : parent.Description,
                Alive = parent.Description != "已故", Death = parent.Description == "已故" ? "早逝" : "",
                EngineId = parent.PersonId, EngineSettlement = parent.PersonId != 0 ? c.Birth.SettlementId : 0,
            });
        }
        var total = TempSiblingWeights.Sum();
        var roll = PNext(total);
        var count = 0;
        for (; count < TempSiblingWeights.Length - 1 && roll >= TempSiblingWeights[count]; count++)
            roll -= TempSiblingWeights[count];
        var family = DemoNames.FamilyOf(c.Name);
        for (var i = 0; i < count; i++)
        {
            var sex = RandomSex();
            var gap = Race.Years(1 + PNext(TempSiblingGapYears)) * DemoSettlementHistory.DaysPerYear;
            var name = RandomName(sex, family);
            for (var attempt = 0; attempt < 8 && (name == c.Name || c.People.Any(p => p.Name == name)); attempt++)
                name = RandomName(sex, family);
            c.People.Add(new Person
            {
                Name = name, Sex = sex, Race = c.Birth.Race, Kin = "手足", Opinion = 10 + PNext(41),
                BirthWorldDay = PNext(2) == 0 ? _birthWorldDay - gap : _birthWorldDay + gap, Rank = c.Rank,
            });
        }
    }

    /// <summary>人-1：接續的子女——上一位是父母之一，配偶是另一位，其他子女是手足。</summary>
    private void InheritFamily(LifeSession parent, ChildInfo child)
    {
        _peopleLastDay = _days;
        var p = parent.Character;
        var c = Character;
        c.People.Add(new Person
        {
            Name = p.Name, Sex = p.Sex, Race = p.Birth.Race, Kin = p.Sex == DemoTempSex.Male ? "父親" : "母親", Opinion = 60,
            BirthWorldDay = parent._birthWorldDay, Rank = p.Rank, Alive = false, Death = p.CauseOfDeath ?? "去世",
        });
        var otherParent = child.OtherParent.Length > 0 ? child.OtherParent : p.Spouse; // 承-12
        if (p.People.FirstOrDefault(x => (x.Intimate || x.Kin == "配偶") && x.Name == otherParent) is { } spouse)
            c.People.Add(new Person
            {
                Name = spouse.Name, Sex = spouse.Sex, Race = spouse.Race, Kin = spouse.Sex == DemoTempSex.Male ? "父親" : "母親", Opinion = 60,
                BirthWorldDay = spouse.BirthWorldDay, Rank = spouse.Rank, Alive = spouse.Alive, Death = spouse.Death,
            });
        foreach (var kid in p.Children.Where(k => k != child))
            c.People.Add(new Person
            {
                Name = kid.Name, Sex = kid.Sex, Race = p.Birth.Race, Kin = "手足", Opinion = 30,
                BirthWorldDay = kid.BirthWorldDay, Alive = kid.Alive, Death = kid.Alive ? "" : "夭折",
            });
        // 人-15、人-17：世代的仇——繼承上一代那一個宿敵（活著的，和死裡逃生還沒回來的）；殺了上一代的人也記上一筆
        // （上一代沒有宿敵，殺他的人就成了子女的宿敵；否則是對手）。
        var parentRole = p.Sex == DemoTempSex.Male ? "父親" : "母親";
        var foes = p.People.Where(x => (x.Alive || x.Hidden) && (x.Relation == "宿敵" || Relations.Hostile(x.Relation) && x.Bouts.LastOrDefault() == "弒"))
            .OrderBy(x => x.Relation == "宿敵" ? 0 : 1).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
        foreach (var foe in foes)
        {
            var slew = foe.Bouts.LastOrDefault() == "弒";
            var heir = new Person
            {
                Name = foe.Name, Sex = foe.Sex, Race = foe.Race, BirthWorldDay = foe.BirthWorldDay,
                Reason = slew ? (parentRole == "父親" ? "殺父之仇" : "殺母之仇") : $"{parentRole}的宿敵", Rank = foe.Rank,
                Alive = foe.Alive, Death = foe.Death, Spouse = foe.Spouse, EngineId = foe.EngineId, EngineSettlement = foe.EngineSettlement,
                Power = foe.Power, Strength = foe.Strength, Weakness = foe.Weakness, Hidden = foe.Hidden, ReturnDay = foe.ReturnDay,
            };
            heir.Relation = Enmity(heir, "宿敵", inherited: true); // 上一代傳下來的仇不受命中影響
            heir.Opinion = Relations.BaseOpinion(heir.Relation);
            heir.Scars.AddRange(foe.Scars);
            heir.Bouts.Add((slew ? "弒" : "仇") + (parentRole == "父親" ? "父" : "母"));
            heir.Memories.Add($"{Age} 歲：{(slew ? $"你的{parentRole}死在{Him(foe)}手裡" : $"{Him(foe)}是你{parentRole}的宿敵")}");
            c.People.Add(heir);
        }
    }

    /// <summary>人-5：人物也在過日子——變老、死去、成婚、升遷或落魄；好感慢慢淡回去（人-3）。</summary>
    private void LivePeople(List<string> result)
    {
        EndTroublePeriod(result); // 人-19：上一段的大事問過就過去了；沒問到的寫成近況
        // 童年一次跳好幾年：照經過了幾段，一段一段過。
        var steps = Math.Clamp((_days - _peopleLastDay) / PeriodLength, 0, 200);
        _peopleLastDay += steps * PeriodLength;
        for (var step = steps - 1; step >= 0; step--)
            LivePeopleOnce(WorldDay - step * PeriodLength, step == 0, result);
    }

    private void LivePeopleOnce(int day, bool now, List<string> result)
    {
        // 人-11：死裡逃生的人回來了。
        foreach (var p in Character.People.Where(x => x.Hidden && x.ReturnDay <= day).ToList())
            Return(p, result);
        foreach (var p in Character.People.Where(x => x.Alive && x.BornBy(day)).ToList())
        {
            if (!p.Alive)
                continue; // 這一段剛被宿敵害死
            if (p.EngineId != 0)
            {
                // 歷史引擎裡的真實人物：不在聚落的代表人物裡了＝去世或下落不明。
                if (!World.RepresentativesOf(p.EngineSettlement).Any(r => r.Id == p.EngineId))
                    PersonDies(p, "去世", result);
                continue;
            }
            var human = RaceProfile.Of(p.Race).HumanAge(p.AgeAt(day));
            if (human >= 50 && PNext(1_000_000) < (int)((human - 50) * (human - 50) / TempOldAgeDivisor * 1_000_000))
            {
                PersonDies(p, "壽終", result);
                continue;
            }
            if (human >= 16)
            {
                var disaster = !now ? null : _worldFlags.Contains("國度開戰") ? "死於戰亂" : _worldFlags.Contains("魔物來襲") ? "死於魔物之手"
                    : _worldFlags.Contains("天災") ? "死於天災" : _worldFlags.Contains("家鄉饑荒") ? "死於饑荒" : null;
                if (disaster is not null && PNext(1000) < TempPeopleDisasterPermille)
                {
                    PersonDies(p, disaster, result);
                    continue;
                }
                if (LivesWithYou(p))
                {
                    // 承-11：後宮裡的人不會另嫁、也不會自己升遷落魄（身分由事件決定）。
                    // 人-8：正跟著你走的旅伴（記號「名字同行」）也一樣，不會「你聽說她成婚了」。
                    // 人-5（2026-12-31 讀完整人生：伯爵夫人「聽說丈夫家道中落，如今睡在橋洞底下」）：和你同住的配偶，家就是你的家。
                }
                else if (p.Spouse.Length == 0 && p.Kin is not ("父親" or "母親" or "配偶") && p.Relation != "戀人" && PNext(1000) < TempPeopleMarryPermille) // 人-20：你的戀人不會另外成婚
                {
                    p.Spouse = RandomName(p.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male);
                    News(p, $"成婚了，對象是{LifeText.Mark("人物", p.Spouse)}", result);
                }
                else if (p.Rank.Length > 0 && p.Rank != "王族" && PNext(1000) < TempPeopleRisePermille && !HomeParent(p))
                {
                    // 人-5（2026-12-28）：平民要打仗時在戰場上立了功，才會受封騎士；近況寫出原因。
                    var noble = SocialRank.Peerage.Contains(p.Rank) || p.Rank == "騎士";
                    var risen = noble ? SocialRank.Promote(p.Rank, 1) : "騎士";
                    if (risen != p.Rank && (noble || _worldFlags.Contains("國度開戰") || _worldFlags.Contains("內戰")))
                    {
                        p.Rank = risen;
                        News(p, noble ? $"受封為{risen}" : $"在戰場上立了功，受封為{risen}", result);
                    }
                }
                else if (p.Rank.Length > 0 && p.Rank is not ("流民" or "奴隸" or "王族") && p.RankBeforeFall.Length == 0 && !ChildAtHome(p)
                         && PNext(1000) < TempPeopleFallPermille && !HomeParent(p)) // 人-5：王族不會無緣無故流落街頭；2026-12-30：一個人一生只落魄一次，還住在家裡的弟妹不會自己落魄
                {
                    p.RankBeforeFall = p.Rank;
                    p.Rank = "流民";
                    if (!(now && Trouble(p, "落魄"))) // 人-19：重要的人落魄，換成事件
                        News(p, "家道中落，流落街頭", result);
                    else
                        Character.Biography.Add($"{Age} 歲：{LifeText.Plain(WhoIs(p))}{p.Name}家道中落。");
                }
                else if (now)
                    RollTrouble(p, result); // 人-19
                MaybeBetray(p, result); // 人-13
                if (p.Relation == "宿敵")
                    NemesisActs(p, result); // 人-14
            }
            Fade(p, result);
        }
    }

    /// <summary>人-8：正跟著你一起走的旅伴（記號「名字同行」）。</summary>
    private bool Traveling(Person p) => Character.Flags.Contains(p.Name + "同行");

    /// <summary>【TEMP】人-8a：善惡變動多少以上旅伴才有反應；暗中惡行多少以上算出賣；同一位旅伴一年最多反應幾次；人-8b：旅伴幫忙的檢定加值。</summary>
    internal const int TempReactMorality = 3, TempReactSecretEvil = 5, TempReactPerYear = 2, TempCompanionHelp = 2, TempReactOrder = 2;

    /// <summary>人-8a、人-8b：四位旅伴（人-8g 卡絲）——同行記號、好感計數、拿手的檢定。</summary>
    private static readonly (string Name, string Counter, string[] Skills)[] Companions =
    {
        ("莉恩", "旅伴好感", new[] { "表演", "說服" }),
        ("霍爾特", "霍爾特好感", new[] { "威嚇", "運動", "求生" }),
        ("妮薇", "妮薇好感", new[] { "奧秘", "歷史" }),
        ("卡絲", "卡絲好感", new[] { "隱匿", "巧手", "欺瞞" }), // 人-8g
    };

    /// <summary>人-8b：這個檢定有沒有旅伴幫得上忙（正跟著你走、還活著、拿手；好幾位時取第一位）。事件寫的就是那位旅伴（勸她留下、她的私事）時，她不會幫你。</summary>
    private string? Helper(string? check)
        => check is null ? null : Companions.Where(c => c.Skills.Contains(check) && Character.Flags.Contains(c.Name + "同行") && Character.People.Any(p => p.Alive && p.Name == c.Name)
                && !(_current is { } e && (e.Text.Contains(c.Name, StringComparison.Ordinal) || e.Title.Contains(c.Name, StringComparison.Ordinal))))
            .Select(c => c.Name).FirstOrDefault() is { } name && !CompanionAway(_current) ? name : null;

    /// <summary>人-8b（2027-01-02）：旅伴不在場的地方不幫——你是角鬥士或奴隸、宮廷的事、寫給上流的權謀算計。</summary>
    private bool CompanionAway(LifeEvent? e)
        => Character.Flags.Contains("角鬥士") || Character.Rank == "奴隸"
            || e is not null && (e.Conditions.Any(c => c.Key == "宮廷" || c is { Key: "在位", Value: "是" })
                || UpperOnly(e) && (e.Focus == "權謀算計" || CourtWords.Any(w => e.Text.Contains(w, StringComparison.Ordinal))));

    /// <summary>人-8b（2027-01-02 讀完整人生：王女在宮裡上禮儀課，「莉恩在旁邊替你說了幾句好話」）：寫給上流、講宮裡的事，旅伴不在場。</summary>
    private static readonly string[] CourtWords = { "宮裡", "宮廷", "王宮", "宮中", "殿上" };

    internal bool CompanionAwayForTest(LifeEvent? e) => CompanionAway(e);

    /// <summary>
    /// 人-8b（2026-12-31 讀完整人生：一生裡 32 次「莉恩在一旁幫你。」）：旅伴怎麼幫你，照拿手的事換著寫；
    /// 用事件與日子挑一句（不動亂數）。
    /// </summary>
    private static readonly Dictionary<(string Name, string Check), string[]> HelpLines = new()
    {
        [("莉恩", "表演")] = new[] { "莉恩撥著琴替你起了個頭。", "莉恩在一旁替你打著拍子。", "莉恩朝你眨了眨眼，先替你暖了場。" },
        [("莉恩", "說服")] = new[] { "莉恩在旁邊替你說了幾句好話。", "莉恩笑著插了一句嘴，氣氛鬆了下來。", "莉恩輕輕碰了碰你的手肘，提醒你別說得太急。" },
        [("霍爾特", "威嚇")] = new[] { "霍爾特抱著手臂站在你身後，一句話也沒說。", "霍爾特往前站了一步，把缺了耳朵的那一邊轉向對方。", "霍爾特的手按在刀柄上，慢慢地摸著。" },
        [("霍爾特", "運動")] = new[] { "霍爾特在你身邊扶了一把。", "霍爾特和你一起使勁。", "霍爾特跟在你後面，一步也沒落下。" },
        [("霍爾特", "求生")] = new[] { "霍爾特在你耳邊低聲說了幾句，都是他當傭兵時學來的門道。", "霍爾特看了一眼，說他見過更糟的。", "霍爾特一路跟在你身邊，替你留意著四周。" },
        [("妮薇", "奧秘")] = new[] { "妮薇在你耳邊念了一段法師塔教的訣竅。", "妮薇湊過來看了一眼，小聲說了幾個你沒聽過的字。", "妮薇的指尖亮起一點藍光，跟著你一起念。" },
        [("卡絲", "隱匿")] = new[] { "卡絲在你耳邊說了一句：「貼著牆走，別看人的眼睛。」", "卡絲先你一步溜了過去，回頭朝你招手。", "卡絲拉了拉你的袖子，要你等那陣腳步聲過去。" },
        [("卡絲", "巧手")] = new[] { "卡絲湊過來看了一眼，把一根細鐵絲塞進你手裡。", "卡絲說，手指要比腦子先動。", "卡絲替你扶著，手穩得像石頭。" },
        [("卡絲", "欺瞞")] = new[] { "卡絲在旁邊替你圓了一句，說得比真的還真。", "卡絲朝你眨了眨眼，先替你把話頭接了過去。", "卡絲搶著嘆了一口氣，好像她也被騙過一樣。" },
        [("妮薇", "歷史")] = new[] { "妮薇小聲提醒你，書上是怎麼寫的。", "妮薇說，她在法師塔的藏書裡讀過這件事。", "妮薇掰著手指，替你把年代算了一遍。" },
    };

    private string HelpLine(string helper, string check, string eventId)
    {
        if (!HelpLines.TryGetValue((helper, check), out var lines))
            return $"{LifeText.Mark("人物", helper)}在一旁幫你。";
        var pick = lines[(int)((uint)(eventId.Sum(ch => (int)ch) + _days) % (uint)lines.Length)];
        return pick.Replace(helper, LifeText.Mark("人物", helper));
    }

    internal string HelpLineForTest(string helper, string check, string eventId) => HelpLine(helper, check, eventId);

    /// <summary>人-8a：每位旅伴今年反應過幾次（第幾歲）。</summary>
    private readonly Dictionary<string, (int Age, int Count)> _reacted = new(StringComparer.Ordinal);

    /// <summary>人-8b：重心選單的狀態列寫出正跟著你走的旅伴（沒有＝空字串）。</summary>
    private string TravelingWith()
    {
        var names = Companions.Where(c => Character.Flags.Contains(c.Name + "同行") && Character.People.Any(p => p.Alive && p.Name == c.Name))
            .Select(c => $"{c.Name}（{Fondness(Character.Counters.GetValueOrDefault(c.Counter))}）").ToList();
        return names.Count == 0 ? "" : $"｜同行：{string.Join("、", names)}";
    }

    /// <summary>人-8b（2027-01-02）：狀態列寫旅伴現在怎麼看你（柏德之門 3 看得到同伴的好感）。</summary>
    internal static string Fondness(int fondness) => fondness switch
    {
        <= 0 => "想走了",
        < 4 => "還在觀望",
        < 8 => "信任你",
        _ => "很在乎你",
    };

    internal string TravelingWithForTest() => TravelingWith();

    /// <summary>測試用：人-8b 這個檢定誰幫得上忙。</summary>
    internal string? HelperForTest(string check) => Helper(check);

    /// <summary>測試用：人-8a 照效果字串看旅伴的反應。</summary>
    internal List<string> CompanionsReactForTest(string effects)
    {
        var result = new List<string>();
        CompanionsReact(LifeEffect.ParseList(effects, "測試"), result);
        return result;
    }

    /// <summary>人-8a：旅伴看你在別的事件裡怎麼選（效果裡的善惡、勇敢、出賣、求知），好感跟著動。</summary>
    private void CompanionsReact(IReadOnlyList<LifeEffect> effects, List<string> result)
    {
        var morality = effects.Where(x => x.Key == "善惡").Sum(x => x.Amount);
        var courage = effects.Where(x => x.Key == "勇敢").Sum(x => x.Amount);
        var betrayal = effects.Any(x => x.Key == "標記" && x.Target is "告密者" or "叛徒")
            || effects.Where(x => x.Key == "暗中惡行").Sum(x => x.Amount) >= TempReactSecretEvil;
        var slaving = effects.Any(x => x.Key == "身分" && x.Target == "奴隸商人"); // 人-8a：當了奴隸商人
        var lawless = effects.Where(x => x.Key == "秩序").Sum(x => x.Amount) <= -TempReactOrder; // 人-8g
        var learning = effects.Any(x => x.Key == "熟練" && x.Target is "奧秘" or "歷史" || x.Key == "屬性" && x.Target == "智力" && x.Amount > 0);
        var milestone = Milestone(effects); // 人-8e
        foreach (var (name, counter, _) in Companions)
        {
            if (!Character.Flags.Contains(name + "同行") || effects.Any(x => x.Key == "計數" && x.Target == counter))
                continue;
            if (!Character.People.Any(p => p.Alive && p.Name == name))
                continue;
            if (milestone is not null && !effects.Any(x => x.Key == "配偶" && x.Target == name))
            {
                result.Add(MilestoneLine(name, milestone, Character.Counters.GetValueOrDefault(counter)));
                continue;
            }
            var (delta, line) = name switch
            {
                "莉恩" when slaving => (-3, "莉恩把琴收了起來，一整晚都沒有彈。"),
                "妮薇" when slaving => (-3, "妮薇看著你很久：「塔裡的人，也是這樣看我們的。」"),
                "莉恩" when morality <= -TempReactMorality => (-1, "莉恩看了你一眼，什麼也沒說。"),
                "莉恩" when morality >= TempReactMorality => (1, "莉恩對你點了點頭。"),
                "霍爾特" when betrayal => (-2, "霍爾特一整天沒跟你說話。"),
                "霍爾特" when courage > 0 => (1, "霍爾特哼了一聲，算是讚許。"),
                "妮薇" when morality <= -TempReactMorality => (-1, "妮薇別過頭去，指尖的火光暗了下來。"),
                "妮薇" when learning => (1, "妮薇湊過來看，眼睛都亮了。"),
                "妮薇" when morality >= TempReactMorality => (1, "妮薇對你笑了笑。"),
                "卡絲" when betrayal => (-2, "卡絲冷冷地說：「告密的人，我見多了。」"),
                "卡絲" when morality <= -TempReactMorality => (-1, "卡絲皺起了眉頭：「偷富不偷窮，你連這個都不懂？」"),
                "卡絲" when lawless => (1, "卡絲朝你眨了眨眼。"),
                _ => (0, ""),
            };
            if (delta == 0)
                continue;
            var seen = _reacted.GetValueOrDefault(name);
            if (seen.Age == Age && seen.Count >= TempReactPerYear)
                continue;
            _reacted[name] = (Age, seen.Age == Age ? seen.Count + 1 : 1);
            Character.Counters[counter] = Character.Counters.GetValueOrDefault(counter) + delta;
            result.Add($"{line}（{LifeText.Mark("人物", name)}的好感 {delta:+0;-0}）");
        }
    }

    /// <summary>人-8e（2026-12-31）：人生的大事——成婚、生子、受封、被通緝（沒有＝null）。</summary>
    private static string? Milestone(IReadOnlyList<LifeEffect> effects)
    {
        if (effects.Any(x => x.Key is "配偶" or "成婚" || x.Key == "標記" && x.Target == "已婚"))
            return "成婚";
        if (effects.Any(x => x.Key == "生子"))
            return "生子";
        if (effects.Any(x => x.Key == "晉爵" || x.Key == "身分" && SocialRank.Expand("上流").Contains(x.Target)))
            return "受封";
        if (effects.Any(x => x.Key == "通緝"))
            return "通緝";
        return null;
    }

    /// <summary>【TEMP】人-8e：好感到這裡，旅伴在你的婚禮上會有一點心事。</summary>
    internal const int TempMilestoneFondness = 8;

    /// <summary>人-8e：正跟著你走的旅伴對人生大事的反應（只是一句話，不動好感）。</summary>
    private static string MilestoneLine(string name, string milestone, int fondness) => (name, milestone) switch
    {
        ("莉恩", "成婚") => fondness >= TempMilestoneFondness ? "莉恩在婚禮上唱了一首歌，唱到一半停了一下，又接著唱完。" : "莉恩在你的婚禮上唱了一整晚的歌。",
        ("莉恩", "生子") => "莉恩替孩子寫了一首搖籃曲，每天晚上唱一遍。",
        ("莉恩", "受封") => "莉恩說，她要把這一段寫進歌裡：「從前從前，有個不怎麼起眼的人……」",
        ("莉恩", _) => "莉恩說，被通緝的人在歌裡都是好人。",
        ("霍爾特", "成婚") => "霍爾特送了你一把磨得發亮的小刀：「傭兵的規矩，成家的人要有一把好刀。」",
        ("霍爾特", "生子") => "霍爾特抱著孩子，笨手笨腳的，半天說不出一句話。",
        ("霍爾特", "受封") => "霍爾特拍拍你的肩：「別忘了你是怎麼走過來的。」",
        ("霍爾特", _) => "霍爾特把你的兜帽往下拉了拉：「從今天起，走小路。」",
        ("妮薇", "成婚") => fondness >= TempMilestoneFondness ? "妮薇在婚禮的燭台上點了一圈藍色的小火。散席時，她一個人站在火邊，很久才走。" : "妮薇在婚禮的燭台上點了一圈藍色的小火，整晚都沒有熄。",
        ("妮薇", "生子") => "妮薇在搖籃上方點了一朵不燙的藍色小火，孩子看得咯咯笑。",
        ("妮薇", "受封") => "妮薇說塔裡的老師最討厭貴族——她決定破例喜歡你一個。",
        ("妮薇", _) => "妮薇在你的斗篷上畫了一個看不見的記號：「這樣比較不容易被認出來。」",
        ("卡絲", "成婚") => fondness >= TempMilestoneFondness ? "卡絲吹了一聲口哨，說恭喜。喜宴散了以後，她一個人坐在屋頂上，很晚才下來。" : "卡絲吹了一聲口哨：「恭喜。喜宴上的銀湯匙，我替你們看著。」",
        ("卡絲", "生子") => "卡絲偷偷往襁褓裡塞了一枚銀幣：「見面禮，別問是哪來的。」",
        ("卡絲", "受封") => "卡絲笑得直不起腰：「大人，您的錢袋，我以後不碰了。」",
        _ => "卡絲替你把兜帽拉低了一點：「歡迎入行。」",
    };

    /// <summary>人-3：一般的好感慢慢淡回去；朋友、對手、戀人看好感升級或結束。</summary>
    private void Fade(Person p, List<string> result)
    {
        if (!Relations.Strong(p.Relation))
        {
            var target = Relations.BaseOpinion(p.Relation);
            if (p.Relation == "後宮" && p.Rank == "奴隸")
                target = Math.Min(p.Opinion, Harem.TempSlaveOpinion); // 承-15：怨恨不會自己消失，只會往下淡
            if (p.Kin.Length > 0)
                target = Math.Max(target, 30); // 家人的好感淡回 30
            p.Opinion += Math.Sign(target - p.Opinion) * Math.Min(TempOpinionFade, Math.Abs(target - p.Opinion));
        }
        Settle(p, result);
    }

    /// <summary>人-3：好感夠高，朋友變摯友；夠低，對手變宿敵；反過來就疏遠、和解、分手。</summary>
    private void Settle(Person p, List<string> result)
    {
        var (to, text) = p.Relation switch
        {
            "朋友" when p.Opinion >= TempBondUp => ("摯友", "成了你最好的朋友"),
            "對手" when p.Opinion <= -TempNemesisBond => ("宿敵", "成了你的宿敵"),
            "朋友" or "摯友" when p.Opinion <= TempBondBreak => ("", "和你疏遠了"),
            "對手" or "宿敵" when p.Opinion > TempBondBreak => ("", "和你化解了恩怨"),
            "戀人" when p.Opinion <= TempBondBreak => ("", "和你分手了"),
            _ => ("", ""),
        };
        if (text.Length == 0 || to == "宿敵" && Enmity(p, to) != "宿敵") // 人-17：位子有人了，對手不會升成宿敵
            return;
        p.Relation = to;
        Arm(p);
        Remember(p, $"{Age} 歲：{text}");
        News(p, text, result, always: true);
    }

    /// <summary>承-11、人-8、人-5：後宮裡的人、正跟著你走的旅伴、和你同住的配偶——不會自己另嫁、升遷、落魄。</summary>
    private bool LivesWithYou(Person p) => p.Relation == "後宮" || Traveling(p) || p.Kin == "配偶";

    internal bool LivesWithYouForTest(Person p) => LivesWithYou(p);

    /// <summary>15-1（2026-12-28）：你還沒成年時，父母和你同一個家——家裡的興衰就是你的出身，不另外升遷、落魄（「母親家道中落，流落街頭」不合理）。</summary>
    private bool HomeParent(Person p) => p.Kin is "父親" or "母親" && Age < AdultYears;

    /// <summary>承-26（2026-12-31）：你帶著家人一起逃難——父母與還住在家裡的弟妹也成了流民（之後不會再「為了田地、房子」分家產）。</summary>
    private void FamilyFalls()
    {
        var fell = false;
        foreach (var p in Character.People.Where(p => p.Alive && (p.Kin is "父親" or "母親" || ChildAtHome(p)) && p.Rank.Length > 0 && p.Rank is not ("流民" or "奴隸")).ToList())
        {
            if (p.RankBeforeFall.Length == 0)
                p.RankBeforeFall = p.Rank;
            p.Rank = "流民";
            fell = true;
        }
        if (fell)
            Character.Biography.Add($"{Age} 歲：家人也一起成了流民。");
    }

    internal void FamilyFallsForTest() => FamilyFalls();

    /// <summary>人-5（2026-12-30）：還沒成年、父母還在世的手足，和父母住在同一個家，不會自己家道中落。</summary>
    private bool ChildAtHome(Person p)
        => p.Kin == "手足" && RaceProfile.Of(p.Race).HumanAge(p.AgeAt(WorldDay)) < Harem.AdultHumanYears
            && Character.People.Any(x => x.Alive && x.Kin is "父親" or "母親");

    private void PersonDies(Person p, string cause, List<string> result, bool quiet = false)
    {
        p.Alive = false;
        p.Death = cause;
        Character.Flags.Remove(p.Name + "同行"); // 人-8：死了的旅伴不再跟著你
        if (!quiet && !Trouble(p, "過世")) // 人-19：重要的人過世，換成事件
            News(p, $"去世了（{cause}）", result, always: true);
        else if (!quiet)
            Character.Biography.Add($"{Age} 歲：{LifeText.Plain(WhoIs(p))}{p.Name}去世了（{cause}）。");
        // 承-9：配偶去世，可以再婚；承-14：還有其他配偶的話，年紀最長的成為正室。
        if (p.Kin == "配偶" && Character.Spouse == p.Name)
        {
            if (Character.People.Where(x => x.Alive && x.Kin == "配偶").OrderBy(x => x.BirthWorldDay).FirstOrDefault() is { } next)
            {
                Character.Spouse = next.Name;
                Character.Flags.Add("已婚");
            }
            else
                Character.Flags.Remove("已婚");
        }
    }

    /// <summary>
    /// 承-18：姦情敗露——那位另一半知道了。被你的特質（威嚇）、名聲、地位震懾就不敢聲張，只是恨你；否則成了你的對手。
    /// </summary>
    private void Cuckold(Person lover, List<string> result)
    {
        var c = Character;
        var spouse = c.People.FirstOrDefault(x => x.Name == lover.Spouse && x.Alive);
        if (spouse is null)
        {
            spouse = new Person
            {
                Name = lover.Spouse, Sex = lover.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male, Race = lover.Race, Rank = lover.Rank,
                BirthWorldDay = lover.BirthWorldDay + (PNext(11) - 5) * DemoSettlementHistory.DaysPerYear, Spouse = lover.Name,
            };
            c.People.Add(spouse);
        }
        int Fame(int fame) => Math.Max(0, fame);
        var target = c.Target("威嚇", _catalog) + Math.Min(TempFameMax, (Fame(c.GoodFame) + Fame(c.BadFame)) / TempFameDivisor)
            + Harem.TempCuckoldStandingStep * (SocialRank.Standing(c.Rank) - SocialRank.Standing(spouse.Rank));
        var who = $"{LifeText.Mark("人物", spouse.Name)}";
        if (DeterForTest ?? Roll(Rules.Chance(target, Harem.TempCuckoldDc)))
        {
            spouse.Opinion = Math.Min(spouse.Opinion, Harem.TempCuckoldOpinion);
            Remember(spouse, $"{Age} 歲：知道你和{lover.Name}的事，卻不敢聲張");
            result.Add($"{who}知道了你和{lover.Name}的事，卻被你震懾住了，不敢聲張。");
            return;
        }
        spouse.Relation = Enmity(spouse, "對手");
        spouse.Opinion = Relations.BaseOpinion(spouse.Relation);
        spouse.Reason = $"你和{lover.Name}的私情";
        Arm(spouse);
        Remember(spouse, $"{Age} 歲：知道了你和{lover.Name}的事");
        c.Biography.Add($"{Age} 歲：和{lover.Name}的私情敗露，{spouse.Name}從此與你為敵。");
        result.Add($"{who}知道了你和{lover.Name}的事，從此成了你的{Relations.Label(spouse.Relation)}。");
    }

    /// <summary>測試用：好感淡一段（人-3）。</summary>
    internal void FadeForTest(Person p) => Fade(p, new List<string>());

    /// <summary>承-18：測試可以指定震懾成不成。</summary>
    internal bool? DeterForTest { get; set; }

    /// <summary>【TEMP】介-32：幾歲起才會「聽說」家人與有關係的人的近況。</summary>
    public const int TempHearsayAge = 6;

    /// <summary>人-5：家人與有關係的人，重要的變化寫進故事紀錄與年表。</summary>
    private void News(Person p, string text, List<string> result, bool always = false)
    {
        if (!always && p.Kin.Length == 0 && p.Relation.Length == 0)
            return;
        var who = $"{WhoIs(p)}{LifeText.Mark("人物", p.Name)}";
        if (Age >= TempHearsayAge)
            result.Add($"你聽說{who}{text}。"); // 介-32：太小的孩子聽不懂這些，只寫進紀錄
        Character.Biography.Add($"{Age} 歲：{LifeText.Plain(who)}{text}。");
    }

    /// <summary>人物是你的誰（家人優先）。</summary>
    private string WhoIs(Person p)
    {
        if (p.Kin == "手足")
            return p.BirthWorldDay < _birthWorldDay ? (p.Sex == DemoTempSex.Female ? "姊姊" : "哥哥") : (p.Sex == DemoTempSex.Female ? "妹妹" : "弟弟");
        if (p.Kin == "配偶")
            return p.Sex == DemoTempSex.Female ? "妻子" : "丈夫";
        if (p.Kin.Length > 0)
            return p.Kin;
        return p.Relation.Length > 0 ? Relations.Label(p.Relation) : "";
    }

    private void Remember(Person p, string memory)
    {
        p.Memories.Insert(0, memory);
        while (p.Memories.Count > TempMemories)
            p.Memories.RemoveAt(p.Memories.Count - 1);
    }

    /// <summary>人-1、人-2：效果 結識:關係[:名字[:男|女]]——認識一個人（已經認識同名的人就改關係）；名字寫「統治者」＝所在國度的統治者。</summary>
    private void Meet(string spec, List<string> result)
    {
        var parts = spec.Split(':');
        var relation = parts[0];
        var name = parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null;
        var reason = _current is { } e ? $"〈{e.Title}〉" : "";
        void Become(Person p)
        {
            p.Relation = Enmity(p, relation); // 人-17
            p.Opinion = Relations.BaseOpinion(p.Relation);
            p.Reason = reason;
            if (p.Relation == "後宮")
                p.Intimate = true; // 承-11
            Arm(p);
            _bound = p;
        }
        if (name is not null && Character.People.FirstOrDefault(p => p.Name == name && p.Alive) is { } known)
        {
            Become(known);
            result.Add($"{LifeText.Mark("人物", known.Name)}成了你的{Relations.Label(known.Relation)}。");
            return;
        }
        Person person;
        if (name == "統治者")
        {
            var realm = Places.RealmOf(World, Here);
            if (World.RepresentativesOf(realm).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id).FirstOrDefault() is not { } leader)
                return;
            if (Character.People.FirstOrDefault(p => p.EngineId == leader.Id) is { } ruler)
            {
                Become(ruler);
                result.Add($"{LifeText.Mark("人物", ruler.Name)}成了你的{Relations.Label(ruler.Relation)}。");
                return;
            }
            person = new Person
            {
                Name = leader.Name, Sex = leader.Sex, Race = Character.Birth.Race, EngineId = leader.Id, EngineSettlement = realm,
                BirthWorldDay = (leader.BirthYear - 1) * DemoSettlementHistory.DaysPerYear, Rank = "統治者",
            };
        }
        else
        {
            var sex = parts.Length > 2 && parts[2] is "男" or "女" ? (parts[2] == "女" ? DemoTempSex.Female : DemoTempSex.Male)
                : parts.Length > 2 && parts[2] == "異性" ? (Character.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male) : RandomSex(); // 承-16
            var age = Math.Max(Race.Years(16), Age + Race.Years(PNext(21) - 10));
            var race = parts.Length > 3 && parts[3].Length > 0 ? parts[3] : Character.Birth.Race;
            if (race != Character.Birth.Race)
            {
                // 人-1（2026-12-30）：寫明種族的人（精靈小時候的人類玩伴）照那一族的歲數算，和你差不多大（換成人類年）。
                var human = relation switch
                {
                    "導師" => HumanAge + 15 + PNext(20),
                    "學生" => Math.Max(10, HumanAge - 10 - PNext(10)),
                    _ => Math.Max(6, HumanAge + PNext(5) - 2),
                };
                age = RaceProfile.Of(race).Years(human);
            }
            else if (relation == "導師")
                age = Age + Race.Years(15 + PNext(20));
            else if (relation == "學生")
                age = Math.Max(Race.Years(10), Age - Race.Years(10 + PNext(10)));
            if (relation == "後宮")
                age = Math.Max(Race.Years(Harem.AdultHumanYears), age); // 承-11：只限成年人
            person = new Person
            {
                Name = name ?? RandomName(sex), Sex = sex, Race = race,
                BirthWorldDay = WorldDay - age * DemoSettlementHistory.DaysPerYear - PNext(DemoSettlementHistory.DaysPerYear),
            };
        }
        Become(person);
        Character.People.Add(person);
        result.Add($"你結識了{LifeText.Mark("人物", person.Name)}（{Relations.Label(person.Relation)}）。");
    }

    /// <summary>人-6：事件找上門時，選出那個人（符合事件上全部的人物條件；有多個就隨機一個）。</summary>
    private void Bind(LifeEvent e)
    {
        _bound = null;
        // 人-19：重要的人出事的事件，找的就是出事的那個人（過世的人也算）。
        if (e.Conditions.Any(c => c.Key is "出事" or "宿敵出事") && _troubled is not null)
        {
            _bound = _troubled;
            _troubleShown = true;
            return;
        }
        var candidates = Candidates(e);
        if (candidates is not { Count: > 0 })
            return;
        _bound = candidates[PNext(candidates.Count)];
        var states = e.Conditions.Where(c => c.Key == "宿敵").Select(c => c.Value).ToList();
        // 人-11、人-13：剛回來、剛背叛的消息，找上門一次就用掉。
        if (states.Contains("歸來"))
            _bound.Returned = false;
        if (states.Contains("背叛"))
            _bound.Betrayed = false;
    }

    /// <summary>人-6：事件上全部的人物條件都符合的人（照名字排；事件沒有人物條件＝null）。</summary>
    private List<Person>? Candidates(LifeEvent e)
    {
        var relations = e.Conditions.Where(c => c.Key == "關係").Select(c => c.Value.Split('|')).ToList();
        var states = e.Conditions.Where(c => c.Key == "宿敵").Select(c => c.Value).ToList();
        var names = e.Conditions.Where(c => c.Key == "人物").Select(c => c.Value).ToList();
        var harem = e.Conditions.Where(c => c.Key is "後宮" or "手足" or "偷情").Select(c => (c.Key, c.Value)).ToList();
        var counterpart = e.Conditions.Where(c => c.Key == "對方").Select(c => c.Value).ToList();
        if (relations.Count == 0 && states.Count == 0 && names.Count == 0 && harem.Count == 0)
            return null;
        return LivingPeople.Where(p => relations.All(set => set.Contains(p.Relation)) && states.All(state => InState(p, state)) && names.All(n => n == p.Name)
                && (relations.Count == 0 || names.Count > 0 || !Traveling(p)) // 人-8：寫「你去看{人物}」的朋友事件不會選到正跟著你走的旅伴
                && harem.All(h => Intimacy(p, h.Key, h.Value)) && counterpart.All(state => Counterpart(p, state)))
            .OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>人-6a：條件「對方:」的狀態。</summary>
    public static readonly IReadOnlyList<string> CounterpartStates = new[] { "未婚", "已婚", "年輕", "年長" };

    /// <summary>【TEMP】人-6a：「年輕」是人類年幾歲以下、「年長」是幾歲以上。</summary>
    public const int TempCounterpartYoungYears = 40, TempCounterpartOldYears = 50;

    private bool Counterpart(Person p, string state)
    {
        var human = RaceProfile.Of(p.Race).HumanAge(p.AgeAt(WorldDay));
        return state switch
        {
            "未婚" => p.Spouse.Length == 0 && p.Kin != "配偶",
            "已婚" => p.Spouse.Length > 0 || p.Kin == "配偶",
            "年輕" => human <= TempCounterpartYoungYears,
            "年長" => human >= TempCounterpartOldYears,
            _ => false,
        };
    }

    internal bool CounterpartFitsForTest(LifeEvent e) => CounterpartFits(e);

    /// <summary>人-6a：寫了「對方:」的事件，要真的有一個符合全部人物條件的人才排得進來。</summary>
    private bool CounterpartFits(LifeEvent e)
        => !e.Conditions.Any(c => c.Key == "對方") || Candidates(e) is { Count: > 0 };

    /// <summary>人-11～人-14：條件 宿敵:狀態（只看宿敵）。</summary>
    private static bool InState(Person p, string state) => Relations.Hostile(p.Relation) && state switch // 人-17：對手也算
    {
        "歸來" => p.Returned,
        "背叛" => p.Betrayed,
        "得勢" => p.Power >= 3,
        "弱點不明" => !p.WeaknessKnown,
        "弱點已知" => p.WeaknessKnown,
        _ => false,
    };

    /// <summary>承-16：條件 後宮:狀態（只看後宮裡的人；有子女、無子女只算異性）。</summary>
    private bool InHarem(Person p, string state) => p.Relation == "後宮" && state switch
    {
        "任何" => true,
        "怨恨" => p.Opinion <= Harem.TempResentOpinion,
        "奴隸" => p.Rank == "奴隸",
        "無子女" => p.Sex != Character.Sex && !Character.Children.Any(k => k.OtherParent == p.Name),
        "有子女" => p.Sex != Character.Sex && Character.Children.Any(k => k.OtherParent == p.Name),
        _ => false,
    };

    /// <summary>承-16～承-18：後宮、手足、偷情這三種條件選不選得到這個人。</summary>
    private bool Intimacy(Person p, string key, string state) => key switch
    {
        "後宮" => InHarem(p, state),
        // 承-17：成年的手足（雙方都相當人類 18 歲以上）。
        "手足" => p.Kin == "手足" && p.BornBy(WorldDay) && HumanAge >= Harem.AdultHumanYears
            && RaceProfile.Of(p.Race).HumanAge(p.AgeAt(WorldDay)) >= Harem.AdultHumanYears && (state == "後宮") == (p.Relation == "後宮"),
        // 承-18：有另一半、不是你配偶的戀人或後宮。
        "偷情" => p.Relation is "戀人" or "後宮" && p.Kin != "配偶" && p.Spouse.Length > 0,
        _ => false,
    };

    /// <summary>人-6：條件 關係:X|Y＝有一個活著的人和你是這種關係；無關係:X＝沒有。</summary>
    private bool HoldsPerson(LifeCondition condition)
    {
        if (condition.Key is "後宮" or "手足" or "偷情")
            return LivingPeople.Any(p => Intimacy(p, condition.Key, condition.Value)); // 承-16～承-18
        if (condition.Key == "宿敵")
            return LivingPeople.Any(p => InState(p, condition.Value));
        if (condition.Key == "人物")
            return LivingPeople.Any(p => p.Name == condition.Value); // 人-8
        var set = condition.Value.Split('|');
        if (condition.Key == "關係")
            return LivingPeople.Any(p => set.Contains(p.Relation) && !Traveling(p)); // 人-8：和 Bind 一致
        return !LivingPeople.Any(p => set.Contains(p.Relation));
    }

    /// <summary>人-3、人-2、人-5：作用在找上門的那個人身上的效果。</summary>
    private void ApplyPerson(LifeEffect effect, List<string> result)
    {
        if (effect.Key == "結識")
        {
            Meet(effect.Target, result);
            return;
        }
        if (_bound is not { } p)
            return;
        switch (effect.Key)
        {
            case "好感":
                p.Opinion = Math.Clamp(p.Opinion + effect.Amount, -100, 100);
                Settle(p, result);
                break;
            case "關係":
                var to = effect.Target == "無" ? "" : Enmity(p, effect.Target); // 人-17
                if (to == p.Relation)
                    break;
                p.Relation = to;
                if (to == "後宮")
                    p.Intimate = true; // 承-11
                if (to.Length > 0)
                {
                    p.Opinion = Relations.BaseOpinion(to);
                    p.Reason = _current is { } e ? $"〈{e.Title}〉" : p.Reason;
                    Arm(p);
                    result.Add($"{LifeText.Mark("人物", p.Name)}成了你的{Relations.Label(to)}。");
                }
                break;
            case "交手":
                Bout(p, effect.Target, result);
                break;
            case "打探":
                Arm(p);
                if (!p.WeaknessKnown)
                {
                    p.WeaknessKnown = true;
                    result.Add($"你打聽到{LifeText.Mark("人物", p.Name)}的弱點：{p.Weakness}（和{Him(p)}較量時，{LifeText.Mark("技能", Nemesis.SkillOf(p.Weakness))}比較容易）。");
                }
                break;
            case "收服":
                Arm(p);
                p.Relation = "效忠";
                p.Opinion = Relations.BaseOpinion("效忠");
                p.Reason = _current is { } sworn ? $"〈{sworn.Title}〉被你收服" : "被你收服";
                Remember(p, $"{Age} 歲：被你收服");
                Character.Biography.Add($"{Age} 歲：收服了{p.Name}。");
                result.Add($"{LifeText.Mark("人物", p.Name)}向你低頭效忠（{Him(p)}的強項「{p.Strength}」成了你的助力：{LifeText.Mark("技能", Nemesis.SkillOf(p.Strength))}+{Nemesis.TempSwornBonus}）。");
                break;
            case "人物死亡":
                // 人-11（2026-12-31）：事件本身寫了他的死，不另外排「噩耗」的事件，只記進生平。
                PersonDies(p, effect.Target, result, quiet: true);
                Character.Biography.Add($"{Age} 歲：{LifeText.Plain(WhoIs(p))}{p.Name}去世了（{effect.Target}）。");
                break;
            case "成婚":
                if (Marry(p.Name, result)) // 承-9：和找上門的那個人成婚；承-14：信仰不允許就不成
                {
                    NoteMark("已婚"); // 時-25：`往事:已婚` 看成婚的日子
                    Character.Flags.Add("已婚");
                    // 承-23：同一個選項剛結識就成婚，畫面直接寫配偶，不先寫「（戀人）」。
                    var met = result.FindLastIndex(l => l.Contains(p.Name, StringComparison.Ordinal) && l.Contains("（戀人）", StringComparison.Ordinal));
                    if (met >= 0)
                        result[met] = result[met].Replace("（戀人）", "（配偶）", StringComparison.Ordinal);
                }
                break;
            case "對方已婚":
                // 承-18：找上門的那個人有另一半（沒有就給他一位）。
                if (p.Spouse.Length == 0 && p.Kin != "配偶")
                    p.Spouse = RandomName(p.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male);
                break;
            case "姦情敗露" when p.Spouse.Length > 0 && p.Kin != "配偶":
                Cuckold(p, result);
                break;
            case "對方身分":
                // 承-15、承-16：改找上門那個人的身分；自由民＝還他自由。
                var role = effect.Target == "自由民" ? "平民" : effect.Target;
                if (p.Rank == role)
                    break;
                var freed = p.Rank == "奴隸" && role != "奴隸";
                p.Rank = role;
                Remember(p, $"{Age} 歲：{(freed ? "被你還了自由" : $"成了你的{role}")}");
                result.Add(freed ? $"{LifeText.Mark("人物", p.Name)}不再是奴隸了。" : $"{LifeText.Mark("人物", p.Name)}成了你的{role}。");
                break;
        }
    }

    /// <summary>人-4：選了這個選項，找上門的那個人記住這件事。</summary>
    private void RememberChoice(LifeEvent e, LifeEventOption option)
    {
        if (_bound is { } p)
            Remember(p, $"{Age} 歲：〈{e.Title}〉{LifeText.Plain(Format(option.Text))}");
    }

    /// <summary>人-6：事件文字裡的 {人物}、{他}（他／她）。</summary>
    private string FormatPerson(string text)
    {
        if (!text.Contains('{'))
            return text;
        if (_bound is not { } p)
            return text.Replace("{人物}", "那個人").Replace("{他}", "他").Replace("{上次交手}", "你們還沒真正交過手").Replace("{傷疤}", "")
                .Replace("{威勢}", "").Replace("{強項}", "").Replace("{弱點}", "");
        var he = Him(p);
        return text.Replace("{人物}", LifeText.Mark("人物", p.Name)).Replace("{他}", he)
            .Replace("{稱呼}", Calling(p)).Replace("{出事}", TroubleText(p.Trouble)) // 人-19
            .Replace("{上次交手}", Nemesis.LastBout(p, he)) // 人-10
            .Replace("{傷疤}", p.Scars.LastOrDefault() ?? "")
            .Replace("{威勢}", Nemesis.PowerName(p.Power))
            .Replace("{強項}", p.Strength)
            .Replace("{弱點}", p.WeaknessKnown ? p.Weakness : "不知道什麼");
    }

    private static string Him(Person p) => p.Sex == DemoTempSex.Female ? "她" : "他";

    /// <summary>人-17：一生只有一個宿敵——位子已經有別人坐了（活著、死了、和好、收服都算），就只能是對手。</summary>
    private string Enmity(Person p, string relation, bool inherited = false)
    {
        if (relation != "宿敵")
            return relation;
        var one = Character.People.FirstOrDefault(x => x.IsNemesis);
        if (one is not null && one != p)
            return "對手";
        if (one is null && !inherited && !NemesisFated)
            return "對手"; // 命中沒有宿敵
        p.IsNemesis = true;
        return "宿敵";
    }

    /// <summary>【TEMP】人-17：命中可能有宿敵的人生（百分比）。</summary>
    public const int TempNemesisFatedPercent = 60;

    /// <summary>人-17：這個人生命中有沒有宿敵（出生就定好，時-20）。測試可以指定。</summary>
    internal bool NemesisFated => NemesisFateForTest ?? FateRoll("宿敵") < TempNemesisFatedPercent;

    internal bool? NemesisFateForTest { get; set; }

    /// <summary>人-9：結仇（或效忠）的那一刻，定下威勢、強項、弱點。</summary>
    private void Arm(Person p)
    {
        if (!Relations.Hostile(p.Relation) && p.Relation != "效忠" || p.Strength.Length > 0)
            return;
        var strength = Nemesis.Strengths[PNext(Nemesis.Strengths.Count)];
        var weaknesses = Nemesis.Weaknesses.Where(w => w.Skill != strength.Skill).ToList();
        p.Strength = strength.Name;
        p.Weakness = weaknesses[PNext(weaknesses.Count)].Name;
        p.Power = p.Rank == "統治者" || p.Rank == "王族" ? Nemesis.MaxPower
            : SocialRank.Peerage.Contains(p.Rank) ? 2 : Math.Max(p.Power, 1);
    }

    /// <summary>人-10：交手一次。</summary>
    private void Bout(Person p, string outcome, List<string> result)
    {
        Arm(p);
        p.Bouts.Add(outcome);
        var name = LifeText.Mark("人物", p.Name);
        switch (outcome)
        {
            case "勝":
                p.Power = Math.Max(0, p.Power - 1);
                p.Opinion = Math.Clamp(p.Opinion - 10, -100, 100);
                if (PNext(100) < TempScarOnWinPercent)
                    Scar(p, result);
                break;
            case "敗" or "逃":
                // 他贏了就變強。
                if (p.Power < Nemesis.MaxPower)
                {
                    p.Power++;
                    result.Add($"{name}的名聲更響了——如今是{Nemesis.PowerName(p.Power)}。");
                }
                break;
            case "饒":
                p.Opinion = Math.Clamp(p.Opinion + TempSpareOpinion, -100, 100);
                Settle(p, result);
                break;
            case "辱":
                p.Power = Math.Max(0, p.Power - 1);
                p.Opinion = Math.Clamp(p.Opinion - TempShameOpinion, -100, 100);
                break;
            case "殺":
                // 人-11：對手、宿敵可能死裡逃生（歷史引擎裡的真實人物不會）；你看到的都一樣。
                if (Relations.Hostile(p.Relation) && p.EngineId == 0 && PNext(100) < TempCheatDeathPercent)
                {
                    p.Hidden = true;
                    p.ReturnDay = WorldDay + (TempReturnMinPeriods + PNext(TempReturnMaxPeriods - TempReturnMinPeriods + 1)) * PeriodLength;
                }
                PersonDies(p, "死在你手裡", result, quiet: true);
                result.Add($"{name}倒下了，再也沒有動靜。");
                Character.Biography.Add($"{Age} 歲：{p.Name}死在你手裡。");
                break;
        }
    }

    private void Scar(Person p, List<string> result)
    {
        var fresh = Nemesis.Scars.Where(x => !p.Scars.Contains(x)).ToList();
        if (fresh.Count == 0)
            return;
        var scar = fresh[PNext(fresh.Count)];
        p.Scars.Add(scar);
        result.Add($"這一仗讓{LifeText.Mark("人物", p.Name)}{scar}。");
    }

    /// <summary>人-11：你以為已經死了的人回來了——帶著傷疤，威勢升一級，成為宿敵。</summary>
    private void Return(Person p, List<string> result)
    {
        p.Hidden = false;
        p.Alive = true;
        p.Death = "";
        p.Returned = true;
        var fresh = Nemesis.Scars.Where(x => !p.Scars.Contains(x)).ToList();
        if (fresh.Count > 0)
            p.Scars.Add(fresh[PNext(fresh.Count)]);
        p.Relation = Enmity(p, "宿敵"); // 人-17：位子有人了就是對手
        Arm(p);
        p.Power = Math.Min(Nemesis.MaxPower, p.Power + 1);
        p.Opinion = -100;
        Remember(p, $"{Age} 歲：從死裡爬了回來");
        result.Add($"你聽到一個傳言：{LifeText.Mark("人物", p.Name)}沒有死。");
        Character.Biography.Add($"{Age} 歲：聽說{p.Name}沒有死。");
    }

    /// <summary>人-13：效忠的人、朋友、學生，好感不高時可能背叛你。</summary>
    private void MaybeBetray(Person p, List<string> result)
    {
        var chance = p.Relation switch
        {
            "效忠" when p.Opinion <= TempSwornLoyalOpinion => TempSwornBetrayPermille,
            "朋友" or "學生" when p.Opinion < TempFriendBetrayOpinion => TempFriendBetrayPermille,
            _ => 0,
        };
        if (chance == 0 || PNext(1000) >= chance)
            return;
        var was = Relations.Label(p.Relation);
        p.Relation = Enmity(p, "宿敵"); // 人-17
        p.Opinion = Relations.BaseOpinion("宿敵");
        p.Reason = "背叛了你";
        p.Betrayed = true;
        Arm(p);
        Remember(p, $"{Age} 歲：背叛了你");
        result.Add($"你聽說{was}{LifeText.Mark("人物", p.Name)}背叛了你。");
        Character.Biography.Add($"{Age} 歲：{was}{p.Name}背叛了你。");
    }

    /// <summary>人-14：宿敵在世上活動——壯大、壞你的事、害死你身邊的人。</summary>
    private void NemesisActs(Person p, List<string> result)
    {
        if (PNext(1000) >= TempNemesisActPermille)
            return;
        var roll = PNext(TempNemesisGrowWeight + TempNemesisRuinWeight + TempNemesisKillWeight);
        if (roll >= TempNemesisGrowWeight + TempNemesisRuinWeight && p.Power >= 2) // 一方之霸以上才有手下害人
        {
            var victims = LivingPeople.Where(x => x != p && x.EngineId == 0 && (x.Kin is "手足" or "配偶" || x.Relation is "朋友" or "摯友" or "戀人" or "導師" or "學生" or "效忠"))
                .OrderBy(x => x.Name, StringComparer.Ordinal).ToList();
            if (victims.Count > 0)
            {
                var victim = victims[PNext(victims.Count)];
                Remember(p, $"{Age} 歲：害死了你的{WhoIs(victim)}{victim.Name}");
                PersonDies(victim, $"死在{p.Name}手裡", result);
                return;
            }
        }
        else if (roll >= TempNemesisGrowWeight && Character.Gold >= 50)
        {
            var lost = Character.Gold / 10;
            Character.Gold -= lost;
            News(p, $"在背後搞鬼，你損失了 {lost} 枚金幣", result, always: true);
            return;
        }
        if (p.Power >= Nemesis.MaxPower)
            return;
        p.Power++;
        News(p, $"的勢力越來越大，如今是{Nemesis.PowerName(p.Power)}", result, always: true);
    }

    /// <summary>人-12：和找上門的對手、宿敵較量（選項效果裡有 交手 或 收服）時的難度與註明。</summary>
    private (int Dc, string Note) Versus(LifeEventOption option)
    {
        if (_bound is not { } p || !Relations.Hostile(p.Relation)
            || !option.Success.Concat(option.Failure).Any(x => x.Key is "交手" or "收服"))
            return (option.Dc, "");
        var dc = option.Dc + p.Power * Nemesis.TempDcPerPower;
        var note = p.Power > 0 ? $"（{Nemesis.PowerName(p.Power)}）" : "";
        if (option.Check is { } check && Nemesis.SkillOf(p.Strength) == check)
        {
            dc += Nemesis.TempStrengthDc;
            note += $"（強項：{p.Strength}）";
        }
        if (option.Check is { } skill && p.WeaknessKnown && Nemesis.SkillOf(p.Weakness) == skill)
        {
            dc -= Nemesis.TempWeaknessDc;
            note += $"（弱點：{p.Weakness}）";
        }
        return (Math.Clamp(dc, 1, 30), note);
    }

    /// <summary>人-15：你死在對手、宿敵找上門的事件裡＝他殺了你。</summary>
    private void SlainBy()
    {
        if (!_resolving || _bound is not { Alive: true } p || !Relations.Hostile(p.Relation))
            return;
        p.Bouts.Add("弒");
        p.Power = Math.Min(Nemesis.MaxPower, p.Power + 1);
        Remember(p, $"{Age} 歲：殺了你");
        Character.Biography.Add($"{Age} 歲：死在{p.Name}手裡。");
    }

    /// <summary>人-16：和人的戰鬥結束時，對手可能成為具名的宿敵。</summary>
    private void Grudge(LifeEvent e, Being foe, string outcome, List<string> result)
    {
        if (foe.Kind.Length > 0 || !foe.Speaks || foe.Name is "君主" or "王族")
            return;
        var (chance, bout) = outcome switch
        {
            "落敗" => (TempGrudgeLostPercent, "敗"),
            "脫身" => (TempGrudgeLostPercent, "逃"),
            "打贏" => (TempGrudgeWonPercent, "勝"),
            "戰死" or "死在競技場上" or "葬身大海" => (TempGrudgeSlainPercent, "弒"),
            "認輸" => (TempGrudgeLostPercent, "敗"), // 鬥-2：認輸、被觀眾饒命
            _ => (0, ""),
        };
        if (chance == 0 || LivingPeople.Count(p => Relations.Hostile(p.Relation)) >= TempGrudgeMaxNemeses || PNext(100) >= chance)
            return;
        var sex = RandomSex();
        var age = Math.Max(Race.Years(16), Age + Race.Years(PNext(21) - 10));
        var foeName = RandomName(sex);
        for (var attempt = 0; attempt < 8 && Character.People.Any(p => p.Name == foeName); attempt++)
            foeName = RandomName(sex);
        var person = new Person
        {
            Name = foeName, Sex = sex, Race = Character.Birth.Race,
            BirthWorldDay = WorldDay - age * DemoSettlementHistory.DaysPerYear - PNext(DemoSettlementHistory.DaysPerYear),
            Reason = $"〈{e.Title}〉那個{foe.Name}",
        };
        // 人-17：打鬥生出的仇人先是對手（恨得比一般對手深）；只有殺了你的人直接是宿敵（給子女繼承）。
        person.Relation = bout == "弒" ? Enmity(person, "宿敵") : "對手";
        person.Opinion = person.Relation == "宿敵" ? Relations.BaseOpinion("宿敵") : TempGrudgeOpinion;
        Arm(person);
        person.Bouts.Add(bout);
        if (bout != "勝")
            person.Power = Math.Min(Nemesis.MaxPower, person.Power + 1); // 他贏了就變強
        Character.People.Add(person);
        var name = LifeText.Mark("人物", person.Name);
        var he = Him(person);
        switch (bout)
        {
            case "敗":
                Remember(person, $"{Age} 歲：打敗了你");
                result.Add($"那個{foe.Name}叫{name}。{he}記住了你的臉——下次見面，{he}不會手下留情。");
                break;
            case "逃":
                Remember(person, $"{Age} 歲：看著你逃走");
                result.Add($"那個{foe.Name}叫{name}。你逃走的時候，聽見{he}在後面大喊你的名字。");
                break;
            case "勝":
                var scar = Nemesis.Scars[PNext(Nemesis.Scars.Count)];
                person.Scars.Add(scar);
                Remember(person, $"{Age} 歲：被你打敗，{scar}");
                result.Add($"那個{foe.Name}——{name}——活了下來。{he}{scar}，逃走前回頭看了你一眼。你知道，{he}還會再來。");
                break;
            default:
                Remember(person, $"{Age} 歲：殺了你");
                result.Add($"殺了你的那個{foe.Name}，名叫{name}。");
                break;
        }
        Character.Biography.Add($"{Age} 歲：和{foe.Name}{person.Name}結下了仇。");
    }

    /// <summary>人-7：人物分頁——兄弟姊妹與結識的人（活著的在前）。</summary>
    private IEnumerable<string> PeopleLines()
    {
        var day = WorldDay;
        string Line(Person p)
        {
            var notes = new List<string>();
            if (WhoIs(p) is { Length: > 0 } who && p.Kin.Length > 0)
                notes.Add(who);
            if (p.Relation.Length > 0)
                notes.Add(Relations.Label(p.Relation));
            notes.Add(p.Alive ? $"{p.AgeAt(day)} 歲" : $"已故：{p.Death}");
            if (p.Rank.Length > 0)
                notes.Add(p.Rank);
            // 人-12：對手、宿敵的威勢、強項、弱點、傷疤。
            if (p.Alive && Relations.Hostile(p.Relation) && p.Strength.Length > 0)
            {
                notes.Add(Nemesis.PowerName(p.Power));
                notes.Add($"強項：{p.Strength}");
                notes.Add($"弱點：{(p.WeaknessKnown ? p.Weakness : "？")}");
            }
            if (p.Alive && p.Relation == "效忠")
                notes.Add($"強項：{p.Strength}");
            if (p.Alive && p.Scars.Count > 0)
                notes.Add($"傷疤：{string.Join("、", p.Scars)}");
            var line = $"{LifeText.Mark("人物", p.Name)}（{string.Join("，", notes)}）";
            if (p.Alive)
                line += $"：{Relations.Attitude(p.Opinion)}";
            if (p.Reason.Length > 0 && p.Relation.Length > 0)
                line += $"；因為{p.Reason}";
            return line;
        }
        var siblings = Character.People.Where(p => p.Kin == "手足" && p.BornBy(day)).OrderBy(p => p.BirthWorldDay).ToList();
        if (siblings.Count > 0)
        {
            yield return "";
            yield return "── 兄弟姊妹 ──";
            foreach (var s in siblings)
                yield return Line(s);
        }
        // 承-11：後宮另外列一段。
        var harem = Character.People.Where(p => p.Kin.Length == 0 && p.Relation == "後宮" && p.Alive).OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
        if (harem.Count > 0)
        {
            yield return "";
            yield return "── 後宮 ──";
            foreach (var p in harem)
                yield return Line(p);
        }
        var others = Character.People.Where(p => p.Kin.Length == 0 && p.BornBy(day) && !harem.Contains(p)).OrderByDescending(p => p.Alive).ThenByDescending(p => Math.Abs(p.Opinion)).ToList();
        yield return "";
        yield return "── 結識的人 ──";
        if (others.Count == 0)
            yield return "（還沒有）";
        foreach (var p in others)
        {
            yield return Line(p);
            foreach (var m in p.Memories)
                yield return $"　　{m}";
        }
    }

    /// <summary>人-7：父母、配偶的一行（有人物資料就加上年紀、生死與態度）。</summary>
    private string KinLine(string role, string name, string fallback)
    {
        if (Character.People.FirstOrDefault(p => p.Name == name && p.Kin.Length > 0) is not { } p)
            return $"{role}　{(name.StartsWith('（') ? name : LifeText.Mark("人物", name))}{fallback}";
        var state = p.Alive ? $"{p.AgeAt(WorldDay)} 歲，{Relations.Attitude(p.Opinion)}" : $"已故：{p.Death}";
        return $"{role}　{LifeText.Mark("人物", p.Name)}（{(p.Rank.Length > 0 ? p.Rank + "，" : "")}{state}）";
    }
}
