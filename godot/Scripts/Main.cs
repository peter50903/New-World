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
    private VBoxContainer _choices = null!;
    private LifeSession? _session;
    private Task? _prepare;
    private bool _busy;
    private string? _waitingText;
    private double _waited;
    private Label? _waitLabel;

    public override void _Ready()
    {
        Theme = new Theme { DefaultFont = Fonts.Regular, DefaultFontSize = 18 };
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
        if (_waitLabel is null || _waitingText is null)
            return;
        _waited += delta;
        _waitLabel.Text = $"{_waitingText}（{_waited:0} 秒）";
    }

    // ── 開局 ──

    private void ShowStart()
    {
        Clear();
        _session = null;
        _root.AddChild(new Label { Text = "New-World｜冒險人生", ThemeTypeVariation = "HeaderLarge" });
        _root.AddChild(new Label { Text = "在一個有數百年歷史的世界裡出生，一路活到死亡。", AutowrapMode = TextServer.AutowrapMode.WordSmart });

        _root.AddChild(new Label { Text = "── 世界 ──" });
        var world = new OptionButton();
        foreach (var w in WorldChoices)
            world.AddItem(w);
        world.Selected = Directory.Exists(LibraryFolder) && File.Exists(Path.Combine(LibraryFolder, WorldLibrary.IndexFileName)) ? 0 : 1;
        _root.AddChild(world);
        _root.AddChild(new Label
        {
            Text = $"世界庫資料夾：{LibraryFolder}\n（從 GitHub Release「world-library-v121」下載 index.json 與 world-*.json.gz 放進這個資料夾）",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        _root.AddChild(new Label { Text = "── 出生 ──" });
        var mode = new OptionButton();
        mode.AddItem("全部隨機");
        mode.AddItem("自選");
        _root.AddChild(mode);
        var custom = new HBoxContainer();
        var status = new OptionButton();
        status.AddItem("出身隨機");
        foreach (var s in Enum.GetValues<BirthStatus>())
            status.AddItem(BirthStatuses.Name(s));
        var sex = new OptionButton();
        sex.AddItem("性別隨機");
        sex.AddItem("男");
        sex.AddItem("女");
        var name = new LineEdit { PlaceholderText = "名字（留空隨機）", CustomMinimumSize = new Vector2(220, 0) };
        custom.AddChild(status);
        custom.AddChild(sex);
        custom.AddChild(name);
        custom.Visible = false;
        mode.ItemSelected += i => custom.Visible = i == 1;
        _root.AddChild(custom);

        var start = new Button { Text = "開始這一生", CustomMinimumSize = new Vector2(0, 48) };
        start.Pressed += () =>
        {
            var options = new NewLifeOptions { StartNumber = (ulong)DateTime.UtcNow.Ticks };
            if (mode.Selected == 1)
            {
                options = options with
                {
                    Status = status.Selected == 0 ? null : (BirthStatus)(status.Selected - 1),
                    Sex = sex.Selected switch { 1 => DemoTempSex.Male, 2 => DemoTempSex.Female, _ => null },
                    GivenName = string.IsNullOrWhiteSpace(name.Text) ? null : name.Text.Trim(),
                };
            }
            _ = StartLife(world.Selected, options);
        };
        _root.AddChild(start);
    }

    private static string LibraryFolder => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "worlds"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "worlds");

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
            Begin(life, options);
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

    private void Begin(NewLife life, NewLifeOptions options)
    {
        Clear();
        _session = LifeSession.Start(life, options);
        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _root.AddChild(_status);
        _log = new RichTextLabel
        {
            ScrollFollowing = true,
            SelectionEnabled = true,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _root.AddChild(_log);
        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 6);
        _root.AddChild(_choices);
        ShowPrompt();
    }

    private void ShowPrompt()
    {
        var session = _session!;
        var c = session.Character;
        _status.Text = $"{c.Name}｜{session.Age} 歲｜健康 {c.Health}/{c.MaxHealth}｜金幣 {c.Gold}｜本心 {Rules.MoralityName(c.Morality)}｜善名 {c.GoodFame}｜惡名 {c.BadFame}";
        var prompt = session.Prompt;
        _log.PushColor(new Color(0.95f, 0.8f, 0.45f));
        _log.AddText($"\n【{prompt.Title}】\n");
        _log.Pop();
        foreach (var line in prompt.Lines)
            _log.AddText(line + "\n");

        foreach (var child in _choices.GetChildren())
            child.QueueFree();
        if (prompt.Choices.Count == 0)
        {
            var again = new Button { Text = "再活一次", CustomMinimumSize = new Vector2(0, 44) };
            again.Pressed += ShowStart;
            _choices.AddChild(again);
            return;
        }
        for (var i = 0; i < prompt.Choices.Count; i++)
        {
            var choice = prompt.Choices[i];
            var index = i;
            var button = new Button
            {
                Text = choice.Check is null ? $"{i + 1}. {choice.Text}" : $"{i + 1}. {choice.Text}　〔{choice.Check}，成功率 {choice.Chance:P0}〕",
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0, 40),
            };
            button.Pressed += () => _ = Choose(index);
            _choices.AddChild(button);
        }
        // 時-10：玩家閱讀與選擇時，背景先推進下一段世界。
        if (session.CanPrepareWorld)
            _prepare = Task.Run(session.PrepareWorld);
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
            var session = _session;
            var chosen = session.Prompt.Choices[index].Text;
            var result = await Task.Run(() => session.Choose(index));
            _log.PushColor(new Color(0.6f, 0.8f, 1f));
            _log.AddText($"→ {chosen}\n");
            _log.Pop();
            foreach (var line in result)
                _log.AddText(line + "\n");
            ShowPrompt();
        }
        finally
        {
            _busy = false;
        }
    }

    private void Clear()
    {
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
            Begin(life, options);
            for (var i = 0; i < 40 && !_session!.Ended; i++)
                await Choose(0);
            GD.Print($"NEW_WORLD_SMOKE_OK: Choices={_session!.ChoicesMade} Age={_session.Age} Font={Fonts.Regular.GetFontName()}");
        }
        catch (Exception e)
        {
            GD.PrintErr($"NEW_WORLD_SMOKE_FAIL: {e}");
        }
        GetTree().Quit();
    }
}
