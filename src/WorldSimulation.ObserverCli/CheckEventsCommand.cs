using NewWorld.Rpg;

namespace WorldSimulation.ObserverCli;

/// <summary>
/// 參-6：事件匯入檢查。用法：--check-events 資料夾
/// 讀資料夾裡的 events*.csv 與 event_options*.csv（例如 GPT 寫好的草稿），和內建事件庫合併後驗證，
/// 通過就列出各階段、各人生重心的事件數；不通過就用中文說明哪裡錯。
/// </summary>
public static class CheckEventsCommand
{
    public static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        if (args.Count != 1 || !Directory.Exists(args[0]))
        {
            output.WriteLine("用法：--check-events 資料夾（放 events*.csv 與 event_options*.csv）");
            return 2;
        }
        var events = Directory.GetFiles(args[0], "events*.csv").OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => (Path.GetFileName(f), File.ReadAllText(f))).ToList();
        var options = Directory.GetFiles(args[0], "event_options*.csv").OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => (Path.GetFileName(f), File.ReadAllText(f))).ToList();
        if (events.Count == 0 && options.Count == 0)
        {
            output.WriteLine("資料夾裡沒有 events*.csv 或 event_options*.csv。");
            return 2;
        }
        LifeCatalog catalog;
        try
        {
            catalog = LifeCatalog.LoadWithExtra(events, options);
        }
        catch (InvalidDataException e)
        {
            output.WriteLine($"✗ 檢查不通過：{e.Message}");
            return 1;
        }
        var builtIn = LifeCatalog.Default.Events.Count;
        output.WriteLine($"✓ 檢查通過：新增 {catalog.Events.Count - builtIn} 個事件，合計 {catalog.Events.Count} 個。");
        foreach (var g in catalog.Events.GroupBy(e => e.Stage + (e.Focus is null ? "" : "／" + e.Focus)).OrderBy(g => g.Key, StringComparer.Ordinal))
            output.WriteLine($"  {g.Key}：{g.Count()} 個");
        return 0;
    }
}
