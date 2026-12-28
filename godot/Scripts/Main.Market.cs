using System.Linq;
using Godot;
using NewWorld.Rpg;

namespace NewWorld.GodotClient;

/// <summary>New-World 市-1～市-7：功能列的「市集」——買賣、找老師、雇人、治療、解咒。</summary>
public partial class Main
{
    private const int MarketPage = 6;
    private Label _marketHeader = null!;
    private RichTextLabel _marketLog = null!;
    private VBoxContainer _marketList = null!;

    private Control MarketPageControl()
    {
        var box = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
        box.AddThemeConstantOverride("separation", 8);
        _marketHeader = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        box.AddChild(_marketHeader);
        _marketLog = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, FocusMode = FocusModeEnum.None };
        box.AddChild(_marketLog);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _marketList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _marketList.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_marketList);
        box.AddChild(scroll);
        return box;
    }

    private static string SectionName(string kind) => kind switch
    {
        "買" => "商人的貨",
        "賣" => "賣掉身上的東西（半價）",
        "學" => "找老師",
        "雇" => "雇人",
        "辭退" => "辭退雇來的人",
        "治療" => "找醫者、法師",
        "解咒" => "找神官",
        _ => kind,
    };

    /// <summary>市-1：打開市集頁（這一段第一次打開＝逛市集）。</summary>
    private void RefreshMarket()
    {
        foreach (var child in _marketList.GetChildren())
            child.QueueFree();
        if (_session is not { } session)
            return;
        // 時-10：市集要看這裡的世界（聚落大小、時局），背景先推進的世界先停下來，看完再接著推進。
        if (TimePassing)
        {
            _marketHeader.Text = "時光流逝中，等一下再逛市集。";
            _marketLog.Clear();
            return;
        }
        PausePreparing().Wait();
        try
        {
            ShowMarket(session);
        }
        finally
        {
            if (!_busy && !_awaitingContinue)
                StartPreparing();
        }
    }

    private void ShowMarket(LifeSession session)
    {
        if (!session.MarketOpen && !session.OpenMarket())
        {
            _marketHeader.Text = session.MarketClosedReason;
            _marketLog.Clear();
            return;
        }
        _marketHeader.Text = $"{session.MarketTitle}　身上 {session.Character.Gold} 金幣（滑鼠移到項目上看說明）";
        var offers = session.MarketOffers();
        string? section = null;
        for (var i = 0; i < offers.Count; i++)
        {
            var o = offers[i];
            if (o.Kind != section)
            {
                section = o.Kind;
                _marketList.AddChild(new Label { Text = $"── {SectionName(o.Kind)} ──", ThemeTypeVariation = "Dim" });
            }
            var free = o.Kind is "賣" or "辭退";
            var price = o.Kind switch { "辭退" => "", "賣" => $"　賣得 {o.Price} 金幣", _ => $"　{o.Price} 金幣" };
            var button = new Button
            {
                Text = $"{o.Name}{price}",
                TooltipText = o.Note,
                Alignment = HorizontalAlignment.Left,
                FocusMode = FocusModeEnum.None,
                Disabled = !free && o.Price > session.Character.Gold,
            };
            var index = i;
            button.Pressed += () => Deal(index);
            _marketList.AddChild(button);
        }
    }

    /// <summary>市-1～市-7：做一筆交易，結果寫在市集頁上面。</summary>
    private void Deal(int index)
    {
        if (_session is not { } session || _busy || TimePassing)
            return;
        PausePreparing().Wait(); // 時-10
        var lines = session.MarketDeal(index);
        _marketLog.Clear();
        _marketLog.AppendText(string.Join("\n", lines.Select(Rich)));
        RefreshMarket();
        RefreshStatus();
        RefreshItems();
        RefreshSheet();
    }

    /// <summary>冒煙測試：市集頁打得開，有東西可買。</summary>
    private bool MarketShowsGoods => _session is { MarketOpen: true } && _marketList.GetChildren().OfType<Button>().Any();
}
