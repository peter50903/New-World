using Godot;
using NewWorld.Rpg;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.GodotClient;

/// <summary>
/// 企劃書 介-1、介-2、時-10：純文字介面。開局畫面（世界來源、出生方式）→ 遊玩畫面（狀態列、故事紀錄、選項按鈕）→ 一生結算。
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
    private Label _status = null!;
    private RichTextLabel _log = null!;
    private RichTextLabel _sheet = null!;
    private RichTextLabel _bag = null!;
    private RichTextLabel _deeds = null!;
    private RichTextLabel _history = null!;
    private RichTextLabel _timeline = null!;
    private RichTextLabel _family = null!;
    private TabContainer _tabs = null!;

    /// <summary>介-11：正在讀史書（讀的時候世界不能推進）。</summary>
    private Task? _digest;

    /// <summary>介-13：這一生存在第幾格。</summary>
    private int _slot = 1;

    /// <summary>介-12：字級。</summary>
    private int _fontSize = 18;

    /// <summary>【TEMP】介-12、介-13：字級範圍與每次調整多少；存檔格數。</summary>
    private const int TempFontMin = 14, TempFontMax = 28, TempFontStep = 2, TempSlots = 5;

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
    private bool _busy;
    private string? _waitingText;
    private double _waited;
    private Label? _waitLabel;

    public override void _Ready()
    {
        _fontSize = LoadFontSize();
        _typewriter = LoadSetting("typewriter", false);
        LoadTips(); // 介-21
        Theme = new Theme { DefaultFont = Fonts.Regular, DefaultFontSize = _fontSize };
        MigrateLegacySave();
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
            margin.AddThemeConstantOverride(side, 24);
        AddChild(margin);
        _root = new VBoxContainer();
        _root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(_root);

        if (System.Environment.GetEnvironmentVariable("NEW_WORLD_SMOKE") == "1")
        {
            _ = Smoke();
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

    /// <summary>介-16：數字鍵選選項；逐字顯示時任何鍵先把文字顯示完。</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;
        // 介-22：F 換人生重心。
        if (_session is not null && key.Keycode == Key.F && !MapOpen)
        {
            GetViewport().SetInputAsHandled();
            RequestFocusChange();
            return;
        }
        // 介-18：M 開關地圖、Esc 關地圖；地圖開著時不選選項。
        if (_session is not null && key.Keycode == Key.M)
        {
            GetViewport().SetInputAsHandled();
            _ = ToggleMap();
            return;
        }
        if (MapOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                CloseMap();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (_typing)
        {
            FinishTyping();
            GetViewport().SetInputAsHandled();
            return;
        }
        var index = key.Keycode switch
        {
            >= Key.Key1 and <= Key.Key9 => (int)(key.Keycode - Key.Key1),
            >= Key.Kp1 and <= Key.Kp9 => (int)(key.Keycode - Key.Kp1),
            _ => -1,
        };
        if (index < 0 || _choices is null || !IsInstanceValid(_choices) || !_choices.IsInsideTree() || !_choices.Visible)
            return;
        var buttons = _choices.GetChildren().OfType<Button>().Where(b => !b.IsQueuedForDeletion() && b.Visible && !b.Disabled).ToList();
        if (index >= buttons.Count)
            return;
        GetViewport().SetInputAsHandled();
        buttons[index].EmitSignal(BaseButton.SignalName.Pressed);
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
        >= TempOddsGood => new Color(0.66f, 0.9f, 0.63f),
        >= TempOddsFair => new Color(0.95f, 0.84f, 0.46f),
        _ => new Color(1f, 0.61f, 0.56f),
    };

    // ── 開局 ──

    private void ShowStart()
    {
        Clear();
        _session = null;
        _root.AddChild(new Label { Text = "New-World｜冒險人生", ThemeTypeVariation = "HeaderLarge" });
        _root.AddChild(new Label { Text = "在一個有數百年歷史的世界裡出生，一路活到死亡。", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        // 介-21：怎麼玩。
        var help = new Button { Text = "怎麼玩", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        help.Pressed += ShowHowToPlay;
        _root.AddChild(help);

        _root.AddChild(FontButtons());

        // 介-10、介-13：存檔欄位——繼續或刪除。
        _root.AddChild(new Label { Text = "── 存檔 ──" });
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
            _root.AddChild(row);
        }

        _root.AddChild(new Label { Text = "── 世界 ──" });
        var world = new OptionButton();
        foreach (var w in WorldChoices)
            world.AddItem(w);
        world.Selected = Directory.Exists(LibraryFolder) && File.Exists(Path.Combine(LibraryFolder, WorldLibrary.IndexFileName)) ? 0 : 1;
        _root.AddChild(world);
        _root.AddChild(new Label
        {
            Text = $"世界庫資料夾：{LibraryFolder}\n（從 GitHub Release「world-library-v123」下載 index.json 與 world-*.json.gz 放進這個資料夾）",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        _root.AddChild(new Label { Text = "── 出生 ──" });
        var mode = new OptionButton();
        mode.AddItem("全部隨機");
        mode.AddItem("自選");
        _root.AddChild(mode);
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
        _root.AddChild(custom);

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
        _root.AddChild(slots);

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
        _root.AddChild(start);

        void StartNew(int slot)
        {
            _slot = slot;
            var options = new NewLifeOptions { StartNumber = (ulong)DateTime.UtcNow.Ticks };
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

    private static int LoadFontSize()
    {
        var config = new ConfigFile();
        return config.Load(SettingsPath) == Error.Ok ? Math.Clamp((int)config.GetValue("ui", "font_size", 18), TempFontMin, TempFontMax) : 18;
    }

    private Control FontButtons()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(new Label { Text = "字級" });
        foreach (var (text, delta) in new[] { ("A－", -TempFontStep), ("A＋", TempFontStep) })
        {
            var button = new Button { Text = text };
            button.Pressed += () => SetFontSize(_fontSize + delta);
            row.AddChild(button);
        }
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
        _fontSize = Math.Clamp(size, TempFontMin, TempFontMax);
        Theme.DefaultFontSize = _fontSize;
        var config = new ConfigFile();
        config.Load(SettingsPath);
        config.SetValue("ui", "font_size", _fontSize);
        config.Save(SettingsPath);
    }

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

    private async Task StartLife(int worldChoice, NewLifeOptions options)
    {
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
                    var index = WorldLibrary.ReadIndex(File.ReadAllText(Path.Combine(LibraryFolder, WorldLibrary.IndexFileName)));
                    if (index.Count == 0)
                        throw new InvalidOperationException("世界庫是空的。");
                    var entry = index[(int)(options.StartNumber % (ulong)index.Count)];
                    var world = WorldLibrary.LoadFromLibrary(Path.Combine(LibraryFolder, entry.FileName), entry);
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
        _session = session;
        // 介-4、介-9：左邊故事與選項，右邊常駐角色欄（能力值、熟練技能、道具）。
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 16);
        _root.AddChild(columns);
        var main = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 10);
        columns.AddChild(main);
        // 介-18：狀態列旁的「地圖」按鈕。
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        main.AddChild(top);
        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        top.AddChild(_status);
        var mapButton = new Button { Text = "地圖（M）", FocusMode = FocusModeEnum.None };
        mapButton.Pressed += () => _ = ToggleMap();
        top.AddChild(mapButton);
        // 介-22：人生重心選了就沿用，想換隨時按這裡（下一段開始時重選）。
        _focusButton = new Button { Text = "換人生重心（F）", FocusMode = FocusModeEnum.None, Visible = false };
        _focusButton.Pressed += RequestFocusChange;
        top.AddChild(_focusButton);
        _log = new RichTextLabel
        {
            ScrollFollowing = true,
            BbcodeEnabled = true,
            SelectionEnabled = true,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        main.AddChild(_log);
        _log.GuiInput += e =>
        {
            if (_typing && e is InputEventMouseButton { Pressed: true })
                FinishTyping();
        };
        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 6);
        main.AddChild(_choices);
        // 介-11：右側分頁——角色、背包、偉業、史書。
        var side = new VBoxContainer { CustomMinimumSize = new Vector2(340, 0) };
        columns.AddChild(side);
        side.AddChild(FontButtons());
        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        side.AddChild(_tabs);
        RichTextLabel Page(string title)
        {
            var page = new RichTextLabel { Name = title, BbcodeEnabled = true, SizeFlagsVertical = SizeFlags.ExpandFill, FitContent = false };
            _tabs.AddChild(page);
            return page;
        }
        _sheet = Page("角色");
        _bag = Page("背包");
        _deeds = Page("偉業");
        _history = Page("史書");
        _timeline = Page("年表"); // 介-19
        _family = Page("人物"); // 介-20、人-7
        _tabs.TabChanged += tab =>
        {
            if (tab == 3)
                _ = RefreshHistory();
        };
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
        var c = session.Character;
        UpdateFocusButton();
        // 介-4、態-9：善惡與名聲是隱藏的道德指標，不顯示。
        _status.Text = $"{c.Name}｜{c.Birth.Race}｜{session.Age} 歲｜{c.Rank}｜在{session.HereName}{(session.WantedHere ? "（被通緝）" : "")}｜健康 {c.Health}/{session.MaxHealth}｜金幣 {c.Gold}"
            + (c.Items.Count == 0 ? "" : $"｜道具 {c.Items.Distinct().Count()} 件");
        RefreshSheet();
        var prompt = session.Prompt;
        _log.PushColor(new Color(0.95f, 0.8f, 0.45f));
        _log.AddText($"\n【{prompt.Title}】\n");
        _log.Pop();
        foreach (var line in prompt.Lines)
            _log.AppendText(Rich(line) + "\n");
        TipsFor(session, prompt); // 介-21

        foreach (var child in _choices.GetChildren())
            child.QueueFree();
        if (prompt.Choices.Count == 0)
        {
            LifeSave.Delete(SaveFolder); // 介-10：這一生結束了，存檔也跟著刪掉
            // 承-4：從活著的子女中任選一位接續。
            foreach (var kid in session.LivingChildren)
            {
                var heir = new Button
                {
                    Text = $"以{kid.Name}（{session.AgeOf(kid)} 歲{(kid == session.LawHeir ? "，繼承人" : "")}）接續",
                    CustomMinimumSize = new Vector2(0, 44),
                };
                heir.Pressed += () => Begin(LifeSession.ContinueAs(session, kid));
                _choices.AddChild(heir);
            }
            // 承-7、世-2：在同一個世界開新局。
            var same = new Button { Text = "在這個世界開新局", CustomMinimumSize = new Vector2(0, 44) };
            same.Pressed += () => Begin(LifeSession.NewLifeInSameWorld(session, (ulong)DateTime.UtcNow.Ticks));
            _choices.AddChild(same);
            var again = new Button { Text = "再活一次", CustomMinimumSize = new Vector2(0, 44) };
            again.Pressed += ShowStart;
            _choices.AddChild(again);
            if (_typeFrom >= 0)
                StartTyping(_typeFrom);
            return;
        }
        for (var i = 0; i < prompt.Choices.Count; i++)
        {
            var choice = prompt.Choices[i];
            var index = i;
            var text = LifeText.Plain(choice.Text);
            var button = new Button
            {
                Text = choice.Check is null ? $"{i + 1}. {text}" : $"{i + 1}. {text}　〔{LifeText.Plain(choice.Check)}，成功率 {choice.Chance:P0}〕",
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0, 40),
                TooltipText = Tooltip(choice.Text + (choice.Check ?? "")),
            };
            if (choice.Check is not null && choice.Chance is { } chance)
            {
                var color = OddsColor(chance);
                foreach (var name in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
                    button.AddThemeColorOverride(name, color);
            }
            button.Pressed += () => _ = Choose(index);
            _choices.AddChild(button);
        }
        if (_typeFrom >= 0)
            StartTyping(_typeFrom);
        // 介-10：輪到選人生重心時自動存檔；時-10：存完再在背景先推進下一段世界（兩件事都不能和選擇同時進行）。
        var save = session.CanSave;
        if (save || session.CanPrepareWorld)
        {
            var folder = SaveFolder;
            var digest = _digest;
            _prepare = Task.Run(() =>
            {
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
                    session.PrepareWorld();
            });
        }
    }

    private async Task Choose(int index)
    {
        if (_busy || _session is null)
            return;
        _busy = true;
        foreach (var child in _choices.GetChildren())
        {
            if (child is Button b)
                b.Disabled = true;
        }
        try
        {
            if (_prepare is not null)
            {
                await _prepare;
                _prepare = null;
            }
            if (_digest is not null)
                await _digest; // 介-11
            var session = _session;
            var chosen = session.Prompt.Choices[index].Text;
            var result = await Task.Run(() => session.Choose(index));
            _typeFrom = _log.GetTotalCharacterCount();
            _log.PushColor(new Color(0.6f, 0.8f, 1f));
            _log.AddText($"→ {LifeText.Plain(chosen)}\n");
            _log.Pop();
            foreach (var line in result)
                _log.AppendText(Rich(line) + "\n");
            ShowPrompt();
        }
        finally
        {
            _busy = false;
        }
    }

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
    };

    /// <summary>把事件文字轉成 BBCode：一般文字跳脫方括號，重要詞依類別上色並加滑鼠說明。</summary>
    private static string Rich(string line)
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
            var hint = Describe(seg.Category, seg.Text).Replace("[", "(").Replace("]", ")").Replace("\"", "'");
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
    private static string Tooltip(string text)
        => string.Join("\n\n", LifeText.Terms(text).Distinct().Select(t => $"【{t.Name}】{Describe(t.Category, t.Name)}"));

    /// <summary>介-9、介-11：右側分頁（角色、背包、偉業；史書切過去時才算）。</summary>
    private void RefreshSheet()
    {
        var session = _session!;
        var c = session.Character;
        var lines = new List<string> { "【能力值】" };
        foreach (var a in Enum.GetValues<Ability>())
        {
            var score = c.EffectiveScore(a, LifeCatalog.Default);
            lines.Add($"{LifeText.Mark("屬性", Rules.Name(a))}　{score,3}{(score != c.Score(a) ? "＊" : "")}（天賦 {c.Talent[(int)a]}）");
        }
        lines.Add("");
        // 態-19、態-20：陣營與性格只顯示文字。
        lines.Add("【為人】");
        lines.Add(Temperament.Describe(c));
        lines.Add("");
        lines.Add("【熟練技能】");
        lines.Add(c.Proficiencies.Count == 0 ? "（尚無）" : string.Join("、", c.TrainedSkillLabels(x => LifeText.Mark("技能", x))));
        lines.Add("");
        lines.Add("【專長】");
        lines.Add(c.Feats.Count == 0 ? "（尚無）" : string.Join("、", c.Feats.Select(x => LifeText.Mark("專長", x))));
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
        _deeds.AppendText($"[b]偉業 {board.Count(d => d.Done)}／{board.Count}[/b]\n");
        foreach (var (name, done) in board)
            _deeds.AppendText(done ? $"[color=#ffd36e]★ {name}[/color]\n" : $"[color=#777777]☆ {name}[/color]\n");
        // 介-19、介-20：年表與家族。
        _timeline.Clear();
        _timeline.AppendText(string.Join("\n", session.Timeline().Select(Rich)));
        _family.Clear();
        _family.AppendText(string.Join("\n", session.FamilyTree().Select(line => line.StartsWith("──", StringComparison.Ordinal) ? $"[b]{Rich(line)}[/b]" : Rich(line))));
        _deeds.AppendText("\n[b]生平統計[/b]\n");
        foreach (var line in session.LifeStats())
            _deeds.AppendText(Rich(line) + "\n");
        if (_tabs.CurrentTab == 3)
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
        // 世界正在背景推進時先等它；讀史書的時候，選擇與推進也會等史書讀完（_digest）。
        var before = _prepare;
        var digest = Task.Run(() =>
        {
            before?.Wait();
            return session.WorldDigest();
        });
        _digest = digest;
        var lines = await digest;
        if (_session != session)
            return;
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

    // ── CI 冒煙測試 ──

    private async Task Smoke()
    {
        try
        {
            var options = new NewLifeOptions { Seed = 1, MapSize = DemoMapSize.Small, PrehistoryYears = 10, StartNumber = 1 };
            var life = await Task.Run(() => NewLifeStarter.Start(options));
            Begin(LifeSession.Start(life, options));
            for (var i = 0; i < 40 && !_session!.Ended; i++)
                await Choose(0);
            // 介-11、介-12：每個分頁都畫得出來、史書讀得完、字級能調。
            for (var tab = 0; tab < _tabs.GetTabCount(); tab++)
                _tabs.CurrentTab = tab;
            if (_digest is not null)
                await _digest;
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
                    await Choose(0);
                if (!_session.Ended && _session.Prompt.Title != "人生重心")
                    throw new InvalidOperationException("按了換人生重心，下一段沒有請你重選");
            }
            // 介-18：地圖畫得出來、關得掉。
            await ToggleMap();
            if (!MapOpen || _mapLayer!.FindChildren("*", "TextureRect", true, false).Count == 0)
                throw new InvalidOperationException("地圖沒有畫出來");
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
            GD.Print($"NEW_WORLD_SMOKE_OK: Choices={_session!.ChoicesMade} Age={_session.Age} Font={Fonts.Regular.GetFontName()} Deeds={_session.DeedBoard.Count(d => d.Done)}/{_session.DeedBoard.Count}");
        }
        catch (Exception e)
        {
            GD.PrintErr($"NEW_WORLD_SMOKE_FAIL: {e}");
        }
        GetTree().Quit();
    }
}
