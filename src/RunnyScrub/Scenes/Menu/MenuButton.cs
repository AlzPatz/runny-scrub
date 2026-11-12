using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// A menu button: a rectangle outline drawn in one go around its edge, a centred label, and a flash when pressed
/// (<c>menu_button.js</c>). Arithmetic in double as the JS numbers; narrowed to float only at the draw call.
/// </summary>
/// <remarks>
/// The button does not fire its own shockwave: the director does that after a hit (<c>director.js:350-366, 2145-2149</c>,
/// 400 px / 0.5 s), so it reads <see cref="X"/>/<see cref="Y"/>.
/// </remarks>
public sealed class MenuButton
{
    private const string Texture = "whitepixel";

    // menu_button.js:20-23
    private static readonly Col4 ColInactive = new(0.3, 0.3, 0.3, 0.8);
    private static readonly Col4 ColHighlight = new(0.8, 0.1, 0.0, 0.8);
    private const double FlashDuration = 0.5;
    private const double NumFlashes = 4;

    private readonly string _font;
    private readonly double _fontSize;
    private readonly double _w;
    private readonly double _h;
    private readonly double _thickness;
    private readonly double _halfThick;
    private readonly Col4 _colEdgeBase;
    private readonly Col4 _colTxtBase;
    private readonly double _tlX, _tlY, _brX, _brY;
    private readonly double _f0, _f1, _f2;
    private readonly double _x0, _x1, _y0, _y1;

    // menu_button.js:17-18. The JS builds col_edge from col_edge.g_col (undefined, a typo for .g); harmless, because
    // update() (run first thing in every draw_intro, :104) overwrites all four channels before any draw. The port
    // starts from the intended base colour.
    private Col4 _colEdge;
    private Col4 _colTxt;
    private double _flashCount;

    public MenuButton(
        string font, double fontSize, string text, double x, double y, double w, double h, double thickness,
        Col4 colEdge, Col4 colTxt, bool active)
    {
        // menu_button.js:1-45
        Active = active;
        _font = font;
        _fontSize = fontSize;
        Text = text;
        X = x;
        Y = y;
        _w = w;
        _h = h;
        _thickness = thickness;
        _halfThick = 0.5 * thickness;

        _colEdgeBase = colEdge;
        _colTxtBase = colTxt;
        _colEdge = colEdge;
        _colTxt = colTxt;

        _tlX = x - (0.5 * w);
        _tlY = y - (0.5 * h);
        _brX = x + (0.5 * w);
        _brY = y + (0.5 * h);

        var totl = 2.0 * (w + h);
        _f0 = w / totl;
        _f1 = _f0 + (h / totl);
        _f2 = _f1 + _f0;

        var hw = w * 0.5;
        var hh = h * 0.5;
        _x0 = x - hw;
        _x1 = x + hw;
        _y0 = y - hh;
        _y1 = y + hh;
    }

    /// <summary>The step's time the flash advances by (<see cref="StepTime.Fixed"/> unless set).</summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    /// <summary>Whether the button takes presses (<c>active</c>); the director rewrites it (<c>director.js:2161-2172</c>).</summary>
    public bool Active { get; set; }

    /// <summary>The label (<c>txt</c>); the director rewrites it (<c>director.js:2161-2172</c>).</summary>
    public string Text { get; set; }

    public double X { get; }

    public double Y { get; }

    /// <summary>True from an accepted press until the 0.5 s flash ends (<c>isflashing</c>).</summary>
    public bool IsFlashing { get; private set; }

    /// <summary>
    /// <c>check_collision</c> (<c>menu_button.js:93-101</c>): only while active and not flashing; inclusive bounds. A hit
    /// starts the flash and returns true, so presses during the flash are ignored.
    /// </summary>
    public bool CheckCollision(double x, double y)
    {
        if (Active && !IsFlashing)
        {
            if (x >= _x0 && x <= _x1 && y >= _y0 && y <= _y1)
            {
                IsFlashing = true;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <c>draw_intro</c> (<c>menu_button.js:103-131</c>): runs <c>update</c> first (:104), clamps, then draws the edges
    /// grown to <paramref name="fraction"/> of the perimeter (top, right, bottom, left) and the label scaled by it.
    /// </summary>
    public void DrawIntro(StepDrawList draw, double fraction)
    {
        Update();
        fraction = Math.Min(Math.Max(fraction, 0.0), 1.0);

        if (fraction <= _f0)
        {
            DrawTop(draw, fraction / _f0);
        }
        else if (fraction <= _f1)
        {
            var percent = (fraction - _f0) / (_f1 - _f0);
            DrawTop(draw, 1.0);
            DrawRight(draw, percent);
        }
        else if (fraction <= _f2)
        {
            var percent = (fraction - _f1) / (_f2 - _f1);
            DrawTop(draw, 1.0);
            DrawRight(draw, 1.0);
            DrawBottom(draw, percent);
        }
        else
        {
            var percent = (fraction - _f2) / (1.0 - _f2);
            DrawTop(draw, 1.0);
            DrawRight(draw, 1.0);
            DrawBottom(draw, 1.0);
            DrawLeft(draw, percent);
        }

        DrawText(draw, fraction);
    }

    // menu_button.js:48-91
    private void Update()
    {
        if (!Active)
        {
            _colEdge = ColInactive;
            _colTxt = ColInactive;
            _flashCount = 0.0;
        }
        else if (IsFlashing)
        {
            _flashCount += Time.Seconds; // frameTimer.seconds, :63
            if (_flashCount > FlashDuration)
            {
                IsFlashing = false;
                _flashCount = 0.0;
            }

            var flashFrac = _flashCount / FlashDuration;
            flashFrac = Math.Sin(flashFrac * Math.PI * NumFlashes * 2.0);
            flashFrac = 1.0 - flashFrac;

            // :71-74 literally: edge red from the base colour, the rest from the highlight.
            _colEdge = new Col4(
                _colEdgeBase.R * flashFrac,
                ColHighlight.G * flashFrac,
                ColHighlight.B * flashFrac,
                ColHighlight.A * flashFrac);
            _colTxt = ColHighlight.Scale(flashFrac);
        }
        else
        {
            _colEdge = _colEdgeBase;
            _colTxt = _colTxtBase;
        }
    }

    // menu_button.js:133-140
    private void DrawTop(StepDrawList draw, double fraction)
    {
        var len = fraction * _w;
        var sy = _tlY + _halfThick;
        var sx = _tlX + (0.5 * len);
        Quad(draw, sx, sy, len, _thickness);
    }

    // menu_button.js:142-149
    private void DrawRight(StepDrawList draw, double fraction)
    {
        var len = fraction * (_h - _thickness);
        var sy = _tlY + _thickness + (0.5 * len);
        var sx = _brX - _halfThick;
        Quad(draw, sx, sy, _thickness, len);
    }

    // menu_button.js:151-158
    private void DrawBottom(StepDrawList draw, double fraction)
    {
        var len = fraction * (_w - _thickness);
        var sy = _brY - _halfThick;
        var sx = _brX - _thickness - (0.5 * len);
        Quad(draw, sx, sy, len, _thickness);
    }

    // menu_button.js:160-167
    private void DrawLeft(StepDrawList draw, double fraction)
    {
        var len = fraction * (_h - (2.0 * _thickness));
        var sy = _brY - _thickness - (0.5 * len);
        var sx = _tlX + _halfThick;
        Quad(draw, sx, sy, _thickness, len);
    }

    // menu_button.js:169-174
    private void DrawText(StepDrawList draw, double fraction)
    {
        var c = _colTxt.Scale(fraction);
        draw.DrawGuiString(Text, _font, (float)_fontSize, (float)X, (float)(Y - 20.0), (float)MenuStyle.ButtonDepth,
            Justify.Centre, (float)c.R, (float)c.G, (float)c.B, (float)c.A);
    }

    private void Quad(StepDrawList draw, double x, double y, double w, double h) =>
        draw.DrawGui(Texture, (float)x, (float)y, (float)w, (float)h, 0f, (float)MenuStyle.ButtonDepth,
            (float)_colEdge.R, (float)_colEdge.G, (float)_colEdge.B, (float)_colEdge.A, 0f, 0f, 1f, 1f);
}
