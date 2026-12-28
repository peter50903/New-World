using Godot;
using NewWorld.Rpg;

namespace NewWorld.GodotClient;

/// <summary>介-18：世界地圖——蓋住整個畫面的一層，畫地理、國度的勢力範圍與領地劃分。</summary>
public partial class Main
{
    /// <summary>【TEMP】介-18：圖例最多列幾個國度；整張地圖時每格最少、最多幾個像素；放大時每格最多幾個像素、每次放大幾倍。</summary>
    private const int TempMapLegendRealms = 12, TempMapMinPixels = 3, TempMapMaxPixels = 40, TempMapZoomMaxPixels = 48;
    private const float TempMapZoomStep = 1.5f;

    /// <summary>圖的邊長上限（像素，貼圖不能太大）。</summary>
    private const int MapTextureLimit = 16000;

    private Control? _mapLayer;
    private bool _mapLoading;

    // 介-18 縮放：目前的地圖、每格幾個像素、整張時幾個像素、捲動框與畫布。
    private WorldMapData? _mapData;
    private IReadOnlyDictionary<int, int>? _mapRealmIndex;
    private List<(string Name, double Column, double Row)> _mapLabels = new();

    /// <summary>介-36：國都的名字（以格為單位，縮放時跟著移）。</summary>
    private List<(string Name, double Column, double Row, Color Color)> _mapCapitals = new();
    private int _mapPx, _mapFitPx;
    private ScrollContainer? _mapScroll;
    private Control? _mapCanvas;
    private Label? _mapZoomLabel;
    private bool _mapDragging;

    private static readonly Color SeaColor = new(0.22f, 0.36f, 0.55f);
    private static readonly Color RiverColor = new(0.47f, 0.67f, 0.86f);
    private static readonly Color BorderColor = new(0.12f, 0.12f, 0.12f);
    private static readonly Color[] WildColors =
    {
        SeaColor,
        new(0.76f, 0.73f, 0.56f), // 草原
        new(0.43f, 0.56f, 0.39f), // 森林
        new(0.63f, 0.56f, 0.45f), // 丘陵
        RiverColor,
    };

    /// <summary>不屬於任何國度的聚落領地。</summary>
    private static readonly Color FreeLandColor = new(0.86f, 0.82f, 0.70f);

    private static Color RealmColor(int index) => Color.FromHsv(index * 0.618034f % 1f, 0.6f, 0.86f);

    private bool MapOpen => _mapLayer is not null && IsInstanceValid(_mapLayer);

    private void CloseMap()
    {
        if (MapOpen)
            _mapLayer!.QueueFree();
        _mapLayer = null;
        _mapData = null;
        _mapScroll = null;
        _mapCanvas = null;
        _mapZoomLabel = null;
        _mapDragging = false;
    }

    private async Task ToggleMap()
    {
        if (MapOpen)
        {
            CloseMap();
            return;
        }
        if (_session is null || _mapLoading)
            return;
        _mapLoading = true;
        try
        {
            var session = _session;
            var layer = MapLayer(out var body);
            body.AddChild(new Label { Text = "正在攤開地圖……" });
            // 和史書一樣：世界正在背景推進時先請它停下來；畫地圖的時候，選擇與推進也等它（_digest），畫完再接著推進。
            var before = PausePreparing();
            var previous = _digest;
            var task = Task.Run(() =>
            {
                before.Wait();
                previous?.Wait();
                return session.WorldMap();
            });
            _digest = task;
            var data = await task;
            if (_session == session && !_busy && !_awaitingContinue)
                StartPreparing();
            if (_session != session || !IsInstanceValid(layer))
                return;
            foreach (var child in body.GetChildren())
                child.QueueFree();
            DrawMap(body, data);
        }
        finally
        {
            _mapLoading = false;
        }
    }

    /// <summary>蓋住整個畫面的底板：標題列（北、關閉）與內容區。</summary>
    private Control MapLayer(out HBoxContainer body)
    {
        var layer = new PanelContainer();
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.AddThemeStyleboxOverride("panel", Pixel.Window(16, 12)); // 介-26
        AddChild(layer);
        _mapLayer = layer;
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        layer.AddChild(column);
        var header = new HBoxContainer();
        header.AddChild(new Label { Text = "世界地圖　　↑ 北", ThemeTypeVariation = "Gold", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var close = new Button { Text = "關閉（M／Esc）", FocusMode = FocusModeEnum.None };
        close.Pressed += CloseMap;
        header.AddChild(close);
        column.AddChild(header);
        body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 16);
        column.AddChild(body);
        return layer;
    }

    private void DrawMap(HBoxContainer body, WorldMapData data)
    {
        var view = GetViewportRect().Size;
        _mapData = data;
        _mapFitPx = (int)Math.Clamp(Math.Min((view.X - 360) / data.Columns, (view.Y - 110) / data.Rows), TempMapMinPixels, TempMapMaxPixels);
        _mapPx = _mapFitPx;
        _mapRealmIndex = data.Realms.Select((r, i) => (r.Id, i)).ToDictionary(x => x.Id, x => x.i);

        // 國度名稱寫在勢力範圍的中心（以格為單位記下，縮放時跟著移）。
        var shown = data.Realms.Take(TempMapLegendRealms).ToList();
        _mapLabels = new();
        foreach (var realm in shown)
        {
            double sx = 0, sy = 0;
            var n = 0;
            for (var row = 0; row < data.Rows; row++)
            {
                for (var col = 0; col < data.Columns; col++)
                {
                    if (data.Realm[data.Index(col, row)] != realm.Id)
                        continue;
                    sx += col;
                    sy += row;
                    n++;
                }
            }
            if (n > 0)
                _mapLabels.Add((realm.Name, sx / n + 0.5, sy / n + 0.5));
        }
        // 介-36：國都標出名字。
        _mapCapitals = data.Sites.Where(s => s.Capital && shown.Any(r => r.Id == s.Realm))
            .Select(s => ($"★{s.Name}", s.Column + 0.5, s.Row + 1.2, RealmColor(_mapRealmIndex[s.Realm]).Lightened(0.35f))).ToList();

        _mapScroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(_mapScroll);
        _mapCanvas = new Control { MouseFilter = MouseFilterEnum.Stop, MouseDefaultCursorShape = CursorShape.Drag };
        _mapCanvas.GuiInput += OnMapInput;
        _mapScroll.AddChild(_mapCanvas);
        PaintMap();

        // 圖例。
        var legend = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0) };
        legend.AddThemeConstantOverride("separation", 4);
        body.AddChild(legend);
        // 介-18 縮放：放大、縮小、全圖、所在地。
        var zoom = new HBoxContainer();
        zoom.AddThemeConstantOverride("separation", 6);
        foreach (var (text, action) in new (string, Action)[]
                 {
                     ("－", () => ZoomMap(1 / TempMapZoomStep, null)), ("＋", () => ZoomMap(TempMapZoomStep, null)),
                     ("全圖", () => ZoomMap(0, null)), ("所在地", ZoomToHere),
                 })
        {
            var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
            button.Pressed += action;
            zoom.AddChild(button);
        }
        legend.AddChild(zoom);
        _mapZoomLabel = new Label();
        legend.AddChild(_mapZoomLabel);
        legend.AddChild(new Label { Text = "滾輪或＋／－放大縮小，按住左鍵拖曳移動。", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        UpdateZoomLabel();
        // 介-36：你在哪裡、屬於哪個國度。
        var here = data.Sites.FirstOrDefault(s => s.Column == data.HereColumn && s.Row == data.HereRow);
        var mine = data.Realms.FirstOrDefault(r => r.Mine);
        legend.AddChild(new Label
        {
            Text = $"\n你在{here?.Name ?? "這裡"}，{(mine is null ? "不屬於任何國度" : $"屬於{mine.Name}")}。",
            ThemeTypeVariation = "Gold", AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });
        legend.AddChild(new Label { Text = "\n── 國度（顏色＝勢力範圍）──" });
        foreach (var realm in shown)
        {
            var capital = data.Sites.FirstOrDefault(s => s.Capital && s.Realm == realm.Id)?.Name;
            legend.AddChild(LegendRow(RealmColor(_mapRealmIndex[realm.Id]),
                $"{(realm.Mine ? "▶ " : "")}{realm.Name}（{(capital is null ? "" : $"國都 {capital}，")}{realm.Settlements} 座）"));
        }
        var rest = data.Realms.Skip(TempMapLegendRealms).ToList();
        if (rest.Count > 0)
            legend.AddChild(new Label { Text = $"其他 {rest.Count} 個國度" });
        if (data.Realms.Count == 0)
            legend.AddChild(new Label { Text = "（還沒有國度）" });
        legend.AddChild(new Label { Text = "\n── 圖例 ──" });
        legend.AddChild(LegendRow(FreeLandColor, "獨立聚落的領地"));
        legend.AddChild(LegendRow(WildColors[1], "荒野（草原）"));
        legend.AddChild(LegendRow(WildColors[2], "荒野（森林）"));
        legend.AddChild(LegendRow(WildColors[3], "荒野（丘陵）"));
        legend.AddChild(LegendRow(SeaColor, "海與湖"));
        legend.AddChild(LegendRow(RiverColor, "河"));
        legend.AddChild(LegendRow(new Color(0.9f, 0.15f, 0.15f), "你在這裡"));
        legend.AddChild(new Label { Text = "粗線＝國界，細線＝聚落的領地之間。\n點越大，聚落越大；白框與★＝國都。", AutowrapMode = TextServer.AutowrapMode.WordSmart });
    }

    /// <summary>介-18：照目前的每格像素重畫地圖與國度名稱。</summary>
    private void PaintMap()
    {
        if (_mapData is not { } data || _mapCanvas is null || _mapRealmIndex is null)
            return;
        foreach (var child in _mapCanvas.GetChildren())
        {
            _mapCanvas.RemoveChild(child);
            child.QueueFree();
        }
        var px = _mapPx;
        var image = Render(data, px, _mapRealmIndex);
        var size = new Vector2(image.GetWidth(), image.GetHeight());
        _mapCanvas.CustomMinimumSize = size;
        _mapCanvas.Size = size;
        _mapCanvas.AddChild(new TextureRect { Texture = ImageTexture.CreateFromImage(image), Size = size, MouseFilter = MouseFilterEnum.Ignore });
        // 介-36：國名寫大一點，國都的名字小一點（跟著國度的顏色）。
        foreach (var (name, column, row) in _mapLabels)
            AddMapLabel(name, column, row, Math.Max(16, _fontSize), new Color(1, 1, 1));
        foreach (var (name, column, row, color) in _mapCapitals)
            AddMapLabel(name, column, row, Math.Max(12, _fontSize - 6), color);

        void AddMapLabel(string text, double column, double row, int size, Color color)
        {
            var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color);
            label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0));
            label.AddThemeConstantOverride("outline_size", 4);
            _mapCanvas.AddChild(label);
            label.Position = new Vector2((float)(column * px) - text.Length * size / 2f, (float)(row * px) - size);
        }
    }

    /// <summary>介-18：放大到最多幾像素一格（貼圖太大的大地圖會更小）。</summary>
    private int MapZoomMax => _mapData is { } data ? Math.Max(_mapFitPx, Math.Min(TempMapZoomMaxPixels, MapTextureLimit / Math.Max(data.Columns, data.Rows))) : _mapFitPx;

    private void UpdateZoomLabel()
    {
        if (_mapZoomLabel is not null)
            _mapZoomLabel.Text = $"放大 ×{(double)_mapPx / Math.Max(1, _mapFitPx):0.#}";
    }

    /// <summary>
    /// 介-18：縮放。factor 0＝回到整張；anchor＝捲動框裡不動的那一點（null＝正中央）。
    /// </summary>
    private void ZoomMap(float factor, Vector2? anchor)
    {
        if (_mapData is null || _mapScroll is null)
            return;
        var old = _mapPx;
        var next = factor == 0 ? _mapFitPx : (int)Math.Round(old * factor);
        if (factor > 1 && next <= old)
            next = old + 1;
        if (factor is > 0 and < 1 && next >= old)
            next = old - 1;
        next = Math.Clamp(next, _mapFitPx, MapZoomMax);
        if (next == old)
            return;
        var at = anchor ?? _mapScroll.Size / 2;
        var cell = (new Vector2(_mapScroll.ScrollHorizontal, _mapScroll.ScrollVertical) + at) / old;
        _mapPx = next;
        PaintMap();
        UpdateZoomLabel();
        _ = ScrollMapTo(cell * next - at);
    }

    /// <summary>介-18：放大並移到所在地（紅圈）。</summary>
    private void ZoomToHere()
    {
        if (_mapData is not { HereColumn: >= 0 } data || _mapScroll is null)
            return;
        _mapPx = Math.Max(_mapPx, Math.Min(MapZoomMax, (int)Math.Round(_mapFitPx * TempMapZoomStep * TempMapZoomStep)));
        PaintMap();
        UpdateZoomLabel();
        _ = ScrollMapTo(new Vector2((data.HereColumn + 0.5f) * _mapPx, (data.HereRow + 0.5f) * _mapPx) - _mapScroll.Size / 2);
    }

    /// <summary>畫布換了大小，下一格才捲得過去。</summary>
    private async Task ScrollMapTo(Vector2 offset)
    {
        var scroll = _mapScroll;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (scroll is null || !IsInstanceValid(scroll) || scroll != _mapScroll)
            return;
        scroll.ScrollHorizontal = Math.Max(0, (int)offset.X);
        scroll.ScrollVertical = Math.Max(0, (int)offset.Y);
    }

    /// <summary>介-18：滾輪縮放（以滑鼠所在為中心）、按住左鍵拖曳移動。</summary>
    private void OnMapInput(InputEvent @event)
    {
        if (_mapScroll is null)
            return;
        var offset = new Vector2(_mapScroll.ScrollHorizontal, _mapScroll.ScrollVertical);
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } up:
                ZoomMap(TempMapZoomStep, up.Position - offset);
                _mapCanvas?.AcceptEvent();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } down:
                ZoomMap(1 / TempMapZoomStep, down.Position - offset);
                _mapCanvas?.AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } left:
                _mapDragging = left.Pressed;
                _mapCanvas?.AcceptEvent();
                break;
            case InputEventMouseMotion motion when _mapDragging:
                _mapScroll.ScrollHorizontal = Math.Max(0, _mapScroll.ScrollHorizontal - (int)motion.Relative.X);
                _mapScroll.ScrollVertical = Math.Max(0, _mapScroll.ScrollVertical - (int)motion.Relative.Y);
                _mapCanvas?.AcceptEvent();
                break;
        }
    }

    /// <summary>介-18：地圖開著時的縮放鍵（＋／－）。回傳有沒有處理。</summary>
    private bool MapZoomKey(Key key)
    {
        switch (key)
        {
            case Key.Equal or Key.Plus or Key.KpAdd:
                ZoomMap(TempMapZoomStep, null);
                return true;
            case Key.Minus or Key.KpSubtract:
                ZoomMap(1 / TempMapZoomStep, null);
                return true;
            default:
                return false;
        }
    }

    /// <summary>給自我測試用：目前每格幾像素。</summary>
    private int MapPixelsForTest => _mapPx;

    private static Control LegendRow(Color color, string text)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(new ColorRect { Color = color, CustomMinimumSize = new Vector2(18, 18) });
        row.AddChild(new Label { Text = text });
        return row;
    }

    /// <summary>介-18：把地圖畫成一張圖（每格 px×px 像素）。</summary>
    private static Image Render(WorldMapData data, int px, IReadOnlyDictionary<int, int> realmIndex)
    {
        var width = data.Columns * px;
        var height = data.Rows * px;
        var bytes = new byte[width * height * 3];
        void Put(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return;
            var i = (y * width + x) * 3;
            bytes[i] = (byte)(Math.Clamp(c.R, 0, 1) * 255);
            bytes[i + 1] = (byte)(Math.Clamp(c.G, 0, 1) * 255);
            bytes[i + 2] = (byte)(Math.Clamp(c.B, 0, 1) * 255);
        }
        int ProvinceAt(int col, int row) => col < 0 || row < 0 || col >= data.Columns || row >= data.Rows ? 0 : data.Province[data.Index(col, row)];
        int RealmAt(int col, int row) => col < 0 || row < 0 || col >= data.Columns || row >= data.Rows ? 0 : data.Realm[data.Index(col, row)];

        for (var row = 0; row < data.Rows; row++)
        {
            for (var col = 0; col < data.Columns; col++)
            {
                var i = data.Index(col, row);
                var terrain = data.Terrain[i];
                var province = data.Province[i];
                var realm = data.Realm[i];
                Color color;
                if (terrain is WorldMapData.Sea or WorldMapData.River)
                    color = WildColors[terrain];
                else if (province == 0)
                    color = WildColors[terrain];
                else
                {
                    color = realm != 0 && realmIndex.TryGetValue(realm, out var k) ? RealmColor(k) : FreeLandColor;
                    color = terrain switch
                    {
                        WorldMapData.Forest => color.Darkened(0.12f),
                        WorldMapData.Hills => color.Darkened(0.06f),
                        _ => color,
                    };
                }
                for (var y = 0; y < px; y++)
                {
                    for (var x = 0; x < px; x++)
                        Put(col * px + x, row * px + y, color);
                }
                // 邊界：右邊、下面的格不同領地就畫線；不同國度畫粗線。
                if (province == 0 && realm == 0)
                    continue;
                foreach (var (dc, dr) in new[] { (1, 0), (0, 1), (-1, 0), (0, -1) })
                {
                    var otherRealm = RealmAt(col + dc, row + dr);
                    var otherProvince = ProvinceAt(col + dc, row + dr);
                    if (otherProvince == province)
                        continue;
                    var thick = realm != otherRealm ? Math.Max(1, px / 4) : 1;
                    var line = realm != otherRealm ? BorderColor : color.Darkened(0.35f);
                    for (var t = 0; t < thick; t++)
                    {
                        for (var s = 0; s < px; s++)
                        {
                            var (x, y) = (dc, dr) switch
                            {
                                (1, 0) => (col * px + px - 1 - t, row * px + s),
                                (-1, 0) => (col * px + t, row * px + s),
                                (0, 1) => (col * px + s, row * px + px - 1 - t),
                                _ => (col * px + s, row * px + t),
                            };
                            Put(x, y, line);
                        }
                    }
                }
            }
        }

        void Disc(double cx, double cy, double r, Color c, bool ring = false)
        {
            for (var y = (int)(cy - r - 1); y <= (int)(cy + r + 1); y++)
            {
                for (var x = (int)(cx - r - 1); x <= (int)(cx + r + 1); x++)
                {
                    var d = Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy));
                    if (ring ? d <= r && d >= r - Math.Max(1.5, r / 4) : d <= r)
                        Put(x, y, c);
                }
            }
        }

        foreach (var site in data.Sites.OrderBy(s => s.Tier))
        {
            var cx = (site.Column + 0.5) * px;
            var cy = (site.Row + 0.5) * px;
            var r = Math.Max(1.0, px * (0.18 + 0.08 * site.Tier));
            if (site.Capital)
                Disc(cx, cy, r + Math.Max(1.5, px / 6.0), new Color(1, 1, 1));
            Disc(cx, cy, r, new Color(0.1f, 0.1f, 0.12f));
        }
        if (data.HereColumn >= 0)
            Disc((data.HereColumn + 0.5) * px, (data.HereRow + 0.5) * px, Math.Max(4, px * 1.1), new Color(0.9f, 0.15f, 0.15f), ring: true);
        return Image.CreateFromData(width, height, false, Image.Format.Rgb8, bytes);
    }
}
