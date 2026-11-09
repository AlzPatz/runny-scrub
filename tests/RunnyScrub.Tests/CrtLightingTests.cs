using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="CrtLighting"/> (the crtlit shader's CPU twin) against the test's own transcription of
/// <c>crt_blinnphong.frag:32-76</c>, <c>crt.vert:17-20</c> and the CRT matrices of <c>graphics.js:1042-1046</c>, with
/// the <see cref="CrtParameters.Default"/> constants (<c>effects.js:114-130</c>).
/// </summary>
public class CrtLightingTests
{
    private static readonly CrtParameters P = CrtParameters.Default;

    private static (double X, double Y, double Z) Norm(double x, double y, double z)
    {
        var l = Math.Sqrt((x * x) + (y * y) + (z * z));
        return (x / l, y / l, z / l);
    }

    private static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) =>
        (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    // The JS lighting at texture coordinate (u, v) (top-down v = frac_y; u is the corner-remapped frac_x).
    private static (double R, double G, double B) JsIntensity(double u, double v)
    {
        // The vertex for this texture coordinate, graphics.js:1891-1935 and 1970-1997.
        var range = Math.PI * P.Curvature;
        var half = 0.5 * range;
        var xScalar = 1.0 / (Math.Sin(half) - Math.Sin(-half));
        var yScalar = 1.0 / (Math.Cos((0.5 * Math.PI) - half) - Math.Cos((0.5 * Math.PI) + half));
        var hAngle = -half + (u * range);
        var vAngle = (0.5 * Math.PI) - half + (v * range);
        var x = Math.Sin(vAngle) * Math.Sin(hAngle) * xScalar;
        var y = Math.Cos(vAngle) * yScalar;
        var z = Math.Sin(vAngle) * Math.Cos(hAngle) * P.Depth;
        var normal = Norm(x, y, z);

        // graphics.js:1042-1046: camera at (0, 0, crt_depth + 0.935·c_width); MV = lookAt · scale(800, 600, 1), a
        // translation by -camZ after the scale; uN = toInverseMat3(MV) = diag(1/800, 1/600, 1).
        var camZ = P.Depth + (0.935 * 800.0);
        // crt.vert:18-19
        var vPos = (X: 800.0 * x, Y: 600.0 * y, Z: z - camZ);
        var transformedNormal = (X: normal.X / 800.0, Y: normal.Y / 600.0, Z: normal.Z);

        // crt_blinnphong.frag:55-69, uCameraPosition = (0, 0, camZ) against the view-space vPosition (graphics.js:1733).
        var light = P.PointLightPosition;
        var l = Norm(light.X - vPos.X, light.Y - vPos.Y, light.Z - vPos.Z);
        var n = Norm(transformedNormal.X, transformedNormal.Y, transformedNormal.Z);
        var lDotN = Math.Max(Dot(l, n), 0.0);
        var view = Norm(0.0 - vPos.X, 0.0 - vPos.Y, camZ - vPos.Z);
        var h = Norm(l.X + view.X, l.Y + view.Y, l.Z + view.Z);
        var nDotH = Math.Max(Dot(n, h), 0.0);
        var spec = Math.Pow(nDotH, P.SpecularShininess);
        var a = P.AmbientColour;
        var c = P.PointLightColour;
        return (a.R + (c.R * lDotN) + (spec * c.R), a.G + (c.G * lDotN) + (spec * c.G), a.B + (c.B * lDotN) + (spec * c.B));
    }

    [Theory]
    [InlineData(0.5, 0.5)]
    [InlineData(0.1, 0.1)]
    [InlineData(0.9, 0.9)]
    public void Intensity_MatchesTheJsTranscription(double u, double v)
    {
        var expected = JsIntensity(u, v);
        var actual = CrtLighting.Intensity(u, v, P);

        Assert.Equal(expected.R, actual.R, 1e-5);
        Assert.Equal(expected.G, actual.G, 1e-5);
        Assert.Equal(expected.B, actual.B, 1e-5);
        // Ambient .2 is the floor; the light is grey, so the channels agree.
        Assert.True(actual.R >= 0.2);
        Assert.Equal(actual.R, actual.G, 1e-12);
        Assert.Equal(actual.R, actual.B, 1e-12);
    }

    [Fact]
    public void CameraZ_Is848()
    {
        // graphics.js:1042: crt_depth + 0.935·c_width.
        Assert.Equal(P.Depth + (0.935 * 800.0), CrtLighting.CameraZ, 1e-9);
    }

    [Fact]
    public void HighlightMaximum_IsTopLeft()
    {
        // Texel-centre-like grid at 0.02 steps; the light (-400, 300, 1000) is up and to the left.
        var best = double.MinValue;
        var bestU = 0.0;
        var bestV = 0.0;
        for (var i = 0; i < 50; i++)
        {
            for (var j = 0; j < 50; j++)
            {
                var u = 0.01 + (0.02 * i);
                var v = 0.01 + (0.02 * j);
                var r = CrtLighting.Intensity(u, v, P).R;
                if (r > best)
                {
                    best = r;
                    bestU = u;
                    bestV = v;
                }
            }
        }

        Assert.True(bestU < 0.5, $"highlight at u = {bestU}");
        Assert.True(bestV < 0.5, $"highlight at v = {bestV} (v = 0 is the top row)");
        // The bottom-right is darker than the maximum.
        Assert.True(CrtLighting.Intensity(0.9, 0.9, P).R < best);
    }

    [Fact]
    public void Shade_BrightensMasksThenLights()
    {
        var col = (R: 0.4, G: 0.5, B: 0.25, A: 0.8);
        var white = (R: 1.0, G: 1.0, B: 1.0, A: 1.0);

        // Brightness x1.7, then col·(1 − .07) + .07·mask, alpha included (vec4 maths, frag:36-45).
        var shaded = CrtLighting.Shade(col, white, (1.0, 1.0, 1.0), P);
        Assert.Equal((col.R * 1.7 * 0.93) + 0.07, shaded.R, 1e-12);
        Assert.Equal((col.G * 1.7 * 0.93) + 0.07, shaded.G, 1e-12);
        Assert.Equal((col.B * 1.7 * 0.93) + 0.07, shaded.B, 1e-12);
        Assert.Equal((col.A * 1.7 * 0.93) + 0.07, shaded.A, 1e-12);

        // rgb·I, alpha untouched by the lighting (frag:71).
        var lit = CrtLighting.Shade(col, white, (0.5, 1.0, 2.0), P);
        Assert.Equal(shaded.R * 0.5, lit.R, 1e-12);
        Assert.Equal(shaded.G * 1.0, lit.G, 1e-12);
        Assert.Equal(shaded.B * 2.0, lit.B, 1e-12);
        Assert.Equal(shaded.A, lit.A, 1e-12);

        // No clamp: the UNORM target clamps on write.
        var bright = CrtLighting.Shade((1.0, 1.0, 1.0, 1.0), white, (1.5, 1.5, 1.5), P);
        Assert.True(bright.R > 1.0);

        // Every toggle off: the colour passes through (frag:73-75).
        var off = P with { IsBrightnessMultiplier = false, IsShadowMask = false, IsLighting = false };
        Assert.Equal(col, CrtLighting.Shade(col, white, (0.5, 0.5, 0.5), off));
    }

    [Fact]
    public void MaskTexCoord_TilesAbout19PxHorizontally()
    {
        // frag:44 with uShadowMaskSizeScalar = 1/0.3 (graphics.js:1717) and the JS's bottom-up v (v = 0 → vGl = 1).
        var (u, v) = CrtLighting.MaskTexCoord(1.0, 0.0, P);
        Assert.Equal(800.0 / 64.0 / 0.3, u, 1e-9);
        Assert.Equal(600.0 / 16.0 / 0.3, v, 1e-9);

        // ≈ 41.67 mask periods across 800 px: 19.2 px each.
        Assert.Equal(19.2, 800.0 / u, 1e-9);
        // Vertically 600 / 125 = 4.8 px per 16-texel period.
        Assert.Equal(4.8, 600.0 / v, 1e-9);

        var origin = CrtLighting.MaskTexCoord(0.0, 1.0, P);
        Assert.Equal(0.0, origin.U);
        Assert.Equal(0.0, origin.V);
    }
}
