using RunnyScrub.Engine;

namespace RunnyScrub.Graphics;

/// <summary>
/// The CPU twin of <c>Shaders/pp.glsl</c>: the live subset of <c>ppMax.frag:58-243</c> (old-movie dropped), in doubles,
/// with no GPU. The one formula, which the shader cites:
/// <code>
/// uv_s   = PixellateSnap(uv) if state s has PIXELATE on (ppMax.frag:104-111, :176-183), else uv
/// col_s  = sample(uv_s)
///          × MixColour_s           if COLOURISE  (all four channels, :115-117, :187-189)
///          rgb → 1 − rgb           if NEGATIVE   (alpha kept, :120-122, :192-194)
///          rgb → mix(rgb, luma, amount) if GRAYSCALE  (alpha kept, luma = 0.3r+0.59g+0.11b, :148-151, :220-223;
///                                  amount = GrayscaleAmount; at amount ≥ 1 the old assignment rgb → luma runs)
/// out    = col_cur                              if Blend == 0  (:161-163)
///          col_cur·(1 − b) + col_next·b         otherwise: a lerp (Q28, A5), not the b² alpha-over of :232-241
/// result = out × BaseColour                     component-wise, all four channels (:163, :241); no clamp anywhere
///                                               (the UNORM target clamps on write; the flicker goes up to ~14)
/// </code>
/// rgb is never multiplied by alpha (<see cref="Model"/> = <see cref="AlphaModel.Correct"/>, Q27). The twin has no
/// texture, so both paths sample the one <c>rgba</c> given to <see cref="Shade"/>; the per-state UV part is
/// <see cref="PixellateSnap"/>.
/// </summary>
public static class PpMath
{
    /// <summary>The alpha model of every full-screen pass: the one use site of <see cref="AlphaModel"/>.</summary>
    public const AlphaModel Model = AlphaModel.Correct;

    /// <summary>The grayscale luma weights (<c>ppMax.frag:149</c>).</summary>
    public static readonly (double R, double G, double B) LumaWeights = (0.3, 0.59, 0.11);

    /// <summary>
    /// The pixellate snap of <c>ppMax.frag:104-111</c> on yak2d's top-down <paramref name="v"/>. The JS grid is in GL's
    /// bottom-up texture space, so it is anchored bottom-left: v is flipped, snapped down to its cell, and flipped back.
    /// Cell y = 0 is the bottom row. The (int) truncation matches GLSL <c>int()</c> for the non-negative UVs.
    /// </summary>
    /// <returns>The cell index and the snapped top-down UV (the cell's bottom-left corner).</returns>
    public static (int X, int Y, double U, double V) PixellateSnap(double u, double v, double divX, double divY)
    {
        var dx = 1.0 / divX;
        var dy = 1.0 / divY;
        var vGl = 1.0 - v;
        var sx = (int)(u / dx);
        var sy = (int)(vGl / dy);
        return (sx, sy, sx * dx, 1.0 - (sy * dy));
    }

    /// <summary>
    /// One state's colour effects on a sample, in the JS order after the (UV-side) pixellate: colourise
    /// (<c>ppMax.frag:115-117</c>), negative (<c>:120-122</c>), grayscale (<c>:148-151</c>). A toggle is on above 0.5.
    /// <paramref name="grayscaleAmount"/> mixes the grayscale toward the luma: at 1 or above the old assignment runs
    /// (exactly today's result), at 0 the colour is unchanged.
    /// </summary>
    public static (double R, double G, double B, double A) ApplyEffects(
        (double R, double G, double B, double A) col, EffectsState s, double grayscaleAmount = 1.0)
    {
        var (r, g, b, a) = col;

        if (s.Effects[EffectsState.Colourise] > 0.5)
        {
            r *= s.MixColour[0];
            g *= s.MixColour[1];
            b *= s.MixColour[2];
            a *= s.MixColour[3];
        }

        if (s.Effects[EffectsState.Negative] > 0.5)
        {
            r = 1.0 - r;
            g = 1.0 - g;
            b = 1.0 - b;
        }

        if (s.Effects[EffectsState.Grayscale] > 0.5)
        {
            var gray = (LumaWeights.R * r) + (LumaWeights.G * g) + (LumaWeights.B * b);
            if (grayscaleAmount >= 1.0)
            {
                r = gray;
                g = gray;
                b = gray;
            }
            else
            {
                r += (gray - r) * grayscaleAmount;
                g += (gray - g) * grayscaleAmount;
                b += (gray - b) * grayscaleAmount;
            }
        }

        return (r, g, b, a);
    }

    /// <summary>
    /// The whole pp formula (class doc) for one sample <paramref name="rgba"/>: the current state's effects, the lerp to
    /// the target state's when <see cref="RenderState.Blend"/> ≠ 0, then the unclamped base-colour multiply.
    /// </summary>
    public static (double R, double G, double B, double A) Shade(
        (double R, double G, double B, double A) rgba, RenderState state)
    {
        var cur = ApplyEffects(rgba, state.Current, state.GrayscaleAmount);
        var blend = state.Blend;

        (double R, double G, double B, double A) o;
        if (blend == 0.0)
        {
            // ppMax.frag:161-163
            o = cur;
        }
        else
        {
            // Lerp (Q28, A5), replacing the alpha-over of ppMax.frag:232-241.
            var next = ApplyEffects(rgba, state.Target, state.GrayscaleAmount);
            var keep = 1.0 - blend;
            o = (
                (cur.R * keep) + (next.R * blend),
                (cur.G * keep) + (next.G * blend),
                (cur.B * keep) + (next.B * blend),
                (cur.A * keep) + (next.A * blend));
        }

        // ppMax.frag:163, :241: × uBaseColour on all four channels, no clamp.
        var c = state.BaseColour;
        return (o.R * c[0], o.G * c[1], o.B * c[2], o.A * c[3]);
    }
}
