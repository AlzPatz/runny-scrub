using RunnyScrub.Engine;

namespace RunnyScrub.Graphics;

/// <summary>
/// The CPU twin of the crtlit shader (<c>Shaders/crtlit.glsl</c>): <c>crt_blinnphong.frag:32-76</c> with
/// <c>crt.vert:17-20</c> and the CRT matrices of <c>graphics.js:1042-1046</c>, evaluated per texture coordinate over the
/// flat image. Each texture coordinate maps to exactly one mesh point (<see cref="CrtMesh.Surface"/>), so the JS's
/// per-vertex varyings are recomputed analytically. All double; pure C#, no GPU.
/// </summary>
public static class CrtLighting
{
    /// <summary>
    /// The CRT camera's z (<c>graphics.js:1042</c>): <c>crt_depth + 0.935·c_width</c> = 100 + 748 = 848. The camera is
    /// at (0, 0, 848) looking at the origin with up Y, so the lookAt view matrix is a pure translation by −848 in z.
    /// </summary>
    public const double CameraZ = 848.0;

    /// <summary>
    /// The Blinn-Phong intensity I of <c>crt_blinnphong.frag:55-69</c> at texture coordinate
    /// (<paramref name="u"/>, <paramref name="v"/>) (yak2d top-down: v = 0 is the top row). With the mesh point
    /// (x, y, z) = <see cref="CrtMesh.Surface"/>(u, v):
    /// vPosition = MV·(x, y, z, 1) = (800x, 600y, z − 848) (<c>crt.vert:19</c>, MV = lookAt·scale(800, 600, 1));
    /// N = normalize(uN·normal) with uN = <c>toInverseMat3(MV)</c> (<c>graphics.js:1046</c>), the plain inverse of
    /// diag(800, 600, 1), not an inverse-transpose; copied literally (diagonal, so it equals it anyway).
    /// V uses the camera position (0, 0, 848) in world units against the view-space position
    /// (<c>graphics.js:1733</c>): a JS quirk the look depends on, copied literally, not fixed.
    /// </summary>
    public static (double R, double G, double B) Intensity(double u, double v, CrtParameters p)
    {
        var (s, normal) = CrtMesh.Surface(u, v, p);

        // crt.vert:19
        var px = CrtMesh.ScreenWidth * s.X;
        var py = CrtMesh.ScreenHeight * s.Y;
        var pz = s.Z - CameraZ;

        // crt.vert:18 then frag:56. The vertex normal is normalised first (graphics.js:1993-1997); the inverse scale
        // and the frag's normalize then give the same direction as normalize(x/800, y/600, z).
        var n = Normalize(normal.X / CrtMesh.ScreenWidth, normal.Y / CrtMesh.ScreenHeight, normal.Z);

        // frag:55
        var light = p.PointLightPosition;
        var l = Normalize(light.X - px, light.Y - py, light.Z - pz);

        // frag:58
        var lDotN = Math.Max(Dot(l, n), 0.0);

        // frag:61, uCameraPosition = (0, 0, 848) against the view-space vPosition (graphics.js:1733): literal.
        var view = Normalize(0.0 - px, 0.0 - py, CameraZ - pz);

        // frag:63-65
        var half = Normalize(l.X + view.X, l.Y + view.Y, l.Z + view.Z);
        var nDotH = Math.Max(Dot(n, half), 0.0);

        // frag:67-69
        var spec = Math.Pow(nDotH, p.SpecularShininess);
        var a = p.AmbientColour;
        var c = p.PointLightColour;
        return (
            a.R + (c.R * lDotN) + (spec * c.R),
            a.G + (c.G * lDotN) + (spec * c.G),
            a.B + (c.B * lDotN) + (spec * c.B));
    }

    /// <summary>
    /// The shadow-mask texture coordinate of <c>crt_blinnphong.frag:8-9, 44</c>:
    /// <c>uShadowMaskSizeScalar·(vTexCoord.x·800/64, vTexCoord.y·600/16)</c> with
    /// <c>uShadowMaskSizeScalar = 1/ShadowMaskSizeScalar</c> (= 1/0.3, <c>graphics.js:1717</c>) and the JS's bottom-up
    /// vTexCoord.y = 1 − <paramref name="v"/>. So the 64-px mask repeats 800/64/0.3 ≈ 41.7 times across, about 19.2 px.
    /// </summary>
    /// <remarks>
    /// This is the JS's GL coordinate. The mask PNG is uploaded with <c>UNPACK_FLIP_Y_WEBGL</c> (<c>graphics.js:357</c>),
    /// while yak2d loads it top-down, so the crtlit shader samples the mask at (U, 1 − V) to hit the same PNG texel
    /// row. The mask tiles (64×16 is POT: linear + mipmaps + repeat, Q19 withdrawn); Wrap handles negatives.
    /// </remarks>
    public static (double U, double V) MaskTexCoord(double u, double v, CrtParameters p)
    {
        const double tcSmScalarX = 800.0 / 64.0;
        const double tcSmScalarY = 600.0 / 16.0;
        var scalar = 1.0 / p.ShadowMaskSizeScalar;
        var vGl = 1.0 - v;
        return (scalar * (u * tcSmScalarX), scalar * (vGl * tcSmScalarY));
    }

    /// <summary>
    /// <c>crt_blinnphong.frag:33-45, 71</c> on one sampled colour: col ×= brightness (if
    /// <see cref="CrtParameters.IsBrightnessMultiplier"/>); col = col·(1 − intensity) + intensity·mask (if
    /// <see cref="CrtParameters.IsShadowMask"/>, alpha included, as the JS's vec4 maths); then rgb·I with alpha kept
    /// (if <see cref="CrtParameters.IsLighting"/>). Not clamped: the UNORM target clamps on write, as in the JS.
    /// </summary>
    public static (double R, double G, double B, double A) Shade(
        (double R, double G, double B, double A) col,
        (double R, double G, double B, double A) mask,
        (double R, double G, double B) intensity,
        CrtParameters p)
    {
        // frag:36-38
        if (p.IsBrightnessMultiplier)
        {
            var b = p.BrightnessScalar;
            col = (col.R * b, col.G * b, col.B * b, col.A * b);
        }

        // frag:41-45
        if (p.IsShadowMask)
        {
            var neg = 1.0 - p.ShadowMaskIntensity;
            var m = p.ShadowMaskIntensity;
            col = (col.R * neg, col.G * neg, col.B * neg, col.A * neg);
            col = (col.R + (m * mask.R), col.G + (m * mask.G), col.B + (m * mask.B), col.A + (m * mask.A));
        }

        // frag:50-75
        if (p.IsLighting)
        {
            return (col.R * intensity.R, col.G * intensity.G, col.B * intensity.B, col.A);
        }

        return col;
    }

    private static (double X, double Y, double Z) Normalize(double x, double y, double z)
    {
        var length = Math.Sqrt((x * x) + (y * y) + (z * z));
        return (x / length, y / length, z / length);
    }

    private static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
}
