using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>一段新人生的開局結果。</summary>
public sealed record NewLife(DemoObserverWorld World, PlayerCharacter Player, IReadOnlyList<string> Opening);

/// <summary>
/// 第 02 步：人物落地。生成世界、跑前史（世-4），再依開局設定讓玩家出生（生-1～生-8）。
/// 抽選只用歷史引擎的實體局部亂數（不推進世界的亂數流，不影響世界本身的歷史；總綱法則 8）。
/// </summary>
public static class NewLifeStarter
{
    /// <summary>生-6：嫁進或入贅統治家族的那一位父母（舊存檔寫「配偶」）。</summary>
    public static bool MarriedIn(BirthParent parent) => parent.Description == "配偶"
        || parent.Description.StartsWith("嫁進", StringComparison.Ordinal) || parent.Description.StartsWith("入贅", StringComparison.Ordinal);

    public const string RngNamespace = "NEWWORLD-BIRTH-v1";

    /// <summary>世界日 → 年、月、日。</summary>
    public static (int Year, int Month, int Day) DateOf(int worldDay)
    {
        var dayOfYear = Math.Max(0, worldDay - 1) % DemoSettlementHistory.DaysPerYear;
        var month = 0;
        while (dayOfYear >= MonthDays[month])
            dayOfYear -= MonthDays[month++];
        return (DemoSettlementHistory.YearOfDay(worldDay), month + 1, dayOfYear + 1);
    }

    /// <summary>【TEMP】生-5：當父母的年齡範圍（人類：父 18～55、母 18～45；其他種族照 族-4 換算）。</summary>
    public const int ParentMinAge = 18;
    public const int FatherMaxAge = 55;
    public const int MotherMaxAge = 45;

    public static int ParentMaxAge(DemoTempSex sex) => sex == DemoTempSex.Male ? FatherMaxAge : MotherMaxAge;

    /// <summary>族-4：某種族當父母的年齡範圍。</summary>
    public static int ParentMinAgeOf(RaceProfile race) => race.Years(ParentMinAge);

    public static int ParentMaxAgeOf(RaceProfile race, DemoTempSex sex) => race.Years(ParentMaxAge(sex));

    private static readonly int[] MonthDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    public static NewLife Start(NewLifeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.PrehistoryYears is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(options), "前史年數須在 1～1000 年之間。");
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(options.Seed, null, options.MapSize), DemoWeeklyTempConfig.LivingForagingSample);
        var days = checked(options.PrehistoryYears * DemoSettlementHistory.DaysPerYear);
        for (var d = 0; d < days; d++)
            world.AdvanceOneDay();
        return Born(world, options);
    }

    /// <summary>目前的世界年份（第 1 年起）。</summary>
    public static int CurrentYear(DemoObserverWorld world) => DemoSettlementHistory.YearOfDay(checked(world.CommittedWeeks * 7));

    /// <summary>世界上所有可以出生的聚落。</summary>
    public static IReadOnlyList<BirthPlace> BirthPlaces(DemoObserverWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var day = checked(world.CommittedWeeks * 7);
        var liege = world.Realms().Liege;
        var heads = liege.Values.ToHashSet();
        var result = new List<BirthPlace>();
        foreach (var s in world.Sites.Settlements.OrderBy(s => s.Id))
        {
            var population = world.SettlementPopulation(s.Id);
            if (s.IsRuin || population <= 0)
                continue;
            var leader = world.RepresentativesOf(s.Id).Where(r => r.Role == DemoRepresentativeRole.Leader).OrderBy(r => r.Id).FirstOrDefault();
            var age = leader is null ? 0 : DemoCohortDemography.AgeAt(leader.BirthYear, day);
            var tier = world.ChronicleOf(s.Id).Tier;
            var race = DemoRaces.Name(world.RaceOf(s.Id));
            result.Add(new BirthPlace(s.Id, s.Name, tier, population, leader, age,
                RealmHead: heads.Contains(s.Id) && !liege.ContainsKey(s.Id))
            {
                Slavery = Slavery.StanceAt(world, s.Id),
                Race = race,
                RaceOdds = RaceOdds(world, s.Id, tier, race),
            });
        }
        return result;
    }

    /// <summary>
    /// 族-10：在這個聚落出生為各種族的機率（千分比）。城鎮以上的聚落，外族少數文化依人口比例有機會；
    /// 其餘一律是主要種族。王族、貴族照統治家族的種族（主要種族）。
    /// </summary>
    private static IReadOnlyDictionary<string, int> RaceOdds(DemoObserverWorld world, int settlementId, DemoSettlementTier tier, string main)
    {
        var odds = new Dictionary<string, int>(StringComparer.Ordinal);
        if (tier >= DemoSettlementTier.Town)
        {
            foreach (var share in world.Culture.SharesOf(settlementId))
            {
                var race = DemoRaces.Name(world.Culture.Culture(share.CultureId)?.Race ?? DemoRaces.Human);
                if (race != main && RaceProfile.Names.Contains(race))
                    odds[race] = odds.GetValueOrDefault(race) + share.Permille;
            }
        }
        odds[main] = Math.Max(0, 1000 - odds.Values.Sum());
        return odds;
    }

    /// <summary>企劃書 生-4、生-5：這種出身能不能出生在這個聚落。</summary>
    public static bool Allows(BirthStatus status, BirthPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (place.Tier < BirthStatuses.MinimumTier(status))
            return false;
        // 生-5：王族、貴族看血統——只要聚落有領袖（有統治家族）就有血脈可以出生。
        var house = place.Leader is not null;
        return status switch
        {
            BirthStatus.Royal => place.RealmHead && house,
            BirthStatus.Noble => !place.RealmHead && house,
            // 態-15：奴隸與奴隸商人只出生在奴隸制合法或受限的地方。
            BirthStatus.Slave or BirthStatus.SlaveTrader => place.Slavery != "禁止",
            _ => true,
        };
    }

    /// <summary>族-10：這個聚落能不能出生為這個種族（王族、貴族只能是統治家族的種族）。</summary>
    public static bool Allows(BirthStatus status, BirthPlace place, string? race)
        => Allows(status, place) && (race is null || (status is BirthStatus.Royal or BirthStatus.Noble ? place.Race == race : place.RaceOdds.GetValueOrDefault(race) > 0));

    /// <summary>在已經跑完前史的世界裡出生。</summary>
    public static NewLife Born(DemoObserverWorld world, NewLifeOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(options);
        var draw = new Draws(options.Seed, world.CommittedWeeks, options.StartNumber);
        var places = BirthPlaces(world);
        if (options.SettlementId is { } wanted && places.All(p => p.SettlementId != wanted))
            throw new InvalidOperationException($"聚落 #{wanted} 不存在、已成遺跡或沒有人，不能在那裡出生。");
        if (options.Race is { } wantedRace && !RaceProfile.Names.Contains(wantedRace))
            throw new InvalidOperationException($"沒有種族「{wantedRace}」，可選：{string.Join("、", RaceProfile.Names)}。");
        var candidates = places.Where(p => options.SettlementId is null || p.SettlementId == options.SettlementId).ToList();

        BirthStatus status;
        if (options.Status is { } chosen)
        {
            if (!candidates.Any(p => Allows(chosen, p, options.Race)))
                throw new InvalidOperationException(options.SettlementId is null
                    ? $"這個世界目前沒有可以出生為「{options.Race}{BirthStatuses.Name(chosen)}」的地方。"
                    : $"這個聚落不能出生為「{options.Race}{BirthStatuses.Name(chosen)}」。");
            status = chosen;
        }
        else
        {
            var open = Enum.GetValues<BirthStatus>().Where(s => candidates.Any(p => Allows(s, p, options.Race))).ToList();
            if (open.Count == 0)
                throw new InvalidOperationException(options.Race is null ? "這個世界目前沒有任何可以出生的地方。" : $"這個世界目前沒有{options.Race}可以出生的地方。");
            status = draw.Weighted(open, BirthStatuses.RandomWeight);
        }

        var allowed = candidates.Where(p => Allows(status, p, options.Race)).ToList();
        // 【TEMP】一般人出身依人口加權（大聚落出生的人多；自選種族時乘上這個種族在當地的比例）；王族、貴族在符合的家庭中平均抽。
        var noble = status is BirthStatus.Royal or BirthStatus.Noble;
        var place = noble
            ? allowed[draw.Next(allowed.Count)]
            : draw.Weighted(allowed, p => (int)Math.Min(options.Race is { } r ? p.Population * p.RaceOdds.GetValueOrDefault(r) / 1000 + 1 : p.Population, int.MaxValue));
        // 族-10：種族——自選的照選；否則王族、貴族是統治家族的種族，一般人依當地的種族比例抽。
        var raceName = options.Race ?? (noble || place.RaceOdds.Count(kv => kv.Value > 0) <= 1 ? place.Race : draw.Weighted(place.RaceOdds.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(), k => place.RaceOdds[k]));
        var race = RaceProfile.Of(raceName);

        var sex = options.Sex ?? (draw.Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male);
        var names = DemoNameTempSettings.Current;
        BirthParent father, mother;
        string family;
        string? claim = null;
        int? rank = null;
        DemoSuccessionLaw? law = null;
        if (status is BirthStatus.Royal or BirthStatus.Noble)
        {
            var leader = place.Leader!;
            family = DemoNames.FamilyOf(leader.Name);
            claim = status == BirthStatus.Royal ? $"{place.Name}王位" : $"{place.Name}領袖之位";
            law = world.SuccessionLawOf(place.SettlementId);
            var (blood, line) = Bloodline(draw, leader, place, status, family, sex, law, race);
            rank = line;
            var spouseSex = blood.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male;
            var spouseAge = Math.Clamp(blood.Age + draw.Next(11) - 5, ParentMinAgeOf(race), ParentMaxAgeOf(race, spouseSex));
            var spouse = new BirthParent(draw.PersonName(spouseSex, draw.Pick(names.Family)), spouseSex, spouseAge, 0,
                spouseSex == DemoTempSex.Female ? $"嫁進{family}家" : $"入贅{family}家"); // 生-6：嫁進統治家族的那一位（原本只寫「配偶」）
            (father, mother) = blood.Sex == DemoTempSex.Male ? (blood, spouse) : (spouse, blood);
        }
        else
        {
            family = draw.Pick(names.Family);
            var job = BirthStatuses.Name(status);
            // 【TEMP】一般人的父母：人類父 18～40、母 18～37 歲，其他種族照 族-4 換算。
            father = new BirthParent(draw.PersonName(DemoTempSex.Male, family), DemoTempSex.Male, race.Years(ParentMinAge + draw.Next(FatherMaxAge - ParentMinAge - 14)), 0, job);
            mother = new BirthParent(draw.PersonName(DemoTempSex.Female, family), DemoTempSex.Female, race.Years(ParentMinAge + draw.Next(MotherMaxAge - ParentMinAge - 7)), 0, job);
        }

        var given = string.IsNullOrWhiteSpace(options.GivenName) ? null : options.GivenName.Trim();
        var name = given is null ? draw.PersonName(sex, family) : $"{given}·{family}";
        for (var i = 0; given is null && i < 8 && (name == father.Name || name == mother.Name); i++)
            name = draw.PersonName(sex, family); // 人-1（2027-01-01 讀完整人生：「艾琳·賽斯，埃里克·賽斯與艾琳·賽斯的女兒」）：你不和父母同名

        var (_, birthMonth, birthDay) = DateOf(checked(world.CommittedWeeks * 7));

        var player = new PlayerCharacter(name, sex, race.Name, status, CurrentYear(world), birthMonth, birthDay,
            place.SettlementId, place.Name, father, mother) { Claim = claim, SuccessionRank = rank, SuccessionLaw = law?.Name, SettlementTier = place.Tier };
        return new NewLife(world, player, Opening(world, player, place));
    }

    /// <summary>企劃書 生-8：開場文字。</summary>
    public static IReadOnlyList<string> Opening(DemoObserverWorld world, PlayerCharacter player, BirthPlace place)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(place);
        var child = player.Sex == DemoTempSex.Male ? "兒子" : "女兒";
        var lines = new List<string>
        {
            $"第 {player.BirthYear} 年 {player.BirthMonth} 月 {player.BirthDayOfMonth} 日，你出生了。",
            $"你是{player.Name}，{player.Race}，{BirthStatuses.Name(player.Status)}出身，{player.Father.Name}與{player.Mother.Name}的{child}。",
            $"父親：{Describe(player.Father)}",
            $"母親：{Describe(player.Mother)}",
        };
        if (player.Claim is not null)
        {
            lines.Add(player.SuccessionRank is { } rank
                ? $"你身上流著統治家族的血。依{player.SuccessionLaw}，你是{player.Claim}的第 {rank} 順位繼承人。"
                : $"你身上流著統治家族的血，但依{player.SuccessionLaw}，你沒有{player.Claim}的繼承權。");
        }
        // 生-8（2026-12-25 遊玩反饋）：地名、國度、統治者與世界近況不在開場一次丟出來——之後在事件裡慢慢認識，也可以在史書、地圖頁看。
        return lines;
    }

    /// <summary>統治家族裡的一員（只為了排繼承順位；歷史引擎只登記在任的領袖）。</summary>
    private sealed record Kin(DemoTempSex Sex, int Age, IReadOnlyList<Kin> Children, bool IsPlayer = false);

    /// <summary>
    /// 企劃書 生-5、生-10、生-11、權-3：決定統治家族那一方的父或母，並依領地的繼承法算出玩家出生時的順位（null＝沒有繼承權）。
    /// 統治者的其他子女、叔伯與他們的孩子在這裡依抽選補齊（【TEMP】人數與年齡）。
    /// </summary>
    private static (BirthParent Blood, int? Rank) Bloodline(Draws draw, DemoRepresentative leader, BirthPlace place, BirthStatus status,
        string family, DemoTempSex playerSex, DemoSuccessionLaw law, RaceProfile race)
    {
        var age = place.LeaderAge;
        var minAge = ParentMinAgeOf(race);
        int MaxAge(DemoTempSex s) => ParentMaxAgeOf(race, s);
        var title = status == BirthStatus.Royal ? "國度的統治者" : $"{place.Name}的領袖";
        var player = new Kin(playerSex, 0, Array.Empty<Kin>(), IsPlayer: true);
        if (age >= minAge && age <= MaxAge(leader.Sex))
        {
            // 統治者本人是父母：繼承人是統治者的子女（玩家的兄姊＋玩家）。
            var children = OlderChildren(draw, minAge, age).Append(player).ToList();
            return (new BirthParent(leader.Name, leader.Sex, age, leader.Id, title), RankOf(law, children));
        }
        var sex = draw.Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male;
        if (age > MaxAge(leader.Sex))
        {
            // 統治者太老：父或母是統治者的第 k 個孩子；統治者其他較年長的子女各自可能已有孩子。
            var hi = Math.Max(minAge, Math.Min(MaxAge(sex), age - minAge - 2));
            var parentAge = minAge + draw.Next(hi - minAge + 1);
            var k = 1 + draw.Next(3);
            var line = new List<Kin>();
            for (var j = 1; j < k; j++)
            {
                var elderAge = Math.Min(age - minAge, parentAge + 2 * (k - j));
                line.Add(new Kin(draw.Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male, elderAge, OlderChildren(draw, minAge, elderAge)));
            }
            line.Add(new Kin(sex, parentAge, OlderChildren(draw, minAge, parentAge).Append(player).ToList()));
            var child = sex == DemoTempSex.Male ? "兒子" : "女兒";
            var parent = new BirthParent(draw.PersonName(sex, family), sex, parentAge, 0, $"{leader.Name}的第 {k} 個孩子，{child}");
            return (parent, RankOf(law, line));
        }
        // 統治者還未成年、沒有後代：父或母是統治者的叔父或姑母，這一支是統治者之後的繼承人。
        var uncleAge = minAge + draw.Next(race.Years(ParentMinAge + 13) - minAge);
        var relation = sex == DemoTempSex.Male ? "叔父" : "姑母";
        var uncle = new Kin(sex, uncleAge, OlderChildren(draw, minAge, uncleAge).Append(player).ToList());
        return (new BirthParent(draw.PersonName(sex, family), sex, uncleAge, 0, $"{title}{leader.Name}的{relation}"), RankOf(law, new[] { uncle }));
    }

    /// <summary>【TEMP】父母已有的孩子（父母越年長越可能有，0～3 個；性別隨機、年齡由大到小）。</summary>
    private static List<Kin> OlderChildren(Draws draw, int minAge, int parentAge)
    {
        var count = draw.Next(Math.Min(4, (parentAge - minAge) / 4 + 1));
        var room = Math.Max(1, parentAge - minAge);
        return Enumerable.Range(0, count)
            .Select(i => new Kin(draw.Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male, Math.Max(1, room - i * 2 - draw.Next(2)), Array.Empty<Kin>()))
            .ToList();
    }

    /// <summary>權-3：依繼承法排出繼承人順序，回傳玩家的順位（1 起算；沒有繼承權＝null）。</summary>
    private static int? RankOf(DemoSuccessionLaw law, IReadOnlyList<Kin> heirs)
    {
        // 限男／限女：另一性別的人與他的後代都沒有繼承權。
        IEnumerable<Kin> Eligible(IEnumerable<Kin> kin) => kin.Where(k => law.Allows(k.Sex));
        var order = new List<Kin>();
        if (law.Order == DemoSuccessionOrder.Seniority)
        {
            var all = new List<Kin>();
            void Collect(IEnumerable<Kin> kin)
            {
                foreach (var k in Eligible(kin))
                {
                    all.Add(k);
                    Collect(k.Children);
                }
            }
            Collect(heirs);
            order.AddRange(all.OrderBy(k => law.SexRank(k.Sex)).ThenByDescending(k => k.Age));
        }
        else
        {
            void Walk(IEnumerable<Kin> kin)
            {
                var sorted = Eligible(kin).OrderBy(k => law.SexRank(k.Sex));
                foreach (var k in law.Order == DemoSuccessionOrder.Youngest ? sorted.ThenBy(k => k.Age) : sorted.ThenByDescending(k => k.Age))
                {
                    order.Add(k);
                    Walk(k.Children);
                }
            }
            Walk(heirs);
        }
        var index = order.FindIndex(k => k.IsPlayer);
        return index < 0 ? null : index + 1;
    }

    private static string Describe(BirthParent parent)
        => $"{parent.Name}（{parent.Age} 歲，{parent.Description}）";

    /// <summary>出生抽選：歷史引擎的實體局部亂數（CHARACTER 流），命名空間與世界本身的抽選分開。</summary>
    private sealed class Draws
    {
        private readonly EntityLocalRandom _random;
        private ulong _index;

        public Draws(ulong seed, int week, ulong startNumber)
            => _random = EntityLocalRandom.Create(RngRegistry.Create(seed), EntityId.From(checked((ulong)week + 1UL)), RngStreams.Character,
                startNumber == 0 ? RngNamespace : $"{RngNamespace}#{startNumber}"); // 世-11：開局序號另成一組抽選

        public int Next(int count)
        {
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            return (int)(_random.GetUInt64(_index++) % (ulong)count);
        }

        public T Pick<T>(IReadOnlyList<T> items) => items[Next(items.Count)];

        public T Weighted<T>(IReadOnlyList<T> items, Func<T, int> weight)
        {
            var total = items.Sum(i => (long)Math.Max(0, weight(i)));
            if (total <= 0)
                return Pick(items);
            var roll = (long)(_random.GetUInt64(_index++) % (ulong)total);
            foreach (var item in items)
            {
                roll -= Math.Max(0, weight(item));
                if (roll < 0)
                    return item;
            }
            return items[^1];
        }

        public string PersonName(DemoTempSex sex, string family)
        {
            var settings = DemoNameTempSettings.Current;
            var given = sex == DemoTempSex.Female ? settings.FemaleGiven : settings.MaleGiven;
            for (var attempt = 0; attempt < 16; attempt++)
            {
                var name = $"{Pick(given)}·{family}";
                if (DemoNames.Length(name) <= settings.MaxLength)
                    return name;
            }
            return $"{given.OrderBy(g => g.Length).First()}·{family}";
        }
    }
}
