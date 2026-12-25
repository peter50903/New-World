using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Godot;
using NewWorld.Rpg;

namespace NewWorld.GodotClient;

/// <summary>
/// 介-30 場景小圖（第二版樣張）：索引圖換上白天／黃昏／夜晚 × 春夏秋冬的調色盤，畫上太陽、落日或月亮，
/// 再疊上時局（戰火、瘟疫、饑荒）與霧。資料在 SceneArt.Data.cs（tools/scene_art.py 產生）。
/// </summary>
internal static partial class SceneArt
{
    /// <summary>【TEMP】介-30：放大幾倍（240×132 × 2＝和舊圖一樣的 480×264）。</summary>
    internal const int TempScale = 2;

    private static readonly Dictionary<string, byte[]> Decoded = new();
    private static readonly Dictionary<SceneLook, Texture2D> Cache = new();

    public static bool Has(string kind) => Indexed.ContainsKey(kind);

    private static bool IsSky(int slot) => slot is SKY0 or SKY1 or SKY2 or SKY3 or CLOUD or CLOUD_SH or STAR0 or STAR1;

    private static byte[] Pixels(string kind)
    {
        if (Decoded.TryGetValue(kind, out var bytes))
            return bytes;
        using var input = new MemoryStream(Convert.FromBase64String(Indexed[kind]));
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return Decoded[kind] = output.ToArray();
    }

    public static Texture2D Render(SceneLook look)
    {
        if (Cache.TryGetValue(look, out var cached))
            return cached;
        var index = Pixels(look.Kind);
        var palette = (uint[])Palettes[(look.Time, look.Season)].Clone();
        if (look.Trouble == "饑荒")
            Wither(palette);
        var rgb = new Color[Width * Height];
        for (var i = 0; i < rgb.Length; i++)
            rgb[i] = ToColor(palette[index[i]]);
        DrawSun(look, index, rgb);
        switch (look.Trouble)
        {
            case "戰爭":
                War(index, rgb);
                break;
            case "瘟疫":
                Blend(rgb, index, y => y >= Height / 2 ? 0.28f : 0f, new Color("7a9a5a"), dither: true);
                break;
        }
        if (look.Fog)
            Blend(rgb, index, y => y is >= 40 and < 110 ? 0.55f - Math.Abs(y - 75) / 70f : 0f, new Color("c8d0dc"), dither: true);
        var image = Image.CreateEmpty(Width * TempScale, Height * TempScale, false, Image.Format.Rgba8);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
                image.FillRect(new Rect2I(x * TempScale, y * TempScale, TempScale, TempScale), rgb[y * Width + x]);
        }
        return Cache[look] = ImageTexture.CreateFromImage(image);
    }

    private static Color ToColor(uint rgb) => new(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f);

    /// <summary>太陽、落日、月亮只畫在天空上——被山、房子擋住的部分自然看不到。</summary>
    private static void DrawSun(SceneLook look, byte[] index, Color[] rgb)
    {
        var at = look.Time switch { "白天" => 0, "黃昏" => 3, _ => 6 };
        var suns = Suns[look.Kind];
        var (cx, cy, r) = (suns[at], suns[at + 1], suns[at + 2]);
        var color = ToColor(SunColors[look.Time]);
        for (var y = cy - r; y <= cy + r; y++)
        {
            for (var x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Height || (x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r + r)
                    continue;
                var i = y * Width + x;
                if (!IsSky(index[i]))
                    continue;
                // 月亮右下缺一角（上弦月）。
                var shade = look.Time == "夜晚" && (x - cx - 2) * (x - cx - 2) + (y - cy + 1) * (y - cy + 1) <= r * r - 2;
                rgb[i] = shade ? rgb[i] : color;
            }
        }
    }

    /// <summary>饑荒：草地、田、樹葉枯黃。</summary>
    private static void Wither(uint[] palette)
    {
        foreach (var slot in new[] { GRASS, GRASS_HI, GRASS_DK, FIELD, FIELD_DK, LEAF, LEAF_HI, LEAF_DK, HILL, HILL_SH, HILL_FAR, HILL_FAR_SH, REED, REED_DK })
        {
            var c = ToColor(palette[slot]);
            var gray = (c.R + c.G + c.B) / 3f;
            var withered = new Color(gray * 1.08f, gray * 0.92f, gray * 0.62f);
            var mixed = c.Lerp(withered, 0.7f);
            palette[slot] = ((uint)(mixed.R8) << 16) | ((uint)mixed.G8 << 8) | (uint)mixed.B8;
        }
    }

    /// <summary>戰火：天邊泛紅，遠處升起兩道黑煙。</summary>
    private static void War(byte[] index, Color[] rgb)
    {
        Blend(rgb, index, y => y < 80 ? 0.35f * y / 80f : 0f, new Color("c0482c"), dither: false, skyOnly: true);
        var smoke = new Color("2e2a30");
        foreach (var (sx, top) in new[] { (58, 6), (186, 14) })
        {
            for (var y = top; y < 72; y++)
            {
                var spread = 2 + (72 - y) / 5;
                var drift = (72 - y) / 6;
                for (var x = sx + drift - spread; x <= sx + drift + spread; x++)
                {
                    if (x < 0 || x >= Width)
                        continue;
                    var edge = Math.Abs(x - (sx + drift)) / (float)spread;
                    if (Bayer(x, y) < 1f - edge * 0.8f - (72 - y) / 140f)
                        rgb[y * Width + x] = rgb[y * Width + x].Lerp(smoke, 0.75f);
                }
            }
        }
    }

    private static readonly int[,] BayerTable = { { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };

    private static float Bayer(int x, int y) => BayerTable[y % 4, x % 4] / 16f;

    private static void Blend(Color[] rgb, byte[] index, Func<int, float> amount, Color tint, bool dither, bool skyOnly = false)
    {
        for (var y = 0; y < Height; y++)
        {
            var a = amount(y);
            if (a <= 0)
                continue;
            for (var x = 0; x < Width; x++)
            {
                var i = y * Width + x;
                if (skyOnly && !IsSky(index[i]))
                    continue;
                if (dither)
                {
                    if (Bayer(x, y) < a)
                        rgb[i] = rgb[i].Lerp(tint, 0.6f);
                }
                else
                    rgb[i] = rgb[i].Lerp(tint, a);
            }
        }
    }
}
