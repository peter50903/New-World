using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WorldSimulation.Core.Entity;
using WorldSimulation.Core.Rng;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>介-10：人生存檔裡角色的部分（世界另存一個檔）。</summary>
public sealed record LifeSaveData
{
    public int Version { get; init; } = LifeSave.Version;

    /// <summary>世界存檔（world.json.gz 解壓後的文字）的 SHA-256：相同就略過世界的重複驗證（同 世-13）。</summary>
    public string WorldSha256 { get; init; } = "";

    public ulong Seed { get; init; }
    public ulong StartNumber { get; init; }
    public PlayerCharacter Birth { get; init; } = null!;

    // 角色
    public int[] Talent { get; init; } = Array.Empty<int>();
    public int[] Trained { get; init; } = Array.Empty<int>();
    public int[] Aging { get; init; } = Array.Empty<int>();
    public string[] Proficiencies { get; init; } = Array.Empty<string>();
    public string[] Expertise { get; init; } = Array.Empty<string>();
    public string[] Flags { get; init; } = Array.Empty<string>();
    public string[] SeenEvents { get; init; } = Array.Empty<string>();
    public string[] Items { get; init; } = Array.Empty<string>();
    public string[] Followers { get; init; } = Array.Empty<string>();
    public string[] Feats { get; init; } = Array.Empty<string>();

    /// <summary>生-12：出生時挑的特質（舊存檔沒有＝空）。</summary>
    public string[] Traits { get; init; } = Array.Empty<string>();

    /// <summary>血-1：血脈（舊存檔沒有＝沒有血脈）。</summary>
    public string? Bloodline { get; init; }

    /// <summary>海-2、海-6：船與私掠許可（舊存檔沒有＝沒有）。</summary>
    public string? Ship { get; init; }
    public WantedRecord? Marque { get; init; }

    /// <summary>疫-1：這一生記下的瘟疫（舊存檔沒有＝0）。</summary>
    public int PlagueSettlement { get; init; }
    public int PlagueDay { get; init; }

    /// <summary>團-1：所屬騎士團的信仰編號（舊存檔沒有＝0）。</summary>
    public int KnightOrder { get; init; }

    /// <summary>商-1～商-6：商會、貨物、投資、放貸、分號、囤糧（舊存檔沒有＝沒有）。</summary>
    public string? House { get; init; }

    /// <summary>態-21：加入組織前的身分（舊存檔沒有＝空）。</summary>
    public Dictionary<string, string> RankBefore { get; init; } = new();
    public string? Cargo { get; init; }
    public int CargoUnits { get; init; }
    public long CargoCost { get; init; }
    public TradeStake[] Stakes { get; init; } = Array.Empty<TradeStake>();
    public TradeLoan[] Loans { get; init; } = Array.Empty<TradeLoan>();
    public int[] Branches { get; init; } = Array.Empty<int>();
    public int HoardSettlement { get; init; }
    public int HoardDay { get; init; }

    /// <summary>匠-1、匠-4、匠-5：行當、附魔（「道具|技能」）、傳說武具（「道具|名字」）（舊存檔沒有＝沒有）。</summary>
    public string? Craft { get; init; }
    public string[] Enchants { get; init; } = Array.Empty<string>();
    public string[] Relics { get; init; } = Array.Empty<string>();

    /// <summary>謀-1、謀-2：宮廷的職位與陰謀（舊存檔沒有＝沒有）。</summary>
    public string? Court { get; init; }

    /// <summary>組-1、組-5：效忠的組織、加入的日子、叛逃紀錄（舊存檔沒有＝空）。</summary>
    public string? Loyalty { get; init; }
    public Dictionary<string, int>? OrgJoined { get; init; }
    public List<DesertionSave>? Desertions { get; init; }
    public string? Scheme { get; init; }
    public int SchemeSeat { get; init; }
    public string? SchemeVictim { get; init; }

    /// <summary>教-3、教-4：邪教（舊存檔沒有＝不在邪教裡）。</summary>
    public CultSave? Cult { get; init; }
    public string? CultWritten { get; init; }
    public string[] Titles { get; init; } = Array.Empty<string>();

    /// <summary>戰-10：殘疾（舊存檔沒有＝沒有殘疾）。</summary>
    public string[] Disabilities { get; init; } = Array.Empty<string>();

    /// <summary>態-22：傷勢（舊存檔沒有＝沒有傷勢）。</summary>
    public InjurySave[] Injuries { get; init; } = Array.Empty<InjurySave>();

    /// <summary>業-4：達成的偉業（舊存檔沒有＝還沒有）。</summary>
    public string[] Deeds { get; init; } = Array.Empty<string>();
    public string[] Equipped { get; init; } = Array.Empty<string>();

    /// <summary>承-3：子女（舊存檔沒有＝沒有子女）。</summary>
    public ChildSave[] Children { get; init; } = Array.Empty<ChildSave>();

    /// <summary>承-9、承-10：配偶與先祖（舊存檔沒有＝未婚、沒有先祖）。</summary>
    public string? Spouse { get; init; }

    public AncestorInfo[] Ancestors { get; init; } = Array.Empty<AncestorInfo>();

    /// <summary>人-1：具名人物與人物用的亂數抽到第幾次（舊存檔沒有＝沒有人物）。</summary>
    public PersonSave[] People { get; init; } = Array.Empty<PersonSave>();

    public ulong PeopleDraws { get; init; }

    public int PeopleLastDay { get; init; }
    public Dictionary<string, int> Counters { get; init; } = new();
    public string Rank { get; init; } = "";
    public int Residence { get; init; }
    public WantedRecord[] Wanted { get; init; } = Array.Empty<WantedRecord>();
    public int Health { get; init; }
    public int MaxHealth { get; init; }
    public long Gold { get; init; }
    public int Morality { get; init; }
    public int Order { get; init; }
    public int Courage { get; init; }
    public int Humility { get; init; }
    public int Integrity { get; init; }
    public int GoodFame { get; init; }
    public int BadFame { get; init; }
    public string[] Biography { get; init; } = Array.Empty<string>();

    // 人生時鐘
    public int Days { get; init; }
    public ulong Draws { get; init; }
    public Dictionary<string, int> LastSeenDay { get; init; } = new();

    /// <summary>時-14、時-15：每個事件出現幾次、每種世界局勢上一次帶出事件的日子（舊存檔沒有＝空）。</summary>
    public Dictionary<string, int>? EventTimes { get; init; }

    public Dictionary<string, int>? FlagLastDay { get; init; }

    /// <summary>時-22：世界記號帶出、還沒過期的時局（「類:級」→ 到期日）、這一段有沒有戰火逼近（舊存檔沒有＝沒有時局）。</summary>
    public Dictionary<string, int>? SituationUntil { get; init; }

    public bool WarNear { get; init; }

    /// <summary>時-22：這一段附近有沒有在打仗（輕微；舊存檔沒有＝沒有）。</summary>
    public bool WarAround { get; init; }

    /// <summary>怨-2：這一生記下的民怨（起事的地方、扣忠誠的聚落、到期日；舊存檔沒有＝沒有）。</summary>
    public List<int[]>? Unrest { get; init; }

    /// <summary>怨-7：平了民怨的聚落，到哪一天以前不再算世界自己的民怨（舊存檔沒有＝沒有）。</summary>
    public Dictionary<int, int>? CalmedUntil { get; init; }

    /// <summary>時-5：沿用的人生重心、選的日子、玩家按了「換人生重心」（舊存檔沒有＝存檔時正在選）。</summary>
    public string? Focus { get; init; }

    public int FocusSinceDay { get; init; }

    /// <summary>承-20：上一次遇到邂逅的日子（舊存檔沒有＝-1）。</summary>
    public int LastCourtDay { get; init; } = -1;

    /// <summary>人-19：這一段出了大事的人（在人物清單裡的位置；沒有＝-1）。</summary>
    public int Troubled { get; init; } = -1;
    /// <summary>人-19：這一段的大事已經變成事件找上門了。</summary>
    public bool TroubleShown { get; init; }
    /// <summary>組-7：上次告假回家的日子、這一段是不是在探親。</summary>
    public int LastLeaveDay { get; init; }
    public bool OnLeave { get; init; }
    /// <summary>市-1、市-5：上次逛市集的日子、雇來的人與工錢（舊存檔沒有＝沒有）。</summary>
    public int MarketVisitDay { get; init; } = -1;

    /// <summary>線-9：正在走的大事線（舊存檔沒有＝不在線上）。</summary>
    public ArcState? Arc { get; init; }
    public Dictionary<string, int>? ArcEnded { get; init; }

    /// <summary>市-9：正在來訪的流浪商人（舊存檔沒有＝沒有）。</summary>
    public WandererSave? Wanderer { get; init; }

    /// <summary>時-25：記號拿到的日子（舊存檔沒有＝都不算剛開始的故事線）。</summary>
    public Dictionary<string, int>? MarkDays { get; init; }
    public Dictionary<string, int>? Hired { get; init; }
    public bool WantFocusChange { get; init; }

    /// <summary>介-10：存檔時畫面上的事件（null＝在選人生重心）。</summary>
    public EventScreenSave? Screen { get; init; }
    public string[] WorldFlags { get; init; } = Array.Empty<string>();
    public int LastNewsWeek { get; init; }
    public long Ruler { get; init; }
    public int BirthWorldDay { get; init; }
    public int WorldAheadDays { get; init; }
    public int AgedHumanYears { get; init; }
    public int ChoicesMade { get; init; }
}

/// <summary>
/// 介-10：人生存檔。只在輪到選人生重心時存（事件進行中不存）；存的是世界的現狀與角色的狀態，
/// 讀回後接著玩，結果和沒有中斷一樣（總綱法則 8）。檔案：life.json（角色）＋world.json.gz（世界）。
/// </summary>
public static class LifeSave
{
    /// <summary>第 2 版（2026-12-25）：屬性改成 1～20（判-1、判-11）。</summary>
    public const int Version = 2;
    public const string LifeFileName = "life.json";
    public const string WorldFileName = "world.json.gz";

    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>存成兩段文字：角色（JSON）與世界（歷史引擎的存檔 JSON）。</summary>
    public static (string Life, string World) Export(LifeSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var world = session.World.ExportTempSave();
        var data = session.ToSaveData() with { WorldSha256 = Sha256(world) };
        return (JsonSerializer.Serialize(data, Json), world);
    }

    public static LifeSession Import(string life, string world, LifeCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(life);
        ArgumentNullException.ThrowIfNull(world);
        var data = JsonSerializer.Deserialize<LifeSaveData>(life, Json) ?? throw new InvalidDataException("人生存檔是空的。");
        if (data.Version == 1)
            data = FromPercentScale(data);
        if (data.Version != Version)
            throw new InvalidDataException($"人生存檔的版本不符（存檔第 {data.Version} 版，目前第 {Version} 版）。");
        if (data.Birth is null || data.Talent.Length != 6 || data.Trained.Length != 6 || data.Aging.Length != 6)
            throw new InvalidDataException("人生存檔不完整。");
        var loaded = data.WorldSha256.Length > 0 && string.Equals(Sha256(world), data.WorldSha256, StringComparison.Ordinal)
            ? DemoObserverWorld.ImportPreverifiedTempSave(world)
            : DemoObserverWorld.ImportTempSave(world);
        return LifeSession.Restore(data, loaded, catalog ?? LifeCatalog.Default);
    }

    /// <summary>判-11：第 1 版存檔的屬性是 0～99——天賦＝（舊天賦－20）÷4＋3，鍛鍊與衰老÷5，四捨五入。</summary>
    internal static LifeSaveData FromPercentScale(LifeSaveData data)
    {
        static int Round(double x) => (int)Math.Round(x, MidpointRounding.AwayFromZero);
        return data with
        {
            Version = Version,
            Talent = data.Talent.Select(t => Math.Clamp(Round((t - 20) / 4.0) + 3, 1, Rules.ScoreCap(0))).ToArray(),
            Trained = data.Trained.Select(t => Round(t / 5.0)).ToArray(),
            Aging = data.Aging.Select(t => Round(t / 5.0)).ToArray(),
        };
    }

    /// <summary>存到資料夾（覆蓋）。先寫暫存檔再換名，存到一半中斷也不會弄壞舊存檔。</summary>
    public static void Save(LifeSession session, string folder)
    {
        var (life, world) = Export(session);
        Directory.CreateDirectory(folder);
        var worldTemp = Path.Combine(folder, WorldFileName + ".tmp");
        using (var file = File.Create(worldTemp))
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
        {
            var bytes = Encoding.UTF8.GetBytes(world);
            gzip.Write(bytes, 0, bytes.Length);
        }
        var lifeTemp = Path.Combine(folder, LifeFileName + ".tmp");
        File.WriteAllText(lifeTemp, life, Encoding.UTF8);
        File.Move(worldTemp, Path.Combine(folder, WorldFileName), overwrite: true);
        File.Move(lifeTemp, Path.Combine(folder, LifeFileName), overwrite: true);
    }

    public static bool Exists(string folder)
        => File.Exists(Path.Combine(folder, LifeFileName)) && File.Exists(Path.Combine(folder, WorldFileName));

    public static LifeSession Load(string folder, LifeCatalog? catalog = null)
    {
        using var file = File.OpenRead(Path.Combine(folder, WorldFileName));
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return Import(File.ReadAllText(Path.Combine(folder, LifeFileName), Encoding.UTF8), reader.ReadToEnd(), catalog);
    }

    /// <summary>介-13：存檔欄位的摘要（只讀角色檔，不讀世界；沒有存檔＝null）。</summary>
    public static SaveSummary? Peek(string folder)
    {
        if (!Exists(folder))
            return null;
        try
        {
            var data = JsonSerializer.Deserialize<LifeSaveData>(File.ReadAllText(Path.Combine(folder, LifeFileName), Encoding.UTF8), Json);
            if (data?.Birth is null)
                return null;
            return new SaveSummary(data.Birth.Name, data.Birth.Race, data.Days / DemoSettlementHistory.DaysPerYear, data.Rank,
                File.GetLastWriteTime(Path.Combine(folder, LifeFileName)));
        }
        catch (JsonException)
        {
            return new SaveSummary("（存檔已損壞）", "", 0, "", File.GetLastWriteTime(Path.Combine(folder, LifeFileName)));
        }
    }

    /// <summary>這一生結束時刪掉存檔（不能繼續已經死去的人生）。</summary>
    public static void Delete(string folder)
    {
        foreach (var name in new[] { LifeFileName, WorldFileName })
        {
            var path = Path.Combine(folder, name);
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}

public sealed partial class LifeSession
{
    /// <summary>介-10：現在可以存檔嗎（成年後輪到選人生重心，或畫面上是一個還沒選的事件；童年與戰鬥中不存）。</summary>
    public bool CanSave => !Ended && !_proceedPending && _childhood.Count == 0 && _fight is null && Age >= AdultYears
        && (_choosingFocus && _current is null && _pending.Count == 0 || !_choosingFocus && _current is not null);

    internal LifeSaveData ToSaveData()
    {
        if (!CanSave)
            throw new InvalidOperationException("只能在選人生重心或事件畫面上存檔。");
        var c = Character;
        return new LifeSaveData
        {
            Seed = _seed,
            StartNumber = _startNumber,
            Birth = c.Birth,
            Talent = (int[])c.Talent.Clone(),
            Trained = (int[])c.Trained.Clone(),
            Aging = (int[])c.Aging.Clone(),
            Proficiencies = c.Proficiencies.Order(StringComparer.Ordinal).ToArray(),
            Expertise = c.Expertise.Order(StringComparer.Ordinal).ToArray(),
            Flags = c.Flags.Order(StringComparer.Ordinal).ToArray(),
            SeenEvents = c.SeenEvents.Order(StringComparer.Ordinal).ToArray(),
            Items = c.Items.ToArray(),
            Followers = c.Followers.ToArray(),
            Feats = c.Feats.ToArray(),
            Traits = c.Traits.ToArray(),
            Cult = c.Cult is { } cult ? new CultSave(cult.Cult, cult.Role, cult.Name, cult.Real, cult.Revealed) : null,
            CultWritten = c.CultWritten,
            Bloodline = c.Bloodline,
            Ship = c.Ship,
            Marque = c.Marque,
            PlagueSettlement = c.PlagueSettlement,
            PlagueDay = c.PlagueDay,
            KnightOrder = c.KnightOrder,
            House = c.House,
            RankBefore = new Dictionary<string, string>(c.RankBefore, StringComparer.Ordinal),
            Cargo = c.Cargo,
            CargoUnits = c.CargoUnits,
            CargoCost = c.CargoCost,
            Stakes = c.Stakes.ToArray(),
            Loans = c.Loans.ToArray(),
            Branches = c.Branches.ToArray(),
            HoardSettlement = c.HoardSettlement,
            HoardDay = c.HoardDay,
            Craft = c.Craft,
            Enchants = c.Enchants.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}|{kv.Value}").ToArray(),
            Relics = c.Relics.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}|{kv.Value}").ToArray(),
            Court = c.Court,
            Loyalty = c.Loyalty,
            OrgJoined = new Dictionary<string, int>(c.OrgJoined),
            Desertions = c.Desertions.Select(d => new DesertionSave(d.Org, d.Realm, d.Day, d.Atoned)).ToList(),
            Scheme = c.Scheme,
            SchemeSeat = c.SchemeSeat,
            SchemeVictim = c.SchemeVictim,
            Titles = c.Titles.ToArray(),
            Disabilities = c.Disabilities.ToArray(),
            Injuries = c.Injuries.Select(i => new InjurySave(i.Name, i.Left)).ToArray(),
            Deeds = c.Deeds.ToArray(),
            Equipped = c.Equipped.ToArray(),
            Children = c.Children.Select(k => new ChildSave(k.Name, k.Sex, k.BirthWorldDay, k.Alive) { OtherParent = k.OtherParent, Standing = k.Standing, Bloodline = k.Bloodline }).ToArray(),
            Spouse = c.Spouse,
            Ancestors = c.Ancestors.ToArray(),
            People = c.People.Select(p => p.ToSave()).ToArray(),
            PeopleDraws = _peopleDraws,
            PeopleLastDay = _peopleLastDay,
            Counters = new Dictionary<string, int>(c.Counters, StringComparer.Ordinal),
            Rank = c.Rank,
            Residence = c.Residence,
            Wanted = c.Wanted.ToArray(),
            Health = c.Health,
            MaxHealth = c.MaxHealth,
            Gold = c.Gold,
            Morality = c.Morality,
            Order = c.Order,
            Courage = c.Courage,
            Humility = c.Humility,
            Integrity = c.Integrity,
            GoodFame = c.GoodFame,
            BadFame = c.BadFame,
            Biography = c.Biography.ToArray(),
            Days = _days,
            Draws = _draws,
            LastSeenDay = new Dictionary<string, int>(_lastSeenDay, StringComparer.Ordinal),
            EventTimes = new Dictionary<string, int>(_eventTimes, StringComparer.Ordinal),
            FlagLastDay = new Dictionary<string, int>(_flagLastDay, StringComparer.Ordinal),
            SituationUntil = new Dictionary<string, int>(_situationUntil, StringComparer.Ordinal),
            WarNear = _warNear,
            WarAround = _warAround,
            Unrest = _unrest.Select(m => new[] { m.Place, m.Target, m.Until }).ToList(),
            CalmedUntil = new Dictionary<int, int>(_calmedUntil),
            WorldFlags = _worldFlags.Order(StringComparer.Ordinal).ToArray(),
            LastNewsWeek = _lastNewsWeek,
            Ruler = _ruler,
            BirthWorldDay = _birthWorldDay,
            WorldAheadDays = _worldAheadDays,
            AgedHumanYears = _agedHumanYears,
            ChoicesMade = ChoicesMade,
            Focus = _focus,
            FocusSinceDay = _focusSinceDay,
            LastCourtDay = _lastCourtDay,
            Troubled = _troubled is null ? -1 : c.People.IndexOf(_troubled),
            TroubleShown = _troubleShown,
            LastLeaveDay = _lastLeaveDay,
            OnLeave = _onLeave,
            MarketVisitDay = _marketVisitDay,
            Arc = _arc,
            ArcEnded = new Dictionary<string, int>(ArcEndedDays),
            MarkDays = new Dictionary<string, int>(MarkDays),
            Wanderer = WandererNow is { } w ? new WandererSave(w.Day, w.Goods.ToArray(), w.Haggled, w.Verified) : null,
            Hired = new Dictionary<string, int>(c.Hired),
            WantFocusChange = _wantFocusChange,
            Screen = _current is { } e
                ? new EventScreenSave(e.Id, Prompt.Title, Prompt.Lines.ToArray(),
                    Prompt.Choices.Select(x => new ChoiceSave(x.Text, x.Check, x.Chance)).ToArray(),
                    _currentOptions.Select(o => o.No).ToArray(), _currentUses.ToArray(),
                    _bound is { } b ? c.People.IndexOf(b) : -1, _currentNewsText, _currentNewsPlace, _pending.Select(x => x.Id).ToArray(), _currentDisaster)
                : null,
        };
    }

    internal static LifeSession Restore(LifeSaveData data, DemoObserverWorld world, LifeCatalog catalog) => new(data, world, catalog);

    private LifeSession(LifeSaveData data, DemoObserverWorld world, LifeCatalog catalog)
    {
        World = world;
        _catalog = catalog;
        _seed = data.Seed;
        _startNumber = data.StartNumber;
        _birthWorldDay = data.BirthWorldDay;
        Race = RaceProfile.Of(data.Birth.Race);
        AdultYears = Race.Years(AdultAge, roundUp: true);
        _childhood = new Queue<(int Age, string Stage)>();
        _random = EntityLocalRandom.Create(RngRegistry.Create(data.Seed), EntityId.From(checked((ulong)Math.Max(1, data.Birth.SettlementId))),
            RngStreams.Character, $"{RngNamespace}#{data.StartNumber}");
        Character = new Character(data.Birth, (int[])data.Talent.Clone(), data.Gold)
        {
            Rank = data.Rank,
            Residence = data.Residence,
            // 態-2（2026-12-27）：舊存檔的健康是 0～100，照比例換成約 30。
            Health = data.MaxHealth > Injuries.TempBaseMaxHealth ? (data.Health * 3 + 9) / 10 : data.Health,
            MaxHealth = data.MaxHealth > Injuries.TempBaseMaxHealth ? Math.Max(3, (data.MaxHealth * 3 + 9) / 10) : data.MaxHealth,
            Morality = data.Morality,
            Order = data.Order,
            Courage = data.Courage,
            Humility = data.Humility,
            Integrity = data.Integrity,
            GoodFame = data.GoodFame,
            BadFame = data.BadFame,
        };
        var c = Character;
        data.Trained.CopyTo(c.Trained, 0);
        data.Aging.CopyTo(c.Aging, 0);
        c.Proficiencies.UnionWith(data.Proficiencies);
        c.Expertise.UnionWith(data.Expertise);
        c.Flags.UnionWith(data.Flags);
        c.SeenEvents.UnionWith(data.SeenEvents);
        c.Items.AddRange(data.Items);
        c.Followers.AddRange(data.Followers);
        c.Feats.AddRange(data.Feats);
        c.Traits.AddRange(data.Traits ?? Array.Empty<string>());
        if (data.Cult is { } cs && Cults.Of(cs.Cult) is not null && Cults.Roles.Contains(cs.Role))
            c.Cult = new CultState { Cult = cs.Cult, Role = cs.Role, Name = cs.Name, Real = cs.Real, Revealed = cs.Revealed };
        c.CultWritten = data.CultWritten ?? "";
        c.Bloodline = data.Bloodline is { } blood && Bloodlines.KindOf(blood) is not null ? blood : "";
        c.Ship = data.Ship is { } ship && Seafaring.Ships.ContainsKey(ship) ? ship : "";
        c.Marque = data.Marque;
        c.PlagueSettlement = data.PlagueSettlement;
        c.PlagueDay = data.PlagueDay;
        c.KnightOrder = data.KnightOrder;
        c.House = data.House ?? "";
        foreach (var (org, rank) in data.RankBefore ?? new())
        {
            if (SocialRank.IsRank(rank))
                c.RankBefore[org] = rank;
        }
        c.Cargo = data.Cargo is { } cargo && Trade.Goods.ContainsKey(cargo) ? cargo : "";
        c.CargoUnits = c.Cargo.Length == 0 ? 0 : data.CargoUnits;
        c.CargoCost = c.Cargo.Length == 0 ? 0 : data.CargoCost;
        c.Stakes.AddRange(data.Stakes ?? Array.Empty<TradeStake>());
        c.Loans.AddRange(data.Loans ?? Array.Empty<TradeLoan>());
        c.Branches.AddRange(data.Branches ?? Array.Empty<int>());
        c.HoardSettlement = data.HoardSettlement;
        c.HoardDay = data.HoardDay;
        c.Craft = data.Craft is { } trade && NewWorld.Rpg.Craft.Trades.ContainsKey(trade) ? trade : "";
        foreach (var pair in (data.Enchants ?? Array.Empty<string>()).Select(x => x.Split('|')).Where(x => x.Length == 2))
            c.Enchants[pair[0]] = pair[1];
        foreach (var pair in (data.Relics ?? Array.Empty<string>()).Select(x => x.Split('|')).Where(x => x.Length == 2))
            c.Relics[pair[0]] = pair[1];
        c.Court = data.Court is { } post && Court.Posts.Contains(post) ? post : "";
        c.Loyalty = data.Loyalty is { } loyal && Orgs.Of(loyal) is not null ? loyal : "";
        foreach (var (org, day) in data.OrgJoined ?? new Dictionary<string, int>())
            if (Orgs.Of(org) is not null)
                c.OrgJoined[org] = day;
        foreach (var d in data.Desertions ?? new List<DesertionSave>())
            if (Orgs.Of(d.Org) is not null)
                c.Desertions.Add(new DesertionRecord(d.Org, d.Realm, d.Day) { Atoned = d.Atoned });
        c.Scheme = data.Scheme is { } scheme && Court.Targets.Contains(scheme) ? scheme : "";
        c.SchemeSeat = c.Scheme.Length == 0 ? 0 : data.SchemeSeat;
        c.SchemeVictim = c.Scheme.Length == 0 ? "" : data.SchemeVictim ?? "";
        c.Titles.AddRange(data.Titles);
        c.Disabilities.AddRange(data.Disabilities);
        c.Injuries.AddRange((data.Injuries ?? Array.Empty<InjurySave>()).Select(i => new InjuryState { Name = i.Name, Left = i.Left }));
        c.Deeds.AddRange(data.Deeds);
        c.Equipped.AddRange(data.Equipped);
        c.Children.AddRange(data.Children.Select(k => new ChildInfo { Name = k.Name, Sex = k.Sex, BirthWorldDay = k.BirthWorldDay, Alive = k.Alive, OtherParent = k.OtherParent ?? "", Standing = k.Standing, Bloodline = k.Bloodline ?? "" }));
        c.Spouse = data.Spouse;
        c.Ancestors.AddRange(data.Ancestors);
        c.People.AddRange(data.People.Select(Person.FromSave));
        _peopleDraws = data.PeopleDraws;
        _peopleLastDay = data.People.Length == 0 ? data.Days : data.PeopleLastDay;
        foreach (var (k, v) in data.Counters)
            c.Counters[k] = v;
        c.Biography.AddRange(data.Biography);
        c.Wanted.AddRange(data.Wanted);
        _days = data.Days;
        _draws = data.Draws;
        foreach (var (k, v) in data.LastSeenDay)
            _lastSeenDay[k] = v;
        foreach (var (k, v) in data.EventTimes ?? new Dictionary<string, int>())
            _eventTimes[k] = v;
        foreach (var (k, v) in data.FlagLastDay ?? new Dictionary<string, int>())
            _flagLastDay[k] = v;
        foreach (var (k, v) in data.SituationUntil ?? new Dictionary<string, int>())
            _situationUntil[k] = v; // 時-22
        _warNear = data.WarNear;
        _warAround = data.WarAround;
        foreach (var m in data.Unrest ?? new List<int[]>())
            if (m.Length == 3)
                _unrest.Add(new UnrestMark(m[0], m[1], m[2]));
        foreach (var (place, until) in data.CalmedUntil ?? new Dictionary<int, int>())
            _calmedUntil[place] = until;
        _worldFlags.UnionWith(data.WorldFlags);
        _lastNewsWeek = data.LastNewsWeek;
        _ruler = data.Ruler;
        _worldAheadDays = data.WorldAheadDays;
        _agedHumanYears = data.AgedHumanYears;
        ChoicesMade = data.ChoicesMade;
        c.Recompute(Age, AdultYears, _catalog);
        _focus = data.Focus;
        _focusSinceDay = data.FocusSinceDay;
        _lastCourtDay = data.LastCourtDay;
        _troubled = data.Troubled >= 0 && data.Troubled < c.People.Count ? c.People[data.Troubled] : null; // 人-19
        _troubleShown = data.TroubleShown;
        _lastLeaveDay = data.LastLeaveDay;
        _onLeave = data.OnLeave;
        _marketVisitDay = data.MarketVisitDay;
        _arc = data.Arc; // 線-9
        RestoreArcEnded(data.ArcEnded);
        RestoreMarkDays(data.MarkDays);
        RestoreWanderer(data.Wanderer is { } w ? new WandererVisit { Day = w.Day, Goods = w.Goods.ToList(), Haggled = w.Haggled, Verified = w.Verified } : null);
        _marketOpen = _marketVisitDay >= 0 && _marketVisitDay == _days; // 市-1：存檔時正在逛
        foreach (var (name, wage) in data.Hired ?? new Dictionary<string, int>())
            if (c.Followers.Contains(name))
                c.Hired[name] = wage;
        _wantFocusChange = data.WantFocusChange;
        if (data.Screen is { } screen)
        {
            // 介-10：讀回事件畫面，一字不差（不重新抽人物、不重算選項）。
            var e = _catalog.Events.First(x => x.Id == screen.EventId);
            _current = e;
            _currentOptions = screen.OptionNos.Select(no => RestoreOption(e, no)).ToArray(); // 組-9
            _currentUses = screen.Uses.ToArray();
            _bound = screen.Bound >= 0 && screen.Bound < c.People.Count ? c.People[screen.Bound] : null;
            _currentNewsText = screen.NewsText;
            _currentNewsPlace = screen.NewsPlace;
            _currentDisaster = screen.Disaster;
            foreach (var id in screen.Pending)
                _pending.Enqueue(_catalog.Events.First(x => x.Id == id));
            Prompt = new LifePrompt(screen.Title, screen.Lines, screen.Choices.Select(x => new LifeChoice(x.Text, x.Check, x.Chance)).ToArray());
            return;
        }
        _choosingFocus = true;
        Prompt = FocusPrompt();
    }
}

/// <summary>介-10：存檔時畫面上的事件（畫面文字、選項對應、找上門的人、世界消息、還沒輪到的事件）。</summary>
public sealed record EventScreenSave(string EventId, string Title, string[] Lines, ChoiceSave[] Choices, int[] OptionNos, string?[] Uses,
    int Bound, string? NewsText, string? NewsPlace, string[] Pending, string? Disaster = null);

public sealed record ChoiceSave(string Text, string? Check, double? Chance);

/// <summary>市-9：一次流浪商人的來訪。</summary>
public sealed record WandererSave(int Day, WandererGood[] Goods, bool Haggled, bool Verified);

/// <summary>態-22：一處傷勢（還要幾段才好）。</summary>
public sealed record InjurySave(string Name, int Left);

/// <summary>承-3：存檔裡的一個孩子。</summary>
/// <summary>教-3：存檔裡的邪教。</summary>
public sealed record CultSave(string Cult, string Role, string Name, bool Real, bool Revealed);

public sealed record ChildSave(string Name, DemoTempSex Sex, int BirthWorldDay, bool Alive)
{
    // 承-12：舊存檔沒有＝不詳、正室所生。
    public string? OtherParent { get; init; }
    public int Standing { get; init; }
    public string? Bloodline { get; init; } // 血-6
}

/// <summary>介-13：存檔欄位的摘要。</summary>
public sealed record SaveSummary(string Name, string Race, int Age, string Rank, DateTime SavedAt);

/// <summary>組-5：存檔裡的一次叛逃。</summary>
public sealed record DesertionSave(string Org, int Realm, int Day, bool Atoned);
