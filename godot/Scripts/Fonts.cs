using Godot;

namespace NewWorld.GodotClient;

/// <summary>
/// 介-23：介面字型是俐方體11號（Cubic 11，SIL OFL 1.1，字型檔與授權檔在 godot/Fonts/），關閉反鋸齒；
/// 字型缺的字退回系統中文字型（Windows 微軟正黑體、macOS 蘋方、Linux 思源黑體）。讀不到字型檔時整個退回系統字型。
/// </summary>
public static class Fonts
{
    private const string PixelFontPath = "res://Fonts/Cubic_11.ttf";

    private static Font? _regular;

    /// <summary>有沒有用上像素字型（冒煙測試檢查）。</summary>
    public static bool Pixel { get; private set; }

    public static Font Regular => _regular ??= Load();

    private static Font Load()
    {
        var system = new SystemFont
        {
            FontNames = new[] { "Microsoft JhengHei UI", "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC", "Noto Sans TC", "Source Han Sans TC" },
            Fallbacks = new Godot.Collections.Array<Font> { ThemeDB.FallbackFont },
        };
        if (!ResourceLoader.Exists(PixelFontPath) || ResourceLoader.Load(PixelFontPath) is not FontFile cubic)
            return system;
        cubic.Antialiasing = TextServer.FontAntialiasing.None;
        cubic.Hinting = TextServer.Hinting.None;
        cubic.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
        cubic.Fallbacks = new Godot.Collections.Array<Font> { system };
        Pixel = true;
        return cubic;
    }
}
