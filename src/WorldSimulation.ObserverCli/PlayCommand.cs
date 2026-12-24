using System.Globalization;
using NewWorld.Rpg;

namespace WorldSimulation.ObserverCli;

/// <summary>
/// 第 03 步：純文字玩一生（企劃書 時-、態-、判-）。
/// 用法：--play [--auto random|first] [--max 選擇數] ＋ --new-life 的開局參數（--seed、--years、--map、--status、--sex、--settlement、--name、--from、--start）。
/// 不加 --auto 就從標準輸入讀數字（1 起算）；--auto 讓 CI 自動玩完一生。
/// </summary>
public static class PlayCommand
{
    public static int Run(IReadOnlyList<string> args, TextReader input, TextWriter output)
    {
        string? auto = null;
        var max = 5000;
        var rest = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "--auto" && i + 1 < args.Count && args[i + 1] is "random" or "first")
                auto = args[++i];
            else if (args[i] == "--max" && i + 1 < args.Count && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var m) && m > 0)
            {
                max = m;
                i++;
            }
            else
                rest.Add(args[i]);
        }
        if (!NewLifeCommand.TryStart(rest, output, out var life, out var options, out _, out var seconds))
            return seconds < 0 ? 2 : 3;
        var session = LifeSession.Start(life!, options);
        var pick = 0UL;
        while (true)
        {
            var prompt = session.Prompt;
            output.WriteLine();
            foreach (var line in prompt.Lead ?? Array.Empty<string>())
                output.WriteLine(LifeText.Plain(line)); // 介-32：過場在標題之前
            output.WriteLine($"【{prompt.Title}】");
            foreach (var line in prompt.Lines)
                output.WriteLine(LifeText.Plain(line));
            if (prompt.Choices.Count == 0)
                break;
            for (var i = 0; i < prompt.Choices.Count; i++)
            {
                var c = prompt.Choices[i];
                var text = LifeText.Plain(c.Text);
                output.WriteLine(c.Check is null ? $"  {i + 1}. {text}" : $"  {i + 1}. {text}　〔{LifeText.Plain(c.Check)}，成功率 {c.Chance:P0}〕");
            }
            if (session.ChoicesMade >= max)
            {
                output.WriteLine($"（已達 {max} 個選擇上限，停止。）");
                return 4;
            }
            int choice;
            if (auto is null)
            {
                output.Write("> ");
                var line = input.ReadLine();
                if (line is null)
                    return 0;
                if (!int.TryParse(line.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out choice) || choice < 1 || choice > prompt.Choices.Count)
                {
                    output.WriteLine($"請輸入 1～{prompt.Choices.Count}。");
                    continue;
                }
                choice--;
            }
            else
            {
                // 自動模式：first 一律選第一項；random 用固定的序列（可重現），不碰世界與人生的亂數。
                choice = auto == "first" ? 0 : (int)(unchecked(pick++ * 2654435761UL + 12345UL) % (ulong)prompt.Choices.Count);
            }
            output.WriteLine($"→ 選擇 {choice + 1}");
            foreach (var line in session.Choose(choice))
                output.WriteLine(LifeText.Plain(line));
        }
        output.WriteLine();
        output.WriteLine($"（共 {session.ChoicesMade} 個選擇）");
        return 0;
    }
}
