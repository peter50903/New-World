using System.Diagnostics;
using System.Globalization;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;

namespace WorldSimulation.ObserverCli;

/// <summary>
/// 第 02-4 步：生成世界庫裡的一個世界（企劃書 世-8、世-9）。
/// 用法：--build-world --seed N [--map large] [--years 150] --out 資料夾
/// 會寫出 world-N.json.gz（壓縮存檔）與 world-N.meta.json（簡介），並試讀一次確認存檔可用。
/// </summary>
public static class WorldLibraryCommand
{
    private const string Usage = "用法：--build-world --seed N [--map small|medium|large|huge] [--years 1～1000] --out 資料夾";

    public static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        ulong? seed = null;
        var map = WorldLibrary.TempMapSize;
        var years = WorldLibrary.TempPrehistoryYears;
        string? outDir = null;
        if (args.Count % 2 != 0)
        {
            output.WriteLine(Usage);
            return 2;
        }
        for (var i = 0; i + 1 < args.Count; i += 2)
        {
            var value = args[i + 1];
            switch (args[i])
            {
                case "--seed" when ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var s):
                    seed = s;
                    break;
                case "--map" when Enum.TryParse<DemoMapSize>(value, ignoreCase: true, out var m) && Enum.IsDefined(m):
                    map = m;
                    break;
                case "--years" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var y) && y is >= 1 and <= 1000:
                    years = y;
                    break;
                case "--out" when !string.IsNullOrWhiteSpace(value):
                    outDir = value;
                    break;
                default:
                    output.WriteLine(Usage);
                    return 2;
            }
        }
        if (seed is null || outDir is null)
        {
            output.WriteLine(Usage);
            return 2;
        }

        Directory.CreateDirectory(outDir);
        var clock = Stopwatch.StartNew();
        var world = WorldLibrary.Generate(seed.Value, map, years);
        var generated = clock.Elapsed;
        var path = Path.Combine(outDir, WorldLibrary.FileNameOf(seed.Value));
        WorldLibrary.Save(world, path);
        var saved = clock.Elapsed;
        var loaded = WorldLibrary.Load(path);
        var loadTime = clock.Elapsed - saved;
        if (loaded.ExportTempSave() != world.ExportTempSave())
        {
            output.WriteLine("錯誤：存檔讀回後與原世界不同。");
            return 1;
        }
        var entry = WorldLibrary.Describe(world, seed.Value, map, years);
        File.WriteAllText(Path.Combine(outDir, $"world-{seed.Value}.meta.json"), WorldLibrary.IndexJson(new[] { entry }));
        output.WriteLine($"世界 {seed.Value}：{DemoMapSizes.Name(map)}地圖、前史 {years} 年｜生成 {generated.TotalSeconds:0} 秒、讀檔 {loadTime.TotalSeconds:0.0} 秒｜"
            + $"存檔 {new FileInfo(path).Length / 1024 / 1024.0:0.0} MB｜人口 {entry.Population}、聚落 {entry.Settlements}、國度 {entry.Realms}、{entry.Age}"
            + (entry.LargestRealm is null ? "" : $"、最大國度 {entry.LargestRealm}（{entry.LargestRealmSettlements} 處）"));
        return 0;
    }

    /// <summary>第 02-5 步：--load-world 世界庫存檔：讀一次並印出各階段耗時（讀檔加速用）。</summary>
    public static int LoadProfile(IReadOnlyList<string> args, TextWriter output)
    {
        if (args.Count != 1 || !File.Exists(args[0]))
        {
            output.WriteLine("用法：--load-world 世界庫存檔");
            return 2;
        }
        DemoPerf.Enabled = true;
        DemoPerf.Reset();
        DemoPerf.Begin();
        var clock = Stopwatch.StartNew();
        var world = WorldLibrary.Load(args[0]);
        output.WriteLine($"讀檔 {clock.Elapsed.TotalSeconds:0.0} 秒｜第 {NewLifeStarter.CurrentYear(world)} 年｜人口 {world.WorldPopulation}");
        output.WriteLine($"剖析：{DemoPerf.Describe()}");
        return 0;
    }

    /// <summary>--index 資料夾：把各世界的 meta 合成 index.json。</summary>
    public static int Index(IReadOnlyList<string> args, TextWriter output)
    {
        if (args.Count != 1 || !Directory.Exists(args[0]))
        {
            output.WriteLine("用法：--world-index 資料夾");
            return 2;
        }
        var entries = Directory.GetFiles(args[0], "world-*.meta.json").SelectMany(f => WorldLibrary.ReadIndex(File.ReadAllText(f))).ToList();
        File.WriteAllText(Path.Combine(args[0], WorldLibrary.IndexFileName), WorldLibrary.IndexJson(entries));
        output.WriteLine($"世界庫索引：{entries.Count} 個世界。");
        return 0;
    }
}
