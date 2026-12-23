using System.Globalization;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;

namespace WorldSimulation.ObserverCli;

/// <summary>
/// 參-24：銜接檢查器——照「出身 × 人生重心」輪流玩完一生，列出不合身分、職業的事件、重心的事件佔多少、一直重複的事件。
/// 用法：--coherence [--lives N] [--seed N] [--map small|large|vast] [--years N] [--births 農民|貴族…] [--focuses 外出冒險|…] [--transcripts N] [--top N] [--out 檔名]
/// </summary>
public static class CoherenceCommand
{
    public static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        var options = new CoherenceOptions();
        string? outPath = null;
        for (var i = 0; i < args.Count; i++)
        {
            var value = i + 1 < args.Count ? args[i + 1] : null;
            switch (args[i])
            {
                case "--lives" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var lives) && lives is >= 1 and <= 10_000:
                    options = options with { Lives = lives };
                    i++;
                    break;
                case "--seed" when ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seed):
                    options = options with { Seed = seed };
                    i++;
                    break;
                case "--map" when value is "small" or "large" or "vast":
                    options = options with { MapSize = Enum.Parse<DemoMapSize>(value, ignoreCase: true) };
                    i++;
                    break;
                case "--years" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var years) && years is >= 1 and <= 1000:
                    options = options with { PrehistoryYears = years };
                    i++;
                    break;
                case "--transcripts" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var transcripts) && transcripts >= 0:
                    options = options with { Transcripts = transcripts };
                    i++;
                    break;
                case "--top" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var top) && top >= 1:
                    options = options with { Top = top };
                    i++;
                    break;
                case "--births" when value is not null:
                    var births = new List<BirthStatus>();
                    foreach (var name in value.Split('|'))
                    {
                        if (!BirthStatuses.TryParse(name, out var status))
                        {
                            output.WriteLine($"不認得的出身：{name}");
                            return 2;
                        }
                        births.Add(status);
                    }
                    options = options with { Births = births };
                    i++;
                    break;
                case "--focuses" when value is not null:
                    options = options with { Focuses = value.Split('|') };
                    i++;
                    break;
                case "--out" when value is not null:
                    outPath = value;
                    i++;
                    break;
                default:
                    output.WriteLine("用法：--coherence [--lives N] [--seed N] [--map small|large|vast] [--years N] [--births 農民|貴族…] [--focuses 外出冒險|…] [--transcripts N] [--top N] [--out 檔名]");
                    return 2;
            }
        }
        var report = Coherence.Run(options, progress: i => { if (i % 10 == 0) Console.Error.WriteLine($"第 {i + 1} 生…"); });
        if (outPath is null)
            output.Write(report);
        else
            File.WriteAllText(outPath, report);
        return 0;
    }
}
