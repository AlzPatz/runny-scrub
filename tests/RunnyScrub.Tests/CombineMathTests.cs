using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="CombineMath"/>, the CPU twin of <c>Shaders/combine.glsl</c>, on 4×4 images. Every expectation is worked
/// out here from the <c>combine.frag:26-77</c> transcription (two-stage off, tint on, correct alpha).
/// </summary>
public class CombineMathTests
{
    // The twin repeats the transcription's arithmetic; the tolerance only absorbs the order of double operations.
    private const double Tolerance = 1e-12;

    private const int Size = 4;

    private static (double R, double G, double B, double A)[,] Fill(
        Func<int, int, (double R, double G, double B, double A)> f)
    {
        var image = new (double R, double G, double B, double A)[Size, Size];
        for (var x = 0; x < Size; x++)
        {
            for (var y = 0; y < Size; y++)
            {
                image[x, y] = f(x, y);
            }
        }

        return image;
    }

    private static void AssertColour(
        (double R, double G, double B, double A) expected,
        (double R, double G, double B, double A) actual,
        double tolerance = Tolerance)
    {
        Assert.Equal(expected.R, actual.R, tolerance);
        Assert.Equal(expected.G, actual.G, tolerance);
        Assert.Equal(expected.B, actual.B, tolerance);
        Assert.Equal(expected.A, actual.A, tolerance);
    }

    [Fact]
    public void Constants_AreTheJsOnes()
    {
        Assert.Equal((1.05, 0.95, 0.85, 1.0), CombineMath.Tint);
        Assert.Equal(1.0 / 8.0, CombineMath.TapWeight);
        Assert.Equal(
            new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) },
            CombineMath.Ring.Select(t => (t.X, t.Y)).ToArray());
    }

    [Fact]
    public void OneStep_B0_5_EqualsTheTranscribedJsSum()
    {
        // Kept small so nothing saturates: Step and Shade must agree with the unclamped transcription.
        var previous = Fill((x, y) => (0.05 * (x + 1), 0.05 * (y + 1), 0.02 * ((4 * x) + y), 1.0));
        var current = Fill((x, y) => (0.1 * (x + 1), 0.1 * (y + 1), 0.3, 1.0));
        const double uBlur = 0.5;

        var stepped = CombineMath.Step(current, previous, uBlur);

        // combine.frag:37-44, the offsets of vTexCoord ± divx / divy in the JS order.
        var taps = new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };
        for (var x = 0; x < Size; x++)
        {
            for (var y = 0; y < Size; y++)
            {
                // :27-28
                var neg = 1.0 - uBlur;
                var multi = (1.0 / 8.0) * uBlur;

                // :34-44, CLAMP_TO_EDGE: an outer tap reads the edge texel.
                double r = 0, g = 0, b = 0, a = 0;
                foreach (var (dx, dy) in taps)
                {
                    var t = previous[Math.Clamp(x + dx, 0, Size - 1), Math.Clamp(y + dy, 0, Size - 1)];
                    r += t.R;
                    g += t.G;
                    b += t.B;
                    a += t.A;
                }

                // :45
                r *= multi;
                g *= multi;
                b *= multi;
                a *= multi;

                // :71-73
                r *= 1.05;
                g *= 0.95;
                b *= 0.85;
                a *= 1.0;

                // :76
                var n = current[x, y];
                var expected = (r + (neg * n.R), g + (neg * n.G), b + (neg * n.B), a + (neg * n.A));

                AssertColour(expected, stepped[x, y]);
                AssertColour(expected, CombineMath.Shade(current, previous, x, y, uBlur, true));
            }
        }
    }

    [Fact]
    public void EdgeTexel_NeverReadsTheOppositeEdge()
    {
        var black = Fill((_, _) => (0.0, 0.0, 0.0, 0.0));

        // Only column 3 lit: a Wrap read at x = 0 would pull it in (1/8 · 0.5 · tint per tap).
        var column = Fill((x, _) => x == 3 ? (1.0, 1.0, 1.0, 1.0) : (0.0, 0.0, 0.0, 0.0));
        var stepped = CombineMath.Step(black, column, 0.5);
        for (var y = 0; y < Size; y++)
        {
            Assert.Equal((0.0, 0.0, 0.0, 0.0), stepped[0, y]);
            Assert.True(stepped[2, y].R > 0.0);
            Assert.True(stepped[2, y].G > 0.0);
            Assert.True(stepped[2, y].B > 0.0);
            Assert.True(stepped[2, y].A > 0.0);
        }

        // Only row 3 lit.
        var row = Fill((_, y) => y == 3 ? (1.0, 1.0, 1.0, 1.0) : (0.0, 0.0, 0.0, 0.0));
        stepped = CombineMath.Step(black, row, 0.5);
        for (var x = 0; x < Size; x++)
        {
            Assert.Equal((0.0, 0.0, 0.0, 0.0), stepped[x, 0]);
            Assert.True(stepped[x, 2].R > 0.0);
            Assert.True(stepped[x, 2].G > 0.0);
            Assert.True(stepped[x, 2].B > 0.0);
            Assert.True(stepped[x, 2].A > 0.0);
        }
    }

    [Fact]
    public void ClampReadsTheEdgeTexelItself()
    {
        // A lone lit texel on the left edge: of its eight taps only (-1, 0) clamps back onto it, so exactly one tap
        // counts (a dropped out-of-range tap would give 0, a Wrap read would read column 3).
        var black = Fill((_, _) => (0.0, 0.0, 0.0, 0.0));
        var lone = Fill((x, y) => x == 0 && y == 1 ? (1.0, 1.0, 1.0, 1.0) : (0.0, 0.0, 0.0, 0.0));

        var stepped = CombineMath.Step(black, lone, 0.5);

        // 1/8 · 0.5 · tint
        AssertColour((0.065625, 0.059375, 0.053125, 0.0625), stepped[0, 1]);
    }

    [Fact]
    public void WhiteInput_60Steps_B0_5_ConvergesToTheJsFixedPoint()
    {
        const double b = 0.5;
        var white = Fill((_, _) => (1.0, 1.0, 1.0, 1.0));
        var previous = Fill((_, _) => (0.0, 0.0, 0.0, 0.0));

        for (var i = 0; i < 60; i++)
        {
            previous = CombineMath.Step(white, previous, b);
        }

        // p = (1 - b) + b·tint_c·p, saturated by the UNORM store: p_c = min(1, (1 - b) / (1 - b·tint_c)).
        // R: unclamped 0.5 / 0.475 = 1.0526..., held at 1 by the store. The geometric error after 60 steps is at most
        // 0.525^60 ~ 1.6e-17, so 1e-3 is a convergence check, not an arithmetic tolerance.
        var expected = (
            Math.Min(1.0, (1 - b) / (1 - (b * 1.05))),
            (1 - b) / (1 - (b * 0.95)),
            (1 - b) / (1 - (b * 0.85)),
            Math.Min(1.0, (1 - b) / (1 - (b * 1.0))));
        Assert.Equal(1.0, expected.Item1);
        Assert.Equal(0.5 / 0.525, expected.Item2, Tolerance);
        Assert.Equal(0.5 / 0.575, expected.Item3, Tolerance);
        Assert.Equal(1.0, expected.Item4);

        for (var x = 0; x < Size; x++)
        {
            for (var y = 0; y < Size; y++)
            {
                AssertColour(expected, previous[x, y], 1e-3);
                Assert.Equal(1.0, previous[x, y].R);
                Assert.True(previous[x, y].G < 1.0);
                Assert.True(previous[x, y].B < 1.0);

                // Unclamped, the fixed point's next red is over 1: the store's saturation is what holds R at 1.
                Assert.True(CombineMath.Shade(white, previous, x, y, b, true).R > 1.0);
            }
        }
    }

    [Fact]
    public void Blur0_PassesTheNewFrameThrough()
    {
        // RenderState.CombineBlur is 0 on the first combining step (graphics.js:1647-1649).
        var current = Fill((x, y) => (0.1 * (x + 1), 0.2 * (y + 1) / 2.0, 0.7, 0.25 * (x + 1)));
        var previous = Fill((_, _) => (1.0, 1.0, 1.0, 1.0));

        var stepped = CombineMath.Step(current, previous, 0.0);

        for (var x = 0; x < Size; x++)
        {
            for (var y = 0; y < Size; y++)
            {
                Assert.Equal(current[x, y], stepped[x, y]);
            }
        }
    }

    [Fact]
    public void CorrectAlpha()
    {
        Assert.Equal(AlphaModel.Correct, CombineMath.Model);

        var current = Fill((_, _) => (0.4, 0.4, 0.4, 0.5));
        var stepped = CombineMath.Step(current, current, 0.0);

        // rgb is not multiplied by alpha: 0.4, not 0.2.
        AssertColour((0.4, 0.4, 0.4, 0.5), stepped[1, 1]);
    }

    [Fact]
    public void Gain_ScalesOnlyTheTapTerm()
    {
        // Small values so nothing saturates: Step equals Shade.
        var previous = Fill((x, y) => (0.05 * (x + 1), 0.05 * (y + 1), 0.02 * ((4 * x) + y), 0.5));
        var current = Fill((x, y) => (0.1 * (x + 1), 0.1 * (y + 1), 0.3, 0.6));
        const double b = 0.5;

        var one = CombineMath.Step(current, previous, b, true, 1.0);
        var omitted = CombineMath.Step(current, previous, b);
        var half = CombineMath.Step(current, previous, b, true, 0.5);

        for (var x = 0; x < Size; x++)
        {
            for (var y = 0; y < Size; y++)
            {
                // Omitting the gain is gain 1.
                Assert.Equal(one[x, y], omitted[x, y]);
                Assert.Equal(one[x, y], CombineMath.Shade(current, previous, x, y, b, true));

                // out = taps + (1 − b)·current: with gain 0.5 the taps halve and the current term stays.
                var n = current[x, y];
                var rest = ((1 - b) * n.R, (1 - b) * n.G, (1 - b) * n.B, (1 - b) * n.A);
                var o = one[x, y];
                var expected = (
                    (0.5 * (o.R - rest.Item1)) + rest.Item1,
                    (0.5 * (o.G - rest.Item2)) + rest.Item2,
                    (0.5 * (o.B - rest.Item3)) + rest.Item3,
                    (0.5 * (o.A - rest.Item4)) + rest.Item4);
                AssertColour(expected, half[x, y]);
                AssertColour(expected, CombineMath.Shade(current, previous, x, y, b, true, 0.5));
            }
        }
    }

    [Fact]
    public void Step_RejectsDifferentSizes()
    {
        var a = new (double R, double G, double B, double A)[4, 4];
        var b = new (double R, double G, double B, double A)[4, 3];
        Assert.Throws<ArgumentException>(() => CombineMath.Step(a, b, 0.5));
    }
}
