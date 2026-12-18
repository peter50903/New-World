using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace WorldSimulation.Core.Rng;

/// <summary>
/// RNG v1 seed derivation. SHA256 over
/// UTF8("WSIM-RNG-v1") || 0x00 || UTF8(purpose) || 0x00 || UInt64LE(parentSeed) || UTF8(namespace);
/// the first 8 digest bytes read as a little-endian ulong.
/// </summary>
internal static class SeedDerivation
{
    private const string Prefix = "WSIM-RNG-v1";

    internal static ulong HistorySeed(ulong worldSeed) => Derive("HISTORY_SEED", worldSeed, string.Empty);

    internal static ulong WorldStream(ulong worldSeed, string streamId) => Derive("WORLD_STREAM", worldSeed, streamId);

    internal static ulong HistoryStream(ulong historySeed, string streamId) => Derive("HISTORY_STREAM", historySeed, streamId);

    /// <summary>
    /// New-World 第 47 步（效能）：同樣的輸入一定得到同樣的種子（純函數），算過的記起來；讀檔重建亂數登記表時
    /// 每一天都要把每條亂數流的種子重算一次。只留最近用到的（超過上限就清空重來），每條執行緒各一份。
    /// </summary>
    [ThreadStatic] private static Dictionary<(string Purpose, ulong Parent, string Ns), ulong>? _derived;

    /// <summary>種子快取的上限（筆；只影響速度，不影響結果）。</summary>
    internal const int DerivedCacheLimit = 4096;

    internal static ulong Derive(string purpose, ulong parentSeed, string ns)
    {
        var cache = _derived ??= new Dictionary<(string, ulong, string), ulong>();
        if (cache.TryGetValue((purpose, parentSeed, ns), out var known))
            return known;
        if (cache.Count >= DerivedCacheLimit)
            cache.Clear();
        return cache[(purpose, parentSeed, ns)] = Compute(purpose, parentSeed, ns);
    }

    private static ulong Compute(string purpose, ulong parentSeed, string ns)
    {
        var prefix = Encoding.UTF8.GetBytes(Prefix);
        var purposeBytes = Encoding.UTF8.GetBytes(purpose);
        var nsBytes = Encoding.UTF8.GetBytes(ns);

        var input = new byte[prefix.Length + 1 + purposeBytes.Length + 1 + 8 + nsBytes.Length];
        var offset = 0;
        prefix.CopyTo(input, offset); offset += prefix.Length;
        input[offset++] = 0x00;
        purposeBytes.CopyTo(input, offset); offset += purposeBytes.Length;
        input[offset++] = 0x00;
        BinaryPrimitives.WriteUInt64LittleEndian(input.AsSpan(offset, 8), parentSeed); offset += 8;
        nsBytes.CopyTo(input, offset);

        var digest = SHA256.HashData(input);
        return BinaryPrimitives.ReadUInt64LittleEndian(digest.AsSpan(0, 8));
    }
}
