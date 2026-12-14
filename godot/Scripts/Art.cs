using Godot;

namespace NewWorld.GodotClient;

/// <summary>
/// 介-24：像素小圖——道具圖示（8×8）、指令窗的 ▶ 游標、場景小圖（160×88）。全部寫在程式裡（字串或方塊），執行時才畫成貼圖並放大整數倍。
/// </summary>
public static class Art
{
    /// <summary>道具圖示與游標用的調色盤（一個字元一種顏色，「.」是透明）。</summary>
    private static readonly Dictionary<char, Color> Palette = new()
    {
        ['w'] = Color.FromHtml("#cfd6e6"),
        ['W'] = Color.FromHtml("#f4f1e8"),
        ['g'] = Color.FromHtml("#f2c35b"),
        ['G'] = Color.FromHtml("#a8802f"),
        ['b'] = Color.FromHtml("#8a5a3a"),
        ['B'] = Color.FromHtml("#5a3a24"),
        ['l'] = Color.FromHtml("#c49a5a"),
        ['r'] = Color.FromHtml("#e8795f"),
        ['R'] = Color.FromHtml("#a8463a"),
        ['p'] = Color.FromHtml("#f6c0b0"),
        ['e'] = Color.FromHtml("#5aa87a"),
        ['E'] = Color.FromHtml("#a8e0b8"),
        ['u'] = Color.FromHtml("#7fb8e8"),
        ['U'] = Color.FromHtml("#3f6fa8"),
        ['v'] = Color.FromHtml("#b48ae0"),
        ['V'] = Color.FromHtml("#6a4a9a"),
        ['d'] = Color.FromHtml("#3a4470"),
        ['k'] = Color.FromHtml("#1a1428"),
        ['y'] = Color.FromHtml("#d8c69a"),
        ['s'] = Color.FromHtml("#8f97ab"),
    };

    /// <summary>介-24：道具圖示，依名稱分類。</summary>
    private static readonly Dictionary<string, string[]> Icons = new()
    {
        ["藥水"] = new[]
        {
            "...yy...",
            "...ww...",
            "..wWww..",
            ".rrrrrr.",
            ".rprrrr.",
            ".rrrrrr.",
            ".RrrrrR.",
            "..RRRR..",
        },
        ["甲"] = new[]
        {
            "ww....ww",
            "wwwddwww",
            "wWwwwwWw",
            ".wwwwww.",
            ".wwddww.",
            ".wwwwww.",
            ".wsssw..",
            "..wwww..",
        },
        ["弓"] = new[]
        {
            "..bbbW..",
            ".b...W..",
            "b....W..",
            "b...wwW.",
            "b....W..",
            "b....W..",
            ".b...W..",
            "..bbbW..",
        },
        ["杖"] = new[]
        {
            ".....uu.",
            "....uWuu",
            "....uuuu",
            ".....uu.",
            "....b...",
            "...b....",
            "..b.....",
            ".b......",
        },
        ["匕首"] = new[]
        {
            "........",
            "......w.",
            ".....wW.",
            "....wW..",
            "..gwW...",
            "...g....",
            "..b.....",
            ".b......",
        },
        ["錘"] = new[]
        {
            "..sws...",
            ".swwws..",
            ".swwws..",
            "..sws...",
            "...b....",
            "...b....",
            "...b....",
            "...B....",
        },
        ["斧"] = new[]
        {
            ".sww....",
            "swwww...",
            "swwwwb..",
            ".swwb...",
            "...b....",
            "..b.....",
            ".b......",
            "b.......",
        },
        ["劍"] = new[]
        {
            "......ww",
            "......wW",
            "....wwW.",
            "...wwW..",
            ".g.wW...",
            "..gg....",
            ".bgG....",
            "b...g...",
        },
        ["斗篷"] = new[]
        {
            "...gg...",
            "..vvvv..",
            ".vvvvvv.",
            ".vvVvvv.",
            "vvvVvvvv",
            "vvvVvvvv",
            "vvvVvvvv",
            "vV.vV.vV",
        },
        ["靴"] = new[]
        {
            "..bbb...",
            "..blb...",
            "..blb...",
            "..blb...",
            "..blbb..",
            "..bllbb.",
            ".bblllb.",
            ".BBBBBB.",
        },
        ["手套"] = new[]
        {
            ".l.l.l..",
            ".l.l.l..",
            ".lllll.l",
            ".lllllll",
            ".llllll.",
            ".lllll..",
            "..bbbb..",
            "..bbbb..",
        },
        ["戒指"] = new[]
        {
            "...uu...",
            "..uWuu..",
            "...uu...",
            "..g..g..",
            ".g....g.",
            ".g....g.",
            "..g..g..",
            "...gg...",
        },
        ["頭飾"] = new[]
        {
            "........",
            "g..gg..g",
            "gg.gg.gg",
            "gggggggg",
            "grggggug",
            "gGgGgGgG",
            "........",
            "........",
        },
        ["護符"] = new[]
        {
            "g......g",
            ".g....g.",
            "..g..g..",
            "...gg...",
            "..gggg..",
            ".gguugg.",
            ".gguUgg.",
            "..gggg..",
        },
        ["書信"] = new[]
        {
            ".yyyyyy.",
            ".ybbby..",
            ".yyyyyy.",
            ".ybbbby.",
            ".yyyyyy.",
            ".ybbyry.",
            ".yyyyyy.",
            "........",
        },
        ["寶石"] = new[]
        {
            "........",
            "..uuuu..",
            ".uWuuuu.",
            "uuWuuuuu",
            "UuuuuuuU",
            ".UuuuuU.",
            "..UuuU..",
            "...UU...",
        },
        ["袋子"] = new[]
        {
            "...bb...",
            "..b..b..",
            "..bbbb..",
            ".bllllb.",
            "blllllb.",
            "bllllllb",
            ".bllllb.",
            "..bbbb..",
        },
    };

    /// <summary>介-24：道具名稱含哪些字就用哪個圖示（照順序找第一個；都沒有＝袋子）。</summary>
    private static readonly (string Icon, string[] Words)[] IconWords =
    {
        ("藥水", new[] { "藥水" }),
        ("甲", new[] { "甲" }),
        ("弓", new[] { "弓" }),
        ("杖", new[] { "杖" }),
        ("匕首", new[] { "匕首", "刃", "鐵片", "龍牙" }),
        ("錘", new[] { "錘" }),
        ("斧", new[] { "斧" }),
        ("劍", new[] { "劍" }),
        ("斗篷", new[] { "斗篷" }),
        ("靴", new[] { "靴", "鞋" }),
        ("手套", new[] { "手套", "護手" }),
        ("戒指", new[] { "戒" }),
        ("頭飾", new[] { "冠", "帽", "頭帶", "頭盔", "護目鏡" }),
        ("護符", new[] { "護符", "護身符", "胸針", "聖徽", "徽章", "徽記", "信物", "鱗" }),
        ("書信", new[] { "書", "信", "地圖", "通行證" }),
        ("寶石", new[] { "心", "眼", "石", "碎片" }),
    };

    private static readonly string[] CursorRows = { "g....", "gg...", "ggg..", "gggg.", "ggg..", "gg...", "g...." };

    /// <summary>城堡廣場（黃昏）：用方塊畫（x, y, 寬, 高, 顏色）。</summary>
    private static readonly (int X, int Y, int W, int H, string Color)[] CastleSquare =
    {
        (0, 0, 160, 88, "3b2a4f"), (0, 18, 160, 14, "5b3a5c"), (0, 32, 160, 10, "8a4a52"), (0, 42, 160, 6, "c4704f"), (122, 8, 10, 10, "f6e3a8"), (124, 6, 6, 2, "f6e3a8"),
        (124, 18, 6, 2, "f6e3a8"), (20, 10, 1, 1, "f4f1e8"), (48, 5, 1, 1, "f4f1e8"), (88, 12, 1, 1, "f4f1e8"), (104, 4, 1, 1, "f4f1e8"), (146, 20, 1, 1, "f4f1e8"),
        (0, 40, 30, 10, "2a1f3a"), (18, 34, 24, 16, "2a1f3a"), (130, 36, 30, 14, "2a1f3a"), (52, 22, 56, 30, "1a1428"), (48, 14, 12, 38, "1a1428"), (100, 14, 12, 38, "1a1428"),
        (74, 8, 12, 20, "1a1428"), (48, 12, 3, 2, "1a1428"), (53, 12, 3, 2, "1a1428"), (57, 12, 3, 2, "1a1428"), (100, 12, 3, 2, "1a1428"), (105, 12, 3, 2, "1a1428"),
        (109, 12, 3, 2, "1a1428"), (74, 6, 3, 2, "1a1428"), (79, 6, 3, 2, "1a1428"), (83, 6, 3, 2, "1a1428"), (53, 20, 2, 3, "f2c35b"), (105, 20, 2, 3, "f2c35b"),
        (79, 14, 2, 3, "f2c35b"), (76, 38, 8, 14, "0d0a16"), (0, 50, 160, 38, "4a3a3a"), (0, 50, 160, 2, "6b5244"), (0, 60, 160, 1, "3d3030"), (0, 72, 160, 1, "3d3030"),
        (24, 52, 2, 12, "2a2020"), (22, 48, 6, 5, "f29a4f"), (23, 46, 4, 2, "f6e3a8"), (134, 52, 2, 12, "2a2020"), (132, 48, 6, 5, "f29a4f"), (133, 46, 4, 2, "f6e3a8"),
        (38, 60, 4, 10, "1a1428"), (39, 57, 2, 3, "1a1428"), (46, 62, 4, 8, "1a1428"), (47, 59, 2, 3, "1a1428"), (110, 61, 4, 9, "1a1428"), (111, 58, 2, 3, "1a1428"),
        (118, 60, 4, 10, "1a1428"), (119, 57, 2, 3, "1a1428"), (58, 64, 4, 7, "1a1428"), (100, 63, 4, 8, "1a1428"), (68, 62, 5, 14, "2d3a6a"), (69, 58, 3, 4, "e8c9a0"),
        (73, 56, 1, 12, "cfd6e6"), (88, 62, 5, 14, "6a2d2d"), (89, 58, 3, 4, "e8c9a0"), (86, 56, 1, 12, "cfd6e6"),
    };

    /// <summary>介-28：墓碑（夜色、月亮、墓碑上的十字與刻字、草與小花）。</summary>
    private static readonly (int X, int Y, int W, int H, string Color)[] Tombstone =
    {
        (0, 0, 64, 72, "2a2140"), (0, 40, 64, 32, "3b3a2a"), (0, 40, 64, 2, "5a6a3a"), (52, 6, 6, 6, "f6e3a8"), (8, 10, 1, 1, "f4f1e8"),
        (30, 4, 1, 1, "f4f1e8"), (44, 16, 1, 1, "f4f1e8"), (18, 20, 28, 36, "8a8fa8"), (20, 16, 24, 4, "8a8fa8"), (24, 14, 16, 2, "8a8fa8"),
        (18, 20, 2, 36, "a8adc4"), (44, 20, 2, 36, "6a6f88"), (30, 22, 4, 12, "5a5f78"), (26, 26, 12, 3, "5a5f78"), (23, 40, 18, 1, "5a5f78"),
        (23, 44, 18, 1, "5a5f78"), (23, 48, 12, 1, "5a5f78"), (14, 56, 36, 4, "5a5f78"), (10, 58, 4, 3, "5aa87a"), (50, 58, 4, 3, "5aa87a"),
        (11, 56, 2, 2, "e8795f"),
    };

    /// <summary>介-28：偉業的緞帶獎章（新的金色、其他銀藍）。</summary>
    private static readonly string[] MedalGold = { "..gggg..", "..gWWg..", "..gWWg..", "..gggg..", "..r..r..", "..r..r..", "..r..r..", "..r..r.." };
    private static readonly string[] MedalSilver = { "..wwww..", "..wuuw..", "..wuuw..", "..wwww..", "..u..u..", "..u..u..", "..u..u..", "..u..u.." };

    private static readonly Dictionary<string, Texture2D> IconCache = new(StringComparer.Ordinal);
    private static Texture2D? _cursor, _scene, _tomb, _medalGold, _medalSilver;

    /// <summary>道具名稱 → 圖示分類。</summary>
    public static string IconOf(string item)
        => IconWords.FirstOrDefault(x => x.Words.Any(w => item.Contains(w, StringComparison.Ordinal))).Icon ?? "袋子";

    /// <summary>道具圖示（放大 5 倍＝40×40）。</summary>
    public static Texture2D Icon(string item)
    {
        var name = IconOf(item);
        if (!IconCache.TryGetValue(name, out var texture))
            IconCache[name] = texture = Draw(Icons[name], 5);
        return texture;
    }

    /// <summary>指令窗的 ▶ 游標（放大 3 倍）。</summary>
    public static Texture2D Cursor => _cursor ??= Draw(CursorRows, 3);

    /// <summary>介-24：場景小圖（第一版只有城堡廣場）。</summary>
    public static Texture2D Scene => _scene ??= DrawScene(CastleSquare, 160, 88, Pixel.SceneScale);

    /// <summary>介-28：墓碑小圖（64×72 放大 4 倍）。</summary>
    public static Texture2D Tomb => _tomb ??= DrawScene(Tombstone, 64, 72, 4);

    /// <summary>介-28：偉業緞帶的獎章（放大 4 倍）。</summary>
    public static Texture2D Medal(bool fresh) => fresh ? _medalGold ??= Draw(MedalGold, 4) : _medalSilver ??= Draw(MedalSilver, 4);

    private static Texture2D Draw(string[] rows, int scale)
    {
        var width = rows.Max(r => r.Length);
        var image = Image.CreateEmpty(width * scale, rows.Length * scale, false, Image.Format.Rgba8);
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                if (Palette.TryGetValue(rows[y][x], out var color))
                    image.FillRect(new Rect2I(x * scale, y * scale, scale, scale), color);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    private static Texture2D DrawScene((int X, int Y, int W, int H, string Color)[] rects, int width, int height, int scale)
    {
        var image = Image.CreateEmpty(width * scale, height * scale, false, Image.Format.Rgba8);
        foreach (var r in rects)
            image.FillRect(new Rect2I(r.X * scale, r.Y * scale, r.W * scale, r.H * scale), Color.FromHtml("#" + r.Color));
        return ImageTexture.CreateFromImage(image);
    }
}
