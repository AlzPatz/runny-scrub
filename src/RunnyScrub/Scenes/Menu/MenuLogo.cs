using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>The Runny Scrub logo on the menu (<c>menu_logo.js</c>): a damped drop-in, a move to the top left, a fade in there.</summary>
public sealed class MenuLogo
{
    private const string Texture = "rsLogo_large";

    // menu_logo.js:3-18
    private const double MainYStartPos = -150.0;
    private const double MainYPos = 160.0;
    private const double WidthStart = 400.0;
    private const double HeightStart = (WidthStart / 512.0) * 256.0; // scale·256 = 200
    private const double HalfHeight = 0.5 * HeightStart;               // 100
    private const double IntroNumOsc = 3.0;
    private const double AmpDivisor = 20.0;
    private const double Len = MainYPos - MainYStartPos;               // 310
    private const double TopLeftX = 130;
    private const double TopLeftY = 95;
    private const double TopLeftWidth = 200;

    private static double HalfWidth => CoordinateHelper.HalfWidth; // graphics.c_halfwidth

    /// <summary>
    /// <c>drawIntro</c> (<c>menu_logo.js:24-57</c>): the logo drops from above and oscillates around y = 160 with a
    /// decaying amplitude. Above the frame's border offset it is not drawn; across it only the visible part is drawn,
    /// with the UVs cut to match.
    /// </summary>
    public void DrawIntro(StepDrawList draw, double fraction)
    {
        var x = HalfWidth;
        if (fraction > 1.0)
        {
            fraction = 1.0;
        }

        if (fraction < 0.0)
        {
            fraction = 0.0;
        }

        double amp;
        if (fraction == 0.0)
        {
            amp = 1.0;
        }
        else
        {
            amp = 1.0 / (AmpDivisor * (fraction / (1.0 / IntroNumOsc)));
        }

        var angle = Math.PI + (2.0 * fraction * IntroNumOsc * Math.PI);
        var y = MainYPos + (Len * amp * Math.Cos(angle));

        var offset = MenuStyle.FrameBorderOffset;
        if (y + HalfHeight < offset)
        {
            // Off the top of the screen (no draw).
        }
        else if (y - HalfHeight > offset)
        {
            Quad(draw, x, y, WidthStart, HeightStart, MenuStyle.LogoOpacity, 0.0);
        }
        else
        {
            var h = y + HalfHeight - offset;
            var fracDraw = h / HeightStart;
            y = offset + (0.5 * h);
            Quad(draw, x, y, WidthStart, h, MenuStyle.LogoOpacity, 1.0 - fracDraw);
        }
    }

    /// <summary><c>drawMoveToTopLeft</c> (<c>menu_logo.js:59-68</c>).</summary>
    public void DrawMoveToTopLeft(StepDrawList draw, double fraction)
    {
        var width = WidthStart - (fraction * (WidthStart - TopLeftWidth));
        var scale = width / 512.0;
        var height = scale * 256.0;
        var x = HalfWidth - (fraction * (HalfWidth - TopLeftX));
        var y = MainYPos - (fraction * (MainYPos - TopLeftY));
        Quad(draw, x, y, width, height, MenuStyle.LogoOpacity, 0.0);
    }

    /// <summary><c>drawAppearInTopLeft</c> (<c>menu_logo.js:70-80</c>).</summary>
    public void DrawAppearInTopLeft(StepDrawList draw, double fraction)
    {
        var width = TopLeftWidth;
        var scale = width / 512.0;
        var height = scale * 256.0;
        var opac = fraction * MenuStyle.LogoOpacity;
        Quad(draw, TopLeftX, TopLeftY, width, height, opac, 0.0);
    }

    private static void Quad(StepDrawList draw, double x, double y, double w, double h, double opacity, double v0) =>
        draw.DrawGui(Texture, (float)x, (float)y, (float)w, (float)h, 0f, (float)MenuStyle.LogoDepth,
            (float)opacity, (float)opacity, (float)opacity, (float)opacity, 0f, (float)v0, 1f, 1f);
}
