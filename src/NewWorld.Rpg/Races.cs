using System.Globalization;
using System.Text.RegularExpressions;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>
/// 族-3、族-4、族-7～族-9：玩家種族。成年與壽命取自歷史引擎（02_種族），能力加值與種族特長在 config/rpg/races.csv。
/// RPG 裡用人類年齡寫的界線（成年 16、童年事件、老化、老死、事件的年齡條件）都照 族-4 換算成這個種族的年齡。
/// </summary>
public sealed record RaceProfile(string Id, string Name, int AdultAge, int Lifespan, IReadOnlyDictionary<string, int> Bonuses, string Feat)
{
    /// <summary>族-14：出生時擲的隱藏計數（例：龍人的龍血濃度「龍血=d100」→ 1～100）；null＝沒有。</summary>
    public (string Name, int Sides)? BirthCounter { get; init; }

    /// <summary>族-4 的人類基準（02_種族 RACE_HUMAN）。</summary>
    public static int HumanAdult => Human.AdultAge;
    public static int HumanLifespan => Human.Lifespan;

    /// <summary>人類年齡 → 這個種族的年齡。</summary>
    public int Years(int humanAge, bool roundUp = false)
        => DemoRaces.ConvertAge(humanAge, HumanAdult, HumanLifespan, AdultAge, Lifespan, roundUp);

    /// <summary>態-20：種族的輕微性格傾向。</summary>
    public IReadOnlyDictionary<string, int> Leans { get; init; } = new Dictionary<string, int>();

    /// <summary>這個種族的年齡相當於人類幾歲（事件的年齡條件、老化、老死都看這個）。</summary>
    public int HumanAge(int age) => DemoRaces.HumanAge(age, HumanAdult, HumanLifespan, AdultAge, Lifespan);

    /// <summary>族-9：成年後一個時段有幾個半年（半年 × 壽命 ÷ 75，取到半年、至少一個）。</summary>
    public int HalfYearsPerPeriod => Math.Max(1, (int)Math.Round((double)Lifespan / HumanLifespan, MidpointRounding.AwayFromZero));

    /// <summary>時段的說法（這半年、這一年、這一年半、這三年…）。</summary>
    public string PeriodName => HalfYearsPerPeriod switch
    {
        1 => "半年",
        2 => "一年",
        var n when n % 2 == 1 => $"{Chinese(n / 2)}年半",
        var n => $"{Chinese(n / 2)}年",
    };

    private static string Chinese(int n) => n switch
    {
        1 => "一", 2 => "兩", 3 => "三", 4 => "四", 5 => "五", 6 => "六", 7 => "七", 8 => "八", 9 => "九", 10 => "十",
        _ => n.ToString(CultureInfo.InvariantCulture),
    };

    private static readonly Lazy<IReadOnlyDictionary<string, RaceProfile>> Table = new(Load);

    public static IReadOnlyCollection<RaceProfile> All => Table.Value.Values.ToArray();

    /// <summary>可選的種族名稱（族-2 的順序）。</summary>
    public static IReadOnlyList<string> Names { get; } = DemoRaces.Playable.Select(DemoRaces.Name).ToArray();

    public static RaceProfile Human => Of(DemoRaces.Human);

    /// <summary>依 RaceID 或中文名稱找種族。</summary>
    public static RaceProfile Of(string raceIdOrName)
    {
        var id = DemoRaces.IdOf(raceIdOrName) ?? raceIdOrName;
        return Table.Value.TryGetValue(id, out var p) ? p : throw new ArgumentException($"沒有種族「{raceIdOrName}」，可選：{string.Join("、", Names)}。", nameof(raceIdOrName));
    }

    private static IReadOnlyDictionary<string, RaceProfile> Load()
    {
        var rows = Csv.ReadEmbedded("races.csv").ToDictionary(r => r["種族"], StringComparer.Ordinal);
        var result = new Dictionary<string, RaceProfile>(StringComparer.Ordinal);
        foreach (var id in DemoRaces.Playable)
        {
            var name = DemoRaces.Name(id);
            if (!rows.TryGetValue(name, out var row))
                throw new InvalidDataException($"races.csv 缺少種族「{name}」。");
            var rules = DemoHumanRulesSource.Load(id);
            var bonuses = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var part in row["加值"].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var m = Regex.Match(part, @"^(.+?)([+-]\d+)$");
                if (!m.Success || Rules.ParseAbility(m.Groups[1].Value) is null)
                    throw new InvalidDataException($"races.csv {name}：加值「{part}」要寫成「屬性±數字」。");
                bonuses[m.Groups[1].Value] = int.Parse(m.Groups[2].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            }
            (string, int)? counter = null;
            if (row.GetValueOrDefault("出生計數", "") is { Length: > 0 } bc)
            {
                var m = Regex.Match(bc, @"^(.+)=d(\d+)$");
                if (!m.Success)
                    throw new InvalidDataException($"races.csv {name}：出生計數「{bc}」要寫成「名稱=d面數」。");
                counter = (m.Groups[1].Value, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
            }
            // 態-20：種族的輕微性格傾向（秩序、勇敢、謙遜、清廉）。
            var leans = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var part in row.GetValueOrDefault("傾向", "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var m = Regex.Match(part, @"^(.+?)([+-]\d+)$");
                if (!m.Success || !Temperament.IsKey(m.Groups[1].Value))
                    throw new InvalidDataException($"races.csv {name}：傾向「{part}」要寫成「秩序、勇敢、謙遜或清廉±數字」。");
                leans[m.Groups[1].Value] = int.Parse(m.Groups[2].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            }
            result[id] = new RaceProfile(id, name, rules.AdultAgeYears, rules.TypicalLifespanYears, bonuses, row["特長"]) { BirthCounter = counter, Leans = leans };
        }
        return result;
    }
}

/// <summary>
/// 族-12：依種族替換的文字（config/rpg/race_text.csv：種族,鍵,文字）。事件文字寫 {族:鍵}；先找玩家的種族，再找「任何」。
/// </summary>
public static partial class RaceText
{
    private static readonly Lazy<Dictionary<(string Race, string Key), string>> Table = new(() =>
        Csv.ReadEmbedded("race_text.csv").ToDictionary(r => (r["種族"], r["鍵"]), r => r["文字"]));

    [GeneratedRegex(@"\{族:([^}]+)\}")]
    private static partial Regex Token();

    /// <summary>表裡有的鍵。</summary>
    public static IReadOnlySet<string> Keys { get; } = new HashSet<string>(Table.Value.Keys.Select(k => k.Key), StringComparer.Ordinal);

    /// <summary>文字裡用到的鍵。</summary>
    public static IEnumerable<string> KeysIn(string text) => Token().Matches(text).Select(m => m.Groups[1].Value);

    public static string Lookup(string race, string key)
        => Table.Value.TryGetValue((race, key), out var exact) ? exact : Table.Value.TryGetValue(("任何", key), out var any) ? any : "";

    public static string Fill(string text, string race) => Token().Replace(text, m => Lookup(race, m.Groups[1].Value));
}
