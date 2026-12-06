using Godot;

namespace NewWorld.GodotClient;

/// <summary>介面字型：用系統裡的中文字型（Windows 微軟正黑體、macOS 蘋方、Linux 思源黑體），找不到時退回 Godot 預設字型。</summary>
public static class Fonts
{
    private static Font? _regular;

    public static Font Regular => _regular ??= new SystemFont
    {
        FontNames = new[] { "Microsoft JhengHei UI", "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC", "Noto Sans TC", "Source Han Sans TC" },
        Fallbacks = new Godot.Collections.Array<Font> { ThemeDB.FallbackFont },
    };
}
