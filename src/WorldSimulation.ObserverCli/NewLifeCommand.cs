using System.Diagnostics;
using System.Globalization;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;

namespace WorldSimulation.ObserverCli;

/// <summary>
/// 第 02 步：無頭開一段新人生，印出開場（企劃書 生-）。也印前史耗時，供 世-6 決定預設地圖與前史年數。
/// 用法：--new-life [--seed N] [--years 1～1000] [--map small|medium|large|huge] [--status 農民…王族] [--sex 男|女] [--settlement 編號] [--name 名]
/// </summary>
public static class NewLifeCommand
{
    private const string Usage = "用法：--new-life [--seed N] [--years 1～1000] [--map small|medium|large|huge] [--status 農民|工匠|士兵|神職|商人|貴族|王族] [--sex 男|女] [--settlement 編號] [--name 名]";

    public static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        var options = new NewLifeOptions();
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
                case "--seed" when ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seed):
                    options = options with { Seed = seed };
                    break;
                case "--years" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var years) && years is >= 1 and <= 1000:
                    options = options with { PrehistoryYears = years };
                    break;
                case "--map" when Enum.TryParse<DemoMapSize>(value, ignoreCase: true, out var map) && Enum.IsDefined(map):
                    options = options with { MapSize = map };
                    break;
                case "--status" when BirthStatuses.TryParse(value, out var status):
                    options = options with { Status = status };
                    break;
                case "--sex" when value is "男" or "女":
                    options = options with { Sex = value == "男" ? DemoTempSex.Male : DemoTempSex.Female };
                    break;
                case "--settlement" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var settlement):
                    options = options with { SettlementId = settlement };
                    break;
                case "--name" when !string.IsNullOrWhiteSpace(value):
                    options = options with { GivenName = value };
                    break;
                default:
                    output.WriteLine(Usage);
                    return 2;
            }
        }

        var clock = Stopwatch.StartNew();
        NewLife life;
        try
        {
            life = NewLifeStarter.Start(options);
        }
        catch (InvalidOperationException e)
        {
            output.WriteLine($"無法出生：{e.Message}");
            return 3;
        }
        output.WriteLine($"=== 新的一生｜種子 {options.Seed}｜前史 {options.PrehistoryYears} 年｜地圖 {DemoMapSizes.Name(options.MapSize)}｜耗時 {clock.Elapsed.TotalSeconds:0.0} 秒 ===");
        foreach (var line in life.Opening)
            output.WriteLine(line);
        var places = NewLifeStarter.BirthPlaces(life.World);
        output.WriteLine();
        output.WriteLine("── 這個世界可選的出身（可出生的聚落數）──");
        output.WriteLine(string.Join("、", Enum.GetValues<BirthStatus>().Select(s => $"{BirthStatuses.Name(s)} {places.Count(p => NewLifeStarter.Allows(s, p))}")));
        return 0;
    }
}
