using Godot;

namespace NewWorld.GodotClient;

/// <summary>
/// 介-24～介-26：像素時代風格的配色、視窗框、按鈕與整套主題。
/// 視窗是深藍底、白框線加一圈內細線（參照勇者鬥惡龍），用一張小圖做九宮格拉伸，像素不會糊。
/// </summary>
public static class Pixel
{
    // 【TEMP】介-26 配色；介-24 道具窗最多幾格、場景圖放大幾倍、視窗之間的間距。
    public static readonly Color Back = Color.FromHtml("#0a0d1a"), WindowBg = Color.FromHtml("#10183a"), Frame = Color.FromHtml("#e9e4d4"),
        Inner = Color.FromHtml("#3a4470"), Text = Color.FromHtml("#f4f1e8"), Gold = Color.FromHtml("#f2c35b"), Dim = Color.FromHtml("#9aa3c7"),
        Red = Color.FromHtml("#e8795f"), Purple = Color.FromHtml("#b48ae0"), Chosen = Color.FromHtml("#9ec8ff"),
        ButtonBg = Color.FromHtml("#1b2550"), ButtonHover = Color.FromHtml("#26346e"), ButtonPressed = Color.FromHtml("#0f1530"), HealthBg = Color.FromHtml("#2a1a24");

    public const int ItemSlots = 16, ItemColumns = 8, SceneScale = 3, Gap = 12;

    /// <summary>視窗框線的粗細（外框 3、底色 3、內細線 2）。</summary>
    private const int FrameWidth = 8;

    private static Texture2D? _frame;

    /// <summary>視窗框的九宮格小圖：外 3 像素白框、3 像素底色、2 像素內細線，四角各缺一點像圓角。</summary>
    private static Texture2D FrameTexture()
    {
        if (_frame is not null)
            return _frame;
        const int size = 20;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        image.Fill(Frame);
        image.FillRect(new Rect2I(3, 3, size - 6, size - 6), WindowBg);
        image.FillRect(new Rect2I(6, 6, size - 12, size - 12), Inner);
        image.FillRect(new Rect2I(8, 8, size - 16, size - 16), WindowBg);
        foreach (var (x, y) in new[] { (0, 0), (size - 1, 0), (0, size - 1), (size - 1, size - 1) })
        {
            image.SetPixel(x, y, Colors.Transparent);
            image.SetPixel(x == 0 ? 1 : size - 2, y, Colors.Transparent);
            image.SetPixel(x, y == 0 ? 1 : size - 2, Colors.Transparent);
        }
        return _frame = ImageTexture.CreateFromImage(image);
    }

    /// <summary>介-24：視窗（框線以內再留 padX、padY 的空白）。</summary>
    public static StyleBox Window(int padX = 14, int padY = 8)
    {
        var style = new StyleBoxTexture { Texture = FrameTexture() };
        style.SetTextureMarginAll(FrameWidth + 1);
        style.ContentMarginLeft = style.ContentMarginRight = FrameWidth + padX;
        style.ContentMarginTop = style.ContentMarginBottom = FrameWidth + padY;
        return style;
    }

    /// <summary>實心方框（按鈕、道具格、健康條）。</summary>
    public static StyleBoxFlat Box(Color background, Color border, int width = 2, int padX = 10, int padY = 4)
    {
        var style = new StyleBoxFlat { BgColor = background, BorderColor = border };
        style.SetBorderWidthAll(width);
        style.ContentMarginLeft = style.ContentMarginRight = padX;
        style.ContentMarginTop = style.ContentMarginBottom = padY;
        return style;
    }

    private static StyleBoxEmpty Empty(int padX = 0, int padY = 0)
        => new() { ContentMarginLeft = padX, ContentMarginRight = padX, ContentMarginTop = padY, ContentMarginBottom = padY };

    /// <summary>介-23～介-26：整套主題。所有畫面（開局、遊玩、怎麼玩、地圖、確認框）都用它。</summary>
    public static Theme Build(int fontSize)
    {
        var t = new Theme { DefaultFont = Fonts.Regular };
        // 視窗、標題、淡字、金字。
        t.SetTypeVariation("PixelWindow", "PanelContainer"); // 不能叫 Window：那是 Godot 內建類別的名字，當不了變體
        t.SetStylebox("panel", "PixelWindow", Window());
        t.SetStylebox("panel", "PanelContainer", Empty());
        t.SetColor("font_color", "Label", Text);
        t.SetTypeVariation("HeaderLarge", "Label");
        t.SetColor("font_color", "HeaderLarge", Gold);
        t.SetTypeVariation("Dim", "Label");
        t.SetColor("font_color", "Dim", Dim);
        t.SetTypeVariation("Gold", "Label");
        t.SetColor("font_color", "Gold", Gold);

        // 按鈕：深藍底白框，滑鼠移上去字變金色。
        foreach (var type in new[] { "Button", "OptionButton", "CheckButton", "Command" })
        {
            t.SetColor("font_color", type, Text);
            t.SetColor("font_hover_color", type, Gold);
            t.SetColor("font_pressed_color", type, Gold);
            t.SetColor("font_hover_pressed_color", type, Gold);
            t.SetColor("font_focus_color", type, Text);
            t.SetColor("font_disabled_color", type, Dim);
        }
        foreach (var type in new[] { "Button", "OptionButton" })
        {
            t.SetStylebox("normal", type, Box(ButtonBg, Frame));
            t.SetStylebox("hover", type, Box(ButtonHover, Frame));
            t.SetStylebox("pressed", type, Box(ButtonPressed, Gold));
            t.SetStylebox("hover_pressed", type, Box(ButtonPressed, Gold));
            t.SetStylebox("disabled", type, Box(WindowBg, Inner));
            var focus = Box(Colors.Transparent, Gold);
            focus.DrawCenter = false;
            t.SetStylebox("focus", type, focus);
        }
        foreach (var name in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            t.SetStylebox(name, "CheckButton", Empty(4, 2));
        // 功能列的按鈕：只有字，像遊戲選單。
        t.SetTypeVariation("Command", "Button");
        foreach (var name in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            t.SetStylebox(name, "Command", Empty(6, 2));

        // 輸入框、下拉選單、提示框、確認框。
        t.SetStylebox("normal", "LineEdit", Box(Back, Inner, padX: 8));
        var editFocus = Box(Colors.Transparent, Gold, padX: 8);
        editFocus.DrawCenter = false;
        t.SetStylebox("focus", "LineEdit", editFocus);
        t.SetColor("font_color", "LineEdit", Text);
        t.SetColor("font_placeholder_color", "LineEdit", Dim);
        t.SetColor("caret_color", "LineEdit", Gold);
        t.SetColor("selection_color", "LineEdit", Inner);
        t.SetStylebox("panel", "PopupMenu", Window(6, 4));
        t.SetStylebox("hover", "PopupMenu", Box(ButtonHover, ButtonHover, 0));
        t.SetColor("font_color", "PopupMenu", Text);
        t.SetColor("font_hover_color", "PopupMenu", Gold);
        t.SetColor("font_disabled_color", "PopupMenu", Dim);
        t.SetStylebox("panel", "TooltipPanel", Box(WindowBg, Frame, padX: 8, padY: 6));
        t.SetColor("font_color", "TooltipLabel", Text);
        t.SetStylebox("panel", "AcceptDialog", Window());

        // 故事與選單裡的文字：像素字沒有粗體，粗體也用同一個字型（標題改用金色）。
        t.SetColor("default_color", "RichTextLabel", Text);
        t.SetColor("selection_color", "RichTextLabel", Inner);
        foreach (var name in new[] { "normal_font", "bold_font", "italics_font", "bold_italics_font", "mono_font" })
            t.SetFont(name, "RichTextLabel", Fonts.Regular);
        t.SetConstant("line_separation", "RichTextLabel", 4);
        t.SetStylebox("normal", "RichTextLabel", Empty());
        t.SetStylebox("focus", "RichTextLabel", Empty());

        // 健康條、捲軸。
        t.SetStylebox("background", "ProgressBar", Box(HealthBg, Frame, padX: 0, padY: 0));
        t.SetStylebox("fill", "ProgressBar", Box(Red, Frame, padX: 0, padY: 0));
        foreach (var type in new[] { "VScrollBar", "HScrollBar" })
        {
            var track = Box(Back, Back, 0, 4, 4);
            t.SetStylebox("scroll", type, track);
            t.SetStylebox("scroll_focus", type, track);
            t.SetStylebox("grabber", type, Box(Inner, Inner, 0, 4, 4));
            t.SetStylebox("grabber_highlight", type, Box(Dim, Dim, 0, 4, 4));
            t.SetStylebox("grabber_pressed", type, Box(Frame, Frame, 0, 4, 4));
        }
        Resize(t, fontSize);
        return t;
    }

    /// <summary>介-12：換字級時，標題跟著放大縮小（一般字的 1.5 倍）。</summary>
    public static void Resize(Theme theme, int fontSize)
    {
        theme.DefaultFontSize = fontSize;
        theme.SetFontSize("font_size", "HeaderLarge", fontSize * 3 / 2);
    }

    /// <summary>一個視窗（PanelContainer 套 介-24 的框）。</summary>
    public static PanelContainer NewWindow(Control content, bool fill = false)
    {
        var window = new PanelContainer { ThemeTypeVariation = "PixelWindow" };
        if (fill)
            window.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        window.AddChild(content);
        return window;
    }
}
