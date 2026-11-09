using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// The director's menu chrome: the gray borders with white piping, the frame background, the double-lined frame
/// border with its corner squares, and <see cref="FractionModifier"/> (<c>director.js:1569-2061, 2155-2159</c>). The
/// geometry is computed once, from <see cref="MenuStyle"/> and the 800×600 screen, as the director does on entering
/// <c>bg_frame_in</c> (<c>director.js:168-169, 1444-1494</c>).
/// </summary>
public sealed class MenuFrame
{
    private const string White = "whitepixel";
    private const string Black = "blackpixel";

    private static double W => CoordinateHelper.Width;       // graphics.c_width
    private static double H => CoordinateHelper.Height;      // graphics.c_height
    private static double HalfW => CoordinateHelper.HalfWidth;
    private static double HalfH => CoordinateHelper.HalfHeight;
    private static double Os => MenuStyle.FrameBorderOffset;  // bg_frame_borderoffset
    private static double T => MenuStyle.WhitebarThickness;   // bg_whitebar_thickness

    private readonly double _menuFrameWidth, _menuFrameHeight;
    private readonly double _cornerSquareSize;
    private readonly double _tlX, _tlY, _trX, _trY, _blX, _blY, _brX, _brY;
    private readonly double _horiFracPercentage, _vertFracPercentage;
    private readonly double _horiS1Inner, _horiS1Outer, _horiS2Inner, _horiS2OuterI, _horiS2OuterO;
    private readonly double _horiS3Inner, _horiS3OuterI, _horiS3OuterO;
    private readonly double _horiStage1Frac, _horiStage2Frac, _horiStage3Frac;
    private readonly double _vertS1Inner, _vertS1Outer, _vertS2Inner, _vertS2OuterI, _vertS2OuterO;
    private readonly double _vertS3Inner, _vertS3OuterI, _vertS3OuterO;
    private readonly double _vertStage1Frac, _vertStage2Frac, _vertStage3Frac;

    public MenuFrame()
    {
        // director.js:168-169
        _menuFrameWidth = W - (2.0 * Os);
        _menuFrameHeight = H - (2.0 * Os);

        // director.js:1448-1453
        _cornerSquareSize = MenuStyle.CornerSquareEdgeSizeMultipleWhitebar * T;
        var workingOs = Os + (2.0 * T) + (0.5 * _cornerSquareSize);
        _tlX = workingOs;
        _tlY = workingOs;
        _trX = W - workingOs;
        _trY = workingOs;
        _blX = workingOs;
        _blY = H - workingOs;
        _brX = W - workingOs;
        _brY = H - workingOs;

        // director.js:1459-1463
        var totalOuterDistance = (2.0 * W) + (2.0 * H) - (8.0 * Os);
        _horiFracPercentage = ((2.0 * W) - (4.0 * Os)) / totalOuterDistance;
        _vertFracPercentage = 1.0 - _horiFracPercentage;
        var horiDis = W - (2.0 * Os) - T;
        var vertDis = H - (2.0 * Os) - T;

        // director.js:1466-1479
        _horiS1Inner = _menuFrameWidth - (2.0 * _cornerSquareSize) - (11.0 * T);
        _horiS1Outer = _menuFrameWidth - (2.0 * _cornerSquareSize) - (7.0 * T);
        _horiS2Inner = _cornerSquareSize + (3.0 * T);
        _horiS2OuterI = _cornerSquareSize + (3.0 * T);
        _horiS2OuterO = _cornerSquareSize + (3.0 * T);
        _horiS3Inner = _cornerSquareSize + (3.0 * T);
        _horiS3OuterI = _cornerSquareSize + (2.0 * T);
        _horiS3OuterO = _cornerSquareSize + (3.0 * T);
        _horiStage1Frac = _horiS1Outer / horiDis;
        _horiStage2Frac = _horiS2OuterO / horiDis;
        _horiStage3Frac = _horiS3OuterO / horiDis;

        // director.js:1481-1494
        _vertS1Inner = _menuFrameHeight - (2.0 * _cornerSquareSize) - (11.0 * T);
        _vertS1Outer = _menuFrameHeight - (2.0 * _cornerSquareSize) - (7.0 * T);
        _vertS2Inner = _cornerSquareSize + (3.0 * T);
        _vertS2OuterI = _cornerSquareSize + (3.0 * T);
        _vertS2OuterO = _cornerSquareSize + (3.0 * T);
        _vertS3Inner = _cornerSquareSize + (3.0 * T);
        _vertS3OuterI = _cornerSquareSize + (2.0 * T);
        _vertS3OuterO = _cornerSquareSize + (3.0 * T);
        _vertStage1Frac = _vertS1Outer / vertDis;
        _vertStage2Frac = _vertS2OuterO / vertDis;
        _vertStage3Frac = _vertS3OuterO / vertDis;
    }

    /// <summary><c>fractionModifier</c> (<c>director.js:2155-2159</c>): a sine ease, 0.5·(sin(−π/2 + fraction·π) + 1).</summary>
    public static double FractionModifier(double fraction)
    {
        fraction = (-0.5 * Math.PI) + (fraction * Math.PI);
        return 0.5 * (Math.Sin(fraction) + 1.0);
    }

    /// <summary><c>draw_BgGrayBorders_Frac</c> (<c>director.js:1569-1590</c>): the borders grown with fraction².</summary>
    public void DrawBgGrayBordersFrac(StepDrawList draw, double fraction)
    {
        fraction = fraction * fraction;
        GrayBorders(draw, 0.5 * fraction * MenuStyle.GrayborderPercentScreenToCover * H);
    }

    /// <summary><c>draw_BgGrayBorders</c> (<c>director.js:1592-1610</c>): black bars top and bottom, 150 px, with white piping.</summary>
    public void DrawBgGrayBorders(StepDrawList draw) =>
        GrayBorders(draw, 0.5 * MenuStyle.GrayborderPercentScreenToCover * H);

    /// <summary><c>draw_BgFrameBackground</c> (<c>director.js:1612-1616</c>).</summary>
    public void DrawBgFrameBackground(StepDrawList draw) =>
        Quad(draw, Black, HalfW, HalfH, _menuFrameWidth, _menuFrameHeight, MenuStyle.FrameBackgroundDepth,
            MenuStyle.FrameBackgroundOpacity);

    /// <summary>
    /// <c>drawFrameIn</c> (<c>director.js:1359-1392</c>; also inlined verbatim in <c>bg_frame_out</c>, <c>:274-306</c>):
    /// truefrac = fraction², the frame background grown to truefrac of its size, then the four corner squares of size
    /// truefrac·cornerSquareSize moving out from the screen centre to their corners (<c>:1450-1457</c>) while turning
    /// truefrac·(rotations·360) degrees (<c>:1447</c>).
    /// </summary>
    public void DrawFrameIn(StepDrawList draw, double fraction)
    {
        // :1360
        var truefrac = fraction * fraction;
        // :1362-1364
        Quad(draw, Black, HalfW, HalfH, _menuFrameWidth * truefrac, _menuFrameHeight * truefrac,
            MenuStyle.FrameBackgroundDepth, MenuStyle.FrameBackgroundOpacity);
        // :1365-1374 (totSquareAngRot, :1447)
        var size = truefrac * _cornerSquareSize;
        var rotDeg = (MainWorld.BgCornersquareNumberRotationsOnEntrance * 360.0) * truefrac;
        // :1376-1391: TL, TR, BL, BR at centre + (corner − centre)·truefrac
        CornerSquare(draw, HalfW + ((_tlX - HalfW) * truefrac), HalfH + ((_tlY - HalfH) * truefrac), size, rotDeg);
        CornerSquare(draw, HalfW + ((_trX - HalfW) * truefrac), HalfH + ((_trY - HalfH) * truefrac), size, rotDeg);
        CornerSquare(draw, HalfW + ((_blX - HalfW) * truefrac), HalfH + ((_blY - HalfH) * truefrac), size, rotDeg);
        CornerSquare(draw, HalfW + ((_brX - HalfW) * truefrac), HalfH + ((_brY - HalfH) * truefrac), size, rotDeg);
    }

    /// <summary>
    /// <c>draw_BgFrameBorder</c> (<c>director.js:1617-1657</c>): the four corner squares, then the border lines grown
    /// at a constant speed: the bottom-left and top-right horizontal runs first, then the bottom-right and top-left
    /// vertical runs.
    /// </summary>
    public void DrawBgFrameBorder(StepDrawList draw, double fraction)
    {
        Border(draw, _tlX, _tlY, _cornerSquareSize, _cornerSquareSize);
        Border(draw, _trX, _trY, _cornerSquareSize, _cornerSquareSize);
        Border(draw, _blX, _blY, _cornerSquareSize, _cornerSquareSize);
        Border(draw, _brX, _brY, _cornerSquareSize, _cornerSquareSize);

        if (fraction > 1.0)
        {
            fraction = 1.0;
        }
        else if (fraction < 0.0)
        {
            fraction = 0.0;
        }

        if (fraction <= _horiFracPercentage)
        {
            var t = fraction / _horiFracPercentage;
            DrawBorderBL(draw, t);
            DrawBorderTR(draw, t);
        }
        else
        {
            var t = (fraction - _horiFracPercentage) / _vertFracPercentage;
            DrawBorderBR(draw, t);
            DrawBorderTL(draw, t);
            DrawBorderBL(draw, 1.0);
            DrawBorderTR(draw, 1.0);
        }
    }

    // director.js:1659-1757 ('vertical')
    private void DrawBorderTL(StepDrawList draw, double fraction)
    {
        var (s1, s2, s3) = Stages(fraction, _vertStage1Frac, _vertStage2Frac, _vertStage3Frac);
        if (s1 > 0.0)
        {
            var len = _vertS1Outer * s1;
            Border(draw, Os + (0.5 * T), H - Os - _cornerSquareSize - (4.0 * T) - (0.5 * len), T, len);
            len = _vertS1Inner * s1;
            Border(draw, Os + (2.5 * T), H - Os - _cornerSquareSize - (6.0 * T) - (0.5 * len), T, len);
        }

        if (s2 > 0.0)
        {
            var len = _vertS2OuterO * s2;
            Border(draw, Os + (0.5 * T), Os + _vertS2OuterO - (0.5 * len), T, len);
            len = _vertS2OuterI * s2;
            Border(draw, Os + T + (0.5 * len), Os + _cornerSquareSize + (3.5 * T), len, T);
            len = _vertS2Inner * s2;
            Border(draw, Os + (3.0 * T) + (0.5 * len), Os + _cornerSquareSize + (5.5 * T), len, T);
        }

        if (s3 > 0.0)
        {
            var len = _vertS3OuterO * s3;
            Border(draw, Os + T + (0.5 * len), Os + (0.5 * T), len, T);
            len = _vertS3OuterI * s3;
            Border(draw, Os + _cornerSquareSize + (3.5 * T), Os + T + _vertS3OuterI - (0.5 * len), T, len);
            len = _vertS3Inner * s3;
            Border(draw, Os + _cornerSquareSize + (5.5 * T), Os + (2.0 * T) + _vertS3Inner - (0.5 * len), T, len);
        }
    }

    // director.js:1759-1859 ('horizontal')
    private void DrawBorderTR(StepDrawList draw, double fraction)
    {
        var (s1, s2, s3) = Stages(fraction, _horiStage1Frac, _horiStage2Frac, _horiStage3Frac);
        if (s1 > 0.0)
        {
            var len = _horiS1Outer * s1;
            Border(draw, (Os + _cornerSquareSize + (4.0 * T)) + (0.5 * len), Os + (0.5 * T), len, T);
            len = _horiS1Inner * s1;
            Border(draw, (Os + _cornerSquareSize + (6.0 * T)) + (0.5 * len), Os + (2.5 * T), len, T);
        }

        if (s2 > 0.0)
        {
            var len = _horiS2OuterO * s2;
            Border(draw, W - Os - _horiS2OuterO + (0.5 * len), Os + (0.5 * T), len, T);
            len = _horiS2OuterI * s2;
            Border(draw, W - Os - _cornerSquareSize - (3.5 * T), Os + T + (0.5 * len), T, len);
            len = _horiS2Inner * s2;
            Border(draw, W - Os - _cornerSquareSize - (5.5 * T), Os + (3.0 * T) + (0.5 * len), T, len);
        }

        if (s3 > 0.0)
        {
            var len = _horiS3OuterO * s3;
            Border(draw, W - Os - (0.5 * T), Os + T + (0.5 * len), T, len);
            len = _horiS3OuterI * s3;
            Border(draw, W - Os - T - _horiS3OuterI + (0.5 * len), Os + _cornerSquareSize + (3.5 * T), len, T);
            len = _horiS3Inner * s3;
            Border(draw, W - Os - (2.0 * T) - _horiS3Inner + (0.5 * len), Os + _cornerSquareSize + (5.5 * T), len, T);
        }
    }

    // director.js:1861-1961 ('horizontal')
    private void DrawBorderBL(StepDrawList draw, double fraction)
    {
        var (s1, s2, s3) = Stages(fraction, _horiStage1Frac, _horiStage2Frac, _horiStage3Frac);
        if (s1 > 0.0)
        {
            var len = _horiS1Outer * s1;
            Border(draw, (W - Os - _cornerSquareSize - (4.0 * T)) - (0.5 * len), H - Os - (0.5 * T), len, T);
            len = _horiS1Inner * s1;
            Border(draw, (W - Os - _cornerSquareSize - (6.0 * T)) - (0.5 * len), H - Os - (2.5 * T), len, T);
        }

        if (s2 > 0.0)
        {
            var len = _horiS2OuterO * s2;
            Border(draw, Os + _horiS2OuterO - (0.5 * len), H - Os - (0.5 * T), len, T);
            len = _horiS2OuterI * s2;
            Border(draw, Os + _cornerSquareSize + (3.5 * T), H - Os - T - (0.5 * len), T, len);
            len = _horiS2Inner * s2;
            Border(draw, Os + _cornerSquareSize + (5.5 * T), H - Os - (3.0 * T) - (0.5 * len), T, len);
        }

        if (s3 > 0.0)
        {
            var len = _horiS3OuterO * s3;
            Border(draw, Os + (0.5 * T), H - Os - T - (0.5 * len), T, len);
            len = _horiS3OuterI * s3;
            Border(draw, Os + T + _horiS3OuterI - (0.5 * len), H - Os - _cornerSquareSize - (3.5 * T), len, T);
            len = _horiS3Inner * s3;
            Border(draw, Os + (2.0 * T) + _horiS3Inner - (0.5 * len), H - Os - _cornerSquareSize - (5.5 * T), len, T);
        }
    }

    // director.js:1963-2061 ('vertical')
    private void DrawBorderBR(StepDrawList draw, double fraction)
    {
        var (s1, s2, s3) = Stages(fraction, _vertStage1Frac, _vertStage2Frac, _vertStage3Frac);
        if (s1 > 0.0)
        {
            var len = _vertS1Outer * s1;
            Border(draw, W - (Os + (0.5 * T)), Os + _cornerSquareSize + (4.0 * T) + (0.5 * len), T, len);
            len = _vertS1Inner * s1;
            Border(draw, W - (Os + (2.5 * T)), Os + _cornerSquareSize + (6.0 * T) + (0.5 * len), T, len);
        }

        if (s2 > 0.0)
        {
            var len = _vertS2OuterO * s2;
            Border(draw, W - (Os + (0.5 * T)), H - Os - _vertS2OuterO + (0.5 * len), T, len);
            len = _vertS2OuterI * s2;
            Border(draw, W - Os - T - (0.5 * len), H - Os - _cornerSquareSize - (3.5 * T), len, T);
            len = _vertS2Inner * s2;
            Border(draw, W - Os - (3.0 * T) - (0.5 * len), H - Os - _cornerSquareSize - (5.5 * T), len, T);
        }

        if (s3 > 0.0)
        {
            var len = _vertS3OuterO * s3;
            Border(draw, W - Os - T - (0.5 * len), H - Os - (0.5 * T), len, T);
            len = _vertS3OuterI * s3;
            Border(draw, W - Os - _cornerSquareSize - (3.5 * T), H - Os - T - _vertS3OuterI + (0.5 * len), T, len);
            len = _vertS3Inner * s3;
            Border(draw, W - Os - _cornerSquareSize - (5.5 * T), H - Os - (2.0 * T) - _vertS3Inner + (0.5 * len), T, len);
        }
    }

    // The stage split shared by the four corner helpers (director.js:1661-1677 and the copies in TR/BL/BR).
    private static (double S1, double S2, double S3) Stages(double fraction, double f1, double f2, double f3)
    {
        if (fraction < 0.0)
        {
            fraction = 0.0;
        }

        if (fraction > 1.0)
        {
            fraction = 1.0;
        }

        if (fraction <= f1)
        {
            return (fraction / f1, 0.0, 0.0);
        }

        if (fraction <= f1 + f2)
        {
            return (1.0, (fraction - f1) / f2, 0.0);
        }

        return (1.0, 1.0, (fraction - f1 - f2) / f3);
    }

    // director.js:1573-1589 / 1593-1609
    private static void GrayBorders(StepDrawList draw, double discalc)
    {
        Quad(draw, Black, HalfW, 0.5 * discalc, W, discalc, MenuStyle.GrayborderDepth, MenuStyle.GrayborderOpacity);
        Quad(draw, White, HalfW, discalc, W, T, MenuStyle.WhitebarDepth, MenuStyle.WhitebarOpacity);
        Quad(draw, Black, HalfW, H - (0.5 * discalc), W, discalc, MenuStyle.GrayborderDepth, MenuStyle.GrayborderOpacity);
        Quad(draw, White, HalfW, H - discalc, W, T, MenuStyle.WhitebarDepth, MenuStyle.WhitebarOpacity);
    }

    private static void Border(StepDrawList draw, double x, double y, double w, double h) =>
        Quad(draw, White, x, y, w, h, MenuStyle.FrameBorderDepth, MenuStyle.FrameBorderOpacity);

    // The rotated whitepixel corner square of drawFrameIn (rotation in degrees, as requestDrawGUI takes it).
    private static void CornerSquare(StepDrawList draw, double x, double y, double size, double rotDeg)
    {
        var o = MenuStyle.FrameBorderOpacity;
        draw.DrawGui(White, (float)x, (float)y, (float)size, (float)size, (float)rotDeg, (float)MenuStyle.FrameBorderDepth,
            (float)o, (float)o, (float)o, (float)o, 0f, 0f, 1f, 1f);
    }

    private static void Quad(StepDrawList draw, string tex, double x, double y, double w, double h, double depth, double opacity) =>
        draw.DrawGui(tex, (float)x, (float)y, (float)w, (float)h, 0f, (float)depth,
            (float)opacity, (float)opacity, (float)opacity, (float)opacity, 0f, 0f, 1f, 1f);
}
