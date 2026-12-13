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
        TempPeopleRisePermille = 10, TempPeopleFallPermille = 10;

    /// <summary>人-3：好感到多少，朋友變摯友、對手變宿敵；到多少，朋友疏遠、對手和解、戀人分手。</summary>
    public const int TempBondUp = 80, TempBondBreak = 0;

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

    /// <summary>人-1：活著、已經出生的人物。</summary>
    public IEnumerable<Person> LivingPeople => Character.People.Where(p => p.Alive && p.BornBy(WorldDay));

    private string RandomName(DemoTempSex sex, string? family = null)
    {
        var settings = DemoNameTempSettings.Current;
        var given = sex == DemoTempSex.Female ? settings.FemaleGiven : settings.MaleGiven;
        return $"{given[PNext(given.Count)]}·{family ?? settings.Family[PNext(settings.Family.Count)]}";
    }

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
                Rank = parent.Description is "已故" or "配偶" ? "" : parent.Description,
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
        if (p.People.FirstOrDefault(x => x.Kin == "配偶" && x.Name == p.Spouse) is { } spouse)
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
    }

    /// <summary>人-5：人物也在過日子——變老、死去、成婚、升遷或落魄；好感慢慢淡回去（人-3）。</summary>
    private void LivePeople(List<string> result)
    {
        // 童年一次跳好幾年：照經過了幾段，一段一段過。
        var steps = Math.Clamp((_days - _peopleLastDay) / PeriodLength, 0, 200);
        _peopleLastDay += steps * PeriodLength;
        for (var step = steps - 1; step >= 0; step--)
            LivePeopleOnce(WorldDay - step * PeriodLength, step == 0, result);
    }

    private void LivePeopleOnce(int day, bool now, List<string> result)
    {
        foreach (var p in Character.People.Where(x => x.Alive && x.BornBy(day)).ToList())
        {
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
                if (p.Spouse.Length == 0 && p.Kin is not ("父親" or "母親" or "配偶") && PNext(1000) < TempPeopleMarryPermille)
                {
                    p.Spouse = RandomName(p.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male);
                    News(p, $"成婚了，對象是{LifeText.Mark("人物", p.Spouse)}", result);
                }
                else if (p.Rank.Length > 0 && p.Rank != "王族" && PNext(1000) < TempPeopleRisePermille)
                {
                    var risen = SocialRank.Peerage.Contains(p.Rank) || p.Rank == "騎士" ? SocialRank.Promote(p.Rank, 1) : "騎士";
                    if (risen != p.Rank)
                    {
                        p.Rank = risen;
                        News(p, $"成了{risen}", result);
                    }
                }
                else if (p.Rank.Length > 0 && p.Rank is not ("流民" or "奴隸") && PNext(1000) < TempPeopleFallPermille)
                {
                    p.Rank = "流民";
                    News(p, "家道中落，流落街頭", result);
                }
            }
            Fade(p, result);
        }
    }

    /// <summary>人-3：一般的好感慢慢淡回去；朋友、對手、戀人看好感升級或結束。</summary>
    private void Fade(Person p, List<string> result)
    {
        if (!Relations.Strong(p.Relation))
        {
            var target = Relations.BaseOpinion(p.Relation);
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
            "對手" when p.Opinion <= -TempBondUp => ("宿敵", "成了你的宿敵"),
            "朋友" or "摯友" when p.Opinion <= TempBondBreak => ("", "和你疏遠了"),
            "對手" or "宿敵" when p.Opinion > TempBondBreak => ("", "和你化解了恩怨"),
            "戀人" when p.Opinion <= TempBondBreak => ("", "和你分手了"),
            _ => ("", ""),
        };
        if (text.Length == 0)
            return;
        p.Relation = to;
        Remember(p, $"{Age} 歲：{text}");
        News(p, text, result, always: true);
    }

    private void PersonDies(Person p, string cause, List<string> result)
    {
        p.Alive = false;
        p.Death = cause;
        News(p, $"去世了（{cause}）", result, always: true);
        // 承-9：配偶去世，可以再婚。
        if (p.Kin == "配偶" && Character.Spouse == p.Name)
            Character.Flags.Remove("已婚");
    }

    /// <summary>人-5：家人與有關係的人，重要的變化寫進故事紀錄與年表。</summary>
    private void News(Person p, string text, List<string> result, bool always = false)
    {
        if (!always && p.Kin.Length == 0 && p.Relation.Length == 0)
            return;
        var who = $"{WhoIs(p)}{LifeText.Mark("人物", p.Name)}";
        result.Add($"你聽說{who}{text}。");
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
        if (name is not null && Character.People.FirstOrDefault(p => p.Name == name && p.Alive) is { } known)
        {
            known.Relation = relation;
            known.Opinion = Relations.BaseOpinion(relation);
            known.Reason = reason;
            _bound = known;
            result.Add($"{LifeText.Mark("人物", known.Name)}成了你的{Relations.Label(relation)}。");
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
                ruler.Relation = relation;
                ruler.Opinion = Relations.BaseOpinion(relation);
                ruler.Reason = reason;
                _bound = ruler;
                result.Add($"{LifeText.Mark("人物", ruler.Name)}成了你的{Relations.Label(relation)}。");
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
            var sex = parts.Length > 2 && parts[2] is "男" or "女" ? (parts[2] == "女" ? DemoTempSex.Female : DemoTempSex.Male) : RandomSex();
            var age = Math.Max(Race.Years(16), Age + Race.Years(PNext(21) - 10));
            if (relation == "導師")
                age = Age + Race.Years(15 + PNext(20));
            if (relation == "學生")
                age = Math.Max(Race.Years(10), Age - Race.Years(10 + PNext(10)));
            person = new Person
            {
                Name = name ?? RandomName(sex), Sex = sex, Race = Character.Birth.Race,
                BirthWorldDay = WorldDay - age * DemoSettlementHistory.DaysPerYear - PNext(DemoSettlementHistory.DaysPerYear),
            };
        }
        person.Relation = relation;
        person.Opinion = Relations.BaseOpinion(relation);
        person.Reason = reason;
        Character.People.Add(person);
        _bound = person;
        result.Add($"你結識了{LifeText.Mark("人物", person.Name)}（{Relations.Label(relation)}）。");
    }

    /// <summary>人-6：事件找上門時，選出那個人（符合事件上全部的人物條件；有多個就隨機一個）。</summary>
    private void Bind(LifeEvent e)
    {
        _bound = null;
        var relations = e.Conditions.Where(c => c.Key == "關係").Select(c => c.Value.Split('|')).ToList();
        if (relations.Count == 0)
            return;
        var candidates = LivingPeople.Where(p => relations.All(set => set.Contains(p.Relation))).OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
        if (candidates.Count > 0)
            _bound = candidates[PNext(candidates.Count)];
    }

    /// <summary>人-6：條件 關係:X|Y＝有一個活著的人和你是這種關係；無關係:X＝沒有。</summary>
    private bool HoldsPerson(LifeCondition condition)
    {
        var set = condition.Value.Split('|');
        var any = LivingPeople.Any(p => set.Contains(p.Relation));
        return condition.Key == "關係" ? any : !any;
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
                var to = effect.Target == "無" ? "" : effect.Target;
                if (to == p.Relation)
                    break;
                p.Relation = to;
                if (to.Length > 0)
                {
                    p.Opinion = Relations.BaseOpinion(to);
                    p.Reason = _current is { } e ? $"〈{e.Title}〉" : p.Reason;
                    result.Add($"{LifeText.Mark("人物", p.Name)}成了你的{Relations.Label(to)}。");
                }
                break;
            case "人物死亡":
                PersonDies(p, effect.Target, result);
                break;
            case "成婚":
                Character.Flags.Add("已婚");
                Marry(p.Name); // 承-9：和找上門的那個人成婚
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
        => _bound is { } p
            ? text.Replace("{人物}", LifeText.Mark("人物", p.Name)).Replace("{他}", p.Sex == DemoTempSex.Female ? "她" : "他")
            : text.Replace("{人物}", "那個人").Replace("{他}", "他");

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
        var others = Character.People.Where(p => p.Kin.Length == 0 && p.BornBy(day)).OrderByDescending(p => p.Alive).ThenByDescending(p => Math.Abs(p.Opinion)).ToList();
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
