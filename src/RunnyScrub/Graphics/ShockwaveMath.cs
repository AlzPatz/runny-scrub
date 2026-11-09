namespace RunnyScrub.Graphics;

/// <summary>
/// CPU twin of the shockwave displacement, the one formula both shaders apply (<c>shockwaveonly.frag:13-17</c> in
/// <c>Shaders/swonly.glsl</c>, <c>ppMax.frag:83-87</c> in the GAMEONLY branch of <c>Shaders/pp.glsl</c>):
/// <c>u += (b·2 − 1)·0.01</c>, <c>v −= (g·2 − 1)·0.01</c>, then the displaced UV is clamped to the half-texel range of
/// the 800×600 source (yak2d binds CustomShader inputs with a Wrap sampler only). The y term is negated because the
/// JS adds it in GL's bottom-up texture space and yak2d's FTex is top-down. Grey (.5, .5, .5) → no shift;
/// bg = (1, 1) → (+0.01, −0.01) in FTex space.
/// </summary>
public static class ShockwaveMath
{
    /// <summary>The displacement scale (<c>shockwaveonly.frag:15-16</c>, <c>ppMax.frag:85-86</c>).</summary>
    public const double Strength = 0.01;

    /// <summary>
    /// (u, v) displaced by the gradient texel's .bg (x from blue, y from green), y negated for yak2d's top-down FTex,
    /// then clamped with <see cref="ClampUv"/>.
    /// </summary>
    public static (double U, double V) Displace(double u, double v, (double R, double G, double B, double A) gradient)
    {
        var dx = ((gradient.B * 2.0) - 1.0) * Strength;
        var dy = ((gradient.G * 2.0) - 1.0) * Strength;
        return ClampUv(u + dx, v - dy);
    }

    /// <summary>The half-texel clamp of an 800×600 target: the JS buffers are CLAMP_TO_EDGE.</summary>
    public static (double U, double V) ClampUv(double u, double v) =>
        (Math.Clamp(u, 0.5 / 800.0, 1.0 - (0.5 / 800.0)), Math.Clamp(v, 0.5 / 600.0, 1.0 - (0.5 / 600.0)));
}
