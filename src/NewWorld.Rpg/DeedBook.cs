using System.Text.Json;
using System.Text.Json.Serialization;

namespace NewWorld.Rpg;

/// <summary>介-29：功績簿裡的一筆——第一次達成這個偉業的人與那一年。</summary>
public sealed record DeedRecord(string Holder, string Race, int Year);

/// <summary>
/// 介-29：功績簿——跨人生的偉業收集（參照 BitLife 收集緞帶）。換人生、換世界、刪存檔都留著。
/// 每個偉業只記第一次達成的人；一生結束時記進去，回傳這一生第一次達成的偉業（墓碑畫面標「新！」）。
/// </summary>
public sealed class DeedBook
{
    public const string FileName = "deed_book.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>偉業名稱 → 第一次達成的人。</summary>
    public Dictionary<string, DeedRecord> Deeds { get; init; } = new(StringComparer.Ordinal);

    /// <summary>活過幾個人生（結束的才算）。</summary>
    public int Lives { get; set; }

    /// <summary>收集到的偉業數（只算現在還有的偉業）。</summary>
    [JsonIgnore]
    public int Collected => LifeSession.DeedNames.Count(Deeds.ContainsKey);

    public static int Total => LifeSession.DeedNames.Count;

    /// <summary>讀功績簿；沒有檔案或檔案壞了就從空的開始。</summary>
    public static DeedBook Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<DeedBook>(File.ReadAllText(path), Json) is { } book)
                return new DeedBook { Deeds = new Dictionary<string, DeedRecord>(book.Deeds, StringComparer.Ordinal), Lives = book.Lives };
        }
        catch (JsonException)
        {
        }
        catch (IOException)
        {
        }
        return new DeedBook();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
    }

    /// <summary>把這一生的偉業記進去；回傳第一次達成的偉業（照達成順序）。</summary>
    public IReadOnlyList<string> Record(LifeSession session)
    {
        Lives++;
        var c = session.Character;
        var fresh = new List<string>();
        foreach (var deed in c.Deeds)
        {
            if (Deeds.ContainsKey(deed))
                continue;
            Deeds[deed] = new DeedRecord(c.Name, c.Birth.Race, session.Year);
            fresh.Add(deed);
        }
        return fresh;
    }
}
