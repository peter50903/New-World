using Godot;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.GodotClient;

/// <summary>
/// 企劃書 介-1、介-2、時-10、介-23～介-26：像素時代風格的文字介面。開局畫面（世界來源、出生方式）→ 遊玩畫面
/// （狀態窗、場景窗、道具窗、訊息窗、指令窗、功能列與選單視窗）→ 一生結算。
/// 規則全在 NewWorld.Rpg；這裡只呈現 <see cref="LifeSession.Prompt"/> 並送出選擇。世界推進在背景執行緒，
/// 玩家閱讀與選擇時先算下一段世界（時-10「背景先算」）。
/// </summary>
public partial class Main : Control
{
    private static readonly string[] WorldChoices =
    {
        "世界庫：隨機一個大地圖世界（需先下載世界庫）",
        "全新生成：測試用小世界、前史 60 年（約 15 秒）",
        "全新生成：中地圖、前史 150 年（約 10 分鐘）",
        "全新生成：大地圖、前史 150 年（約 50 分鐘）",
    };

    private VBoxContainer _root = null!;
    private RichTextLabel _log = null!;
    private RichTextLabel _sheet = null!;
    private RichTextLabel _bag = null!;
    private RichTextLabel _deeds = null!;
    private RichTextLabel _history = null!;
    private RichTextLabel _timeline = null!;
    private RichTextLabel _family = null!;

    /// <summary>介-11：正在讀史書（讀的時候世界不能推進）。</summary>
    private Task? _digest;

    /// <summary>介-13：這一生存在第幾格。</summary>
    private int _slot = 1;

    /// <summary>介-12：字級（像素字在 24 最清楚）。</summary>
    private int _fontSize = TempFontDefault;

    /// <summary>【TEMP】介-12、介-13：字級範圍、預設與每次調整多少；存檔格數。</summary>
    private const int TempFontMin = 18, TempFontMax = 30, TempFontStep = 6, TempFontDefault = 24, TempSlots = 5;

    /// <summary>【TEMP】介-17：逐字顯示每秒幾個字；介-15：成功率多高算綠、算黃。</summary>
    private const double TempTypeSpeed = 80, TempOddsGood = 0.7, TempOddsFair = 0.4;

    /// <summary>介-17：逐字顯示開關、這一次從第幾個字開始、已經顯示了多少。</summary>
    private bool _typewriter;
    private int _typeFrom = -1;
    private double _typed;
    private bool _typing;
    private VBoxContainer _choices = null!;
    private LifeSession? _session;
    private Task? _prepare;
    private Task<(WorldLibraryEntry Entry, WorldSimulation.Core.World.DemoObserverWorld World)>? _preloadWorld;
    private ulong _preloadStart;
    private CancellationTokenSource? _prepareStop;
    private bool _busy;
    private string? _waitingText;
    private double _waited;
    private Label? _waitLabel;

    public override void _Ready()
    {
        _fontSize = LoadFontSize();
        _typewriter = LoadSetting("typewriter", false);
        _diceAnimation = LoadSetting("dice", true); // 介-33
        LoadTips(); // 介-21
        LoadScreen(); // 介-34
        Theme = Pixel.Build(_fontSize); // 介-23～介-26
        MigrateLegacySave();
        var back = new ColorRect { Color = Pixel.Back, MouseFilter = MouseFilterEnum.Ignore };
        back.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(back);
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
            margin.AddThemeConstantOverride(side, 14);
        AddChild(margin);
        _root = new VBoxContainer();
        _root.AddThemeConstantOverride("separation", Pixel.Gap);
        margin.AddChild(_root);

        if (System.Environment.GetEnvironmentVariable("NEW_WORLD_SMOKE") == "1")
        {
            _ = Smoke();
            return;
        }
        if (System.Environment.GetEnvironmentVariable("NEW_WORLD_SHOT") is { Length: > 0 } shots)
        {
            _ = Shots(shots);
            return;
        }
        ShowStart();
    }

    public override void _Process(double delta)
    {
        if (_typing)
        {
            _typed += delta * TempTypeSpeed;
            var total = _log.GetTotalCharacterCount();
            if (_typeFrom + (int)_typed >= total)
                FinishTyping();
            else
                _log.VisibleCharacters = _typeFrom + (int)_typed;
        }
        if (_waitLabel is null || _waitingText is null)
            return;
        _waited += delta;
        _waitLabel.Text = $"{_waitingText}（{_waited:0} 秒）";
    }

    /// <summary>
    /// 介-16、介-24、介-25：數字鍵或 ↑↓＋Enter 選選項；功能列的快捷鍵打開選單；逐字顯示時任何鍵先把文字顯示完。
    /// </summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        // 介-34：F11 切換全螢幕（開局畫面也可以）。
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 })
        {
            SetFullscreen(GetWindow().Mode != Window.ModeEnum.Fullscreen);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || _session is null)
            return;
        // 介-33：擲骰窗開著時，任意鍵跳到下一顆、Esc 全部跳過。
        if (DiceKey(key.Keycode))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        // 介-18：M 開關地圖、Esc 關地圖；地圖開著時不做別的事。
        if (MapOpen)
        {
            if (key.Keycode is Key.Escape or Key.M)
            {
                CloseMap();
                GetViewport().SetInputAsHandled();
            }
            else if (MapZoomKey(key.Keycode))
                GetViewport().SetInputAsHandled(); // 介-18 縮放
            return;
        }
        if (_typing)
        {
            FinishTyping();
            GetViewport().SetInputAsHandled();
            return;
        }
        // 介-25：選單開著時只能切換或關掉選單。
        var page = Array.FindIndex(Pages, x => x.Key == key.Keycode);
        if (PageOpen)
        {
            if (key.Keycode == Key.Escape)
                ClosePage();
            else if (page >= 0)
                OpenPage(page);
            GetViewport().SetInputAsHandled();
            return;
        }
        GetViewport().SetInputAsHandled();
        switch (key.Keycode)
        {
            case Key.F: // 介-22
                RequestFocusChange();
                return;
            case Key.M:
                _ = ToggleMap();
                return;
            case Key.Up:
                MoveCursor(-1);
                return;
            case Key.Down:
                MoveCursor(1);
                return;
            case Key.Enter or Key.KpEnter or Key.Space:
                Activate(_cursor);
                return;
        }
        if (page >= 0)
        {
            OpenPage(page);
            return;
        }
        var index = key.Keycode switch
        {
            >= Key.Key1 and <= Key.Key9 => (int)(key.Keycode - Key.Key1),
            >= Key.Kp1 and <= Key.Kp9 => (int)(key.Keycode - Key.Kp1),
            _ => -1,
        };
        if (index >= 0)
            Activate(index);
    }

    /// <summary>介-17：從第 from 個字開始逐字顯示（關著就直接顯示）。</summary>
    private void StartTyping(int from)
    {
        if (!_typewriter || from >= _log.GetTotalCharacterCount())
        {
            FinishTyping();
            return;
        }
        _typeFrom = from;
        _typed = 0;
        _typing = true;
        _log.VisibleCharacters = from;
        _choices.Visible = false;
    }

    private void FinishTyping()
    {
        _typing = false;
        _typeFrom = -1;
        if (_log is not null && IsInstanceValid(_log))
            _log.VisibleCharacters = -1;
        if (_choices is not null && IsInstanceValid(_choices))
            _choices.Visible = true;
    }

    /// <summary>介-15：成功率的顏色。</summary>
    private static Color OddsColor(double chance) => chance switch
    {
        >= TempOddsGood => Color.FromHtml("#7fd07f"),
        >= TempOddsFair => Pixel.Gold,
        _ => Pixel.Red,
    };

    // ── 開局 ──

    private void ShowStart()
    {
        Clear();
        _session = null;
        _commands.Clear();
        // 介-26：開局畫面也是一個視窗；內容多，可以捲動。
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _root.AddChild(Pixel.NewWindow(scroll, fill: true));
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(page);
        page.AddChild(new Label { Text = "New-World｜冒險人生", ThemeTypeVariation = "HeaderLarge" });
        page.AddChild(new Label { Text = "在一個有數百年歷史的世界裡出生，一路活到死亡。", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        // 介-21：怎麼玩。
        var help = new Button { Text = "怎麼玩", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        help.Pressed += ShowHowToPlay;
        // 介-29：功績簿。
        var book = new Button { Text = "功績簿", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        book.Pressed += ShowDeedBook;
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 10);
        buttons.AddChild(help);
        buttons.AddChild(book);
        page.AddChild(buttons);

        page.AddChild(FontButtons());

        // 介-10、介-13：存檔欄位——繼續或刪除。
        page.AddChild(new Label { Text = "── 存檔 ──", ThemeTypeVariation = "Gold" });
        for (var i = 1; i <= TempSlots; i++)
        {
            var slot = i;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            var peek = LifeSave.Peek(SlotFolder(slot));
            row.AddChild(new Label { Text = $"第 {slot} 格：{SlotText(peek)}", SizeFlagsHorizontal = SizeFlags.ExpandFill });
            if (peek is not null)
            {
                var resume = new Button { Text = "繼續" };
                resume.Pressed += () => _ = ResumeLife(slot);
                row.AddChild(resume);
                var delete = new Button { Text = "刪除" };
                delete.Pressed += () => Confirm($"確定要刪除第 {slot} 格的存檔（{peek.Name}）？刪了就找不回來。", () =>
                {
                    LifeSave.Delete(SlotFolder(slot));
                    ShowStart();
                });
                row.AddChild(delete);
            }
            page.AddChild(row);
        }

        page.AddChild(new Label { Text = "── 世界 ──", ThemeTypeVariation = "Gold" });
        var world = new OptionButton();
        foreach (var w in WorldChoices)
            world.AddItem(w);
        world.Selected = Directory.Exists(LibraryFolder) && File.Exists(Path.Combine(LibraryFolder, WorldLibrary.IndexFileName)) ? 0 : 1;
        page.AddChild(world);
        PreloadLibraryWorld(); // 介-3：玩家在開局畫面選出生方式的時候，世界庫的世界先在背景讀進來
        page.AddChild(new Label
        {
            ThemeTypeVariation = "Dim",
            Text = $"世界庫資料夾：{LibraryFolder}\n（從 GitHub Release「world-library-v123」下載 index.json 與 world-*.json.gz 放進這個資料夾）",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        page.AddChild(new Label { Text = "── 出生 ──", ThemeTypeVariation = "Gold" });
        var mode = new OptionButton();
        mode.AddItem("全部隨機");
        mode.AddItem("自選");
        page.AddChild(mode);
        var custom = new HBoxContainer();
        var race = new OptionButton();
        race.AddItem("種族隨機");
        foreach (var r in RaceProfile.Names)
            race.AddItem(r);
        var status = new OptionButton();
        status.AddItem("出身隨機");
        foreach (var s in Enum.GetValues<BirthStatus>())
            status.AddItem(BirthStatuses.Name(s));
        var sex = new OptionButton();
        sex.AddItem("性別隨機");
        sex.AddItem("男");
        sex.AddItem("女");
        var name = new LineEdit { PlaceholderText = "名字（留空隨機）", CustomMinimumSize = new Vector2(220, 0) };
        custom.AddChild(race);
        custom.AddChild(status);
        custom.AddChild(sex);
        custom.AddChild(name);
        custom.Visible = false;
        mode.ItemSelected += i => custom.Visible = i == 1;
        page.AddChild(custom);

        // 介-13：新的一生存到哪一格（預設第一個空格）。
        var slots = new OptionButton();
        var firstEmpty = 0;
        for (var i = 1; i <= TempSlots; i++)
        {
            var peek = LifeSave.Peek(SlotFolder(i));
            slots.AddItem($"存到第 {i} 格{(peek is null ? "（空）" : $"（覆蓋 {peek.Name}）")}");
            if (peek is null && firstEmpty == 0)
                firstEmpty = i;
        }
        slots.Selected = Math.Max(0, firstEmpty - 1);
        page.AddChild(slots);

        var start = new Button { Text = "開始這一生", CustomMinimumSize = new Vector2(0, 48) };
        start.Pressed += () =>
        {
            var slot = slots.Selected + 1;
            if (LifeSave.Peek(SlotFolder(slot)) is { } taken)
            {
                Confirm($"第 {slot} 格已經有 {taken.Name} 的人生，開始新的一生會把它蓋掉。確定嗎？", () => StartNew(slot));
                return;
            }
            StartNew(slot);
        };
        page.AddChild(start);

        void StartNew(int slot)
        {
            _slot = slot;
            var options = new NewLifeOptions { StartNumber = world.Selected == 0 && _preloadWorld is not null ? _preloadStart : (ulong)DateTime.UtcNow.Ticks };
            if (mode.Selected == 1)
            {
                options = options with
                {
                    Race = race.Selected == 0 ? null : RaceProfile.Names[race.Selected - 1],
                    Status = status.Selected == 0 ? null : (BirthStatus)(status.Selected - 1),
                    Sex = sex.Selected switch { 1 => DemoTempSex.Male, 2 => DemoTempSex.Female, _ => null },
                    GivenName = string.IsNullOrWhiteSpace(name.Text) ? null : name.Text.Trim(),
                };
            }
            _ = StartLife(world.Selected, options);
        }
    }

    // ── 介-12 字級、介-13 存檔欄位 ──

    private const string SettingsPath = "user://settings.cfg";

    /// <summary>介-12：2026-12-14 換成像素字，舊的字級（font_size）不沿用，改記在 font_px。</summary>
    private static int LoadFontSize()
    {
        var config = new ConfigFile();
        var size = config.Load(SettingsPath) == Error.Ok ? (int)config.GetValue("ui", "font_px", TempFontDefault) : TempFontDefault;
        return SnapFont(size);
    }

    private static int SnapFont(int size)
        => TempFontMin + (int)Math.Round((Math.Clamp(size, TempFontMin, TempFontMax) - TempFontMin) / (double)TempFontStep) * TempFontStep;

    private Control FontButtons()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(new Label { Text = "字級" });
        foreach (var (text, delta) in new[] { ("A－", -TempFontStep), ("A＋", TempFontStep) })
        {
            var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
            button.Pressed += () => SetFontSize(_fontSize + delta);
            row.AddChild(button);
        }
        _fontLabel = new Label { Text = $"{_fontSize}", ThemeTypeVariation = "Dim" };
        row.AddChild(_fontLabel);
        // 介-17：逐字顯示開關。
        var typing = new CheckButton { Text = "逐字", ButtonPressed = _typewriter, FocusMode = FocusModeEnum.None };
        typing.Toggled += on =>
        {
            _typewriter = on;
            SaveSetting("typewriter", on);
            if (!on && _typing)
                FinishTyping();
        };
        row.AddChild(typing);
        row.AddChild(TipsToggle()); // 介-21
        row.AddChild(DiceToggle()); // 介-33
        return row;
    }

    private static bool LoadSetting(string key, bool fallback)
    {
        var config = new ConfigFile();
        return config.Load(SettingsPath) == Error.Ok ? (bool)config.GetValue("ui", key, fallback) : fallback;
    }

    private static void SaveSetting(string key, bool value)
    {
        var config = new ConfigFile();
        config.Load(SettingsPath);
        config.SetValue("ui", key, value);
        config.Save(SettingsPath);
    }

    private void SetFontSize(int size)
    {
        _fontSize = SnapFont(size);
        Pixel.Resize(Theme, _fontSize);
        var config = new ConfigFile();
        config.Load(SettingsPath);
        config.SetValue("ui", "font_px", _fontSize);
        config.Save(SettingsPath);
        if (_fontLabel is not null && IsInstanceValid(_fontLabel))
            _fontLabel.Text = $"{_fontSize}";
    }

    private Label? _fontLabel;

    private static string SlotFolder(int slot) => ProjectSettings.GlobalizePath($"user://life/slot{slot}");

    private static string SlotText(SaveSummary? peek)
        => peek is null ? "（空）" : $"{peek.Name}｜{peek.Race}｜{peek.Age} 歲｜{peek.Rank}｜{peek.SavedAt:yyyy-MM-dd HH:mm}";

    /// <summary>介-13：舊版只有一份存檔（user://life），第一次開啟時搬進第 1 格。</summary>
    private static void MigrateLegacySave()
    {
        var legacy = ProjectSettings.GlobalizePath("user://life");
        if (!LifeSave.Exists(legacy) || LifeSave.Exists(SlotFolder(1)))
            return;
        Directory.CreateDirectory(SlotFolder(1));
        foreach (var name in new[] { LifeSave.LifeFileName, LifeSave.WorldFileName })
            File.Move(Path.Combine(legacy, name), Path.Combine(SlotFolder(1), name));
    }

    /// <summary>介-13：刪除、覆蓋前再確認一次。</summary>
    private void Confirm(string text, Action yes)
    {
        var dialog = new ConfirmationDialog { DialogText = text, Title = "確認", OkButtonText = "確定", CancelButtonText = "取消" };
        dialog.Confirmed += () =>
        {
            dialog.QueueFree();
            yes();
        };
        dialog.Canceled += dialog.QueueFree;
        AddChild(dialog);
        dialog.PopupCentered();
    }

    private static string LibraryFolder => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "worlds"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "worlds");

    /// <summary>介-10、介-13：這一生的存檔資料夾。</summary>
    private string SaveFolder => SlotFolder(_slot);

    private async Task ResumeLife(int slot)
    {
        _slot = slot;
        _preloadWorld = null; // 介-3：讀存檔就用不到先讀好的世界
        Clear();
        _waitLabel = new Label();
        _root.AddChild(_waitLabel);
        _waited = 0;
        _waitingText = "正在讀取存檔";
        try
        {
            var folder = SaveFolder;
            var session = await Task.Run(() => LifeSave.Load(folder));
            _waitingText = null;
            _waitLabel = null;
            Begin(session, resumed: true);
        }
        catch (Exception e)
        {
            _waitingText = null;
            _waitLabel = null;
            Clear();
            _root.AddChild(new Label { Text = $"無法讀取存檔：{e.Message}", AutowrapMode = TextServer.AutowrapMode.WordSmart });
            var back = new Button { Text = "回到開局" };
            back.Pressed += ShowStart;
            _root.AddChild(back);
        }
    }

    /// <summary>介-3：開局畫面一出現就在背景讀世界庫裡的一個世界（大地圖要讀好幾秒）；按下開始時多半已經讀好了。</summary>
    private void PreloadLibraryWorld()
    {
        if (_preloadWorld is not null)
            return;
        var folder = LibraryFolder;
        var indexPath = Path.Combine(folder, WorldLibrary.IndexFileName);
        if (!File.Exists(indexPath))
            return;
        var start = _preloadStart = (ulong)DateTime.UtcNow.Ticks;
        _preloadWorld = Task.Run(() => LoadLibraryWorld(folder, start));
    }

    private static (WorldLibraryEntry Entry, WorldSimulation.Core.World.DemoObserverWorld World) LoadLibraryWorld(string folder, ulong start)
    {
        var index = WorldLibrary.ReadIndex(File.ReadAllText(Path.Combine(folder, WorldLibrary.IndexFileName)));
        if (index.Count == 0)
            throw new InvalidOperationException("世界庫是空的。");
        var entry = index[(int)(start % (ulong)index.Count)];
        return (entry, WorldLibrary.LoadFromLibrary(Path.Combine(folder, entry.FileName), entry));
    }

    private async Task StartLife(int worldChoice, NewLifeOptions options)
    {
        var preload = _preloadWorld;
        _preloadWorld = null; // 讀好的世界只給這一生用；沒用到就丟掉
        Clear();
        _waitLabel = new Label();
        _root.AddChild(_waitLabel);
        _waited = 0;
        _waitingText = worldChoice == 0 ? "正在讀取世界" : "正在生成世界與前史";
        try
        {
            var life = await Task.Run(() =>
            {
                if (worldChoice == 0)
                {
                    var (entry, world) = preload is not null && options.StartNumber == _preloadStart
                        ? preload.GetAwaiter().GetResult()
                        : LoadLibraryWorld(LibraryFolder, options.StartNumber);
                    return NewLifeStarter.Born(world, options with { Seed = entry.Seed });
                }
                var (map, years) = worldChoice switch
                {
                    1 => (DemoMapSize.Small, 60),
                    2 => (DemoMapSize.Large, 150),
                    _ => (DemoMapSize.Vast, 150),
                };
                return NewLifeStarter.Start(options with { Seed = options.StartNumber, MapSize = map, PrehistoryYears = years });
            });
            _waitingText = null;
            _waitLabel = null;
            Begin(LifeSession.Start(life, options));
        }
        catch (Exception e)
        {
            _waitingText = null;
            _waitLabel = null;
            Clear();
            _root.AddChild(new Label { Text = $"無法開始：{e.Message}", AutowrapMode = TextServer.AutowrapMode.WordSmart });
            var back = new Button { Text = "回到開局" };
            back.Pressed += ShowStart;
            _root.AddChild(back);
        }
    }

    // ── 遊玩 ──

    private void Begin(LifeSession session, bool resumed = false)
    {
        Clear();
        session.DeferProceed = true; // 時-10：選擇的結果先出來，接下來的時光在背景算
        _session = session;
        _commands.Clear();
        _page = -1;
        // 介-24：上面是狀態窗，中間左邊場景窗與道具窗、右邊訊息窗與指令窗，下面是功能列；選單視窗蓋在中間（介-25）。
        _root.AddChild(StatusWindow());
        var middle = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        _root.AddChild(middle);
        var columns = new HBoxContainer();
        columns.SetAnchorsPreset(LayoutPreset.FullRect);
        columns.AddThemeConstantOverride("separation", Pixel.Gap);
        middle.AddChild(columns);

        var left = new VBoxContainer();
        left.AddThemeConstantOverride("separation", Pixel.Gap);
        columns.AddChild(left);
        _scene = new TextureRect { Texture = Art.Scene(SceneKind.Default), StretchMode = TextureRect.StretchModeEnum.KeepCentered };
        left.AddChild(Pixel.NewWindow(_scene));
        left.AddChild(ItemWindow());

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", Pixel.Gap);
        columns.AddChild(right);
        _log = new RichTextLabel
        {
            ScrollFollowing = true,
            BbcodeEnabled = true,
            SelectionEnabled = true,
            FocusMode = FocusModeEnum.None, // ↑↓ 留給指令窗的游標
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        right.AddChild(Pixel.NewWindow(_log, fill: true));
        _log.GuiInput += e =>
        {
            if (_typing && e is InputEventMouseButton { Pressed: true })
                FinishTyping();
        };
        var command = new VBoxContainer();
        command.AddThemeConstantOverride("separation", 4);
        _choices = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _choices.AddThemeConstantOverride("separation", 2);
        // 介-24：選項多的時候（例：挑特質）指令窗最高佔右邊的一半多一點，其餘捲動，故事才看得到。
        _choiceScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _choiceScroll.AddChild(_choices);
        command.AddChild(_choiceScroll);
        command.AddChild(new Label { Text = "↑↓ 選擇　Enter 決定　數字鍵直接選", ThemeTypeVariation = "Dim" });
        right.AddChild(Pixel.NewWindow(command));
        _rightColumn = right;
        _choices.MinimumSizeChanged += FitCommands;
        right.Resized += FitCommands;

        middle.AddChild(MenuWindow());
        _root.AddChild(FunctionBar());

        _typing = false;
        _typeFrom = 0;
        if (resumed)
        {
            _log.AppendText("（讀取存檔，接著上次的人生。）\n\n── 生平 ──\n");
            foreach (var line in session.Character.Biography)
                _log.AppendText(Rich(line) + "\n");
            _typeFrom = _log.GetTotalCharacterCount();
        }
        Tip("開始"); // 介-21
        ShowPrompt();
    }

    // ── 介-28 墓碑畫面、介-29 功績簿 ──

    private static string DeedBookPath => ProjectSettings.GlobalizePath("user://" + DeedBook.FileName);

    private LifeSession? _recorded;
    private IReadOnlyList<string> _freshDeeds = Array.Empty<string>();

    /// <summary>介-29：一生結束時把偉業記進功績簿（同一個人生只記一次）；回傳第一次達成的偉業與功績簿。</summary>
    private (IReadOnlyList<string> Fresh, DeedBook Book) RecordDeeds(LifeSession session)
    {
        var book = DeedBook.Load(DeedBookPath);
        if (session.Ended && !ReferenceEquals(_recorded, session))
        {
            _freshDeeds = book.Record(session);
            _recorded = session;
            try
            {
                book.Save(DeedBookPath);
            }
            catch (Exception e)
            {
                GD.PrintErr($"功績簿存不了：{e.Message}");
            }
        }
        return (ReferenceEquals(_recorded, session) ? _freshDeeds : Array.Empty<string>(), book);
    }

    /// <summary>介-28：墓碑畫面——左邊墓碑，右邊一生、偉業緞帶與接下來怎麼辦。</summary>
    private void ShowTomb(LifeSession session)
    {
        Clear();
        _commands.Clear();
        _page = -1;
        _typing = false;
        _typeFrom = -1;
        var (fresh, book) = RecordDeeds(session);
        var c = session.Character;
        var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", Pixel.Gap);
        _root.AddChild(row);

        // 左：墓碑窗。
        var stone = new VBoxContainer { CustomMinimumSize = new Vector2(300, 0) };
        stone.AddThemeConstantOverride("separation", 10);
        stone.AddChild(new TextureRect { Texture = Art.Tomb, StretchMode = TextureRect.StretchModeEnum.KeepCentered });
        stone.AddChild(new Label { Text = c.Name, ThemeTypeVariation = "HeaderLarge", HorizontalAlignment = HorizontalAlignment.Center });
        foreach (var text in new[]
                 {
                     $"{c.Birth.BirthYear}～{session.Year}・享年 {session.Age} 歲",
                     session.Ended ? $"{c.Rank}・因{c.CauseOfDeath}死於{session.HereName}" : $"{c.Rank}・在{session.HereName}",
                 })
        {
            stone.AddChild(new Label
            {
                Text = text,
                ThemeTypeVariation = "Dim",
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(300, 0),
            });
        }
        row.AddChild(Pixel.NewWindow(stone));

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", Pixel.Gap);
        row.AddChild(right);

        // 右上：一生窗（結算全文）。
        var life = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        life.AddChild(new Label { Text = "一生", ThemeTypeVariation = "Gold" });
        _log = new RichTextLabel
        {
            BbcodeEnabled = true,
            SelectionEnabled = true,
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        foreach (var line in session.Prompt.Lines)
            _log.AppendText((line.StartsWith("──", StringComparison.Ordinal) ? $"[color=#f2c35b]{Rich(line)}[/color]" : Rich(line)) + "\n");
        life.AddChild(_log);
        right.AddChild(Pixel.NewWindow(life, fill: true));

        // 右中：偉業窗（緞帶；第一次達成的金框「新！」）。
        var deeds = new VBoxContainer();
        deeds.AddThemeConstantOverride("separation", 8);
        var header = new HBoxContainer();
        header.AddChild(new Label { Text = "這一生的偉業", ThemeTypeVariation = "Gold", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        header.AddChild(new Label { Text = $"功績簿 已收集 {book.Collected}／{DeedBook.Total}", ThemeTypeVariation = "Dim" });
        deeds.AddChild(header);
        if (c.Deeds.Count == 0)
        {
            deeds.AddChild(new Label { Text = "這一生沒有留下偉業。", ThemeTypeVariation = "Dim" });
        }
        else
        {
            var grid = new GridContainer { Columns = 3 };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 8);
            foreach (var deed in c.Deeds)
                grid.AddChild(Ribbon(deed, fresh.Contains(deed)));
            deeds.AddChild(grid);
        }
        right.AddChild(Pixel.NewWindow(deeds));

        // 右下：指令窗。
        _choiceScroll = null;
        var command = new VBoxContainer();
        command.AddThemeConstantOverride("separation", 4);
        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 2);
        command.AddChild(_choices);
        command.AddChild(new Label { Text = "↑↓ 選擇　Enter 決定　數字鍵直接選", ThemeTypeVariation = "Dim" });
        right.AddChild(Pixel.NewWindow(command));
        // 承-4：從活著的子女中任選一位接續。
        foreach (var kid in session.LivingChildren)
        {
            var heir = kid;
            AddCommand(Rich($"以{LifeText.Mark("人物", heir.Name)}（{session.AgeOf(heir)} 歲{(heir == session.LawHeir ? "，繼承人" : "")}）接續"), null, null, "",
                () => Begin(LifeSession.ContinueAs(session, heir)));
        }
        // 承-7、世-2：在同一個世界開新局。
        AddCommand("在這個世界開新局", null, null, "", () => Begin(LifeSession.NewLifeInSameWorld(session, (ulong)DateTime.UtcNow.Ticks)));
        AddCommand("再活一次", null, null, "", ShowStart);
        Tip("死亡"); // 介-21
    }

    private static Control Ribbon(string deed, bool fresh)
    {
        // 格子會縮到最小寬度，緞帶要給固定寬度，名字才不會被裁掉。
        var ribbon = new PanelContainer { TooltipText = deed, CustomMinimumSize = new Vector2(270, 0) };
        ribbon.AddThemeStyleboxOverride("panel", Pixel.Box(Pixel.Back, fresh ? Pixel.Gold : Pixel.Inner, padX: 8, padY: 4));
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 8);
        ribbon.AddChild(line);
        line.AddChild(new TextureRect { Texture = Art.Medal(fresh), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
        line.AddChild(new Label
        {
            Text = deed,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        if (fresh)
            line.AddChild(new Label { Text = "新！", ThemeTypeVariation = "Gold", VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore });
        return ribbon;
    }

    /// <summary>介-29：開局畫面的「功績簿」——全部偉業，達成過的金色★與第一次達成的人。</summary>
    private void ShowDeedBook()
    {
        var book = DeedBook.Load(DeedBookPath);
        var layer = new PanelContainer();
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.AddThemeStyleboxOverride("panel", Pixel.Window(24, 16));
        AddChild(layer);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        layer.AddChild(column);
        column.AddChild(new Label { Text = "功績簿", ThemeTypeVariation = "HeaderLarge" });
        column.AddChild(new Label { Text = $"已收集 {book.Collected}／{DeedBook.Total}・活過 {book.Lives} 個人生", ThemeTypeVariation = "Dim" });
        var list = new RichTextLabel { BbcodeEnabled = true, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var name in LifeSession.DeedNames)
        {
            list.AppendText(book.Deeds.TryGetValue(name, out var r)
                ? $"[color=#f2c35b]★ {Escape(name)}[/color]　[color=#{Pixel.Dim.ToHtml(false)}]{Escape(r.Holder)}（{Escape(r.Race)}），第 {r.Year} 年[/color]\n"
                : $"[color=#{Pixel.Inner.Lightened(0.2f).ToHtml(false)}]☆ {Escape(name)}[/color]\n");
        }
        column.AddChild(list);
        var close = new Button { Text = "關閉", SizeFlagsHorizontal = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(160, 0) };
        close.Pressed += layer.QueueFree;
        column.AddChild(close);
    }

    // ── 介-24 狀態窗 ──

    /// <summary>介-30：場景窗的小圖（依事件換）。</summary>
    private TextureRect _scene = null!;

    private Label _nameLabel = null!, _infoLabel = null!, _healthText = null!, _goldText = null!, _placeLabel = null!, _wantedLabel = null!;
    private ProgressBar _health = null!;

    private Control StatusWindow()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        _nameLabel = new Label { ThemeTypeVariation = "Gold" };
        _infoLabel = new Label();
        row.AddChild(_nameLabel);
        row.AddChild(_infoLabel);
        var health = new HBoxContainer();
        health.AddThemeConstantOverride("separation", 8);
        health.AddChild(new Label { Text = "健康" });
        _health = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(120, 18), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        health.AddChild(_health);
        _healthText = new Label();
        health.AddChild(_healthText);
        row.AddChild(health);
        var gold = new HBoxContainer();
        gold.AddThemeConstantOverride("separation", 8);
        gold.AddChild(new Label { Text = "金幣" });
        _goldText = new Label { ThemeTypeVariation = "Gold" };
        gold.AddChild(_goldText);
        row.AddChild(gold);
        _placeLabel = new Label
        {
            ThemeTypeVariation = "Dim",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        row.AddChild(_placeLabel);
        _wantedLabel = new Label { Text = "被通緝", Visible = false };
        _wantedLabel.AddThemeColorOverride("font_color", Pixel.Red);
        row.AddChild(_wantedLabel);
        return Pixel.NewWindow(row);
    }

    /// <summary>介-24、態-9：善惡與名聲是隱藏的道德指標，不顯示。</summary>
    private void RefreshStatus()
    {
        var session = _session!;
        var c = session.Character;
        _nameLabel.Text = c.Name;
        _infoLabel.Text = $"{c.Birth.Race}・{session.Age} 歲・{session.RankLine}"; // 介-31
        _health.MaxValue = Math.Max(1, session.MaxHealth);
        _health.Value = Math.Clamp(c.Health, 0, session.MaxHealth);
        _healthText.Text = $"{c.Health}/{session.MaxHealth}";
        _goldText.Text = $"{c.Gold}";
        _placeLabel.Text = $"第 {session.Year} 年・在{session.HereName}";
        _wantedLabel.Visible = session.WantedHere;
    }

    // ── 介-24 道具窗 ──

    private GridContainer _itemGrid = null!;
    private Label _itemNote = null!;

    private Control ItemWindow()
    {
        var column = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 6);
        column.AddChild(new Label { Text = "道具", ThemeTypeVariation = "Gold" });
        _itemGrid = new GridContainer { Columns = Pixel.ItemColumns };
        _itemGrid.AddThemeConstantOverride("h_separation", 6);
        _itemGrid.AddThemeConstantOverride("v_separation", 6);
        column.AddChild(_itemGrid);
        _itemNote = new Label
        {
            ThemeTypeVariation = "Dim",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ClipText = true,
            CustomMinimumSize = new Vector2(Pixel.ItemColumns * 58 - 6, 0),
        };
        column.AddChild(_itemNote);
        return Pixel.NewWindow(column, fill: true);
    }

    /// <summary>介-24：同名道具疊一格、穿戴中的金框、世界道具紫框；放不下時最後一格寫「＋N」。</summary>
    private void RefreshItems()
    {
        var c = _session!.Character;
        foreach (var child in _itemGrid.GetChildren())
            child.QueueFree();
        var catalog = LifeCatalog.Default;
        var items = c.Items.Distinct().ToList();
        var ordered = items.Where(c.Equipped.Contains).Concat(items.Where(i => !c.Equipped.Contains(i))).ToList();
        var shown = ordered.Count > Pixel.ItemSlots ? ordered.Take(Pixel.ItemSlots - 1).ToList() : ordered;
        foreach (var item in shown)
        {
            var world = catalog.Glossary.GetValueOrDefault(("道具", item)) is { World.Length: > 0 };
            var worn = c.Equipped.Contains(item);
            var count = c.Items.Count(x => x == item);
            var slot = ItemSlot(worn ? Pixel.Gold : world ? Pixel.Purple : Pixel.Inner, Art.Icon(item), count > 1 ? $"{count}" : null);
            // 介-24：下方一行寫名字，完整說明在提示框（說明太長，一行放不下）。
            var note = $"{item}{(worn ? "（穿戴中）" : "")}{(count > 1 ? $"×{count}" : "")}";
            slot.TooltipText = $"{note}\n{Describe("道具", item)}";
            slot.MouseEntered += () => _itemNote.Text = note;
            slot.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true })
                    _itemNote.Text = note;
            };
            _itemGrid.AddChild(slot);
        }
        if (ordered.Count > shown.Count)
        {
            var more = ItemSlot(Pixel.Inner, null, $"＋{ordered.Count - shown.Count}");
            more.MouseEntered += () => _itemNote.Text = $"還有 {ordered.Count - shown.Count} 件，按 I 看全部";
            more.GuiInput += e =>
            {
                if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    OpenPage(1);
            };
            _itemGrid.AddChild(more);
        }
        for (var i = shown.Count + (ordered.Count > shown.Count ? 1 : 0); i < Pixel.ItemSlots; i++)
            _itemGrid.AddChild(ItemSlot(Pixel.Inner, null, null));
        _itemNote.Text = items.Count == 0 ? "（身上沒有道具）" : "滑鼠移到格子上看說明";
    }

    private static PanelContainer ItemSlot(Color border, Texture2D? icon, string? corner)
    {
        var slot = new PanelContainer { CustomMinimumSize = new Vector2(52, 52) };
        slot.AddThemeStyleboxOverride("panel", Pixel.Box(Pixel.Back, border, padX: 0, padY: 0));
        var box = new Control { MouseFilter = MouseFilterEnum.Ignore };
        slot.AddChild(box);
        if (icon is not null)
        {
            var picture = new TextureRect { Texture = icon, StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore };
            picture.SetAnchorsPreset(LayoutPreset.FullRect);
            box.AddChild(picture);
        }
        if (corner is not null)
        {
            var label = new Label
            {
                Text = corner,
                HorizontalAlignment = icon is null ? HorizontalAlignment.Center : HorizontalAlignment.Right,
                VerticalAlignment = icon is null ? VerticalAlignment.Center : VerticalAlignment.Bottom,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            label.SetAnchorsPreset(LayoutPreset.FullRect);
            label.AddThemeConstantOverride("outline_size", 4);
            label.AddThemeColorOverride("font_outline_color", Pixel.Back);
            box.AddChild(label);
        }
        return slot;
    }

    // ── 介-24 指令窗 ──

    /// <summary>指令窗的一行：▶ 游標、選項文字（後面接淡色的檢定）、成功率。</summary>
    private sealed class Command
    {
        public required PanelContainer Row { get; init; }
        public required TextureRect Cursor { get; init; }
        public required Action Run { get; init; }
        public bool Enabled { get; set; } = true;
    }

    private readonly List<Command> _commands = new();
    private int _cursor;
    private ScrollContainer? _choiceScroll;
    private Control? _rightColumn;

    /// <summary>【TEMP】介-24：指令窗最高佔右邊一欄的幾成（多的捲動）。</summary>
    private const float TempCommandShare = 0.55f;

    /// <summary>介-24：指令窗的高度跟著選項走，但不超過右邊一欄的一半多一點。</summary>
    private void FitCommands()
    {
        if (_choiceScroll is null || !IsInstanceValid(_choiceScroll) || _rightColumn is null || !IsInstanceValid(_rightColumn))
            return;
        var want = _choices.GetCombinedMinimumSize().Y;
        var max = Math.Max(120f, _rightColumn.Size.Y * TempCommandShare - 60);
        _choiceScroll.CustomMinimumSize = new Vector2(0, Math.Min(want, max));
    }

    private void ClearCommands()
    {
        foreach (var child in _choices.GetChildren())
            child.QueueFree();
        _commands.Clear();
        _cursor = 0;
    }

    /// <summary>介-24：加一行選項（rich＝已轉好的 BBCode，重要詞照 介-8 上色）。</summary>
    private void AddCommand(string rich, string? check, double? chance, string tooltip, Action run)
    {
        var index = _commands.Count;
        var row = new PanelContainer { TooltipText = tooltip, MouseDefaultCursorShape = CursorShape.PointingHand };
        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", 8);
        row.AddChild(line);
        var cursor = new TextureRect
        {
            Texture = Art.Cursor,
            StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(24, Fonts.Regular.GetHeight(_fontSize)),
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        line.AddChild(cursor);
        var label = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AppendText($"{index + 1} {rich}" + (check is null ? "" : $"　[color=#{Pixel.Dim.ToHtml(false)}]{Escape(check)}[/color]"));
        line.AddChild(label);
        if (chance is { } odds)
        {
            var percent = new Label
            {
                Text = $"{odds * 100:0}%",
                HorizontalAlignment = HorizontalAlignment.Right,
                CustomMinimumSize = new Vector2(72, 0),
                SizeFlagsVertical = SizeFlags.ShrinkBegin,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            percent.AddThemeColorOverride("font_color", OddsColor(odds));
            line.AddChild(percent);
        }
        row.MouseEntered += () => Point(index);
        row.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                Activate(index);
        };
        _commands.Add(new Command { Row = row, Cursor = cursor, Run = run });
        _choices.AddChild(row);
        Point(_cursor);
    }

    private static string Escape(string text) => text.Replace("[", "[lb]");

    /// <summary>介-24：游標移到第 index 行（滑鼠移上去、或按 ↑↓）。</summary>
    private void Point(int index)
    {
        if (index < 0 || index >= _commands.Count)
            return;
        _cursor = index;
        for (var i = 0; i < _commands.Count; i++)
            _commands[i].Cursor.SelfModulate = i == index ? Colors.White : Colors.Transparent;
        if (_choiceScroll is not null && IsInstanceValid(_choiceScroll) && _choiceScroll.IsAncestorOf(_commands[index].Row))
            _choiceScroll.EnsureControlVisible(_commands[index].Row);
    }

    private void MoveCursor(int step)
    {
        if (_commands.Count == 0)
            return;
        Point((_cursor + step + _commands.Count) % _commands.Count);
    }

    /// <summary>介-16、介-24：決定第 index 行（逐字顯示中、選單開著、正在算的時候不行）。</summary>
    private void Activate(int index)
    {
        if (_typing || PageOpen || MapOpen || index < 0 || index >= _commands.Count || !_commands[index].Enabled)
            return;
        Point(index);
        _commands[index].Run();
    }

    private void SetCommandsEnabled(bool enabled)
    {
        foreach (var command in _commands)
        {
            command.Enabled = enabled;
            if (IsInstanceValid(command.Row))
                command.Row.Modulate = enabled ? Colors.White : new Color(1, 1, 1, 0.5f);
        }
    }

    // ── 介-24 功能列、介-25 選單視窗 ──

    private static readonly (string Name, Key Key)[] Pages =
    {
        ("角色", Key.C), ("道具", Key.I), ("人物", Key.P), ("偉業", Key.D), ("史書", Key.H), ("年表", Key.T), ("市集", Key.B), ("設定", Key.O),
    };

    private const int HistoryPage = 4;
    private PanelContainer _menu = null!;
    private Label _menuTitle = null!;
    private readonly List<Control> _pages = new();
    private readonly List<Button> _pageButtons = new();
    private int _page = -1;

    private bool PageOpen => _page >= 0;

    private Control MenuWindow()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        var header = new HBoxContainer();
        _menuTitle = new Label { ThemeTypeVariation = "HeaderLarge", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        header.AddChild(_menuTitle);
        header.AddChild(new Label { Text = "C I P D H T B O 切換　Esc 關閉", ThemeTypeVariation = "Dim", SizeFlagsVertical = SizeFlags.ShrinkCenter });
        column.AddChild(header);
        _pages.Clear();
        RichTextLabel Page()
        {
            var page = new RichTextLabel { BbcodeEnabled = true, SelectionEnabled = true, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
            column.AddChild(page);
            _pages.Add(page);
            return page;
        }
        _sheet = Page();
        _bag = Page();
        _family = Page(); // 介-20、人-7
        _deeds = Page();
        _history = Page();
        _timeline = Page(); // 介-19
        var market = MarketPageControl(); // 市-1
        column.AddChild(market);
        _pages.Add(market);
        // 設定：字級、逐字、提示、怎麼玩。
        var settings = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
        settings.AddThemeConstantOverride("separation", 12);
        settings.AddChild(FontButtons());
        settings.AddChild(ScreenButtons()); // 介-34
        var help = new Button { Text = "怎麼玩", SizeFlagsHorizontal = SizeFlags.ShrinkBegin, FocusMode = FocusModeEnum.None };
        help.Pressed += ShowHowToPlay;
        settings.AddChild(help);
        column.AddChild(settings);
        _pages.Add(settings);
        _menu = Pixel.NewWindow(column);
        _menu.SetAnchorsPreset(LayoutPreset.FullRect);
        _menu.Visible = false;
        return _menu;
    }

    private Control FunctionBar()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _pageButtons.Clear();
        for (var i = 0; i < Pages.Length - 1; i++)
            row.AddChild(PageButton(i));
        var map = new Button { Text = "地圖 M", ThemeTypeVariation = "Command", FocusMode = FocusModeEnum.None };
        map.Pressed += () => _ = ToggleMap();
        row.AddChild(map);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        // 介-22：人生重心選了就沿用，想換隨時按這裡（下一段開始時重選）。
        _focusButton = new Button { Text = "換重心 F", ThemeTypeVariation = "Command", FocusMode = FocusModeEnum.None, Visible = false };
        _focusButton.Pressed += RequestFocusChange;
        row.AddChild(_focusButton);
        row.AddChild(PageButton(Pages.Length - 1));
        return Pixel.NewWindow(row);

        Button PageButton(int page)
        {
            var button = new Button { Text = $"{Pages[page].Name} {Pages[page].Key}", ThemeTypeVariation = "Command", FocusMode = FocusModeEnum.None };
            button.Pressed += () =>
            {
                if (!_typing)
                    OpenPage(page);
            };
            while (_pageButtons.Count <= page)
                _pageButtons.Add(null!);
            _pageButtons[page] = button;
            return button;
        }
    }

    /// <summary>介-25：打開第 page 頁（已經開著同一頁＝關掉）。</summary>
    private void OpenPage(int page)
    {
        if (_page == page)
        {
            ClosePage();
            return;
        }
        _page = page;
        _menu.Visible = true;
        _menuTitle.Text = Pages[page].Name;
        for (var i = 0; i < _pages.Count; i++)
            _pages[i].Visible = i == page;
        MarkPageButtons();
        if (page == HistoryPage)
            _ = RefreshHistory();
        if (page == MarketPage)
            RefreshMarket();
    }

    private void ClosePage()
    {
        _page = -1;
        _menu.Visible = false;
        MarkPageButtons();
    }

    private void MarkPageButtons()
    {
        for (var i = 0; i < _pageButtons.Count; i++)
        {
            if (_pageButtons[i] is not { } button || !IsInstanceValid(button))
                continue;
            if (i == _page)
                button.AddThemeColorOverride("font_color", Pixel.Gold);
            else
                button.RemoveThemeColorOverride("font_color");
        }
    }

    /// <summary>介-22：按了「換人生重心」——這一段照常，下一段開始時重選。</summary>
    private void RequestFocusChange()
    {
        if (_session is not { Ended: false } session || _busy || session.FocusChangeRequested || session.Prompt.Title == "人生重心" || session.Age < session.AdultYears)
            return;
        session.RequestFocusChange();
        _log.PushColor(new Color(0.6f, 0.8f, 1f));
        _log.AddText("（下一段開始時重選人生重心。）\n");
        _log.Pop();
        UpdateFocusButton();
    }

    private void UpdateFocusButton()
    {
        if (_focusButton is null || _session is null)
            return;
        _focusButton.Visible = !_session.Ended && _session.Age >= _session.AdultYears;
        _focusButton.Disabled = _session.FocusChangeRequested || _session.Prompt.Title == "人生重心";
    }

    private Button? _focusButton;

    private void ShowPrompt()
    {
        var session = _session!;
        UpdateFocusButton();
        RefreshStatus();
        RefreshItems();
        _scene.Texture = Art.Scene(SceneKind.Look(session)); // 介-30：時間、季節、時局
        RefreshSheet();
        var prompt = session.Prompt;
        // 介-32：過場（童年聽到的近況）放在標題之前，淡色另成一段。
        if (prompt.Lead is { Count: > 0 } lead)
        {
            _log.AddText("\n");
            foreach (var line in lead)
                _log.AppendText($"[color=#{Pixel.Dim.ToHtml(false)}]{Rich(line)}[/color]\n");
        }
        // 介-24：事件標題用金色大字。
        _log.AddText("\n");
        _log.PushFontSize(_fontSize * 3 / 2);
        _log.PushColor(Pixel.Gold);
        _log.AddText($"〈{prompt.Title}〉");
        _log.Pop();
        _log.Pop();
        _log.AddText("\n");
        foreach (var line in prompt.Lines)
            _log.AppendText(Rich(line) + "\n");
        TipsFor(session, prompt); // 介-21

        ClearCommands();
        if (prompt.Choices.Count == 0)
        {
            LifeSave.Delete(SaveFolder); // 介-10：這一生結束了，存檔也跟著刪掉
            ShowTomb(session); // 介-28
            return;
        }
        for (var i = 0; i < prompt.Choices.Count; i++)
        {
            var choice = prompt.Choices[i];
            var index = i;
            AddCommand(Rich(choice.Text), choice.Check is null ? null : LifeText.Plain(choice.Check), choice.Check is null ? null : choice.Chance,
                Tooltip(choice.Text + (choice.Check ?? "")), () => _ = Choose(index));
        }
        if (_typeFrom >= 0)
            StartTyping(_typeFrom);
        // 介-10：輪到選人生重心時自動存檔；時-10：存完再在背景先推進世界（兩件事都不能和選擇同時進行）。
        StartPreparing(session.CanSave);
    }

    /// <summary>時-10：在背景先推進世界（要存檔時先存）；玩家一選、一打開地圖或史書就停下來，已經推進的照樣算數。</summary>
    private void StartPreparing(bool save = false)
    {
        if (_session is not { } session || !save && !session.CanPrepareWorld)
            return;
        var folder = SaveFolder;
        var digest = _digest;
        var previous = _prepare;
        var stop = new CancellationTokenSource();
        _prepareStop = stop;
        _prepare = Task.Run(() =>
        {
            previous?.Wait();
            digest?.Wait(); // 介-11：史書讀完才推進世界
            if (save)
            {
                try
                {
                    LifeSave.Save(session, folder);
                }
                catch (Exception e)
                {
                    GD.PrintErr($"自動存檔失敗：{e.Message}");
                }
            }
            if (session.CanPrepareWorld)
                session.PrepareWorld(stop.Token);
        });
    }

    /// <summary>時-10：選擇之後的時光正在背景算（停不下來，只能等）。</summary>
    private bool TimePassing => _prepare is { IsCompleted: false } && _prepareStop is null;

    /// <summary>時-10：請背景的推進停下來（做完這一天就停），回傳要等的工作。</summary>
    private Task PausePreparing()
    {
        _prepareStop?.Cancel();
        return _prepare ?? Task.CompletedTask;
    }

    private async Task Choose(int index)
    {
        if (_busy || _session is null)
            return;
        _busy = true;
        SetCommandsEnabled(false);
        try
        {
            if (_prepare is not null)
            {
                await PausePreparing();
                _prepare = null;
            }
            if (_digest is not null)
                await _digest; // 介-11
            var session = _session;
            var chosen = session.Prompt.Choices[index].Text;
            var title = session.Prompt.Title;
            var wasFight = session.InFight;
            var before = LifeSnapshot.Of(session); // 介-27
            LifeSnapshot? resolved = null;
            session.OnResolved = () => resolved = LifeSnapshot.Of(session); // 介-32：結果與過場的變化分開列
            var result = await Task.Run(() => session.Choose(index));
            session.OnResolved = null;
            var rolls = session.Rolls.ToList();
            _rollsSeen += rolls.Count;
            var mid = resolved ?? LifeSnapshot.Of(session);
            var split = Math.Clamp(session.OutcomeLines, 0, result.Count);
            var inFight = session.InFight;
            // 結果的文字先排好（排的時候會看人物與地點的說明），再讓接下來的時光在背景算。
            var outcome = result.Take(split).Select(Rich).ToList();
            var interlude = result.Skip(split).ToList();
            // 時-10：選擇的結果先出來；接下來的時光（推進世界、下一件事）在播擲骰動畫、讀結果的時候在背景算。
            Task<IReadOnlyList<string>>? rest = null;
            if (session.ProceedPending)
            {
                rest = Task.Run(() => session.Continue());
                _prepare = rest;
                _prepareStop = null;
            }
            // 介-33：先播擲骰動畫，再顯示結果。
            await PlayDice(rolls);
            _typeFrom = _log.GetTotalCharacterCount();
            _log.PushColor(Pixel.Chosen);
            _log.AddText($"→ {LifeText.Plain(chosen)}\n");
            _log.Pop();
            foreach (var line in outcome)
                _log.AppendText(line + "\n");
            var outcomeTags = LifeSnapshot.Changes(before, mid);
            AppendTags(outcomeTags);
            // 介-32：事件選完先停在結果，按「繼續」才往下（開局挑特質、選人生重心、戰鬥中的回合不停）。
            var pause = (split > 0 || outcomeTags.Count > 0) && title is not ("特質" or "人生重心" or "新的一生") && !inFight && !wasFight
                || wasFight && !inFight;
            if (pause)
            {
                ClearCommands();
                AddCommand("繼續", null, null, "按 Enter、空白鍵或點一下", () => _continuing = ContinueAfterResult(rest, interlude, mid));
                if (_typeFrom >= 0)
                    StartTyping(_typeFrom);
                _awaitingContinue = true;
                _sawPause = true;
                return;
            }
            await FinishTurn(rest, interlude, mid);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>時-10：等背景算完接下來的時光，列出過場，再出現下一個畫面。</summary>
    private async Task FinishTurn(Task<IReadOnlyList<string>>? rest, List<string> interlude, LifeSnapshot mid)
    {
        if (rest is not null)
        {
            if (!rest.IsCompleted)
            {
                ClearCommands();
                _choices.AddChild(new Label { Text = "時光流逝……", ThemeTypeVariation = "Dim" });
            }
            interlude.AddRange(await rest);
            _prepare = null;
        }
        var session = _session!;
        ShowInterlude(interlude, LifeSnapshot.Changes(mid, LifeSnapshot.Of(session)));
        ShowPrompt();
    }

    private bool _awaitingContinue, _sawPause;

    /// <summary>時-10：按了「繼續」之後，等背景算完的那件工作（自動玩要等它）。</summary>
    private Task? _continuing;

    /// <summary>冒煙測試：一共擲了幾次骰（介-33）。</summary>
    private int _rollsSeen;

    /// <summary>介-32：按了「繼續」——先列過場（平靜時光、近況），再出現下一段（時-10：背景還沒算完就等它）。</summary>
    private async Task ContinueAfterResult(Task<IReadOnlyList<string>>? rest, List<string> interlude, LifeSnapshot mid)
    {
        if (!_awaitingContinue || _session is null || _busy)
            return;
        _awaitingContinue = false;
        _busy = true;
        try
        {
            _typeFrom = _log.GetTotalCharacterCount();
            await FinishTurn(rest, interlude, mid);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>介-32：過場淡色另成一段，標籤另列。</summary>
    private void ShowInterlude(IReadOnlyList<string> interlude, IReadOnlyList<ChangeTag> tags)
    {
        if (interlude.Count == 0 && tags.Count == 0)
            return;
        _log.AddText("\n");
        foreach (var line in interlude)
            _log.AppendText($"[color=#{Pixel.Dim.ToHtml(false)}]{Rich(line)}[/color]\n");
        AppendTags(tags);
    }

    /// <summary>介-32：自動玩（冒煙測試、截圖）用——停在結果就先按繼續，再選。</summary>
    private async Task Pick(int index)
    {
        await ResumeIfPaused();
        await Choose(index);
    }

    private async Task ResumeIfPaused()
    {
        if (_awaitingContinue)
            _commands[0].Run();
        if (_continuing is { } c)
        {
            await c;
            _continuing = null;
        }
    }

    /// <summary>介-27：結果下面一行變化標籤（變好綠、變壞紅、大事金、其他淡色）。</summary>
    private void AppendTags(IReadOnlyList<ChangeTag> tags)
    {
        if (tags.Count == 0)
            return;
        var shown = tags.Take(LifeSnapshot.TempMaxTags).Select(t => $"[color=#{ToneColor(t.Tone).ToHtml(false)}]〔{Escape(t.Text)}〕[/color]");
        var more = tags.Count > LifeSnapshot.TempMaxTags ? $" [color=#{Pixel.Dim.ToHtml(false)}]等 {tags.Count - LifeSnapshot.TempMaxTags} 項[/color]" : "";
        _log.AppendText(string.Join(" ", shown) + more + "\n");
    }

    private static Color ToneColor(ChangeTone tone) => tone switch
    {
        ChangeTone.Good => Color.FromHtml("#7fd07f"),
        ChangeTone.Bad => Pixel.Red,
        ChangeTone.Notable => Pixel.Gold,
        _ => Pixel.Dim,
    };

    // ── 介-8：重要詞上色與說明 ──

    private static readonly Dictionary<string, string> CategoryColors = new()
    {
        ["道具"] = "#f2c35b",
        ["專長"] = "#ff8fa3",
        ["技能"] = "#7ec8ff",
        ["屬性"] = "#9be38a",
        ["人物"] = "#e3a6ff",
        ["地點"] = "#ffb07a",
        ["部屬"] = "#c9b27a",
        ["稱號"] = "#ffd36e",
        ["殘疾"] = "#d98a8a",
        ["傷勢"] = "#e0a070",
        ["特質"] = "#7fe0c8", // 生-12
        ["邪神"] = "#d070e0", // 教-1
        ["血脈"] = "#e05050", // 血-1
        ["船"] = "#5aa0d8", // 海-2
    };

    /// <summary>把事件文字轉成 BBCode：一般文字跳脫方括號，重要詞依類別上色並加滑鼠說明（介-35：人物、地點、技能、屬性寫出和你的關係）。</summary>
    private string Rich(string line)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var seg in LifeText.Parse(line))
        {
            var text = seg.Text.Replace("[", "[lb]");
            if (seg.Category is null)
            {
                sb.Append(text);
                continue;
            }
            var hint = (_session?.Explain(seg.Category, seg.Text) ?? Describe(seg.Category, seg.Text)).Replace("[", "(").Replace("]", ")").Replace("\"", "'");
            sb.Append($"[hint=\"{hint}\"][color={CategoryColors[seg.Category]}]{text}[/color][/hint]");
        }
        return sb.ToString();
    }

    private static string Describe(string category, string name)
        => LifeCatalog.Default.Describe(category, name) ?? category switch
        {
            "人物" => $"人物：{name}",
            "地點" => $"地點：{name}",
            _ => $"{category}：{name}",
        };

    /// <summary>按鈕不能上色，標註的詞說明放在按鈕的提示框。</summary>
    private string Tooltip(string text)
        => string.Join("\n\n", LifeText.Terms(text).Distinct().Select(t => $"【{t.Name}】{_session?.Explain(t.Category, t.Name) ?? Describe(t.Category, t.Name)}"));

    /// <summary>介-9、介-11：右側分頁（角色、背包、偉業；史書切過去時才算）。</summary>
    private void RefreshSheet()
    {
        var session = _session!;
        var c = session.Character;
        var lines = new List<string> { "【能力值】" };
        foreach (var a in Enum.GetValues<Ability>())
        {
            var score = c.EffectiveScore(a, LifeCatalog.Default);
            lines.Add($"{LifeText.Mark("屬性", Rules.Name(a))}　{score,2}{(score != c.Score(a) ? "＊" : "")}（加值 {Rules.Signed(Rules.Modifier(score))}，天賦 {c.Talent[(int)a]}）"); // 判-12
        }
        lines.Add("");
        // 態-19、態-20：陣營與性格只顯示文字。
        lines.Add("【為人】");
        lines.Add(Temperament.Describe(c));
        lines.Add("");
        // 生-12：出生時挑的特質。
        lines.Add("【特質】");
        lines.Add(c.Traits.Count == 0 ? "（尚無）" : string.Join("、", c.Traits.Select(x => $"{LifeText.Mark("特質", x)}（{LifeCatalog.Default.Glossary.GetValueOrDefault(("特質", x))?.Rarity}）")));
        // 血-1：血脈。
        if (session.BloodLine() is { } bloodLine)
        {
            lines.Add("");
            lines.Add("【血脈】");
            lines.Add(bloodLine);
        }
        // 會-2：公會。
        if (session.GuildLines().ToList() is { Count: > 0 } guildLines)
        {
            lines.Add("");
            lines.Add("【公會】");
            lines.AddRange(guildLines);
        }
        // 疫-3、疫-4：染疫與醫者。
        if (session.PlagueLines().ToList() is { Count: > 0 } plagueLines)
        {
            lines.Add("");
            lines.Add("【瘟疫與醫者】");
            lines.AddRange(plagueLines);
        }
        // 匠-1～匠-5：行當、名號、傳說武具、附魔。
        if (session.CraftLines().ToList() is { Count: > 0 } craftLines)
        {
            lines.Add("");
            lines.Add("【匠人】");
            lines.AddRange(craftLines);
        }
        // 謀-1、謀-2：宮廷與陰謀。
        if (session.CourtLines().ToList() is { Count: > 0 } courtLines)
        {
            lines.Add("");
            lines.Add("【宮廷】");
            lines.AddRange(courtLines);
        }
        // 商-1～商-7：商會、貨物、投資、放貸、欠債。
        if (session.TradeLines().ToList() is { Count: > 0 } tradeLines)
        {
            lines.Add("");
            lines.Add("【商會】");
            lines.AddRange(tradeLines);
        }
        // 團-1、團-2：騎士團、階級與誓言。
        if (session.KnightLines().ToList() is { Count: > 0 } knightLines)
        {
            lines.Add("");
            lines.Add("【騎士團】");
            lines.AddRange(knightLines);
        }
        // 海-2、海-4、海-6：船、海盜、私掠許可。
        if (session.SeaLines().ToList() is { Count: > 0 } seaLines)
        {
            lines.Add("");
            lines.Add("【海上】");
            lines.AddRange(seaLines);
        }
        // 鬥-3：競技場與比武大會。
        if (session.ArenaLines().ToList() is { Count: > 0 } arenaLines)
        {
            lines.Add("");
            lines.Add("【競技場】");
            lines.AddRange(arenaLines);
        }
        // 教-3：邪教。
        if (session.CultLine() is { } cultLine)
        {
            lines.Add("");
            lines.Add("【邪教】");
            lines.Add(cultLine);
        }
        lines.Add("");
        lines.Add("【熟練技能】");
        lines.Add(c.Proficiencies.Count == 0 ? "（尚無）" : string.Join("、", c.TrainedSkillLabels(x => LifeText.Mark("技能", x))));
        lines.Add("");
        lines.Add("【專長】");
        lines.Add(c.Feats.Count == 0 ? "（尚無）" : string.Join("、", c.Feats.Select(x => LifeText.Mark("專長", x))));
        // 賦-7、賦-8：天賦型與綜合型的特性。
        if (session.FeatureLines().ToList() is { Count: > 0 } featureLines)
        {
            lines.Add("");
            lines.Add("【特性】");
            lines.AddRange(featureLines);
        }
        // 態-22、態-23：傷勢與傷病。
        if (session.InjuryLines().ToList() is { Count: > 0 } injuryLines)
        {
            lines.Add("");
            lines.Add("【傷勢】");
            lines.AddRange(injuryLines);
        }
        // 戰-10：殘疾。
        if (c.Disabilities.Count > 0)
        {
            lines.Add("");
            lines.Add("【殘疾】");
            lines.Add(string.Join("、", c.Disabilities.Select(x => LifeText.Mark("殘疾", x))));
        }
        lines.Add("");
        lines.Add("【稱號】");
        lines.Add(c.Titles.Count == 0 ? "（尚無）" : string.Join("、", c.Titles.Select(x => LifeText.Mark("稱號", x))));
        lines.Add("");
        lines.Add("【部屬】");
        lines.Add(c.Followers.Count == 0 ? "（尚無）" : string.Join("、", c.Followers.Select(x => LifeText.Mark("部屬", x))));
        // 承-3：子女與年紀。
        if (session.LivingChildren.Count > 0)
        {
            lines.Add("");
            lines.Add("【子女】");
            lines.Add(string.Join("、", session.LivingChildren.Select(k => $"{k.Name}（{session.AgeOf(k)} 歲）")));
        }
        _sheet.Clear();
        _sheet.AppendText(string.Join("\n", lines.Select(Rich)));

        // 介-11：背包——金幣、穿戴中的裝備（依欄位）、背包裡的裝備、消耗品、世界道具。
        var bag = new List<string> { $"【金幣】{c.Gold}", "" };
        var catalog = LifeCatalog.Default;
        string Line(string item)
        {
            var g = catalog.Glossary.GetValueOrDefault(("道具", item));
            var bonus = g is { Bonuses.Count: > 0 } ? "　" + string.Join("、", g.Bonuses.Select(b => $"{b.Key}{b.Value:+0;-0}")) : "";
            var count = c.Items.Count(x => x == item);
            return $"{LifeText.Mark("道具", item)}{(count > 1 ? $"×{count}" : "")}{bonus}";
        }
        var items = c.Items.Distinct().ToList();
        var worn = items.Where(c.Equipped.Contains).ToList();
        void Section(string title, IEnumerable<string> list, Func<string, string> show)
        {
            var shown = list.ToList();
            bag.Add($"【{title}】");
            bag.AddRange(shown.Count == 0 ? new[] { "（無）" } : shown.Select(show));
            bag.Add("");
        }
        Section("穿戴中", worn.OrderBy(i => catalog.Glossary.GetValueOrDefault(("道具", i))?.Slot, StringComparer.Ordinal),
            i => $"〔{catalog.Glossary.GetValueOrDefault(("道具", i))?.Slot}〕{Line(i)}");
        Section("背包裡的裝備", items.Where(i => !worn.Contains(i) && catalog.Glossary.GetValueOrDefault(("道具", i)) is { Wearable: true, World.Length: 0 }), Line);
        Section("消耗品", items.Where(i => catalog.Glossary.GetValueOrDefault(("道具", i)) is { Slot: "消耗", World.Length: 0 }), Line);
        Section("世界道具", items.Where(i => catalog.Glossary.GetValueOrDefault(("道具", i)) is { World.Length: > 0 }), Line);
        Section("其他", items.Where(i => catalog.Glossary.GetValueOrDefault(("道具", i)) is not { } g || g.World.Length == 0 && !g.Wearable && g.Slot != "消耗"), Line);
        _bag.Clear();
        _bag.AppendText(string.Join("\n", bag.Select(Rich)));

        // 介-11：偉業像成就一樣條列，達成的標★亮色；下面接生平統計。
        _deeds.Clear();
        var board = session.DeedBoard;
        _deeds.AppendText($"[color=#f2c35b]偉業 {board.Count(d => d.Done)}／{board.Count}[/color]\n");
        foreach (var (name, done) in board)
            _deeds.AppendText(done ? $"[color=#ffd36e]★ {name}[/color]\n" : $"[color=#777777]☆ {name}[/color]\n");
        // 介-19、介-20：年表與家族。
        _timeline.Clear();
        _timeline.AppendText(string.Join("\n", session.Timeline().Select(Rich)));
        _family.Clear();
        _family.AppendText(string.Join("\n", session.FamilyTree().Select(line => line.StartsWith("──", StringComparison.Ordinal) ? $"[color=#f2c35b]{Rich(line)}[/color]" : Rich(line))));
        _deeds.AppendText("\n[color=#f2c35b]生平統計[/color]\n");
        foreach (var line in session.LifeStats())
            _deeds.AppendText(Rich(line) + "\n");
        if (_page == HistoryPage)
            _ = RefreshHistory();
    }

    /// <summary>介-11：史書分頁（要讀整部史書，在背景算；世界正在推進時先等它）。</summary>
    private async Task RefreshHistory()
    {
        if (_session is null || _digest is { IsCompleted: false })
            return;
        _history.Clear();
        _history.AppendText("正在翻閱史書……");
        var session = _session;
        // 世界正在背景推進時先請它停下來；讀史書的時候，選擇與推進也會等史書讀完（_digest），讀完再接著推進。
        var before = PausePreparing();
        var digest = Task.Run(() =>
        {
            before.Wait();
            return session.WorldDigest();
        });
        _digest = digest;
        var lines = await digest;
        if (_session != session)
            return;
        if (!_busy && !_awaitingContinue)
            StartPreparing();
        _history.Clear();
        foreach (var line in lines)
            _history.AppendText((line.StartsWith("★", StringComparison.Ordinal) ? $"[color=#ffd36e]{Rich(line)}[/color]" : Rich(line)) + "\n");
    }

    private void Clear()
    {
        CloseMap();
        _waitLabel = null;
        foreach (var child in _root.GetChildren())
            child.QueueFree();
    }

    // ── CI 截圖（介-23～介-26：在虛擬螢幕上真的畫出來，存成 PNG 給人看） ──

    private async Task Shots(string folder)
    {
        _diceInstant = true; // 介-33：截圖不等擲骰動畫
        try
        {
            Directory.CreateDirectory(folder);
            async Task Shot(string name)
            {
                for (var i = 0; i < 3; i++)
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder, name + ".png"));
            }
            ShowStart();
            await Shot("0-start");
            var options = new NewLifeOptions { Seed = 3, MapSize = DemoMapSize.Small, PrehistoryYears = 10, StartNumber = 3 };
            var life = await Task.Run(() => NewLifeStarter.Start(options));
            Begin(LifeSession.Start(life, options));
            await Shot("1-childhood");
            // 玩到成年後第一個要檢定的事件。
            for (var i = 0; i < 80 && !_session!.Ended; i++)
            {
                if (_session.Age >= _session.AdultYears && _session.Prompt.Choices.Count(c => c.Check is not null) >= 2)
                    break;
                await Pick(0);
            }
            await ResumeIfPaused();
            MoveCursor(1);
            await Shot("2-event");
            // 只在截圖時塞幾件道具，看道具窗的圖示（金框＝穿戴中、紫框＝世界道具）。
            var c = _session!.Character;
            c.Items.AddRange(new[] { "精鋼長劍", "皮甲", "治療藥水", "治療藥水", "古地圖", "雄辯者之戒", "精靈斗篷", "獵弓", "全視之眼", "初王之冠", "盜賊工具" });
            c.Equipped.AddRange(new[] { "精鋼長劍", "皮甲", "雄辯者之戒" });
            RefreshItems();
            await Shot("2-items");
            for (var page = 0; page < Pages.Length; page++)
            {
                OpenPage(page);
                if (page == HistoryPage && _digest is not null)
                    await _digest;
                await Shot($"3-page{page}");
            }
            ClosePage();
            await ToggleMap();
            await Shot("4-map");
            CloseMap();
            // 介-28：一路玩到死，看墓碑畫面。
            for (var i = 0; i < 900 && !_session!.Ended; i++)
                await Pick(0);
            await ResumeIfPaused(); // 介-32：最後的結果看完才是墓碑
            await Shot("5-tomb");
            ShowDeedBook();
            await Shot("6-deedbook");
            GD.Print("NEW_WORLD_SHOT_OK");
        }
        catch (Exception e)
        {
            GD.PrintErr($"NEW_WORLD_SHOT_FAIL: {e}");
        }
        GetTree().Quit();
    }

    // ── CI 冒煙測試 ──

    private async Task Smoke()
    {
        try
        {
            // 冒煙測試要一個選 40 次還活著的人生（後面的檢查都在遊戲畫面上做）；選第一個選項可能早死，就換下一個人生。
            _diceInstant = true; // 介-33：擲骰窗照樣建出來，但不等
            var sawTags = false;
            for (ulong start = 1; start <= 6; start++)
            {
                var options = new NewLifeOptions { Seed = 1, MapSize = DemoMapSize.Small, PrehistoryYears = 10, StartNumber = start };
                var life = await Task.Run(() => NewLifeStarter.Start(options));
                _tipsSeen.Clear(); // 介-21：換了人生，第一次玩的提示要重新出現（後面會檢查）
                Begin(LifeSession.Start(life, options));
                // 介-27：變化標籤要在人生結束前看（結束後一生窗換成墓碑畫面）。
                sawTags = false;
                for (var i = 0; i < 40 && !_session!.Ended; i++)
                {
                    await Pick(0);
                    sawTags |= !_session.Ended && _log.GetParsedText().Contains("〕", StringComparison.Ordinal);
                }
                await ResumeIfPaused();
                if (!_session!.Ended)
                    break;
                GD.Print($"NEW_WORLD_SMOKE_NOTE: 第 {start} 個人生選 40 次內就結束了（{_session.Character.CauseOfDeath}，{_session.Age} 歲），換下一個。");
            }
            if (_session!.Ended)
                throw new InvalidOperationException("六個人生都在選 40 次內結束");
            // 生-12：一開始挑了三個特質。
            if (_session.Character.Traits.Count != LifeSession.TempTraitPicks)
                throw new InvalidOperationException("開局沒有挑滿特質");
            // 介-23：像素字型載入了。
            if (!Fonts.Pixel)
                throw new InvalidOperationException("像素字型沒有載入");
            // 介-30：每一種場景都有圖。
            foreach (var kind in SceneKind.All)
            {
                if (!Art.HasScene(kind))
                    throw new InvalidOperationException($"沒有「{kind}」的場景圖");
            }
            // 介-30 第二版樣張：日夜、四季、時局、霧都畫得出來。
            foreach (var time in new[] { "白天", "黃昏", "夜晚" })
            {
                foreach (var (season, trouble) in new[] { ("春", ""), ("夏", "戰爭"), ("秋", "饑荒"), ("冬", "瘟疫") })
                {
                    foreach (var kind in new[] { "村莊", "城堡", "渡口" })
                    {
                        var texture = Art.Scene(new SceneLook(kind, time, season, trouble, season == "冬"));
                        if (texture.GetWidth() != 480 || texture.GetHeight() != 264)
                            throw new InvalidOperationException($"「{kind}」的場景圖大小不對");
                    }
                }
            }
            // 介-34：兩種畫面模式都切得過去。
            SetScreenMode("清晰像素");
            SetScreenMode("填滿視窗");
            // 介-32：選完事件會先停在結果，按繼續才往下。
            if (!_sawPause)
                throw new InvalidOperationException("選完事件沒有停在結果");
            // 介-33：擲了骰就有擲骰窗，播完會關掉。
            if (_rollsSeen > 0 && !_sawDice || DiceOpen)
                throw new InvalidOperationException("擲骰動畫沒有播或沒有關掉");
            // 介-27：選過之後有變化標籤。
            if (!sawTags)
                throw new InvalidOperationException("沒有出現結果變化標籤");
            // 介-11、介-12、介-25：每一頁選單都畫得出來、史書讀得完、字級能調；選單開著時數字鍵不選選項。
            for (var page = 0; page < Pages.Length; page++)
                OpenPage(page);
            // 市-1：成年之後市集頁有東西可買。
            if (!_session.Ended && _session.Age >= _session.AdultYears && !MarketShowsGoods)
                throw new InvalidOperationException("市集頁沒有東西");
            OpenPage(HistoryPage);
            if (_digest is not null)
                await _digest;
            if (!_session.Ended)
            {
                var made = _session.ChoicesMade;
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Key1, Pressed = true });
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (_session.ChoicesMade != made || _busy)
                    throw new InvalidOperationException("選單開著時數字鍵還是選了選項");
            }
            Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = true });
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (PageOpen)
                throw new InvalidOperationException("Esc 沒有關掉選單");
            // 介-24：道具窗有格子、場景窗有圖、指令窗的游標跟著 ↑↓ 走。
            if (_itemGrid.GetChildren().Count(x => !x.IsQueuedForDeletion()) != Pixel.ItemSlots)
                throw new InvalidOperationException("道具窗的格子數不對");
            if (!_session.Ended && _commands.Count > 1)
            {
                Point(0);
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Down, Pressed = true });
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (_cursor != 1)
                    throw new InvalidOperationException("↓ 沒有移動游標");
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Up, Pressed = true });
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            SetFontSize(_fontSize + TempFontStep);
            SetFontSize(_fontSize - TempFontStep);
            if (_history.GetParsedText().Length == 0 || _deeds.GetParsedText().Length == 0 || _bag.GetParsedText().Length == 0
                || _timeline.GetParsedText().Length == 0 || !_family.GetParsedText().Contains("── 父母 ──", StringComparison.Ordinal))
                throw new InvalidOperationException("分頁是空的");
            // 介-21：第一次玩的提示出現過、說明頁打得開。
            if (!_log.GetParsedText().Contains("【提示】", StringComparison.Ordinal))
                throw new InvalidOperationException("沒有出現提示");
            ShowHowToPlay();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            // 介-22：換人生重心按得下去，下一段開始時真的請你重選。
            if (!_session.Ended && _session.Age >= _session.AdultYears && _session.Prompt.Title != "人生重心")
            {
                RequestFocusChange();
                if (!_session.FocusChangeRequested)
                    throw new InvalidOperationException("換人生重心沒有作用");
                for (var i = 0; i < 20 && !_session.Ended && _session.Prompt.Title != "人生重心"; i++)
                    await Pick(0);
                await ResumeIfPaused();
                if (!_session.Ended && _session.Prompt.Title != "人生重心")
                    throw new InvalidOperationException("按了換人生重心，下一段沒有請你重選");
            }
            // 介-18：地圖畫得出來、關得掉。
            await ToggleMap();
            if (!MapOpen || _mapLayer!.FindChildren("*", "TextureRect", true, false).Count == 0)
                throw new InvalidOperationException("地圖沒有畫出來");
            // 介-18：放得大、回得去整張。
            var fit = MapPixelsForTest;
            ZoomMap(TempMapZoomStep, null);
            if (MapPixelsForTest <= fit)
                throw new InvalidOperationException("地圖放不大");
            ZoomToHere();
            ZoomMap(0, null);
            if (MapPixelsForTest != fit)
                throw new InvalidOperationException("地圖回不到整張");
            CloseMap();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            // 介-16、介-17：逐字顯示時選項先藏起來，按鍵先顯示完；數字鍵選得到選項。
            if (!_session.Ended)
            {
                _typewriter = true;
                var before = _session.ChoicesMade;
                StartTyping(0);
                if (!_typing || _choices.Visible)
                    throw new InvalidOperationException("逐字顯示沒有開始");
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Key1, Pressed = true });
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (_typing || !_choices.Visible)
                    throw new InvalidOperationException("按鍵沒有把文字顯示完");
                _typewriter = false;
                Input.ParseInputEvent(new InputEventKey { Keycode = Key.Key1, Pressed = true });
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (_session.ChoicesMade == before && clock.Elapsed.TotalSeconds < 120)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (_session.ChoicesMade == before)
                    throw new InvalidOperationException("數字鍵沒有選到選項");
            }
            // 介-28、介-29：墓碑畫面畫得出來、有接下來的選項；功績簿打得開。（還沒死，不會記進功績簿。）
            ShowTomb(_session!);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (_commands.Count < 2 || _log.GetParsedText().Length == 0)
                throw new InvalidOperationException("墓碑畫面是空的");
            ShowDeedBook();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print($"NEW_WORLD_SMOKE_OK: Choices={_session!.ChoicesMade} Age={_session.Age} Font={Fonts.Regular.GetFontName()} Items={_session.Character.Items.Distinct().Count()} Deeds={_session.DeedBoard.Count(d => d.Done)}/{_session.DeedBoard.Count}");
        }
        catch (Exception e)
        {
            GD.PrintErr($"NEW_WORLD_SMOKE_FAIL: {e}");
        }
        GetTree().Quit();
    }
}
