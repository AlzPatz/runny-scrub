using RunnyScrub.Audio;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// A two-state picture on the menu (<c>menu_toggle.js</c>): one GUI quad from <c>texture</c> with the "on" or "off"
/// UV rectangle.
/// </summary>
/// <remarks>
/// The JS has no press code for toggles and never reads the speaker (survey TL;DR 3). Per the ticket the port adds
/// <see cref="CheckCollision"/> for a toggle built with a handler (only <see cref="Speaker"/>): a hit on the drawn
/// picture flips <see cref="On"/> and calls the handler. The three display-only toggles never react.
/// </remarks>
public sealed class MenuToggle
{
    // menu_toggle.js:21
    private static readonly Col4 ColPic = new(0.8, 0.8, 0.8, 0.8);

    private readonly double _picX, _picY, _picW, _picH;
    private readonly string _texture;
    private readonly double _onX0, _onX1, _onY0, _onY1;
    private readonly double _offX0, _offX1, _offY0, _offY1;
    private readonly Action<bool>? _onToggled;

    public MenuToggle(
        bool on, double picX, double picY, double picW, double picH, string texture,
        double onX0, double onX1, double onY0, double onY1,
        double offX0, double offX1, double offY0, double offY1,
        Action<bool>? onToggled = null)
    {
        // menu_toggle.js:1-23
        On = on;
        _picX = picX;
        _picY = picY;
        _picW = picW;
        _picH = picH;
        _texture = texture;
        _onX0 = onX0;
        _onX1 = onX1;
        _onY0 = onY0;
        _onY1 = onY1;
        _offX0 = offX0;
        _offX1 = offX1;
        _offY0 = offY0;
        _offY1 = offY1;
        _onToggled = onToggled;
    }

    /// <summary>The toggle state (<c>on</c>).</summary>
    public bool On { get; private set; }

    /// <summary>The speaker toggle (<c>director.js:99-101</c>): on; a hit sets <c>sound.Muted = !On</c>.</summary>
    public static MenuToggle Speaker(SoundManager sound) =>
        new(true, 650.0, 152.0, 64.0, 64.0, "toggle",
            0.0, 0.125, 0.0, 0.125,
            0.25, 0.375, 0.0, 0.125,
            on => sound.Muted = !on);

    /// <summary>Display only (<c>director.js:102-104</c>).</summary>
    public static MenuToggle Barebones() =>
        new(false, 190.0, 505.0, 192.0, 72.0, "toggle",
            0.5, 0.875, 0.25, 0.390625,
            0.0, 0.375, 0.25, 0.390625);

    /// <summary>Display only (<c>director.js:105-107</c>).</summary>
    public static MenuToggle HalfSparkly() =>
        new(false, 395.0, 505.0, 192.0, 72.0, "toggle",
            0.5, 0.875, 0.5, 0.640625,
            0.0, 0.375, 0.5, 0.640625);

    /// <summary>Display only (<c>director.js:108-110</c>).</summary>
    public static MenuToggle BellsNWhistles() =>
        new(true, 610.0, 505.0, 192.0, 72.0, "toggle",
            0.5, 0.875, 0.75, 0.890625,
            0.0, 0.375, 0.75, 0.890625);

    /// <summary>
    /// Port addition (no JS counterpart): for a toggle with a handler, a point inside the picture
    /// (picX ± picW/2, picY ± picH/2, inclusive) flips <see cref="On"/>, calls the handler with the new state and
    /// returns true. Display-only toggles always return false.
    /// </summary>
    public bool CheckCollision(double x, double y)
    {
        if (_onToggled is null)
        {
            return false;
        }

        var hw = 0.5 * _picW;
        var hh = 0.5 * _picH;
        if (x >= _picX - hw && x <= _picX + hw && y >= _picY - hh && y <= _picY + hh)
        {
            On = !On;
            _onToggled(On);
            return true;
        }

        return false;
    }

    /// <summary>
    /// <c>draw_intro</c> (<c>menu_toggle.js:25-41</c>): the picture at colour colPic·fraction, UVs (x0, y0, x1, y1) of
    /// the current state (requestDrawGUI's u0, v0, u1, v1).
    /// </summary>
    public void DrawIntro(StepDrawList draw, double fraction)
    {
        var c = ColPic.Scale(fraction);
        var (u0, v0, u1, v1) = On ? (_onX0, _onY0, _onX1, _onY1) : (_offX0, _offY0, _offX1, _offY1);
        draw.DrawGui(_texture, (float)_picX, (float)_picY, (float)_picW, (float)_picH, 0f,
            (float)MenuStyle.ToggleboxPicDepth, (float)c.R, (float)c.G, (float)c.B, (float)c.A,
            (float)u0, (float)v0, (float)u1, (float)v1);
    }
}
