namespace NewWorld.Rpg;

/// <summary>
/// 介-30：場景小圖的分類。戰鬥中是戰場（對手是龍時是龍）；其他事件先看標題、再看事件內文，照順序找第一個出現的關鍵字；
/// 都沒有、人生重心、一生結束時是村莊。介面依這裡的名字畫圖。
/// </summary>
public static class SceneKind
{
    public const string Default = "村莊";
    public const string Battle = "戰場";
    public const string Dragon = "龍";

    /// <summary>關鍵字表（照順序，先找到的算）。</summary>
    public static readonly IReadOnlyList<(string Scene, string[] Words)> Table = new (string, string[])[]
    {
        (Dragon, new[] { "龍" }),
        ("地城", new[] { "地城", "洞穴", "洞窟", "遺跡", "地底", "地窖", "墓穴", "礦坑" }),
        ("墓地", new[] { "墓", "亡靈", "屍", "幽靈", "鬼魂", "喪禮", "葬禮", "送葬", "死靈" }),
        ("神殿", new[] { "神殿", "教會", "祭司", "神父", "修道", "禱告", "祈禱", "女神", "祭壇", "聖徽", "朝聖", "神明", "神諭" }),
        ("酒館", new[] { "酒館", "旅店", "麥酒", "酒杯", "醉", "吟遊" }),
        ("渡口", new[] { "渡口", "擺渡", "渡船", "渡河", "渡頭" }),
        ("港口", new[] { "港", "船", "海", "碼頭", "水手", "漁" }),
        ("市集", new[] { "市集", "商人", "商隊", "買賣", "攤", "貨", "商行", "生意", "店" }),
        (Battle, new[] { "戰爭", "戰場", "軍隊", "圍城", "士兵", "出征", "傭兵", "決鬥", "交手", "比武", "兵", "戰事", "盜匪", "搶", "襲擊", "劫" }),
        ("書房", new[] { "書", "學院", "法師", "魔法", "法術", "學徒", "卷軸", "研究", "學者", "咒", "巫" }),
        ("城堡", new[] { "城堡", "王宮", "宮廷", "國王", "女王", "領主", "貴族", "騎士", "朝會", "王座", "加冕", "王位", "爵", "公主", "王子", "國" }),
        ("荒野", new[] { "森林", "荒野", "山", "野外", "狼", "獵", "路上", "旅途", "河", "草原", "遠行", "野獸", "怪物", "熊", "林" }),
    };

    /// <summary>全部場景的名字（介面要每一張都畫得出來）。</summary>
    public static IReadOnlyList<string> All { get; } = new[] { Default }.Concat(Table.Select(x => x.Scene)).Distinct().ToArray();

    /// <summary>依標題與內文分類（文字裡的上色標記要先去掉）。</summary>
    public static string Classify(string title, string text, bool fight)
    {
        if (fight)
            return title.Contains(Dragon, StringComparison.Ordinal) || text.Contains(Dragon, StringComparison.Ordinal) ? Dragon : Battle;
        foreach (var source in new[] { title, text })
        {
            foreach (var (scene, words) in Table)
            {
                if (words.Any(w => source.Contains(w, StringComparison.Ordinal)))
                    return scene;
            }
        }
        return Default;
    }

    /// <summary>【TEMP】介-30：寫著這些字的事件是夜裡、黃昏（其他是白天）。</summary>
    public static readonly IReadOnlyList<string> NightWords = new[] { "夜裡", "夜晚", "深夜", "半夜", "午夜", "入夜", "夜色", "夜空", "今夜", "那夜", "霧夜", "夜半", "月光", "星光", "燈火", "火把", "月亮" };

    public static readonly IReadOnlyList<string> DuskWords = new[] { "黃昏", "傍晚", "夕陽", "日落", "晚霞", "暮色", "天快黑" };

    /// <summary>介-30：白天、黃昏、夜晚（看標題與內文）。</summary>
    public static string TimeOf(string text)
        => NightWords.Any(w => text.Contains(w, StringComparison.Ordinal)) ? "夜晚" : DuskWords.Any(w => text.Contains(w, StringComparison.Ordinal)) ? "黃昏" : "白天";

    /// <summary>每個月的天數（世界曆，第 1 天是 1 月 1 日）。</summary>
    private static readonly int[] MonthDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    /// <summary>介-30：世界日 → 季節（3～5 月春、6～8 月夏、9～11 月秋、12～2 月冬）；內文寫著雪就是冬天。</summary>
    public static string SeasonOf(int worldDay, string text)
    {
        if (text.Contains('雪'))
            return "冬";
        var day = ((worldDay - 1) % 365 + 365) % 365;
        var month = 0;
        while (month < 11 && day >= MonthDays[month])
            day -= MonthDays[month++];
        return (month + 1) switch
        {
            3 or 4 or 5 => "春",
            6 or 7 or 8 => "夏",
            9 or 10 or 11 => "秋",
            _ => "冬",
        };
    }

    /// <summary>介-30：場景圖的樣子——哪一張、什麼時候、什麼季節、時局（戰爭、瘟疫、饑荒或空字串）、有沒有霧。</summary>
    public static SceneLook Look(LifeSession session)
    {
        var kind = Of(session);
        var prompt = session.Prompt;
        var text = session.Ended ? "" : LifeText.Plain(prompt.Title) + "\n" + (prompt.Lines.Count == 0 ? "" : LifeText.Plain(prompt.Lines[^1]));
        return new SceneLook(kind, TimeOf(text), SeasonOf(session.WorldDay, text), session.SceneTrouble, text.Contains('霧'));
    }

    /// <summary>現在畫面上的事件該用哪張圖。</summary>
    public static string Of(LifeSession session)
    {
        var prompt = session.Prompt;
        if (session.Ended || prompt.Title == "人生重心")
            return Default;
        // 事件的內文在最後一行；前面是世界新聞與「（N 歲）」，不看。戰鬥中整段都看（對手寫在前面）。
        var text = session.InFight ? string.Join("\n", prompt.Lines) : prompt.Lines.Count == 0 ? "" : prompt.Lines[^1];
        return Classify(LifeText.Plain(prompt.Title), LifeText.Plain(text), session.InFight);
    }
}

/// <summary>介-30：場景圖的樣子。</summary>
public sealed record SceneLook(string Kind, string Time, string Season, string Trouble, bool Fog);
