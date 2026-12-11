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

        // 介-10：有存檔就能繼續上一次的人生。
        if (LifeSave.Exists(SaveFolder))
        {
            var resume = new Button { Text = "繼續上一次的人生", CustomMinimumSize = new Vector2(0, 48) };
            resume.Pressed += () => _ = ResumeLife();
            _root.AddChild(resume);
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

        var start = new Button { Text = "開始這一生", CustomMinimumSize = new Vector2(0, 48) };
        start.Pressed += () =>
        {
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
        };
        _root.AddChild(start);
    }

    private static string LibraryFolder => OS.HasFeature("editor")
        ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "worlds"))
        : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? ".", "worlds");

    /// <summary>介-10：人生存檔的資料夾。</summary>
    private static string SaveFolder => ProjectSettings.GlobalizePath("user://life");

    private async Task ResumeLife()
    {
        Clear();
        _waitLabel = new Label();
        _root.AddChild(_waitLabel);
        _waited = 0;
        _waitingText = "正在讀取存檔";
        try
        {
            var session = await Task.Run(() => LifeSave.Load(SaveFolder));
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
        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        main.AddChild(_status);
        _log = new RichTextLabel
        {
            ScrollFollowing = true,
            BbcodeEnabled = true,
            SelectionEnabled = true,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        main.AddChild(_log);
        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 6);
        main.AddChild(_choices);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(300, 0) };
        columns.AddChild(panel);
        _sheet = new RichTextLabel { BbcodeEnabled = true, SizeFlagsVertical = SizeFlags.ExpandFill, FitContent = false };
        panel.AddChild(_sheet);
        if (resumed)
        {
            _log.AppendText("（讀取存檔，接著上次的人生。）\n\n── 生平 ──\n");
            foreach (var line in session.Character.Biography)
                _log.AppendText(Rich(line) + "\n");
        }
        ShowPrompt();
    }

    private void ShowPrompt()
    {
        var session = _session!;
        var c = session.Character;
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
            button.Pressed += () => _ = Choose(index);
            _choices.AddChild(button);
        }
        // 介-10：輪到選人生重心時自動存檔；時-10：存完再在背景先推進下一段世界（兩件事都不能和選擇同時進行）。
        var save = session.CanSave;
        if (save || session.CanPrepareWorld)
        {
            _prepare = Task.Run(() =>
            {
                if (save)
                {
                    try
                    {
                        LifeSave.Save(session, SaveFolder);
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
            var session = _session;
            var chosen = session.Prompt.Choices[index].Text;
            var result = await Task.Run(() => session.Choose(index));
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

    /// <summary>介-9：常駐角色欄。</summary>
    private void RefreshSheet()
    {
        var c = _session!.Character;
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
        lines.Add("【熟練技能】");
        lines.Add(c.Proficiencies.Count == 0 ? "（尚無）" : string.Join("、", c.TrainedSkillLabels(x => LifeText.Mark("技能", x))));
        lines.Add("");
        lines.Add("【專長】");
        lines.Add(c.Feats.Count == 0 ? "（尚無）" : string.Join("、", c.Feats.Select(x => LifeText.Mark("專長", x))));
        lines.Add("");
        // 戰-10：殘疾。
        if (c.Disabilities.Count > 0)
        {
            lines.Add("【殘疾】");
            lines.Add(string.Join("、", c.Disabilities.Select(x => LifeText.Mark("殘疾", x))));
        }
        lines.Add("【稱號】");
        lines.Add(c.Titles.Count == 0 ? "（尚無）" : string.Join("、", c.Titles.Select(x => LifeText.Mark("稱號", x))));
        lines.Add("【部屬】");
        lines.Add(c.Followers.Count == 0 ? "（尚無）" : string.Join("、", c.Followers.Select(x => LifeText.Mark("部屬", x))));
        // 承-3：子女與年紀。
        if (_session!.LivingChildren.Count > 0)
        {
            lines.Add("【子女】");
            lines.Add(string.Join("、", _session.LivingChildren.Select(k => $"{k.Name}（{_session.AgeOf(k)} 歲）")));
        }
        lines.Add("");
        lines.Add("【道具】");
        if (c.Items.Count == 0)
            lines.Add("（尚無）");
        // 物-1：穿戴中的裝備標示欄位；背包裡沒穿的裝備與消耗品不算加成。
        foreach (var item in c.Items.Distinct())
        {
            var g = LifeCatalog.Default.Glossary.GetValueOrDefault(("道具", item));
            var bonus = g is { Bonuses.Count: > 0 } ? "　" + string.Join("、", g.Bonuses.Select(b => $"{b.Key}{b.Value:+0;-0}")) : "";
            var count = c.Items.Count(x => x == item);
            var tag = g is null ? "" : g.World.Length > 0 ? "〔世界道具〕" : g.Wearable ? (c.Equipped.Contains(item) ? $"〔{g.Slot}〕" : "〔背包〕") : g.Slot == "消耗" ? "〔消耗〕" : "";
            lines.Add($"{tag}{LifeText.Mark("道具", item)}{(count > 1 ? $"×{count}" : "")}{bonus}");
        }
        _sheet.Clear();
        _sheet.AppendText(string.Join("\n", lines.Select(Rich)));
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
            Begin(LifeSession.Start(life, options));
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
