namespace RunnyScrub.Graphics;

/// <summary>
/// The CPU twin of <c>Shaders/combine.glsl</c>: the frame-feedback blur of <c>combine.frag:26-77</c>, in doubles, with
/// no GPU. The one formula, which the shader cites:
/// <code>
/// col    = ( sum_{k=1..8} prev[clamp(x+dx_k), clamp(y+dy_k)] ) * (1/8) * b * gain   taps (dx,dy) in the JS order :37-44:
///                                                                             (+1,0) (-1,0) (0,+1) (0,-1) (+1,+1) (+1,-1) (-1,+1) (-1,-1)
///          * tint(1.05, 0.95, 0.85, 1.0)   if tint is on (:71-73; CrtParameters.BlurIsTint)
/// out    = col + (1 - b) * new[x, y]                                           (:76); no clamp here (as PpMath)
/// stored = saturate(out) to [0, 1] per channel                                 the alt[i] target is UNORM: the next step
///                                                                             re-reads the stored, clamped value
/// </code>
/// <para>
/// <c>b</c> is <c>RenderState.CombineBlur</c>: already clamped below 0.99999 and 0 on the first combining step by
/// <c>Effects</c> (<c>graphics.js:1641-1649</c>). <c>gain</c> is the <see cref="FadeLook.FeedbackGain"/> of the step
/// (<c>CombineUniforms.Params.z</c>, 1 at rest); it scales only the tap term. rgb is never multiplied by alpha (<see cref="Model"/> =
/// <see cref="PpMath.Model"/> = <see cref="AlphaModel.Correct"/>, Q27); alpha goes through the same sum (tint.a = 1).
/// </para>
/// <para>
/// Why the twin saturates where <see cref="PpMath"/> doesn't: pp's unclamped value is only ever read once more, by the
/// UNORM write, but combine's stored value is the next frame's input, so the clamp is part of the feedback arithmetic.
/// A white input's red channel settles at 1.0, not at the unclamped 0.5 / 0.475 = 1.0526... (b = 0.5).
/// </para>
/// <para>
/// The two-stage branch (<c>combine.frag:30-32, 48-68</c>) is not ported: <c>blur_isTwoStage</c> is false
/// (<c>effects.js:110</c>, <c>CrtParameters.BlurIsTwoStage</c>).
/// </para>
/// Images are indexed <c>[x, y]</c> (x = column, y = row, top-down as FTex). The ring is symmetric in y, so the JS's
/// bottom-up texture space gives the same sum.
/// </summary>
public static class CombineMath
{
    /// <summary>The alpha model of every full-screen pass (<see cref="PpMath.Model"/>, the one use site).</summary>
    public const AlphaModel Model = PpMath.Model;

    /// <summary>The tint of <c>combine.frag:15</c>.</summary>
    public static readonly (double R, double G, double B, double A) Tint = (1.05, 0.95, 0.85, 1.0);

    /// <summary><c>multi_one</c> of <c>combine.frag:12</c>.</summary>
    public const double TapWeight = 1.0 / 8.0;

    /// <summary>The eight tap offsets in texels, in the JS order of <c>combine.frag:37-44</c>.</summary>
    public static readonly (int X, int Y)[] Ring =
    {
        (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1),
    };

    /// <summary>
    /// The texel at (<paramref name="x"/>, <paramref name="y"/>) with both indices clamped to the image edge. This is
    /// what the shader's half-texel UV clamp does under Point sampling (CLAMP_TO_EDGE in the JS; yak2d binds a Wrap
    /// sampler, so the shader clamps each tap's UV itself): an edge texel's outer tap reads the edge texel, never the
    /// opposite edge.
    /// </summary>
    public static (double R, double G, double B, double A) Texel(
        (double R, double G, double B, double A)[,] image, int x, int y)
    {
        var w = image.GetLength(0);
        var h = image.GetLength(1);
        return image[Math.Clamp(x, 0, w - 1), Math.Clamp(y, 0, h - 1)];
    }

    /// <summary>
    /// The unclamped <c>fragColor</c> of one texel (class doc, <c>out</c>): the eight clamped taps of
    /// <paramref name="previous"/> summed in <see cref="Ring"/> order, × <see cref="TapWeight"/> × <paramref name="blur"/>,
    /// × <paramref name="gain"/> (the <see cref="FadeLook.FeedbackGain"/>), × <see cref="Tint"/> when
    /// <paramref name="tint"/>, + (1 − blur) × <paramref name="current"/>[x, y].
    /// </summary>
    public static (double R, double G, double B, double A) Shade(
        (double R, double G, double B, double A)[,] current,
        (double R, double G, double B, double A)[,] previous,
        int x,
        int y,
        double blur,
        bool tint,
        double gain = 1.0)
    {
        // combine.frag:27-28, then the FadeLook gain (combine.glsl: multi *= Params.z)
        var neg = 1.0 - blur;
        var multi = TapWeight * blur * gain;

        // :34-44
        double r = 0.0, g = 0.0, b = 0.0, a = 0.0;
        foreach (var (dx, dy) in Ring)
        {
            var t = Texel(previous, x + dx, y + dy);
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
        if (tint)
        {
            r *= Tint.R;
            g *= Tint.G;
            b *= Tint.B;
            a *= Tint.A;
        }

        // :76
        var c = current[x, y];
        return (r + (neg * c.R), g + (neg * c.G), b + (neg * c.B), a + (neg * c.A));
    }

    /// <summary>
    /// One combine pass: <see cref="Shade"/> for every texel, each channel saturated to [0, 1] (the UNORM store into
    /// alt[i]). <paramref name="blur"/> is <c>RenderState.CombineBlur</c>, <paramref name="gain"/> the
    /// <see cref="FadeLook.FeedbackGain"/> (<c>CombineUniforms.Params.z</c>).
    /// </summary>
    /// <exception cref="ArgumentException">The two images differ in size.</exception>
    public static (double R, double G, double B, double A)[,] Step(
        (double R, double G, double B, double A)[,] current,
        (double R, double G, double B, double A)[,] previous,
        double blur,
        bool tint = true,
        double gain = 1.0)
    {
        var w = current.GetLength(0);
        var h = current.GetLength(1);
        if (previous.GetLength(0) != w || previous.GetLength(1) != h)
        {
            throw new ArgumentException("current and previous must be the same size", nameof(previous));
        }

        var result = new (double R, double G, double B, double A)[w, h];
        for (var x = 0; x < w; x++)
        {
            for (var y = 0; y < h; y++)
            {
                var o = Shade(current, previous, x, y, blur, tint, gain);
                result[x, y] = (
                    Math.Clamp(o.R, 0.0, 1.0),
                    Math.Clamp(o.G, 0.0, 1.0),
                    Math.Clamp(o.B, 0.0, 1.0),
                    Math.Clamp(o.A, 0.0, 1.0));
            }
        }

        return result;
    }
}
