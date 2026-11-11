using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="PpMath"/>, the CPU twin of <c>Shaders/pp.glsl</c>, on the six ticket cases. Every expectation is worked
/// out here from the <c>ppMax.frag</c> transcription, with the lerp (Q28, A5) in place of the alpha-over and correct
/// alpha (Q27).
/// </summary>
public class PpMathTests
{
    // The twin repeats the transcription's arithmetic; the tolerance only absorbs the order of double operations.
    private const double Tolerance = 1e-12;

    private static readonly double[] One4 = [1.0, 1.0, 1.0, 1.0];

    private static readonly (double R, double G, double B, double A) Input = (0.2, 0.4, 0.6, 0.8);

    // The default Effects state: no effect on, Blend 0, base colour 1.
    private static RenderState Identity() => new Effects().State;

    private static RenderState WithCurrent(double[] effects, double[] mixColour)
    {
        var current = new EffectsState();
        current.Set(effects, mixColour, 4, 3, 0.0, false);
        return Identity() with { Current = current, Blend = 0.0, BaseColour = One4 };
    }

    private static void AssertColour(
        (double R, double G, double B, double A) expected, (double R, double G, double B, double A) actual)
    {
        Assert.Equal(expected.R, actual.R, Tolerance);
        Assert.Equal(expected.G, actual.G, Tolerance);
        Assert.Equal(expected.B, actual.B, Tolerance);
        Assert.Equal(expected.A, actual.A, Tolerance);
    }

    [Fact]
    public void Grayscale_UsesThePpMaxLumaWeights()
    {
        // ppMax.frag:149
        Assert.Equal((0.3, 0.59, 0.11), PpMath.LumaWeights);

        var state = WithCurrent([0.0, 1.0, 0.0, 0.0], One4);
        var gray = (0.3 * 0.2) + (0.59 * 0.4) + (0.11 * 0.6);
        AssertColour((gray, gray, gray, 0.8), PpMath.Shade(Input, state));
    }

    [Fact]
    public void Negative_InvertsRgb_KeepsAlpha()
    {
        // ppMax.frag:120-122
        var state = WithCurrent([1.0, 0.0, 0.0, 0.0], One4);
        AssertColour((1.0 - 0.2, 1.0 - 0.4, 1.0 - 0.6, 0.8), PpMath.Shade(Input, state));
    }

    [Fact]
    public void Colourise_MultipliesByTheMixColour()
    {
        // ppMax.frag:115-117, with MainScreen_Start's mix colour (effectscontroller.js:28).
        var state = WithCurrent([0.0, 0.0, 1.0, 0.0], [0.5, 0.9, 0.7, 1.0]);
        AssertColour((0.2 * 0.5, 0.4 * 0.9, 0.6 * 0.7, 0.8 * 1.0), PpMath.Shade(Input, state));
        AssertColour((0.1, 0.36, 0.42, 0.8), PpMath.Shade(Input, state));
    }

    [Fact]
    public void Pixellate4x3_SnapsTheTexelCentreCorners_BottomLeftAnchored()
    {
        // ppMax.frag:104-111 in GL's bottom-up space: GL cell row 0 is the bottom row.
        const double du = 0.5 / 800.0;
        const double dv = 0.5 / 600.0;

        var topLeft = PpMath.PixellateSnap(du, dv, 4, 3);
        Assert.Equal((0, 2), (topLeft.X, topLeft.Y));
        Assert.Equal(0.0, topLeft.U, Tolerance);
        Assert.Equal(1.0 / 3.0, topLeft.V, Tolerance);

        var topRight = PpMath.PixellateSnap(1.0 - du, dv, 4, 3);
        Assert.Equal((3, 2), (topRight.X, topRight.Y));
        Assert.Equal(0.75, topRight.U, Tolerance);
        Assert.Equal(1.0 / 3.0, topRight.V, Tolerance);

        var bottomLeft = PpMath.PixellateSnap(du, 1.0 - dv, 4, 3);
        Assert.Equal((0, 0), (bottomLeft.X, bottomLeft.Y));
        Assert.Equal(0.0, bottomLeft.U, Tolerance);
        Assert.Equal(1.0, bottomLeft.V, Tolerance);

        var bottomRight = PpMath.PixellateSnap(1.0 - du, 1.0 - dv, 4, 3);
        Assert.Equal((3, 0), (bottomRight.X, bottomRight.Y));
        Assert.Equal(0.75, bottomRight.U, Tolerance);
        Assert.Equal(1.0, bottomRight.V, Tolerance);
    }

    [Fact]
    public void BaseColour13_8_IsNotClamped()
    {
        // ppMax.frag:163; the lightning flicker writes basePPColour unclamped (effects.js:485-490).
        var state = Identity() with { BaseColour = [13.8, 13.8, 13.8, 13.8] };
        var o = PpMath.Shade((0.5, 0.5, 0.5, 1.0), state);
        AssertColour((0.5 * 13.8, 0.5 * 13.8, 0.5 * 13.8, 1.0 * 13.8), o);
        Assert.True(o.R > 1.0);
        Assert.True(o.A > 1.0);
    }

    [Fact]
    public void Blend0_5_IsALerp_NotTheAlphaOver()
    {
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        fx.Update();
        // 45 steps of the float-widened 1/60 don't land on 0.5 exactly, so the blend is pinned.
        var state = fx.State with { Blend = 0.5, BaseColour = One4 };
        var input = (R: 0.2, G: 0.4, B: 0.6, A: 1.0);

        // Current: colourise (.5, .9, .7, 1), then negative (pixellate is UV-side).
        var cur = (R: 1.0 - (0.2 * 0.5), G: 1.0 - (0.4 * 0.9), B: 1.0 - (0.6 * 0.7), A: 1.0 * 1.0);
        // Next: grayscale.
        var gray = (0.3 * 0.2) + (0.59 * 0.4) + (0.11 * 0.6);
        var next = (R: gray, G: gray, B: gray, A: 1.0);

        var o = PpMath.Shade(input, state);
        AssertColour(
            ((0.5 * cur.R) + (0.5 * next.R), (0.5 * cur.G) + (0.5 * next.G), (0.5 * cur.B) + (0.5 * next.B),
                (0.5 * cur.A) + (0.5 * next.A)),
            o);

        // ppMax.frag:232-241 (E3): cur·(1−b) + next·b·(1 − cur.a·(1−b)) = cur·0.5 + next·0.25 for an opaque frame.
        Assert.True(Math.Abs(o.R - ((cur.R * 0.5) + (next.R * 0.25))) > 0.05);
        Assert.True(Math.Abs(o.G - ((cur.G * 0.5) + (next.G * 0.25))) > 0.05);
        Assert.True(Math.Abs(o.B - ((cur.B * 0.5) + (next.B * 0.25))) > 0.05);
    }

    [Fact]
    public void CorrectAlpha_RgbIsNotMultipliedByAlpha()
    {
        Assert.Equal(AlphaModel.Correct, PpMath.Model);
        AssertColour((0.4, 0.4, 0.4, 0.5), PpMath.Shade((0.4, 0.4, 0.4, 0.5), Identity()));
    }

    // A grid of inputs, each channel over these values (alpha included), for the grayscale amount tests.
    private static readonly double[] GridValues = [0.0, 0.1, 0.25, 1.0 / 3.0, 0.5, 0.7, 0.9, 1.0, 1.7];

    private static IEnumerable<(double R, double G, double B, double A)> Grid() =>
        from r in GridValues
        from g in GridValues
        from b in GridValues
        from a in new[] { 0.0, 0.5, 1.0 }
        select (r, g, b, a);

    private static EffectsState GrayState()
    {
        var s = new EffectsState();
        s.Set([0.0, 1.0, 0.0, 0.0], One4, 4, 3, 0.0, false);
        return s;
    }

    [Fact]
    public void GrayscaleAmountOne_IsTodaysAssignment_Exactly()
    {
        var state = GrayState();
        foreach (var c in Grid())
        {
            // Today's assignment (ppMax.frag:148-151), written out here.
            var gray = (0.3 * c.R) + (0.59 * c.G) + (0.11 * c.B);
            var old = (gray, gray, gray, c.A);
            // Exact equality, no tolerance: the default amount and amount 1 run the old assignment.
            Assert.Equal(old, PpMath.ApplyEffects(c, state));
            Assert.Equal(old, PpMath.ApplyEffects(c, state, 1.0));
        }
    }

    [Fact]
    public void GrayscaleAmountZero_LeavesTheInputUnchanged_Exactly()
    {
        var state = GrayState();
        foreach (var c in Grid())
        {
            Assert.Equal(c, PpMath.ApplyEffects(c, state, 0.0));
        }
    }

    [Fact]
    public void GrayscaleAmountHalf_IsTheMidpoint()
    {
        var state = GrayState();
        foreach (var c in Grid())
        {
            var full = PpMath.ApplyEffects(c, state, 1.0);
            var mid = ((c.R + full.R) / 2.0, (c.G + full.G) / 2.0, (c.B + full.B) / 2.0, c.A);
            AssertColour(mid, PpMath.ApplyEffects(c, state, 0.5));
        }
    }

    [Fact]
    public void Shade_PassesTheStatesGrayscaleAmount()
    {
        var state = WithCurrent([0.0, 1.0, 0.0, 0.0], One4) with { GrayscaleAmount = 0.0 };
        AssertColour(Input, PpMath.Shade(Input, state));

        // RenderState and Effects default to 1: today's look.
        Assert.Equal(1.0, Identity().GrayscaleAmount);
        Assert.Equal(1.0, new Effects().GrayscaleAmount);
        var fx = new Effects { GrayscaleAmount = 0.25 };
        fx.Update();
        Assert.Equal(0.25, fx.State.GrayscaleAmount);
    }
}
