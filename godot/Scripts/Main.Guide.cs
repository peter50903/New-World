using Godot;
using NewWorld.Rpg;

namespace NewWorld.GodotClient;

/// <summary>介-21：第一次玩的引導——「怎麼玩」說明頁與第一次遇到機制時的提示。</summary>
public partial class Main
{
    /// <summary>介-21：「怎麼玩」說明頁的內容。</summary>
    private static readonly string[] HowToPlay =
    {
        "[b]一生怎麼進行[/b]",
        "你從出生開始玩，一路活到死亡。童年和少年會遇到成長的事件；成年後每隔一段時間（人類約半年）選一次「人生重心」，決定接下來這段日子把心力放在哪裡。",
        "",
        "[b]事件與選項[/b]",
        "每個事件都有幾個選項。有的選項要檢定，會標出用什麼技能、成功率多少；成功率的顏色代表把握：綠色把握大、黃色一半一半、紅色很冒險。能力值、熟練的技能、身上的道具都會提高成功率。選完之後，結果下面的彩色標籤列出這次的變化（綠色變好、紅色變壞、金色是大事）。",
        "",
        "[b]戰鬥[/b]",
        "小衝突一下就分勝負，劣勢時還有一次逃跑的機會；重要的戰鬥一輪一輪選打法。勝算不高還硬打，死得快，贏了的回報也大；只打有把握的仗，就很難戰死。",
        "",
        "[b]善惡與名聲[/b]",
        "你做的每件事都會改變你的為人與名聲，但數字不會顯示。好名聲讓人信任你，惡名讓人怕你；有些選項只有好人、或只有壞人才看得到。",
        "",
        "[b]偉業與傳承[/b]",
        "「偉業」選單列出這個世界上能完成的偉業，重大的會寫進史書。死後可以選一個活著的子女接著玩，繼承家產、身分與一半的名聲；也可以在同一個世界開新的一生。",
        "",
        "[b]畫面與選單[/b]",
        "上面是狀態，左邊是場景與道具（滑鼠移到格子上看說明），右邊是故事與選項。下面的功能列打開選單：角色、道具、人物（先祖、父母、配偶、子女）、偉業、史書（世界大勢）、年表（你這一生的大事）、設定。",
        "",
        "[b]快捷鍵[/b]",
        "↑↓ 移動、Enter 決定，或數字鍵 1～9 直接選選項",
        "C 角色　I 道具　P 人物　D 偉業　H 史書　T 年表　O 設定　M 地圖　F 換人生重心　Esc 關閉選單或地圖",
        "開著「逐字」時，按任何鍵或點一下故事，先把文字顯示完。",
    };

    /// <summary>介-21：第一次遇到的機制與提示的話。</summary>
    private static readonly Dictionary<string, string> Tips = new()
    {
        ["開始"] = "下面的功能列可以打開角色、道具、人物等選單（也可以按 C、I、P……）；按 M 打開地圖；用 ↑↓ 和 Enter，或數字鍵 1～9 選選項。",
        ["人生重心"] = "人生重心決定接下來這段日子會遇到什麼事：營生賺錢、磨練戰技、外出冒險……每次都可以換。",
        ["檢定"] = "標了技能與成功率的選項要檢定。成功率綠色把握大、黃色一半一半、紅色很冒險；成功和失敗的結果不一樣。",
        ["戰鬥"] = "打起來了！勝算寫在選項上。情勢不對時可以逃跑——硬撐的人死得快，但打贏的回報也更大。",
        ["通緝"] = "你在這裡被通緝了。衛兵會找你麻煩；離開這個國度、自首，或等統治者換人，通緝就會解除。",
        ["死亡"] = "這一生結束了。可以選一個活著的子女接著玩（繼承人拿走家產與身分），或在同一個世界開新的一生。",
    };

    private bool _tipsOn = true;
    private HashSet<string> _tipsSeen = new(StringComparer.Ordinal);

    private void LoadTips()
    {
        _tipsOn = LoadSetting("tips", true);
        var config = new ConfigFile();
        _tipsSeen = config.Load(SettingsPath) == Error.Ok
            ? ((string)config.GetValue("ui", "tips_seen", "")).Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    private void SaveTipsSeen()
    {
        var config = new ConfigFile();
        config.Load(SettingsPath);
        config.SetValue("ui", "tips_seen", string.Join("|", _tipsSeen.Order(StringComparer.Ordinal)));
        config.Save(SettingsPath);
    }

    /// <summary>介-21：這個機制第一次出現就在故事紀錄插一行提示。</summary>
    private void Tip(string key)
    {
        if (!_tipsOn || !_tipsSeen.Add(key) || !Tips.TryGetValue(key, out var text))
            return;
        SaveTipsSeen();
        _log.AppendText($"[color=#{Pixel.Dim.ToHtml(false)}]【提示】{text}[/color]\n");
    }

    /// <summary>介-21：看這一次的畫面有哪些第一次出現的機制。</summary>
    private void TipsFor(LifeSession session, LifePrompt prompt)
    {
        if (prompt.Choices.Count == 0)
            Tip("死亡");
        if (prompt.Title == "人生重心")
            Tip("人生重心");
        if (session.InFight)
            Tip("戰鬥");
        else if (prompt.Choices.Any(c => c.Check is not null))
            Tip("檢定");
        if (session.WantedHere)
            Tip("通緝");
    }

    /// <summary>介-21：「怎麼玩」說明頁（蓋住整個畫面，按關閉回去）。</summary>
    private void ShowHowToPlay()
    {
        var layer = new PanelContainer();
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.AddThemeStyleboxOverride("panel", Pixel.Window(24, 16)); // 介-26
        AddChild(layer);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        layer.AddChild(column);
        column.AddChild(new Label { Text = "怎麼玩", ThemeTypeVariation = "HeaderLarge" });
        var text = new RichTextLabel { BbcodeEnabled = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        text.AppendText(string.Join("\n", HowToPlay).Replace("[b]", "[color=#f2c35b]").Replace("[/b]", "[/color]"));
        column.AddChild(text);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        column.AddChild(row);
        var close = new Button { Text = "知道了", CustomMinimumSize = new Vector2(160, 44) };
        close.Pressed += layer.QueueFree;
        row.AddChild(close);
        var reset = new Button { Text = "重新顯示提示", CustomMinimumSize = new Vector2(0, 44) };
        reset.Pressed += () =>
        {
            _tipsSeen.Clear();
            SaveTipsSeen();
            reset.Text = "提示會重新出現";
            reset.Disabled = true;
        };
        row.AddChild(reset);
    }

    /// <summary>介-21：「提示」開關。</summary>
    private CheckButton TipsToggle()
    {
        var tips = new CheckButton { Text = "提示", ButtonPressed = _tipsOn, FocusMode = FocusModeEnum.None };
        tips.Toggled += on =>
        {
            _tipsOn = on;
            SaveSetting("tips", on);
        };
        return tips;
    }
}
