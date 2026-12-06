using System.Collections.Immutable;
using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;

namespace WorldSimulation.Core.World.Demo;

/// <summary>
/// New-World 族-2～族-6：種族。開局的聚落群依地形抽種族；聚落人口的生死照主要種族（02_種族）；
/// 用人類年齡寫的界線依 族-4 換算。
/// </summary>
public static class DemoRaces
{
    public const string Human = "RACE_HUMAN";
    public const string Elf = "RACE_ELF";
    public const string Dwarf = "RACE_DWARF";
    public const string Orc = "RACE_ORC";
    public const string Demon = "RACE_DEMON";
    public const string Dragonborn = "RACE_DRAGONBORN";

    /// <summary>族-2：首批六族（依 02_種族 的 RaceID）。</summary>
    public static IReadOnlyList<string> Playable { get; } = new[] { Human, Elf, Dwarf, Orc, Demon, Dragonborn };

    private static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
    {
        [Human] = "人類", [Elf] = "精靈", [Dwarf] = "矮人", [Orc] = "獸人", [Demon] = "魔族", [Dragonborn] = "龍人"
    };

    /// <summary>種族的中文名稱（未知的 ID 原樣傳回）。</summary>
    public static string Name(string raceId) => Names.TryGetValue(raceId, out var n) ? n : raceId;

    /// <summary>中文名稱 → RaceID（找不到傳回 null）。</summary>
    public static string? IdOf(string name) => Names.FirstOrDefault(kv => kv.Value == name).Key;

    public const string Namespace = "TEMP-RACE-v1";

    /// <summary>
    /// 族-4：人類年齡 <paramref name="humanAge"/> 換成 <paramref name="race"/> 的年齡（成年前依成年年齡比例，成年後依成年到典型壽命的比例）。
    /// 人類換算後不變。
    /// </summary>
    public static int ConvertAge(int humanAge, DemoTempDemographyRules human, DemoTempDemographyRules race)
    {
        ArgumentNullException.ThrowIfNull(human);
        ArgumentNullException.ThrowIfNull(race);
        return ConvertAge(humanAge, human.AdultAgeYears, human.TypicalLifespanYears, race.AdultAgeYears, race.TypicalLifespanYears);
    }

    /// <summary>
    /// 族-4 的換算（數字版，給 RPG 用）。<paramref name="roundUp"/>＝向上取整（給「未滿」的上界用，例如育齡上限：
    /// 未滿人類上界的年齡換算後一定也未滿換算後的上界）；預設向下取整。
    /// </summary>
    public static int ConvertAge(int humanAge, int humanAdult, int humanLifespan, int raceAdult, int raceLifespan, bool roundUp = false)
    {
        if (humanAdult == raceAdult && humanLifespan == raceLifespan)
            return humanAge;
        long Div(long a, long b) => roundUp ? (a + b - 1) / b : a / b;
        if (humanAge < humanAdult)
            return (int)Div((long)humanAge * raceAdult, humanAdult);
        return checked(raceAdult + (int)Div((long)(humanAge - humanAdult) * (raceLifespan - raceAdult), humanLifespan - humanAdult));
    }

    /// <summary>族-4 的反向換算：某族年齡相當於人類幾歲（向下取整）。</summary>
    public static int HumanAge(int raceAge, int humanAdult, int humanLifespan, int raceAdult, int raceLifespan)
    {
        if (humanAdult == raceAdult && humanLifespan == raceLifespan)
            return raceAge;
        if (raceAge < raceAdult)
            return (int)((long)raceAge * humanAdult / raceAdult);
        return checked(humanAdult + (int)((long)(raceAge - raceAdult) * (humanLifespan - humanAdult) / (raceLifespan - raceAdult)));
    }

    /// <summary>族-5【TEMP】基礎權重。</summary>
    public static IReadOnlyList<(string Race, int Weight)> TempBaseWeights { get; } = new[]
    {
        (Human, 30), (Orc, 15), (Dwarf, 10), (Elf, 10), (Dragonborn, 6), (Demon, 6)
    };

    /// <summary>族-5：聚落群周圍（本格與八鄰格）的地形。</summary>
    public sealed record Terrain(bool Forest, bool River, bool Sea, bool Grassland, bool Hills);

    public static Terrain TerrainOf(DemoHexWorld map, IEnumerable<DemoSettlement> settlements)
    {
        ArgumentNullException.ThrowIfNull(map);
        var cells = settlements.SelectMany(s =>
        {
            var o = map.GetCell(s.Column, s.Row);
            return map.Neighbors(o).Prepend(o);
        }).ToList();
        return new Terrain(cells.Any(c => c.Terrain == DemoTerrain.Forest), cells.Any(c => c.MainWaterway && !c.Sea),
            cells.Any(c => c.Sea), cells.Any(c => c.Terrain == DemoTerrain.Grassland), cells.Any(c => c.Terrain == DemoTerrain.Hills));
    }

    /// <summary>族-5【TEMP】：依地形加權後的權重。</summary>
    public static IReadOnlyList<(string Race, int Weight)> WeightsFor(Terrain t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return TempBaseWeights.Select(x => (x.Race, x.Weight * (x.Race switch
        {
            Human => t.River ? 2 : 1,
            Orc => t.Grassland ? 2 : 1,
            Dwarf => t.Hills ? 4 : 1,
            Elf => t.Forest ? 4 : 1,
            Dragonborn => t.Sea ? 3 : 1,
            Demon => !t.Forest && !t.River ? 3 : 1,
            _ => 1
        }))).ToList();
    }

    /// <summary>依權重抽一個種族（<paramref name="raw"/> 為 64 位元抽樣值）。</summary>
    public static string Pick(IReadOnlyList<(string Race, int Weight)> weights, ulong raw)
    {
        ArgumentNullException.ThrowIfNull(weights);
        var pick = (long)(raw % (ulong)weights.Sum(w => w.Weight));
        foreach (var (race, weight) in weights)
        {
            if (pick < weight) return race;
            pick -= weight;
        }
        return weights[^1].Race;
    }

    /// <summary>
    /// 族-5：開局每個聚落群（與開局文化相同的分群）抽一個種族；群內聚落同族。
    /// 抽樣用世界種子 ECOLOGY_INIT 流的實體局部亂數（同一個世界種子，不同歷史種子的地盤相同）（實體＝群的序號，命名空間 <see cref="Namespace"/>；不推進計數器）。
    /// </summary>
    public static ImmutableSortedDictionary<int, string> Opening(DemoHexWorld map, DemoWorldSites sites, RngRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(registry);
        var result = ImmutableSortedDictionary.CreateBuilder<int, string>();
        var clusters = DemoCultures.OpeningClusters(map, sites);
        for (var i = 0; i < clusters.Count; i++)
        {
            var raw = EntityLocalRandom.Create(registry, EntityId.From((ulong)(i + 1)), RngStreams.EcologyInit, Namespace).GetUInt64(0);
            var race = Pick(WeightsFor(TerrainOf(map, clusters[i])), raw);
            foreach (var s in clusters[i])
                result[s.Id] = race;
        }
        return result.ToImmutable();
    }
}
