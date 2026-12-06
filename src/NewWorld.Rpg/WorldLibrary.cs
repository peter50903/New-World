using System.IO.Compression;
using System.Text;
using System.Text.Json;
using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>世界庫裡一個世界的簡介（企劃書 世-8），開局挑選時顯示。</summary>
public sealed record WorldLibraryEntry(
    ulong Seed,
    string MapSize,
    int PrehistoryYears,
    int Year,
    long Population,
    int Settlements,
    int Realms,
    string Age,
    string? LargestRealm,
    int LargestRealmSettlements,
    string FileName)
{
    /// <summary>世-13：存檔檔案（壓縮後）的 SHA-256，生成時完整讀回驗證後才寫入；遊戲讀檔時一致就走快速讀檔。</summary>
    public string Sha256 { get; init; } = "";
}

/// <summary>
/// 第 02-4 步：預製世界庫（企劃書 世-7～世-12）。世界存成 gzip 壓縮的歷史引擎存檔；讀回後與直接跑出來的世界完全相同
/// （歷史引擎的存檔本身有版本與校驗碼，版本不符一律拒讀，世-10）。
/// </summary>
public static class WorldLibrary
{
    /// <summary>【TEMP】世-8：世界庫的世界數、地圖、前史年數。</summary>
    public const int TempWorldCount = 30;
    public const DemoMapSize TempMapSize = DemoMapSize.Vast; // 選單上的「大」（程式的 Large 在選單上叫「中」）
    public const int TempPrehistoryYears = 150;

    public const string IndexFileName = "index.json";

    public static string FileNameOf(ulong seed) => $"world-{seed}.json.gz";

    /// <summary>生成一個世界並跑完前史（不含出生）。</summary>
    public static DemoObserverWorld Generate(ulong seed, DemoMapSize mapSize, int prehistoryYears)
    {
        if (prehistoryYears is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(prehistoryYears), "前史年數須在 1～1000 年之間。");
        var world = new DemoObserverWorld(WorldRecipe.ForSeeds(seed, null, mapSize), DemoWeeklyTempConfig.LivingForagingSample);
        var days = checked(prehistoryYears * DemoSettlementHistory.DaysPerYear);
        for (var d = 0; d < days; d++)
            world.AdvanceOneDay();
        return world;
    }

    public static void Save(DemoObserverWorld world, string path)
    {
        ArgumentNullException.ThrowIfNull(world);
        using var file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionLevel.SmallestSize);
        var bytes = Encoding.UTF8.GetBytes(world.ExportTempSave());
        gzip.Write(bytes, 0, bytes.Length);
    }

    /// <summary>完整驗證讀檔。</summary>
    public static DemoObserverWorld Load(string path) => DemoObserverWorld.ImportTempSave(ReadJson(path));

    /// <summary>
    /// 世-13：從世界庫讀檔。檔案雜湊與索引記錄相同＝與生成時驗證過的內容逐位元組相同，略過重複驗證；
    /// 不同（或索引沒有雜湊）就完整驗證。
    /// </summary>
    public static DemoObserverWorld LoadFromLibrary(string path, WorldLibraryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var json = ReadJson(path);
        return entry.Sha256.Length > 0 && string.Equals(Sha256Of(path), entry.Sha256, StringComparison.OrdinalIgnoreCase)
            ? DemoObserverWorld.ImportPreverifiedTempSave(json)
            : DemoObserverWorld.ImportTempSave(json);
    }

    public static string Sha256Of(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(file)).ToLowerInvariant();
    }

    private static string ReadJson(string path)
    {
        using var file = File.OpenRead(path);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>世-8：世界簡介。</summary>
    public static WorldLibraryEntry Describe(DemoObserverWorld world, ulong seed, DemoMapSize mapSize, int prehistoryYears)
    {
        ArgumentNullException.ThrowIfNull(world);
        var places = NewLifeStarter.BirthPlaces(world);
        var liege = world.Realms().Liege;
        int Top(int id)
        {
            for (var guard = 0; guard < 64 && liege.TryGetValue(id, out var up); guard++)
                id = up;
            return id;
        }
        var realms = places.GroupBy(p => Top(p.SettlementId)).Where(g => g.Count() > 1).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList();
        var largest = realms.FirstOrDefault();
        return new WorldLibraryEntry(seed, DemoMapSizes.Name(mapSize), prehistoryYears, NewLifeStarter.CurrentYear(world),
            world.WorldPopulation, places.Count, realms.Count, DemoAges.Name(world.Age),
            largest is null ? null : places.First(p => p.SettlementId == largest.Key).Name, largest?.Count() ?? 0, FileNameOf(seed));
    }

    public static string IndexJson(IEnumerable<WorldLibraryEntry> entries)
        => JsonSerializer.Serialize(entries.OrderBy(e => e.Seed).ToArray(), new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        });

    public static IReadOnlyList<WorldLibraryEntry> ReadIndex(string json)
        => JsonSerializer.Deserialize<WorldLibraryEntry[]>(json) ?? Array.Empty<WorldLibraryEntry>();
}
