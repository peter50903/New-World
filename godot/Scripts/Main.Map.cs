using Godot;
using NewWorld.Rpg;

namespace NewWorld.GodotClient;

/// <summary>介-18：世界地圖——蓋住整個畫面的一層，畫地理、國度的勢力範圍與領地劃分。</summary>
public partial class Main
{
    /// <summary>【TEMP】介-18：圖例最多列幾個國度；每格最少、最多幾個像素。</summary>
    private const int TempMapLegendRealms = 12, TempMapMinPixels = 3, TempMapMaxPixels = 14;

    private Control? _mapLayer;
    private bool _mapLoading;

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

    private static Color RealmColor(int index) => Color.FromHsv(index * 0.618034f % 1f, 0.5f, 0.86f);

    private bool MapOpen => _mapLayer is not null && IsInstanceValid(_mapLayer);

    private void CloseMap()
    {
        if (MapOpen)
            _mapLayer!.QueueFree();
        _mapLayer = null;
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
            // 和史書一樣：世界正在背景推進時先等它；畫地圖的時候，選擇與推進也等它（_digest）。
            var before = _prepare;
            var previous = _digest;
            var task = Task.Run(() =>
            {
                before?.Wait();
                previous?.Wait();
                return session.WorldMap();
            });
            _digest = task;
            var data = await task;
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
        var style = new StyleBoxFlat { BgColor = new Color(0.08f, 0.09f, 0.11f, 0.97f) };
        style.SetContentMarginAll(20);
        layer.AddThemeStyleboxOverride("panel", style);
        AddChild(layer);
        _mapLayer = layer;
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        layer.AddChild(column);
        var header = new HBoxContainer();
        header.AddChild(new Label { Text = "世界地圖　　↑ 北", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var close = new Button { Text = "關閉（M／Esc）" };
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
        var px = (int)Math.Clamp(Math.Min((view.X - 360) / data.Columns, (view.Y - 110) / data.Rows), TempMapMinPixels, TempMapMaxPixels);
        var realmIndex = data.Realms.Select((r, i) => (r.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var image = Render(data, px, realmIndex);

        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(scroll);
        var canvas = new Control { CustomMinimumSize = new Vector2(image.GetWidth(), image.GetHeight()) };
        scroll.AddChild(canvas);
        canvas.AddChild(new TextureRect { Texture = ImageTexture.CreateFromImage(image), Size = new Vector2(image.GetWidth(), image.GetHeight()) });

        // 國度名稱寫在勢力範圍的中心。
        var shown = data.Realms.Take(TempMapLegendRealms).ToList();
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
            if (n == 0)
                continue;
            var label = new Label { Text = realm.Name };
            label.AddThemeFontSizeOverride("font_size", Math.Max(12, _fontSize - 4));
            label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0));
            label.AddThemeConstantOverride("outline_size", 4);
            canvas.AddChild(label);
            label.Position = new Vector2((float)((sx / n + 0.5) * px) - realm.Name.Length * label.GetThemeFontSize("font_size") / 2f,
                (float)((sy / n + 0.5) * px) - label.GetThemeFontSize("font_size"));
        }

        // 圖例。
        var legend = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0) };
        legend.AddThemeConstantOverride("separation", 4);
        body.AddChild(legend);
        legend.AddChild(new Label { Text = "── 國度 ──" });
        foreach (var realm in shown)
            legend.AddChild(LegendRow(RealmColor(realmIndex[realm.Id]), $"{(realm.Mine ? "▶ " : "")}{realm.Name}（{realm.Settlements} 座）"));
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
        legend.AddChild(new Label { Text = "點越大，聚落越大；白框＝國都。\n細線＝領地之間，粗線＝國界。", AutowrapMode = TextServer.AutowrapMode.WordSmart });
    }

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
