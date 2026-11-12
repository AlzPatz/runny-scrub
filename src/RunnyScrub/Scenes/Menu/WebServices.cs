using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// The server message box (<c>webservices.js:1-174</c>) without its XHR fields (there is no server; the game logic
/// asks the <see cref="Score.IScoreBoard"/> instead): a spinning, growing square while the request runs, the spin to
/// "axis aligned", the squeeze-and-stretch into the 700×120 box, and the scrambled-letter reveal of the reply text.
/// All randomness is drawn in <see cref="SetupMsgResultText"/> (<c>:136, :152</c>), from the one global stream in JS
/// call order; the draws draw none.
/// </summary>
/// <remarks>
/// Kept as found (Q-candidate): <c>setUpSpinToAxisAllign</c> (<c>:74-81</c>) mixes degrees and π, and its chained
/// assignment sets <c>startangle</c> to the same multiple of π as <c>angledelta</c>, so the target angle is always
/// π (degrees): the align passes on its first step and parks the square at π degrees.
/// </remarks>
public sealed class WebServices
{
    private const string Texture = "whitepixel";

    // webservices.js:22
    private const int NumLetterRotations = 2;

    // :25-31
    private const double FinalWidth = 700.0;
    private const double FinalHeight = 120.0;
    private const double IntroMinDimension = 5.0;
    private const double IntroMaxDimension = 50.0;
    private const double IntroNumRotations = 2.0;
    private const double IntroTotalanglurrot = 360.0 * IntroNumRotations;

    // :15
    private static readonly Col4 BaseCol = new(0.05, 0.3, 0.5, 0.6);

    private readonly SpriteBatch _measure;
    private readonly IRandomSource _random;
    private readonly string _font;
    private readonly double _fontSize;
    private readonly Col4 _textCol;

    // Working values (:12-13, 34-48)
    private double _tx;
    private double _ty;
    private double _introDimension;
    private double _ww;
    private double _wh;
    private double _angledelta;
    private int[] _rndChars = [];

    /// <summary><c>webServicesObject(main, font, font_size, col_txt)</c> (<c>webservices.js:1-49</c>).</summary>
    /// <param name="measure">Measures the reply text (<c>graphics.measureString</c>, <c>:122</c>).</param>
    /// <param name="random">The global stream (<c>Math.random</c>, <c>:136, :152</c>).</param>
    public WebServices(SpriteBatch measure, IRandomSource random, string font, double fontSize, Col4 colTxt)
    {
        _measure = measure;
        _random = random;
        _font = font;
        _fontSize = fontSize;
        _textCol = colTxt;
    }

    /// <summary>The step's time the waiting square spins by (<see cref="StepTime.Fixed"/> unless set).</summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    /// <summary><c>x</c> (<c>:9</c>).</summary>
    public double X { get; } = 400;

    /// <summary><c>y</c> (<c>:10</c>).</summary>
    public double Y { get; } = 300;

    /// <summary><c>text</c> (<c>:20</c>); null until <see cref="SetupMsgResultText"/>.</summary>
    public string? Text { get; private set; }

    /// <summary>The random letter indices (<c>rndchars</c>), 2 per character of <see cref="Text"/>.</summary>
    public IReadOnlyList<int> RndChars => _rndChars;

    /// <summary><c>intro_angle</c> (<c>:34</c>), degrees.</summary>
    public double IntroAngle { get; set; }

    /// <summary><c>intro_angularv</c> (<c>:36</c>), degrees per second.</summary>
    public double IntroAngularv { get; private set; }

    /// <summary><c>startangle</c> (<c>:40</c>).</summary>
    public double StartAngle { get; private set; } = double.NaN;

    /// <summary><c>timetoallign</c> (<c>:42</c>).</summary>
    public double TimeToAllign { get; private set; } = double.NaN;

    /// <summary>
    /// <c>drawMsgIntro</c> (<c>webservices.js:51-64</c>): the square grows from 5 to 50 px and turns two full turns as
    /// <paramref name="fraction"/> goes 0 → 1, its colour scaled by the fraction.
    /// </summary>
    public void DrawMsgIntro(StepDrawList draw, double fraction, double totaltime)
    {
        UpdateMsgIntro(fraction, totaltime);
        var r = fraction * BaseCol.R;
        var g = fraction * BaseCol.G;
        var b = fraction * BaseCol.B;
        var a = fraction * BaseCol.A;
        Quad(draw, _introDimension, _introDimension, IntroAngle, r, g, b, a);
    }

    /// <summary>
    /// <c>drawMsgIntro</c>'s state (<c>webservices.js:53-55</c>) without its quad; used where the original's quad never
    /// passes the depth test (<see cref="GameLogic"/> <c>game_end_submitting_score</c>).
    /// </summary>
    public void UpdateMsgIntro(double fraction, double totaltime)
    {
        IntroAngularv = IntroTotalanglurrot / totaltime;
        _introDimension = IntroMinDimension + (fraction * (IntroMaxDimension - IntroMinDimension));
        IntroAngle = fraction * IntroTotalanglurrot;
    }

    /// <summary><c>drawMsgWait</c> (<c>webservices.js:66-72</c>): the 50 px square keeps spinning.</summary>
    public void DrawMsgWait(StepDrawList draw)
    {
        IntroAngle += Time.Seconds * IntroAngularv;
        Quad(draw, IntroMaxDimension, IntroMaxDimension, IntroAngle, BaseCol.R, BaseCol.G, BaseCol.B, BaseCol.A);
    }

    /// <summary><c>setUpSpinToAxisAllign</c> (<c>webservices.js:74-81</c>), literally (see the remarks).</summary>
    public void SetUpSpinToAxisAllign()
    {
        StartAngle = IntroAngle;
        var wnum = StartAngle / Math.PI;
        wnum = Math.Floor(wnum);
        // :78 `this.angledelta = this.startangle = (this.wnum * Math.PI);`
        StartAngle = wnum * Math.PI;
        _angledelta = StartAngle;
        _angledelta = Math.PI - _angledelta;
        TimeToAllign = _angledelta / IntroAngularv;
    }

    /// <summary>
    /// <c>drawSpinToAxisAllign</c> (<c>webservices.js:83-99</c>): spins on until <c>startangle + angledelta</c>, where it
    /// stops and returns true.
    /// </summary>
    public bool DrawSpinToAxisAllign(StepDrawList draw)
    {
        IntroAngle += Time.Seconds * IntroAngularv;
        var pass = false;
        if (IntroAngle >= StartAngle + _angledelta)
        {
            IntroAngle = StartAngle + _angledelta;
            pass = true;
        }

        Quad(draw, IntroMaxDimension, IntroMaxDimension, IntroAngle, BaseCol.R, BaseCol.G, BaseCol.B, BaseCol.A);
        return pass;
    }

    /// <summary>
    /// <c>drawMsgResultIntro</c> (<c>webservices.js:101-119</c>): the square squeezes and stretches to 5×120, then widens
    /// to 700×120 (each half eased with <c>fractionModifier</c>).
    /// </summary>
    public void DrawMsgResultIntro(StepDrawList draw, double fraction)
    {
        if (fraction <= 0.5)
        {
            fraction *= 2.0;
            fraction = MenuFrame.FractionModifier(fraction);
            _ww = IntroMaxDimension - (fraction * (IntroMaxDimension - IntroMinDimension));
            _wh = IntroMaxDimension + (fraction * (FinalHeight - IntroMaxDimension));
        }
        else
        {
            fraction = 2.0 * (fraction - 0.5);
            fraction = MenuFrame.FractionModifier(fraction);
            _ww = IntroMinDimension + (fraction * (FinalWidth - IntroMinDimension));
            _wh = FinalHeight;
        }

        Quad(draw, _ww, _wh, 0.0, BaseCol.R, BaseCol.G, BaseCol.B, BaseCol.A);
    }

    /// <summary>
    /// <c>setupMsgResultText</c> (<c>webservices.js:121-155</c>): centres the text and fills <c>rndchars</c> with
    /// 2·length indices. Entry 0 takes one draw (<c>:152</c>); every later entry re-rolls (<c>:136</c>) while it equals
    /// the previous one, and on every second entry also while its letter equals the letter being revealed.
    /// </summary>
    public void SetupMsgResultText(string text)
    {
        var textwidth = (double)_measure.MeasureString(text, _font, (float)_fontSize);
        _tx = X - (0.5 * textwidth);
        _ty = Y - (0.5 * _fontSize);
        Text = text;
        var numChars = text.Length;
        var numRandoms = NumLetterRotations * numChars;
        _rndChars = new int[numRandoms];
        var letCount = 0;
        var letter = 0;
        for (var i = 0; i < numRandoms; i++)
        {
            letCount++;
            if (i != 0)
            {
                var pass = false;
                while (!pass)
                {
                    _rndChars[i] = (int)Math.Floor(_random.NextDouble() * numChars);
                    if (_rndChars[i] != _rndChars[i - 1])
                    {
                        if (letCount == NumLetterRotations)
                        {
                            if (text[_rndChars[i]] != text[letter])
                            {
                                pass = true;
                                letter++;
                                letCount = 0;
                            }
                        }
                        else
                        {
                            pass = true;
                        }
                    }
                }
            }
            else
            {
                _rndChars[i] = (int)Math.Floor(_random.NextDouble() * numChars);
            }
        }
    }

    /// <summary>
    /// <c>drawMsgResult</c> (<c>webservices.js:157-174</c>): the 700×120 box, then the first floor(fraction·length)
    /// letters and (unless fraction is exactly 1) the letter at <c>rndchars[floor(fraction·2·length)]</c>, as a GUI
    /// string, left-justified at the text depth.
    /// </summary>
    public void DrawMsgResult(StepDrawList draw, double fraction)
    {
        Quad(draw, FinalWidth, FinalHeight, 0.0, BaseCol.R, BaseCol.G, BaseCol.B, BaseCol.A);

        var text = Text ?? "";
        var numChars = text.Length;
        var numRandoms = _rndChars.Length;
        var numToDraw = (int)Math.Floor(fraction * numChars);
        var textToDraw = "";
        for (var i = 1; i <= numToDraw && i <= numChars; i++)
        {
            textToDraw += text[i - 1];
        }

        if (fraction != 1.0 && numRandoms > 0)
        {
            // The JS index leaves the array only for a fraction outside [0, 1) (rndchars[n] is undefined and
            // charAt(undefined) is charAt(0)); the port clamps it into the array, as MenuTitleText does.
            var index = Math.Clamp((int)Math.Floor(fraction * numRandoms), 0, numRandoms - 1);
            textToDraw += text[_rndChars[index]];
        }

        draw.DrawGuiString(textToDraw, _font, (float)_fontSize, (float)_tx, (float)_ty, (float)MainWorld.WebMsgTextdepth,
            Justify.Left, (float)_textCol.R, (float)_textCol.G, (float)_textCol.B, (float)_textCol.A);
    }

    // graphics.requestDrawGUI("whitepixel", x, y, w, h, rot, web_msg_depth, r, g, b, a, 0, 0, 1, 1)
    private void Quad(StepDrawList draw, double w, double h, double rotDeg, double r, double g, double b, double a) =>
        draw.DrawGui(Texture, (float)X, (float)Y, (float)w, (float)h, (float)rotDeg, (float)MainWorld.WebMsgDepth,
            (float)r, (float)g, (float)b, (float)a, 0f, 0f, 1f, 1f);
}
