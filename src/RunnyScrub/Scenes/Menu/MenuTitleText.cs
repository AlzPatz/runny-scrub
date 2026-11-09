using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// The scrambled-letter title on the text-entry and highscore screens (<c>menu_titletext.js</c>). The letters are
/// revealed left to right with a random letter of the title flickering after them. All randomness is drawn in
/// <see cref="SetText"/> (<c>:30, :46</c>), from the one global stream in JS call order; <see cref="Draw"/> draws none.
/// </summary>
public sealed class MenuTitleText
{
    // menu_titletext.js:9
    private const int NumLetterRotations = 3;

    private readonly IRandomSource _random;
    private readonly string _font;
    private readonly double _fontSize;
    private readonly double _x;
    private readonly double _y;
    private readonly Col4 _col;
    private int[] _rndChars = [];

    public MenuTitleText(IRandomSource random, string font, double fontSize, string text, double x, double y, Col4 col)
    {
        // menu_titletext.js:1-16
        _random = random;
        _font = font;
        _fontSize = fontSize;
        _x = x;
        _y = y;
        _col = col;
        Text = text;
        SetText(text);
    }

    public string Text { get; private set; }

    /// <summary>The random letter indices (<c>rndchars</c>), 3 per character of <see cref="Text"/>.</summary>
    public IReadOnlyList<int> RndChars => _rndChars;

    /// <summary>
    /// <c>setText</c> (<c>menu_titletext.js:18-49</c>): fills <c>rndchars</c> with 3·length indices. Entry 0 takes one
    /// draw (:46); every later entry re-rolls (:30) while it equals the previous one, and on every third entry also
    /// while its letter equals the letter being revealed at that step.
    /// </summary>
    public void SetText(string text)
    {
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
    /// <c>draw</c> (<c>menu_titletext.js:51-64</c>): the first floor(fraction·length) letters, then (unless fraction is
    /// exactly 1) the letter at <c>rndchars[floor(fraction·3·length)]</c>; GUI string, left-justified, at the
    /// button depth (the JS uses <c>bg_buttondepth</c> here, not <c>title_text_depth</c>), colour unscaled.
    /// </summary>
    public void Draw(StepDrawList draw, double fraction)
    {
        var numChars = Text.Length;
        var numRandoms = _rndChars.Length;
        var numToDraw = (int)Math.Floor(fraction * numChars);
        var textToDraw = "";
        for (var i = 1; i <= numToDraw && i <= numChars; i++)
        {
            textToDraw += Text[i - 1];
        }

        if (fraction != 1.0 && numRandoms > 0)
        {
            // The JS index reaches num_randoms only for fraction > 1 (rndchars[n] is undefined, and charAt(undefined)
            // is charAt(0)); the port clamps the index into the array instead.
            var index = Math.Clamp((int)Math.Floor(fraction * numRandoms), 0, numRandoms - 1);
            textToDraw += Text[_rndChars[index]];
        }

        draw.DrawGuiString(textToDraw, _font, (float)_fontSize, (float)_x, (float)_y, (float)MenuStyle.ButtonDepth,
            Justify.Left, (float)_col.R, (float)_col.G, (float)_col.B, (float)_col.A);
    }
}
