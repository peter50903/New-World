using System.Globalization;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;

namespace WorldSimulation.ObserverCli;

/// <summary>
/// 參-11：自動試玩。用法：--playtest [--lives N] [--seed S] [--map small|large|vast] [--years N] [--parallel N] [--library 世界庫資料夾] [--out 報告.md]
/// 印出一行摘要；有 --out 就寫出完整報告（Markdown）。有崩潰時結束碼 1。
/// </summary>
public static class PlaytestCommand
{
    public static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        var options = new PlaytestOptions();
        string? outPath = null;
        for (var i = 0; i < args.Count; i++)
        {
            var value = i + 1 < args.Count ? args[i + 1] : null;
            switch (args[i])
            {
                case "--lives" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var lives) && lives is >= 1 and <= 100_000:
                    options = options with { Lives = lives };
                    i++;
                    break;
                case "--seed" when ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seed):
                    options = options with { Seed = seed };
                    i++;
                    break;
                case "--years" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var years) && years is >= 1 and <= 1000:
                    options = options with { PrehistoryYears = years };
                    i++;
                    break;
                case "--map" when value is "small" or "large" or "vast":
                    options = options with { MapSize = value switch { "large" => DemoMapSize.Large, "vast" => DemoMapSize.Vast, _ => DemoMapSize.Small } };
                    i++;
                    break;
                case "--live": // 參-11：會動的世界
                    options = options with { Live = true };
                    break;
                case "--rulers": // 參-11：君主開局
                    options = options with { Rulers = true };
                    break;
                case "--periods" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var periods) && periods is >= 0 and <= 1000:
                    options = options with { LivePeriods = periods };
                    i++;
                    break;
                case "--generations" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var generations) && generations is >= 1 and <= 50: // 參-14
                    options = options with { Generations = generations };
                    i++;
                    break;
                case "--parallel" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parallel) && parallel is >= 1 and <= 16: // 參-23
                    options = options with { Parallel = parallel };
                    i++;
                    break;
                case "--library" when value is not null: // 參-25：從世界庫開始
                    options = options with { LibraryDir = value };
                    i++;
                    break;
                case "--out" when value is not null:
                    outPath = value;
                    i++;
                    break;
                default:
                    output.WriteLine("用法：--playtest [--lives 1～100000] [--seed 非負整數] [--map small|large|vast] [--years 1～1000] [--live] [--rulers] [--periods 0～1000] [--generations 1～50] [--parallel 1～16] [--library 世界庫資料夾] [--out 報告.md]");
                    return 2;
            }
        }
        if (options.LibraryDir is { } dir)
        {
            try
            {
                Playtest.FindLibraryWorld(dir, options.Seed); // 參-25：先確認世界庫有這個種子
            }
            catch (FileNotFoundException e)
            {
                output.WriteLine(e.Message);
                return 2;
            }
        }
        var report = Playtest.Run(options, progress: Progress);
        void Progress(int i)
        {
            // 參-23：平行跑時 i＝跑完的人生數；一個一個跑時＝開始第 i 個之前已跑完的數。
            if (i > 0 && (options.Live ? i % 5 == 0 : i % 100 == 0))
                output.WriteLine($"……已模擬 {i} 個人生");
        }
        output.WriteLine(report.Summary);
        if (outPath is not null)
        {
            File.WriteAllText(outPath, report.ToMarkdown());
            output.WriteLine($"報告：{outPath}");
        }
        foreach (var crash in report.Crashes.Take(20))
            output.WriteLine($"崩潰：{crash}");
        return report.Crashes.Count == 0 ? 0 : 1;
    }
}
