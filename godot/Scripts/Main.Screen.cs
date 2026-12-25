using System;
using Godot;

namespace NewWorld.GodotClient;

/// <summary>介-23、介-34：畫面大小——填滿視窗（等比放大，可以不是整數倍）或清晰像素（整數倍放大、不留黑邊），以及全螢幕（F11）。</summary>
public partial class Main
{
    /// <summary>介-23：畫面基準。</summary>
    private const int BaseWidth = 1280, BaseHeight = 720;

    private static readonly string[] ScreenModes = { "填滿視窗", "清晰像素" };

    private string _screenMode = ScreenModes[0];

    private void LoadScreen()
    {
        var config = new ConfigFile();
        if (config.Load(SettingsPath) == Error.Ok)
            _screenMode = (string)config.GetValue("ui", "screen", ScreenModes[0]);
        if (Array.IndexOf(ScreenModes, _screenMode) < 0)
            _screenMode = ScreenModes[0];
        GetWindow().SizeChanged += ApplyScreen;
        ApplyScreen();
        if (LoadSetting("fullscreen", false))
            SetFullscreen(true);
    }

    /// <summary>介-34：照目前的模式設定縮放。清晰像素時，基準大小跟著視窗算，讓整數倍剛好填滿。</summary>
    private void ApplyScreen()
    {
        var window = GetWindow();
        window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        window.ContentScaleAspect = Window.ContentScaleAspectEnum.Expand;
        if (_screenMode == "清晰像素")
        {
            var size = window.Size;
            var scale = Math.Max(1, Math.Min(size.X / BaseWidth, size.Y / BaseHeight));
            window.ContentScaleStretch = Window.ContentScaleStretchEnum.Integer;
            window.ContentScaleSize = new Vector2I(Math.Max(1, size.X / scale), Math.Max(1, size.Y / scale));
        }
        else
        {
            window.ContentScaleStretch = Window.ContentScaleStretchEnum.Fractional;
            window.ContentScaleSize = new Vector2I(BaseWidth, BaseHeight);
        }
    }

    private void SetScreenMode(string mode)
    {
        _screenMode = mode;
        var config = new ConfigFile();
        config.Load(SettingsPath);
        config.SetValue("ui", "screen", mode);
        config.Save(SettingsPath);
        ApplyScreen();
    }

    private void SetFullscreen(bool on)
    {
        GetWindow().Mode = on ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
        SaveSetting("fullscreen", on);
        if (_fullscreenToggle is not null && IsInstanceValid(_fullscreenToggle))
            _fullscreenToggle.SetPressedNoSignal(on);
    }

    private CheckButton? _fullscreenToggle;

    /// <summary>介-34：設定頁的「畫面」一列。</summary>
    private Control ScreenButtons()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(new Label { Text = "畫面" });
        var modes = new OptionButton { FocusMode = FocusModeEnum.None };
        foreach (var mode in ScreenModes)
            modes.AddItem(mode);
        modes.Selected = Array.IndexOf(ScreenModes, _screenMode);
        modes.ItemSelected += i => SetScreenMode(ScreenModes[i]);
        row.AddChild(modes);
        _fullscreenToggle = new CheckButton { Text = "全螢幕 F11", ButtonPressed = GetWindow().Mode == Window.ModeEnum.Fullscreen, FocusMode = FocusModeEnum.None };
        _fullscreenToggle.Toggled += SetFullscreen;
        row.AddChild(_fullscreenToggle);
        return row;
    }
}
