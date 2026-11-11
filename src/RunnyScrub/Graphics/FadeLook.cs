namespace RunnyScrub.Graphics;

/// <summary>
/// The look-matching layer (decisions da5afe91, 56e1bc8b). The original re-multiplied rgb by alpha in every pass and in
/// the frame-feedback loop, so its fades ran darker than their nominal values. The port keeps the corrected alpha
/// (<see cref="AlphaModel.Correct"/>, Q27) and matches the original's look by shaping only the fade inputs: the pp
/// block's base colour (<see cref="Fade"/>, <see cref="Dip"/>) and the combine feedback gain
/// (<see cref="FeedbackGain"/>). The alpha model stays <see cref="AlphaModel.Correct"/>. The constants are fitted
/// against the 52 P0 reference frames (asset a-f1b0c32f32aa0209 v6) and are exact. Arguments and results are double,
/// as <see cref="PpMath"/> and <see cref="CombineMath"/> widen to double; the uniform code casts to float.
/// At rest (base colour 1, no cross-fade, no negative state, no flicker) every function returns its input or 1.
/// </summary>
public static class FadeLook
{
    /// <summary>The exponent of <see cref="Fade"/> (fitted).</summary>
    public const float FadeExponent = 1.5f;

    /// <summary>The depth of <see cref="Dip"/> at the middle of a cross-fade (fitted).</summary>
    public const float CrossFadeDip = 0.5f;

    /// <summary>The exponent of the base alpha in <see cref="FeedbackGain"/> (fitted).</summary>
    public const float FeedbackFadeExponent = 3f;

    /// <summary>The feedback gain while the current or target colour state is negative (fitted).</summary>
    public const float NegativeFeedbackGain = 0.95f;

    // NegativeFeedbackGain as the decimal 0.95 in double: widening the float gives 0.949999988..., 1.2e-9 off.
    private const double NegativeFeedbackGainDouble = 0.95;

    /// <summary>
    /// A base-colour component <paramref name="k"/> shaped as k^<see cref="FadeExponent"/> when 0 &lt; k &lt; 1;
    /// otherwise unchanged (rest k = 1 and the flicker's k &gt; 1 pass through).
    /// </summary>
    public static double Fade(double k) => k > 0.0 && k < 1.0 ? Math.Pow(k, FadeExponent) : k;

    /// <summary>
    /// The colour cross-fade's brightness dip at blend <paramref name="b"/>: 1 − <see cref="CrossFadeDip"/>·4b(1 − b)
    /// when 0 &lt; b &lt; 1 (0.5 at b = 0.5), else 1.
    /// </summary>
    public static double Dip(double b) => b > 0.0 && b < 1.0 ? 1.0 - (CrossFadeDip * 4.0 * b * (1.0 - b)) : 1.0;

    /// <summary>
    /// The combine pass's feedback gain on the tap term: (<paramref name="negative"/> ? <see cref="NegativeFeedbackGain"/>
    /// : 1) × (not <paramref name="flicker"/> and 0 &lt; k &lt; 1 ? k^<see cref="FeedbackFadeExponent"/> : 1), with
    /// <paramref name="k"/> the raw (unshaped) base alpha.
    /// </summary>
    public static double FeedbackGain(bool negative, double k, bool flicker)
    {
        var gain = negative ? NegativeFeedbackGainDouble : 1.0;
        if (!flicker && k > 0.0 && k < 1.0)
        {
            gain *= Math.Pow(k, FeedbackFadeExponent);
        }

        return gain;
    }
}
