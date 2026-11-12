using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// The menu text box (<c>menu_textbox.js</c>): a white bar that opens, moves to the text-input or table position,
/// and shows typed text with a flickering cursor.
/// </summary>
/// <remarks>
/// The JS constructor takes a <c>text</c> argument it never stores (<c>this.txt</c> stays undefined, :11), so the port
/// drops it and <see cref="Text"/> starts empty.
/// </remarks>
public sealed class MenuTextbox
{
    private const string Texture = "whitepixel";

    // menu_textbox.js:18
    private static readonly Col4 ColTextBase = new(0.01, 0.2, 0.8, 0.9);
    private const double FlickerSpeed = 50.0;

    private readonly SpriteBatch _measure;
    private readonly string _font;
    private readonly double _fontSize;
    private readonly Col4 _colBg;
    private readonly double _startX, _startY, _startW, _startH;
    private readonly double _textInputX, _textInputY, _textInputH;
    private readonly double _tableDisplayX, _tableDisplayY, _tableDisplayW, _tableDisplayH;
    private readonly double _lenDash;

    private double _x, _y, _w, _h;

    // menu_textbox.js:15. State carried from DrawIntro into the MoveTo*/OpenClose draws, as in the JS.
    private Col4 _tempColBg = new(1.0, 1.0, 1.0, 1.0);
    private double _flickerCount;

    public MenuTextbox(
        SpriteBatch measure, string font, double fontSize, double x, double y, double w, double h,
        Col4 colBg, Col4 colTxt)
    {
        // menu_textbox.js:1-41
        _measure = measure;
        _x = x;
        _y = y;
        _w = w;
        _h = h;
        _font = font;
        _fontSize = fontSize;
        _colBg = colBg;
        ColTxt = colTxt;

        _startX = x;
        _startY = y;
        _startH = h;
        _startW = w;
        _textInputX = x;
        _textInputY = 185.0;
        _textInputH = 50.0;

        const double tableDisplayShift = 66.0;
        _tableDisplayX = _startX + (0.25 * _startW) - (0.5 * tableDisplayShift);
        _tableDisplayY = 359.0;
        _tableDisplayH = 398.0;
        _tableDisplayW = (0.5 * _startW) + tableDisplayShift;

        _lenDash = measure.MeasureString("_", font, (float)fontSize);
    }

    /// <summary>The step's time the cursor flicker advances by (<see cref="StepTime.Fixed"/> unless set).</summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    /// <summary>The typed text (<c>txt</c>); the director sets it.</summary>
    public string Text { get; set; } = "";

    /// <summary><c>col_txt</c>: stored by the JS, never read by its draws; the end table's text colour (A9).</summary>
    public Col4 ColTxt { get; }

    /// <summary>The table box's centre x (<c>tableDisplayX</c>, <c>menu_textbox.js</c>).</summary>
    public double TableDisplayX => _tableDisplayX;

    /// <summary>The table box's centre y (<c>tableDisplayY</c>).</summary>
    public double TableDisplayY => _tableDisplayY;

    /// <summary>The table box's width (<c>tableDisplayW</c>).</summary>
    public double TableDisplayW => _tableDisplayW;

    /// <summary>The table box's height (<c>tableDisplayH</c>).</summary>
    public double TableDisplayH => _tableDisplayH;

    /// <summary>
    /// <c>draw_text_input</c> (<c>menu_textbox.js:43-64</c>): the text centred at (x, y − size/2) with a flicker of
    /// 50 rad/s, and the "_" cursor after it while the flicker is above 0.8.
    /// </summary>
    public void DrawTextInput(StepDrawList draw)
    {
        double wLength = _measure.MeasureString(Text, _font, (float)_fontSize);
        _flickerCount += FlickerSpeed * Time.Seconds;
        if (_flickerCount > 2.0 * Math.PI)
        {
            _flickerCount -= 2.0 * Math.PI;
        }

        var wFrac = 0.25 + (0.75 * (0.5 * (Math.Sin(_flickerCount) + 1.0)));
        var colText = new Col4(wFrac * ColTextBase.R, wFrac * ColTextBase.G, wFrac * ColTextBase.B, ColTextBase.A);

        var ty = _y - (_fontSize * 0.5);
        draw.DrawGuiString(Text, _font, (float)_fontSize, (float)_x, (float)ty, (float)MenuStyle.TextboxTxtDepth,
            Justify.Centre, (float)colText.R, (float)colText.G, (float)colText.B, (float)colText.A);
        if (wFrac > 0.8)
        {
            draw.DrawGuiString("_", _font, (float)_fontSize, (float)(_x + (0.5 * wLength) + (0.5 * _lenDash)), (float)ty,
                (float)MenuStyle.TextboxTxtDepth, Justify.Centre,
                (float)ColTextBase.R, (float)ColTextBase.G, (float)ColTextBase.B, (float)ColTextBase.A);
        }
    }

    /// <summary><c>draw_intro</c> (<c>menu_textbox.js:66-71</c>): the bar opening to fraction·w, colour colBg·fraction.</summary>
    public void DrawIntro(StepDrawList draw, double fraction)
    {
        _tempColBg = _colBg.Scale(fraction);
        Quad(draw, _x, _y, fraction * _w, _startH, MenuStyle.TextboxBgDepth, _tempColBg);
    }

    /// <summary><c>move_to_text_input</c> (<c>menu_textbox.js:73-80</c>).</summary>
    public void MoveToTextInput(StepDrawList draw, double fraction)
    {
        _x = _startX - (fraction * (_startX - _textInputX));
        _y = _startY - (fraction * (_startY - _textInputY));
        _h = _startH - (fraction * (_startH - _textInputH));
        Quad(draw, _x, _y, _w, _h, MenuStyle.TextboxBgDepth, _tempColBg);
    }

    /// <summary><c>move_to_table_display</c> (<c>menu_textbox.js:82-90</c>).</summary>
    public void MoveToTableDisplay(StepDrawList draw, double fraction)
    {
        _x = _startX - (fraction * (_startX - _tableDisplayX));
        _y = _startY - (fraction * (_startY - _tableDisplayY));
        _h = _startH - (fraction * (_startH - _tableDisplayH));
        _w = _startW - (fraction * (_startW - _tableDisplayW));
        Quad(draw, _x, _y, _w, _h, MenuStyle.TextboxBgDepth, _tempColBg);
    }

    /// <summary><c>draw_textinput_openclose</c> (<c>menu_textbox.js:92-100</c>).</summary>
    public void DrawTextInputOpenClose(StepDrawList draw, double fraction)
    {
        _x = _textInputX;
        _y = _textInputY;
        _h = _textInputH;
        _w = fraction * _startW;
        Quad(draw, _x, _y, _w, _h, MenuStyle.TextboxBgDepth, _tempColBg);
    }

    /// <summary>
    /// <c>draw_end_game_highscorebox_from_nothing</c> (<c>menu_textbox.js:102-104</c>): the table box grown from its
    /// centre, at the literal depth 0.5 and colour 0.5×4.
    /// </summary>
    public void DrawEndGameHighscoreBoxFromNothing(StepDrawList draw, double fraction) =>
        Quad(draw, _tableDisplayX, _tableDisplayY, fraction * _tableDisplayW, fraction * _tableDisplayH, 0.5,
            new Col4(0.5, 0.5, 0.5, 0.5));

    private static void Quad(StepDrawList draw, double x, double y, double w, double h, double depth, Col4 c) =>
        draw.DrawGui(Texture, (float)x, (float)y, (float)w, (float)h, 0f, (float)depth,
            (float)c.R, (float)c.G, (float)c.B, (float)c.A, 0f, 0f, 1f, 1f);
}
