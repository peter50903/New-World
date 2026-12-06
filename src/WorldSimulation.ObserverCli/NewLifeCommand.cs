using System.Diagnostics;
using System.Globalization;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;

namespace WorldSimulation.ObserverCli;

/// <summary>
/// 第 02 步：無頭開一段新人生，印出開場（企劃書 生-）。也印前史耗時，供 世-6 決定預設地圖與前史年數。
/// 用法：--new-life [--seed N] [--years 1～1000] [--map small|medium|large|huge] [--status 農民…王族] [--sex 男|女] [--settlement 編號] [--name 名] [--from 世界庫存檔] [--start 開局序號]
/// </summary>
public static class NewLifeCommand
{
    private const string Usage = "用法：--new-life [--seed N] [--years 1～1000] [--map small|medium|large|huge] [--status 農民|工匠|士兵|神職|商人|貴族|王族] [--sex 男|女] [--settlement 編號] [--name 名] [--from 世界庫存檔] [--start 開局序號]";

    public static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        if (!TryStart(args, output, out var life, out var options, out var from, out var seconds))
            return life is null && seconds < 0 ? 2 : 3;
        output.WriteLine(from is null
            ? $"=== 新的一生｜種子 {options.Seed}｜前史 {options.PrehistoryYears} 年｜地圖 {DemoMapSizes.Name(options.MapSize)}｜耗時 {seconds:0.0} 秒 ==="
            : $"=== 新的一生｜世界庫 {Path.GetFileName(from)}｜開局序號 {options.StartNumber}｜耗時 {seconds:0.0} 秒 ===");
        foreach (var line in life!.Opening)
            output.WriteLine(line);
        var places = NewLifeStarter.BirthPlaces(life.World);
        output.WriteLine();
        output.WriteLine("── 這個世界可選的出身（可出生的聚落數）──");
        output.WriteLine(string.Join("、", Enum.GetValues<BirthStatus>().Select(s => $"{BirthStatuses.Name(s)} {places.Count(p => NewLifeStarter.Allows(s, p))}")));
        return 0;
    }

    /// <summary>解析開局參數並出生（--new-life 與 --play 共用）。失敗時 seconds＜0＝參數錯誤，否則＝無法出生。</summary>
    internal static bool TryStart(IReadOnlyList<string> args, TextWriter output, out NewLife? life, out NewLifeOptions options, out string? from, out double seconds)
    {
        life = null;
        seconds = -1;
        options = new NewLifeOptions();
        from = null;
        if (args.Count % 2 != 0)
        {
            output.WriteLine(Usage);
            return false;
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
                case "--from" when File.Exists(value):
                    from = value;
                    break;
                case "--start" when ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var start):
                    options = options with { StartNumber = start };
                    break;
                default:
                    output.WriteLine(Usage);
                    return false;
            }
        }

        var clock = Stopwatch.StartNew();
        try
        {
            // 世-11：從世界庫開局時直接讀檔。
            life = from is null ? NewLifeStarter.Start(options) : NewLifeStarter.Born(WorldLibrary.Load(from), options);
        }
        catch (InvalidOperationException e)
        {
            output.WriteLine($"無法出生：{e.Message}");
            seconds = 0;
            return false;
        }
        seconds = clock.Elapsed.TotalSeconds;
        return true;
    }
}
