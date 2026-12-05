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
    public const string RngNamespace = "NEWWORLD-BIRTH-v1";
    public const string Race = "人類";

    /// <summary>【TEMP】生-5：當父母的年齡範圍（父 18～55、母 18～45）。</summary>
    public const int ParentMinAge = 18;
    public const int FatherMaxAge = 55;
    public const int MotherMaxAge = 45;

    public static int ParentMaxAge(DemoTempSex sex) => sex == DemoTempSex.Male ? FatherMaxAge : MotherMaxAge;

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
            result.Add(new BirthPlace(s.Id, s.Name, world.ChronicleOf(s.Id).Tier, population, leader, age,
                RealmHead: heads.Contains(s.Id) && !liege.ContainsKey(s.Id)));
        }
        return result;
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
            _ => true,
        };
    }

    /// <summary>在已經跑完前史的世界裡出生。</summary>
    public static NewLife Born(DemoObserverWorld world, NewLifeOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(options);
        var draw = new Draws(options.Seed, world.CommittedWeeks);
        var places = BirthPlaces(world);
        if (options.SettlementId is { } wanted && places.All(p => p.SettlementId != wanted))
            throw new InvalidOperationException($"聚落 #{wanted} 不存在、已成遺跡或沒有人，不能在那裡出生。");
        var candidates = places.Where(p => options.SettlementId is null || p.SettlementId == options.SettlementId).ToList();

        BirthStatus status;
        if (options.Status is { } chosen)
        {
            if (!candidates.Any(p => Allows(chosen, p)))
                throw new InvalidOperationException(options.SettlementId is null
                    ? $"這個世界目前沒有可以出生為「{BirthStatuses.Name(chosen)}」的地方。"
                    : $"這個聚落不能出生為「{BirthStatuses.Name(chosen)}」。");
            status = chosen;
        }
        else
        {
            var open = Enum.GetValues<BirthStatus>().Where(s => candidates.Any(p => Allows(s, p))).ToList();
            if (open.Count == 0)
                throw new InvalidOperationException("這個世界目前沒有任何可以出生的地方。");
            status = draw.Weighted(open, BirthStatuses.RandomWeight);
        }

        var allowed = candidates.Where(p => Allows(status, p)).ToList();
        // 【TEMP】一般人出身依人口加權（大聚落出生的人多）；王族、貴族在符合的家庭中平均抽。
        var place = status is BirthStatus.Royal or BirthStatus.Noble
            ? allowed[draw.Next(allowed.Count)]
            : draw.Weighted(allowed, p => (int)Math.Min(p.Population, int.MaxValue));

        var sex = options.Sex ?? (draw.Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male);
        var names = DemoNameTempSettings.Current;
        BirthParent father, mother;
        string family;
        string? claim = null;
        int? rank = null;
        if (status is BirthStatus.Royal or BirthStatus.Noble)
        {
            var leader = place.Leader!;
            family = DemoNames.FamilyOf(leader.Name);
            claim = status == BirthStatus.Royal ? $"{place.Name}的王位" : $"{place.Name}的領袖之位";
            var (blood, line) = Bloodline(draw, leader, place, status, family);
            rank = line;
            var spouseSex = blood.Sex == DemoTempSex.Male ? DemoTempSex.Female : DemoTempSex.Male;
            var spouseAge = Math.Clamp(blood.Age + draw.Next(11) - 5, ParentMinAge, ParentMaxAge(spouseSex));
            var spouse = new BirthParent(draw.PersonName(spouseSex, draw.Pick(names.Family)), spouseSex, spouseAge, 0, "配偶");
            (father, mother) = blood.Sex == DemoTempSex.Male ? (blood, spouse) : (spouse, blood);
        }
        else
        {
            family = draw.Pick(names.Family);
            var job = BirthStatuses.Name(status);
            father = new BirthParent(draw.PersonName(DemoTempSex.Male, family), DemoTempSex.Male, ParentMinAge + draw.Next(FatherMaxAge - ParentMinAge - 14), 0, job);
            mother = new BirthParent(draw.PersonName(DemoTempSex.Female, family), DemoTempSex.Female, ParentMinAge + draw.Next(MotherMaxAge - ParentMinAge - 7), 0, job);
        }

        var given = string.IsNullOrWhiteSpace(options.GivenName) ? null : options.GivenName.Trim();
        var name = given is null ? draw.PersonName(sex, family) : $"{given}·{family}";

        var dayOfYear = Math.Max(0, checked(world.CommittedWeeks * 7) - 1) % DemoSettlementHistory.DaysPerYear;
        var month = 0;
        while (dayOfYear >= MonthDays[month])
            dayOfYear -= MonthDays[month++];

        var player = new PlayerCharacter(name, sex, Race, status, CurrentYear(world), month + 1, dayOfYear + 1,
            place.SettlementId, place.Name, father, mother) { Claim = claim, SuccessionRank = rank };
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
            $"出生地：{place.Name}（{BirthStatuses.TierName(place.Tier)}，約 {place.Population} 人）。",
            $"父親：{Describe(player.Father)}",
            $"母親：{Describe(player.Mother)}",
            world.RulerLine(place.SettlementId) is { Length: > 0 } ruler ? ruler : "這裡不屬於任何國度。",
        };
        if (player.Claim is not null && player.SuccessionRank is { } rank)
            lines.Add($"你身上流著統治家族的血，擁有{player.Claim}的繼承權，目前是第 {rank} 順位。");
        lines.AddRange(new[]
        {
            "",
            "── 世界近況 ──",
        });
        var saga = DemoSaga.Write(world);
        var last = -1;
        for (var i = 0; i < saga.Count; i++)
        {
            if (saga[i].StartsWith("卷 ", StringComparison.Ordinal))
                last = i;
        }
        lines.AddRange(last < 0 ? saga.Take(12) : saga.Skip(last).Take(12));
        return lines;
    }

    /// <summary>
    /// 企劃書 生-5、生-10、生-11：決定統治家族那一方的父或母，以及玩家出生時的繼承順位（平等長嗣繼承）。
    /// 歷史引擎只登記在任的領袖；其餘家族成員（統治者的其他子女、叔伯）在這裡依抽選補齊人數，名字只有玩家的父或母需要。
    /// </summary>
    private static (BirthParent Blood, int Rank) Bloodline(Draws draw, DemoRepresentative leader, BirthPlace place, BirthStatus status, string family)
    {
        var age = place.LeaderAge;
        var title = status == BirthStatus.Royal ? "國度的統治者" : $"{place.Name}的領袖";
        if (age >= ParentMinAge && age <= ParentMaxAge(leader.Sex))
        {
            // 統治者本人是父母：玩家前面只有自己的兄姊。
            return (new BirthParent(leader.Name, leader.Sex, age, leader.Id, title), OlderSiblings(draw, age) + 1);
        }
        var sex = draw.Next(2) == 0 ? DemoTempSex.Female : DemoTempSex.Male;
        if (age > ParentMaxAge(leader.Sex))
        {
            // 統治者太老：父或母是統治者的第 k 個孩子；前面每位兄姊一支（本人＋0～2 個後代）都排在前面。
            var hi = Math.Max(ParentMinAge, Math.Min(ParentMaxAge(sex), age - 20));
            var parentAge = ParentMinAge + draw.Next(hi - ParentMinAge + 1);
            var k = 1 + draw.Next(3);
            var earlier = 0;
            for (var j = 1; j < k; j++)
                earlier += 1 + draw.Next(3);
            var child = sex == DemoTempSex.Male ? "兒子" : "女兒";
            var parent = new BirthParent(draw.PersonName(sex, family), sex, parentAge, 0, $"{leader.Name}的{child}（第 {k} 個孩子）");
            return (parent, earlier + 1 + OlderSiblings(draw, parentAge) + 1);
        }
        // 統治者還未成年、沒有後代：父或母是統治者的叔父或姑母，這一支緊接在統治者之後。
        var uncleAge = ParentMinAge + draw.Next(13);
        var relation = sex == DemoTempSex.Male ? "叔父" : "姑母";
        var uncle = new BirthParent(draw.PersonName(sex, family), sex, uncleAge, 0, $"{title}{leader.Name}的{relation}");
        return (uncle, 1 + OlderSiblings(draw, uncleAge) + 1);
    }

    /// <summary>【TEMP】父母已有的孩子數（父母越年長越可能有）：0～3。</summary>
    private static int OlderSiblings(Draws draw, int parentAge) => draw.Next(Math.Min(4, (parentAge - ParentMinAge) / 4 + 1));

    private static string Describe(BirthParent parent)
        => $"{parent.Name}（{parent.Age} 歲，{parent.Description}{(parent.PersonId != 0 ? "，史書人物" : "")}）";

    /// <summary>出生抽選：歷史引擎的實體局部亂數（CHARACTER 流），命名空間與世界本身的抽選分開。</summary>
    private sealed class Draws
    {
        private readonly EntityLocalRandom _random;
        private ulong _index;

        public Draws(ulong seed, int week)
            => _random = EntityLocalRandom.Create(RngRegistry.Create(seed), EntityId.From(checked((ulong)week + 1UL)), RngStreams.Character, RngNamespace);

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
