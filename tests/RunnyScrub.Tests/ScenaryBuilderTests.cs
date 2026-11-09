using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// One scenery frame (<c>scenarybuilder.js</c>) against counts and UVs worked by hand from the JS, at camera focus
/// (0,0), zoom 0.7 (bounds ±571.43 × ±428.57).
/// </summary>
public class ScenaryBuilderTests
{
    // UV sets (scenarybuilder.js:12-44, :56-92): texCoordEdge 0.001, delta_128 = 0.125, delta_256 = 0.25.
    private static readonly double[] SkyDark = [0.001, 0.751, 0.249, 0.999];
    private static readonly double[] SkyGrad = [0.126, 0.501, 0.249, 0.624];
    private static readonly double[] SkyLight = [0.126, 0.626, 0.249, 0.749];
    private static readonly double[] Floor = [0.001, 0.501, 0.124, 0.749];
    private static readonly double[] FarTops1 = [0.251, 0.751, 0.499, 0.999];
    private static readonly double[] FarTops2 = [0.501, 0.751, 0.749, 0.999];
    private static readonly double[] FarMiddle = [0.751, 0.751, 0.999, 0.999];
    private static readonly double[] NearTops1 = [0.251, 0.501, 0.499, 0.749];
    private static readonly double[] NearTops2 = [0.501, 0.501, 0.749, 0.749];
    private static readonly double[] NearMiddle = [0.751, 0.501, 0.999, 0.749];

    private static SpriteRequest[] Frame(double focusX, double focusY)
    {
        var director = Directors.Create();
        director.CameraFocusX = focusX;
        director.CameraFocusY = focusY;
        director.UpdateCameraBounds(new GameCamera { Zoom = 0.7f });
        var scenery = new ScenaryBuilder(director);
        var list = new StepDrawList();
        scenery.Update();
        scenery.Draw(list);
        return list.Requests.Cast<SpriteRequest>().ToArray();
    }

    // The UVs are float in the request; 1e-6 is float rounding of the double constants.
    private static bool HasUv(SpriteRequest r, double[] uv) =>
        Math.Abs(r.U0 - uv[0]) < 1e-6 && Math.Abs(r.V0 - uv[1]) < 1e-6 &&
        Math.Abs(r.U1 - uv[2]) < 1e-6 && Math.Abs(r.V1 - uv[3]) < 1e-6;

    [Fact]
    public void Focus00_Zoom07_102Tiles_PerLayerCountsAndUvs()
    {
        var all = Frame(0.0, 0.0);

        Assert.Equal(102, all.Length);
        Assert.All(all, r =>
        {
            Assert.False(r.Gui);
            Assert.False(r.FromScreen);
            Assert.Equal("spritesheet_1", r.Tex);
            Assert.Equal(0f, r.RotDeg);
            Assert.Equal((1f, 1f, 1f, 1f), (r.R, r.G, r.B, r.A));
        });

        var sky = all.Where(r => r.Depth == 0.9f).ToArray();
        var far = all.Where(r => r.Depth == 0.8f).ToArray();
        var near = all.Where(r => r.Depth == 0.7f).ToArray();
        Assert.Equal(72, sky.Length);
        Assert.Equal(18, far.Length);
        Assert.Equal(12, near.Length);
        Assert.DoesNotContain(all, r => r.Depth == 0.55f);

        // Sky: sky_start_y 576, sky_start_x -771. One dark 256 row (middle 448, 6 columns), the 128 gradient row
        // (middle 256, 11 columns), then light rows until a row bottom passes -428.57 (5 rows × 11).
        var dark = sky.Where(r => HasUv(r, SkyDark)).ToArray();
        Assert.Equal(6, dark.Length);
        Assert.All(dark, r => Assert.Equal((256f, 256f, 448f), (r.W, r.H, r.Y)));
        Assert.Equal((-643f, 448f), (dark[0].X, dark[0].Y));
        var grad = sky.Where(r => HasUv(r, SkyGrad)).ToArray();
        Assert.Equal(11, grad.Length);
        Assert.All(grad, r => Assert.Equal((128f, 128f, 256f), (r.W, r.H, r.Y)));
        Assert.Equal(-707f, grad[0].X);
        var light = sky.Where(r => HasUv(r, SkyLight)).ToArray();
        Assert.Equal(55, light.Length);
        Assert.Equal(new[] { 128f, 0f, -128f, -256f, -384f }, light.Select(r => r.Y).Distinct().ToArray());

        // Far: start_y 896, 3 blank rows, tops at row middle 0 from x -742 (π indices 3..8 -> bits 1,1,1,0,0,1),
        // then 2 middle rows (-256, -512).
        var farTops = far.Where(r => r.Y == 0f).ToArray();
        Assert.Equal(6, farTops.Length);
        Assert.Equal(
            new[] { FarTops2, FarTops2, FarTops2, FarTops1, FarTops1, FarTops2 },
            farTops.Select(r => HasUv(r, FarTops1) ? FarTops1 : HasUv(r, FarTops2) ? FarTops2 : null).ToArray());
        Assert.Equal(-614f, farTops[0].X);
        var farMiddle = far.Where(r => HasUv(r, FarMiddle)).ToArray();
        Assert.Equal(12, farMiddle.Length);
        Assert.Equal(new[] { -256f, -512f }, farMiddle.Select(r => r.Y).Distinct().ToArray());

        // Near: start_y 896 (the far ratio, :190), 4 blank rows, tops at row middle -256 from x -714
        // (π indices 36..41 -> bits 0,1,1,1,1,0), then 1 middle row (-512).
        var nearTops = near.Where(r => r.Y == -256f).ToArray();
        Assert.Equal(6, nearTops.Length);
        Assert.Equal(
            new[] { NearTops1, NearTops2, NearTops2, NearTops2, NearTops2, NearTops1 },
            nearTops.Select(r => HasUv(r, NearTops1) ? NearTops1 : HasUv(r, NearTops2) ? NearTops2 : null).ToArray());
        Assert.Equal(-586f, nearTops[0].X);
        var nearMiddle = near.Where(r => HasUv(r, NearMiddle)).ToArray();
        Assert.Equal(6, nearMiddle.Length);
        Assert.All(nearMiddle, r => Assert.Equal(-512f, r.Y));
        Assert.All(far.Concat(near), r => Assert.Equal((256f, 256f), (r.W, r.H)));
    }

    [Fact]
    public void Floor_DrawnOnlyWhenTheCameraBottomIsBelowFloorPlus256()
    {
        // y = -4800: bottom -5228.57 < -4744, so two floor rows (top -4744: middles -4872 and -5128).
        var low = Frame(0.0, -4800.0);
        var floor = low.Where(r => r.Depth == 0.55f).ToArray();
        Assert.NotEmpty(floor);
        Assert.All(floor, r =>
        {
            Assert.True(HasUv(r, Floor));
            Assert.Equal((128f, 256f), (r.W, r.H));
            Assert.Equal("spritesheet_1", r.Tex);
        });
        Assert.Equal(new[] { -4872f, -5128f }, floor.Select(r => r.Y).Distinct().ToArray());

        // y = -4300: bottom -4728.57 is not below -4744: no floor.
        Assert.DoesNotContain(Frame(0.0, -4300.0), r => r.Depth == 0.55f);
    }

    [Fact]
    public void PiBits_FromTheFirst100Digits()
    {
        // 3,1,4,1,5,9,2,6,5 -> 1,1,0,1,1,1,0,0,1; negatives clamp to 0; 100 wraps to 0.
        Assert.Equal(
            new[] { 1.0, 1.0, 0.0, 1.0, 1.0, 1.0, 0.0, 0.0, 1.0 },
            Enumerable.Range(0, 9).Select(i => ScenaryBuilder.ReturnBGTopPartFromTileCount(i)).ToArray());
        Assert.Equal(1.0, ScenaryBuilder.ReturnBGTopPartFromTileCount(-5));
        Assert.Equal(1.0, ScenaryBuilder.ReturnBGTopPartFromTileCount(100));
        Assert.Equal(1.0, ScenaryBuilder.ReturnBGTopPartFromTileCount(99.7)); // digit 7
    }
}
