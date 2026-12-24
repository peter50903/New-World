using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NewWorld.Rpg;

namespace NewWorld.GodotClient;

/// <summary>介-33：擲骰動畫（柏德之門式）——二十面骰翻滾、停在擲出的數字、逐項加上加值、亮出成敗。</summary>
public partial class Main
{
    /// <summary>【TEMP】介-33：翻滾多久、每次換數字的間隔、每項加值之間、亮出成敗後停多久（秒）。</summary>
    private const double TempDiceRollSeconds = 0.8, TempDiceTickSeconds = 0.05, TempDicePartSeconds = 0.25, TempDiceHoldSeconds = 1.0;

    private bool _diceAnimation = true;
    private Control? _diceLayer;
    private bool _diceSkip, _diceSkipAll;

    /// <summary>冒煙測試、截圖時照樣建出擲骰窗，但不等待。</summary>
    private bool _diceInstant;

    /// <summary>冒煙測試：至少播過一次擲骰窗。</summary>
    private bool _sawDice;

    private bool DiceOpen => _diceLayer is not null && IsInstanceValid(_diceLayer);

    private CheckButton DiceToggle()
    {
        var toggle = new CheckButton { Text = "擲骰動畫", ButtonPressed = _diceAnimation, FocusMode = FocusModeEnum.None };
        toggle.Toggled += on =>
        {
            _diceAnimation = on;
            SaveSetting("dice", on);
        };
        return toggle;
    }

    /// <summary>介-33：依序播這次選擇擲的骰；關掉動畫時什麼都不做。</summary>
    private async Task PlayDice(IReadOnlyList<DiceRoll> rolls)
    {
        if (rolls.Count == 0 || !_diceAnimation && !_diceInstant)
            return;
        _diceSkipAll = false;
        foreach (var roll in rolls)
        {
            if (_diceSkipAll)
                break;
            await PlayOne(roll);
        }
        CloseDice();
    }

    private async Task PlayOne(DiceRoll roll)
    {
        CloseDice();
        _diceSkip = false;
        _sawDice = true;
        var layer = new Control { MouseFilter = MouseFilterEnum.Stop };
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.GuiInput += e =>
        {
            if (e is InputEventMouseButton { Pressed: true })
                _diceSkip = true;
        };
        var shade = new ColorRect { Color = new Color(Pixel.Back, 0.6f), MouseFilter = MouseFilterEnum.Ignore };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.AddChild(shade);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.AddChild(center);
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(_fontSize * 22, 0) };
        column.AddThemeConstantOverride("separation", 10);
        var header = new Label { Text = $"{roll.Check}檢定　難度 {roll.Dc}", HorizontalAlignment = HorizontalAlignment.Center };
        header.AddThemeColorOverride("font_color", Pixel.Gold);
        column.AddChild(header);
        var number = Rules.Die;
        var spin = 0f;
        var tint = Pixel.Text;
        var die = new Control { CustomMinimumSize = new Vector2(_fontSize * 6, _fontSize * 6), SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        var dieFont = _fontSize * 2;
        die.Draw += () => DrawDie(die, number, spin, tint, dieFont);
        column.AddChild(die);
        var parts = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        parts.AddThemeColorOverride("font_color", Pixel.Dim);
        column.AddChild(parts);
        var total = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        column.AddChild(total);
        var verdict = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        column.AddChild(verdict);
        var hint = new Label { Text = "點一下或按任意鍵繼續；Esc 全部跳過", HorizontalAlignment = HorizontalAlignment.Center, ThemeTypeVariation = "Dim" };
        column.AddChild(hint);
        center.AddChild(Pixel.NewWindow(column));
        AddChild(layer);
        _diceLayer = layer;

        // 翻滾：數字亂跳、骰子轉動。
        var random = new Random(roll.Roll * 7919 + roll.Dc);
        for (var t = 0.0; t < TempDiceRollSeconds && !_diceSkip; t += TempDiceTickSeconds)
        {
            number = random.Next(1, Rules.Die + 1);
            spin = (float)(t / TempDiceRollSeconds * Math.PI * 4);
            die.QueueRedraw();
            if (!await Wait(TempDiceTickSeconds))
                break;
        }
        number = roll.Roll;
        spin = 0;
        tint = roll.Critical > 0 ? Pixel.Gold : roll.Critical < 0 ? Pixel.Red : Pixel.Text;
        die.QueueRedraw();

        // 逐項加上加值。
        var shown = new List<string>();
        foreach (var (label, value) in roll.Parts.Where(p => p.Value != 0))
        {
            shown.Add($"{label} {Rules.Signed(value)}");
            parts.Text = string.Join("　", shown);
            if (!_diceSkip)
                await Wait(TempDicePartSeconds);
        }
        if (shown.Count == 0)
            parts.Text = "沒有加值";
        total.Text = $"{roll.Roll} {Rules.Signed(roll.Bonus)} ＝ {roll.Total}　（難度 {roll.Dc}）";
        var word = roll.Critical > 0 ? "大成功！" : roll.Critical < 0 ? "大失敗！" : roll.Success ? "成功" : "失敗";
        verdict.Text = word;
        verdict.AddThemeColorOverride("font_color", roll.Critical > 0 ? Pixel.Gold : roll.Success ? Pixel.Chosen : Pixel.Red);
        _diceSkip = false;
        await Wait(TempDiceHoldSeconds);
    }

    /// <summary>等一下；被點一下或按鍵就提早結束（回傳 false）。</summary>
    private async Task<bool> Wait(double seconds)
    {
        if (_diceInstant)
            return true;
        for (var t = 0.0; t < seconds; t += TempDiceTickSeconds)
        {
            if (_diceSkip || _diceSkipAll || !DiceOpen)
                return false;
            await ToSignal(GetTree().CreateTimer(TempDiceTickSeconds), SceneTreeTimer.SignalName.Timeout);
        }
        return true;
    }

    private void CloseDice()
    {
        if (DiceOpen)
            _diceLayer!.QueueFree();
        _diceLayer = null;
    }

    /// <summary>介-33：擲骰窗開著時，任意鍵跳到下一顆、Esc 全部跳過。</summary>
    private bool DiceKey(Key key)
    {
        if (!DiceOpen)
            return false;
        if (key == Key.Escape)
            _diceSkipAll = true;
        _diceSkip = true;
        return true;
    }

    /// <summary>介-33：二十面骰的剪影（六角形外框、裡面的三角面）與擲出的數字。</summary>
    private static void DrawDie(Control die, int number, float spin, Color tint, int fontSize)
    {
        var c = die.Size / 2;
        var r = Math.Min(die.Size.X, die.Size.Y) / 2 - 2;
        Vector2 At(float radius, double angle) => c + new Vector2((float)Math.Cos(angle + spin), (float)Math.Sin(angle + spin)) * radius;
        var outer = Enumerable.Range(0, 6).Select(i => At(r, Math.PI / 6 + i * Math.PI / 3)).ToArray();
        var inner = Enumerable.Range(0, 3).Select(i => At(r * 0.55f, -Math.PI / 2 + i * 2 * Math.PI / 3)).ToArray();
        die.DrawColoredPolygon(outer, Pixel.ButtonBg);
        die.DrawColoredPolygon(inner, Pixel.Inner);
        die.DrawPolyline(outer.Append(outer[0]).ToArray(), tint, 3);
        die.DrawPolyline(inner.Append(inner[0]).ToArray(), tint, 2);
        foreach (var o in outer)
            foreach (var n in inner)
                if ((o - c).AngleTo(n - c) is var a && Math.Abs(a) < 1.1f)
                    die.DrawLine(o, n, tint, 2); // 外框的每個角連到最近的三角面頂點
        var text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var font = Fonts.Regular;
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        die.DrawString(font, c + new Vector2(-size.X / 2, size.Y / 4), text, HorizontalAlignment.Left, -1, fontSize, tint);
    }
}
