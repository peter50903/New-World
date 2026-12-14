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
