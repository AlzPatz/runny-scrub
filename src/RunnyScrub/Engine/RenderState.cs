namespace RunnyScrub.Engine;

/// <summary>Where shockwaves apply (<c>graphics.swavType</c>, <c>effects.js:381-388</c>).</summary>
public enum ShockwaveMode
{
    /// <summary>"ALL": applied over the final image, GUI included.</summary>
    All,

    /// <summary>"GAMEONLY": applied inside the post-process pass, before the GUI.</summary>
    GameOnly,
}

/// <summary>One live shockwave slot (<c>effects.js:135-147</c>): position, current size and intensity, space flag.</summary>
public readonly record struct LiveWave(int Slot, float X, float Y, float Size, float Intensity, bool IsScreenSpace);

/// <summary>
/// The CRT constants (<c>effects.js:114-130</c>) and the combine constants (<c>effects.js:110-112</c>). Never changed
/// at run time in the original.
/// </summary>
public sealed record CrtParameters
{
    public static CrtParameters Default { get; } = new();

    public (double X, double Y, double Z) PointLightPosition { get; init; } = (-400.0, 300.0, 1000.0);

    public (double R, double G, double B) PointLightColour { get; init; } = (0.8, 0.8, 0.8);

    public (double R, double G, double B) AmbientColour { get; init; } = (0.2, 0.2, 0.2);

    public double SpecularShininess { get; init; } = 200.0;

    public bool IsLighting { get; init; } = true;

    public bool IsBrightnessMultiplier { get; init; } = true;

    public double BrightnessScalar { get; init; } = 1.7;

    public bool IsShadowMask { get; init; } = true;

    public double ShadowMaskIntensity { get; init; } = 0.07;

    public double ShadowMaskSizeScalar { get; init; } = 0.3;

    public double Curvature { get; init; } = 0.18;

    public double EdgeCurvature { get; init; } = 0.28;

    public double Depth { get; init; } = 100.0;

    public int MeshNumDivs { get; init; } = 100;

    // Combine (effects.js:110-112).
    public bool BlurIsTwoStage { get; init; } = false;

    public double BlurTwoStageShare { get; init; } = 0.65;

    public bool BlurIsTint { get; init; } = true;
}

/// <summary>
/// The read-only snapshot of <see cref="Effects"/> after a step: what the render passes (T4-T7) read. It is the ppMax
/// uniform set of <c>graphics.js:1481-1499</c> without the old-movie fields, plus the combine, CRT and shockwave state.
/// Every array is a copy.
/// </summary>
public sealed record RenderState
{
    /// <summary>Post-process base colour (<c>gfx.basePPColour</c>), r g b a. Not clamped: the flicker goes above 1.</summary>
    public required double[] BaseColour { get; init; }

    /// <summary>A copy of <c>effectState_Init</c>.</summary>
    public required EffectsState Current { get; init; }

    /// <summary>A copy of <c>effectState_Target</c>.</summary>
    public required EffectsState Target { get; init; }

    /// <summary><c>gfx.shaderEffectsBlend</c>: 0 to 1 between Current and Target.</summary>
    public required double Blend { get; init; }

    public required bool Transitioning { get; init; }

    /// <summary>timecount / duration while transitioning, else null (what capture.js records as transitionPct).</summary>
    public required double? TransitionPct { get; init; }

    /// <summary>The live <c>gfx.pixellate_Divions_X</c>.</summary>
    public required double PixellateDivX { get; init; }

    /// <summary>The live <c>gfx.pixellate_Divions_Y</c>.</summary>
    public required double PixellateDivY { get; init; }

    /// <summary>The live <c>gfx.bluramount</c>.</summary>
    public required double BlurAmount { get; init; }

    /// <summary><c>gfx.cmbActive</c>: the frame-feedback combine pass runs.</summary>
    public required bool CombineOn { get; init; }

    /// <summary>
    /// The blur the combine pass uses (<c>graphics.js:1641-1649</c>): <see cref="BlurAmount"/> below 0 → 0, at or above
    /// 1 → 0.99999, and 0 when the previous step was not combining. 0 when combine is off.
    /// </summary>
    public required double CombineBlur { get; init; }

    public required bool CrtOn { get; init; }

    public CrtParameters Crt { get; init; } = CrtParameters.Default;

    /// <summary><c>graphics.swavActive</c>.</summary>
    public required bool ShockwaveOn { get; init; }

    public required ShockwaveMode Mode { get; init; }

    /// <summary>The live shockwave slots in slot order.</summary>
    public required IReadOnlyList<LiveWave> Waves { get; init; }

    public required bool RenderGuiOverEffects { get; init; }

    /// <summary>
    /// The <c>isOverExposureFlickering</c> snapshot (<c>effects.js:61</c>); read by
    /// <see cref="RunnyScrub.Graphics.FadeLook.FeedbackGain"/>.
    /// </summary>
    public required bool Flickering { get; init; }

    /// <summary>
    /// <see cref="Effects.GrayscaleAmount"/>: how much GRAYSCALE replaces the colour with its luma, 1 = full (today).
    /// Not required, so a state built without it is today's look.
    /// </summary>
    public double GrayscaleAmount { get; init; } = 1.0;
}
