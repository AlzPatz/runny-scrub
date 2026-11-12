using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// One key of the on-screen keyboard (<c>menu_keyboard.js:1-139</c>, JS <c>key</c>): its outline is a horizontal line
/// along its top and a vertical line along its left edge, grown with the intro fraction; letter keys draw their text
/// and flash when touched.
/// </summary>
public sealed class MenuKey
{
    private const string Texture = "whitepixel";

    // menu_keyboard.js:22, :29, :31
    private static readonly Col4 ColFlash = new(0.8, 0.1, 0.0, 0.8);
    private const double AniTime = 0.6;
    private const double AniNumPulses = 4;

    private readonly MenuKeyboard _keyboard;
    private readonly string _font;
    private readonly double _fontSize;
    private readonly double _fx0, _fx1, _fy0, _fy1;
    private readonly Col4 _col;
    private readonly double _thickness;
    private bool _isAnimating;
    private double _aniCount;

    internal MenuKey(
        MenuKeyboard keyboard, string txt, string font, double fontSize, double x, double y,
        double fx0, double fx1, double fy0, double fy1, double x0, double x1, double y0, double y1,
        bool hori, bool vert, bool letter, Col4 col, double thickness)
    {
        _keyboard = keyboard;
        Text = txt;
        X = x;
        Y = y;
        _font = font;
        _fontSize = fontSize;
        _fx0 = fx0;
        _fx1 = fx1;
        _fy0 = fy0;
        _fy1 = fy1;
        X0 = x0;
        X1 = x1;
        Y0 = y0;
        Y1 = y1;
        Hori = hori;
        Vert = vert;
        Letter = letter;
        _col = col;
        _thickness = thickness;
    }

    public string Text { get; }

    public double X { get; }

    public double Y { get; }

    public double X0 { get; }

    public double X1 { get; }

    public double Y0 { get; }

    public double Y1 { get; }

    /// <summary>Draws a horizontal line (<c>hori</c>).</summary>
    public bool Hori { get; }

    /// <summary>Draws a vertical line (<c>vert</c>).</summary>
    public bool Vert { get; }

    /// <summary>A typeable key with text (<c>letter</c>); blanks are false.</summary>
    public bool Letter { get; }

    /// <summary>
    /// <c>checktouch</c> (<c>menu_keyboard.js:34-44</c>): strict bounds. A hit starts the flash and fires a screen-space
    /// shockwave at the key centre, 200 px over 0.3 s (:40).
    /// </summary>
    public bool CheckTouch(double x, double y)
    {
        var hit = x > X0 && y > Y0 && x < X1 && y < Y1;
        if (hit)
        {
            Press();
            return true;
        }

        return false;
    }

    /// <summary>
    /// The hit of <see cref="CheckTouch"/> without a position (a typed key): starts the flash and fires the key's
    /// screen-space shockwave (<c>menu_keyboard.js:38-40</c>).
    /// </summary>
    public void Press()
    {
        _isAnimating = true;
        _aniCount = 0.0;
        _keyboard.Sfx.TriggerSimpleScreenSpaceShockWave(X, Y, MenuStyle.KeyWarpSize, MenuStyle.KeyWarpTime);
    }

    /// <summary>
    /// <c>draw</c> (<c>menu_keyboard.js:46-139</c>). <c>working_kfx</c>/<c>working_kfy</c> live on the keyboard and
    /// are shared by all keys, as in the JS: a key without a horizontal (or vertical) line uses the value the previous
    /// key left, which shows in the line colour of the blanks mid-intro.
    /// </summary>
    public void Draw(StepDrawList draw, double fraction)
    {
        if (Hori)
        {
            if (_fx1 <= fraction)
            {
                _keyboard.WorkingKfx = 1.0;
            }
            else if (fraction > _fx0)
            {
                _keyboard.WorkingKfx = (fraction - _fx0) / (_fx1 - _fx0);
            }
            else
            {
                _keyboard.WorkingKfx = 0.0;
            }
        }

        if (Vert)
        {
            if (_fy1 <= fraction)
            {
                _keyboard.WorkingKfy = 1.0;
            }
            else if (fraction > _fy0)
            {
                _keyboard.WorkingKfy = (fraction - _fy0) / (_fy1 - _fy0);
            }
            else
            {
                _keyboard.WorkingKfy = 0.0;
            }
        }

        var kfx = _keyboard.WorkingKfx;
        var kfy = _keyboard.WorkingKfy;
        var kf = kfx;
        if (kfx < kfy)
        {
            kf = kfy;
        }

        if (kf < 0.1)
        {
            kf = 0.1;
        }

        var lineCol = _col.Scale(kf);

        // Horizontal line (:89-96): from x1 leftwards along y0.
        if (Hori)
        {
            var len = kfx * (X1 - X0);
            var wx = X1 - (0.5 * len);
            Quad(draw, wx, Y0, len, _thickness, lineCol);
        }

        // Vertical line (:99-110): from y1 upwards along x0; the "A" key's line is shifted by half a key (:101-103).
        if (Vert)
        {
            var wx = X0;
            if (Letter && Text == "A")
            {
                wx += 0.5 * _keyboard.KeyWidth;
            }

            var len = kfy * (Y1 - Y0);
            var wy = Y1 - (0.5 * len);
            Quad(draw, wx, wy, _thickness, len, lineCol);
        }

        var textCol = _col.Scale(kfx * kfy);

        if (_isAnimating)
        {
            _aniCount += _keyboard.Time.Seconds; // frameTimer.seconds, :120
            if (_aniCount > AniTime)
            {
                _aniCount = AniTime;
                _isAnimating = false;
            }

            var aniFrac = _aniCount / AniTime;
            aniFrac *= 2.0 * AniNumPulses * Math.PI;
            aniFrac = 1.0 - (0.5 * (Math.Sin(aniFrac) + 1.0));
            textCol = ColFlash.Scale(aniFrac);
        }

        if (Letter)
        {
            draw.DrawGuiString(Text, _font, (float)_fontSize, (float)X, (float)(Y - (_fontSize * 0.5)),
                (float)MenuStyle.KeyboardDepth, Justify.Centre,
                (float)textCol.R, (float)textCol.G, (float)textCol.B, (float)textCol.A);
        }
    }

    private static void Quad(StepDrawList draw, double x, double y, double w, double h, Col4 c) =>
        draw.DrawGui(Texture, (float)x, (float)y, (float)w, (float)h, 0f, (float)MenuStyle.KeyboardDepth,
            (float)c.R, (float)c.G, (float)c.B, (float)c.A, 0f, 0f, 1f, 1f);
}

/// <summary>
/// The on-screen keyboard (<c>menu_keyboard.js:141-612</c>): digits, QWERTY letters, "_" and "DEL" in four rows plus a
/// row of blanks, 52 keys in all (<c>total_num_keys = 11 + 11 + 10 + 10 + 10</c>, :186).
/// </summary>
public sealed class MenuKeyboard
{
    private readonly List<MenuKey> _keys = [];
    private readonly double _x0, _y0;
    private readonly double _keyHeight;
    private readonly double _modWidth, _modHeight;
    private readonly string _font;
    private readonly double _fontSize;
    private readonly Col4 _col;
    private readonly double _thickness;

    public MenuKeyboard(
        IScreenShockwaves sfx, double x0, double y0, double x1, double y1, string font, double fontSize, Col4 col,
        double thickness)
    {
        // menu_keyboard.js:141-190
        Sfx = sfx;
        _x0 = x0;
        _y0 = y0;
        _font = font;
        _fontSize = fontSize;
        _col = col;
        _thickness = thickness;

        var width = x1 - x0;
        var height = y1 - y0;
        KeyWidth = width / 10.0;
        _keyHeight = height / 4.0;
        _modWidth = 11.0 * KeyWidth;
        _modHeight = 5.0 * _keyHeight;

        CreateKeyboard();
    }

    public IReadOnlyList<MenuKey> Keys => _keys;

    /// <summary><c>keywidth</c> = width / 10.</summary>
    public double KeyWidth { get; }

    internal IScreenShockwaves Sfx { get; }

    /// <summary>The step's time the keys' flash advances by (<see cref="StepTime.Fixed"/> unless set).</summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    // The shared working_kfx / working_kfy (menu_keyboard.js:163-164), see MenuKey.Draw.
    internal double WorkingKfx { get; set; }

    internal double WorkingKfy { get; set; }

    /// <summary>
    /// <c>checktouch</c> (<c>menu_keyboard.js:192-204</c>): the text of the first letter key hit, or null where the JS
    /// returned "NONE". Blank keys are never tested.
    /// </summary>
    public string? CheckTouch(double x, double y)
    {
        foreach (var key in _keys)
        {
            if (key.Letter && key.CheckTouch(x, y))
            {
                return key.Text;
            }
        }

        return null;
    }

    /// <summary>
    /// A typed key's feedback: the first letter key labelled <paramref name="key"/> (e.g. "R", "7", "_", "DEL") is
    /// pressed as if touched (<see cref="MenuKey.Press"/>: flash and shockwave). False, and nothing happens, if no key
    /// has that label.
    /// </summary>
    public bool Press(string key)
    {
        foreach (var k in _keys)
        {
            if (k.Letter && k.Text == key)
            {
                k.Press();
                return true;
            }
        }

        return false;
    }

    /// <summary><c>drawintro</c> (<c>menu_keyboard.js:608-612</c>): every key, in order.</summary>
    public void DrawIntro(StepDrawList draw, double fraction)
    {
        foreach (var key in _keys)
        {
            key.Draw(draw, fraction);
        }
    }

    // menu_keyboard.js:206-602
    private void CreateKeyboard()
    {
        var kw = KeyWidth;
        var kh = _keyHeight;

        // Row 1 (:210-274): "0".."9" plus a blank.
        for (var i = 0; i < 11; i++)
        {
            var wx = _x0 + ((i + 0.5) * kw);
            var wy = _y0 + (0.5 * kh);
            var l = i < 10 ? i.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            var wx0 = _x0 + (i * kw);
            var wx1 = _x0 + ((i + 1) * kw);
            var wy0 = _y0;
            var wy1 = _y0 + kh;
            var last = i == 10;
            Add(l, wx, wy, wx0, wx1, wy0, wy1, hori: !last, vert: true, letter: !last);
        }

        // Row 2 (:279-346): "QWERTYUIOP" plus a blank.
        const string row2 = "QWERTYUIOP";
        for (var i = 0; i < 11; i++)
        {
            var wx = _x0 + ((i + 0.5) * kw);
            var wy = _y0 + (1.5 * kh);
            var l = i < 10 ? row2[i].ToString() : "";
            var wx0 = _x0 + (i * kw);
            var wx1 = _x0 + ((i + 1) * kw);
            var wy0 = _y0 + kh;
            var wy1 = _y0 + (2.0 * kh);
            var last = i == 10;
            Add(l, wx, wy, wx0, wx1, wy0, wy1, hori: !last, vert: true, letter: !last);
        }

        // Row 3 (:351-428): "ASDFGHJKL" plus a blank, shifted half a key; A and L are 1.5 keys wide.
        const string row3 = "ASDFGHJKL";
        for (var i = 0; i < 10; i++)
        {
            var wx = _x0 + ((i + 1.0) * kw);
            var wy = _y0 + (2.5 * kh);
            var l = i < 9 ? row3[i].ToString() : "";
            double wx0, wx1;
            if (i == 0)
            {
                wx0 = _x0;
                wx1 = _x0 + (1.5 * kw);
            }
            else if (i == 8)
            {
                wx0 = _x0 + ((i + 0.5) * kw);
                wx1 = _x0 + ((i + 2.0) * kw);
            }
            else
            {
                wx0 = _x0 + ((i + 0.5) * kw);
                wx1 = _x0 + ((i + 1.5) * kw);
            }

            var wy0 = _y0 + (2.0 * kh);
            var wy1 = _y0 + (3.0 * kh);
            var last = i == 9;
            Add(l, wx, wy, wx0, wx1, wy0, wy1, hori: !last, vert: true, letter: !last);
        }

        // Row 4 (:433-530): "_", "ZXCVBNM", "DEL", a blank.
        string[] row4 = ["_", "Z", "X", "C", "V", "B", "N", "M", "DEL", ""];
        for (var i = 0; i < 10; i++)
        {
            var wx = RowFourFiveX(i);
            var wy = _y0 + (3.5 * kh);
            double wx0, wx1;
            switch (i)
            {
                case 0:
                    wx0 = _x0;
                    wx1 = wx0 + (1.5 * kw);
                    break;
                case 8:
                    wx0 = _x0 + (8.5 * kw);
                    wx1 = wx0 + (1.5 * kw);
                    break;
                case 9:
                    wx0 = _x0 + (10.0 * kw);
                    wx1 = wx0 + (0.5 * kw);
                    break;
                default:
                    wx0 = _x0 + ((0.5 + i) * kw);
                    wx1 = wx0 + kw;
                    break;
            }

            var wy0 = _y0 + (3.0 * kh);
            var wy1 = _y0 + (4.0 * kh);
            var last = i == 9;
            Add(row4[i], wx, wy, wx0, wx1, wy0, wy1, hori: !last, vert: true, letter: !last);
        }

        // Row 5 (:535-601): blanks, horizontal lines only (the last one draws nothing).
        for (var i = 0; i < 10; i++)
        {
            var wx = RowFourFiveX(i);
            var wy = _y0 + (4.5 * kh);
            double wx0, wx1;
            switch (i)
            {
                case 0:
                    wx0 = _x0;
                    wx1 = wx0 + (1.5 * kw);
                    break;
                case 8:
                    wx0 = _x0 + (8.5 * kw);
                    wx1 = wx0 + (1.5 * kw);
                    break;
                case 9:
                    wx0 = _x0 + (10 * kw);
                    wx1 = wx0 + (1.5 * kw);
                    break;
                default:
                    wx0 = _x0 + ((0.5 + i) * kw);
                    wx1 = wx0 + kw;
                    break;
            }

            var wy0 = _y0 + (4.0 * kh);
            var wy1 = _y0 + (5.0 * kh);
            Add("", wx, wy, wx0, wx1, wy0, wy1, hori: i != 9, vert: false, letter: false);
        }
    }

    // menu_keyboard.js:436-449 and :538-551
    private double RowFourFiveX(int i) => i switch
    {
        0 => _x0 + (0.75 * KeyWidth),
        8 => _x0 + (9.25 * KeyWidth),
        9 => _x0 + (10.5 * KeyWidth),
        _ => _x0 + ((i + 1.0) * KeyWidth),
    };

    private void Add(
        string l, double wx, double wy, double wx0, double wx1, double wy0, double wy1, bool hori, bool vert,
        bool letter)
    {
        var fx0 = (wx0 - _x0) / _modWidth;
        var fx1 = (wx1 - _x0) / _modWidth;
        var fy0 = (wy0 - _y0) / _modHeight;
        var fy1 = (wy1 - _y0) / _modHeight;
        _keys.Add(new MenuKey(this, l, _font, _fontSize, wx, wy, fx0, fx1, fy0, fy1, wx0, wx1, wy0, wy1,
            hori, vert, letter, _col, _thickness));
    }
}
