using System.Numerics;
using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

public class CoordinateHelperTests
{
    // Rotation results involve π, so compare with a tolerance; positions are exact integer arithmetic.
    private const double AngleTolerance = 1e-5;

    public static TheoryData<float, float, float, float> GuiToScreenCases => new()
    {
        { 0f, 0f, -400f, 300f },      // top-left
        { 800f, 0f, 400f, 300f },     // top-right
        { 0f, 600f, -400f, -300f },   // bottom-left
        { 800f, 600f, 400f, -300f },  // bottom-right
        { 400f, 300f, 0f, 0f },       // centre
    };

    [Theory]
    [MemberData(nameof(GuiToScreenCases))]
    public void GuiToScreen_CornersAndCentre(float gx, float gy, float sx, float sy)
    {
        Assert.Equal(new Vector2(sx, sy), CoordinateHelper.GuiToScreen(gx, gy));
        Assert.Equal(new Vector2(gx, gy), CoordinateHelper.ScreenToGui(sx, sy));
    }

    [Theory]
    [MemberData(nameof(GuiToScreenCases))]
    public void GuiScreen_RoundTrip(float gx, float gy, float _, float __)
    {
        var gui = new Vector2(gx, gy);
        Assert.Equal(gui, CoordinateHelper.ScreenToGui(CoordinateHelper.GuiToScreen(gui)));

        var screen = new Vector2(gx - 123f, gy - 77f);
        Assert.Equal(screen, CoordinateHelper.GuiToScreen(CoordinateHelper.ScreenToGui(screen)));
    }

    public static TheoryData<float, float, float, float> MouseToWorldCases => new()
    {
        { 0f, 0f, -400f, 300f },
        { 800f, 0f, 400f, 300f },
        { 0f, 600f, -400f, -300f },
        { 800f, 600f, 400f, -300f },
        { 400f, 300f, 0f, 0f },
    };

    [Theory]
    [MemberData(nameof(MouseToWorldCases))]
    public void MouseToWorld_CornersAndCentre(float mx, float my, float wx, float wy)
    {
        Assert.Equal(new Vector2(wx, wy), CoordinateHelper.MouseToWorld(mx, my));
        Assert.Equal(new Vector2(mx, my), CoordinateHelper.WorldToMouse(wx, wy));
    }

    [Theory]
    [MemberData(nameof(MouseToWorldCases))]
    public void MouseWorld_RoundTrip(float mx, float my, float wx, float wy)
    {
        var mouse = new Vector2(mx, my);
        Assert.Equal(mouse, CoordinateHelper.WorldToMouse(CoordinateHelper.MouseToWorld(mouse)));

        var world = new Vector2(wx, wy);
        Assert.Equal(world, CoordinateHelper.MouseToWorld(CoordinateHelper.WorldToMouse(world)));
    }

    // A float at magnitude 45768 has an ulp of about 0.004; 1e-2 covers the sum of the scaled offset and the camera.
    private const float WorldTolerance = 1e-2f;

    public static TheoryData<float, float, float, float> Zoom07Camera45768_64Cases => new()
    {
        // returnWorldPoint (graphics.js:200-210): (x − 400, −(y − 300)) / zoom + camera.
        { 0f, 0f, 45768f - 400f / 0.7f, 64f + 300f / 0.7f },
        { 800f, 600f, 45768f + 400f / 0.7f, 64f - 300f / 0.7f },
        { 400f, 300f, 45768f, 64f },
    };

    [Theory]
    [MemberData(nameof(Zoom07Camera45768_64Cases))]
    public void ScreenTopLeftToWorld_Zoom07_Camera45768_64(float sx, float sy, float wx, float wy)
    {
        var world = CoordinateHelper.ScreenTopLeftToWorld(sx, sy, new Vector2(45768f, 64f), 0.7f);
        Assert.InRange(world.X, wx - WorldTolerance, wx + WorldTolerance);
        Assert.InRange(world.Y, wy - WorldTolerance, wy + WorldTolerance);

        var camera = new GameCamera { Position = new Vector2(45768f, 64f), Zoom = 0.7f };
        Assert.Equal(world, CoordinateHelper.ScreenTopLeftToWorld(sx, sy, camera));
    }

    [Theory]
    [MemberData(nameof(MouseToWorldCases))]
    public void ScreenTopLeftToWorld_Zoom1_CameraOrigin_MatchesMouseToWorld(float mx, float my, float wx, float wy)
    {
        Assert.Equal(new Vector2(wx, wy), CoordinateHelper.ScreenTopLeftToWorld(mx, my, Vector2.Zero, 1f));
        Assert.Equal(CoordinateHelper.MouseToWorld(mx, my), CoordinateHelper.ScreenTopLeftToWorld(mx, my, Vector2.Zero, 1f));
    }

    [Fact]
    public void ScreenSizeToWorld_Zoom07()
    {
        // graphics.js:2556-2557: width *= camera_one_over_zoom.
        Assert.InRange(CoordinateHelper.ScreenSizeToWorld(32f, 0.7f), 32f / 0.7f - 1e-4f, 32f / 0.7f + 1e-4f);
        Assert.Equal(32f, CoordinateHelper.ScreenSizeToWorld(32f, 1f));
    }

    [Theory]
    [MemberData(nameof(MouseToWorldCases))]
    public void MouseToGui_IsIdentity_AndRoundTrips(float mx, float my, float _, float __)
    {
        var mouse = new Vector2(mx, my);
        Assert.Equal(mouse, CoordinateHelper.MouseToGui(mouse));
        Assert.Equal(mouse, CoordinateHelper.GuiToMouse(mouse));
        Assert.Equal(mouse, CoordinateHelper.GuiToMouse(CoordinateHelper.MouseToGui(mouse)));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-400f, 300f)]
    [InlineData(400f, 300f)]
    [InlineData(-400f, -300f)]
    [InlineData(400f, -300f)]
    [InlineData(12.5f, -7.25f)]
    public void WorldToScreen_IsIdentity_AndRoundTrips(float x, float y)
    {
        var world = new Vector2(x, y);
        Assert.Equal(world, CoordinateHelper.WorldToScreen(world));
        Assert.Equal(world, CoordinateHelper.ScreenToWorld(world));
        Assert.Equal(world, CoordinateHelper.ScreenToWorld(CoordinateHelper.WorldToScreen(world)));
    }

    [Theory]
    [InlineData(0f, 0.0)]
    [InlineData(90f, -Math.PI / 2)]
    [InlineData(180f, -Math.PI)]
    [InlineData(-90f, Math.PI / 2)]
    public void WorldRotation_CounterClockwiseDegrees_ToClockwiseRadians(float degrees, double expectedRadians)
    {
        var radians = CoordinateHelper.WorldDegreesToYakRadians(degrees);
        Assert.Equal(expectedRadians, radians, AngleTolerance);
        Assert.Equal(degrees, CoordinateHelper.YakRadiansToWorldDegrees(radians), 1e-3);
    }

    [Theory]
    [InlineData(0f, 0.0)]
    [InlineData(90f, Math.PI / 2)]
    [InlineData(180f, Math.PI)]
    [InlineData(-90f, -Math.PI / 2)]
    public void GuiRotation_ToClockwiseRadians(float degrees, double expectedRadians)
    {
        var radians = CoordinateHelper.GuiDegreesToYakRadians(degrees);
        Assert.Equal(expectedRadians, radians, AngleTolerance);
        Assert.Equal(degrees, CoordinateHelper.YakRadiansToGuiDegrees(radians), 1e-3);
    }

    [Fact]
    public void SpriteUv_NormalAndMirrored()
    {
        Assert.Equal((0f, 0f, 1f, 1f), CoordinateHelper.SpriteUv(false));
        Assert.Equal((1f, 0f, 0f, 1f), CoordinateHelper.SpriteUv(true));
    }

    [Fact]
    public void GameUvToYak_PassesTopLeftUvsThrough()
    {
        Assert.Equal((1f, 0f, 0f, 1f), CoordinateHelper.GameUvToYak(1f, 0f, 0f, 1f));
        Assert.Equal((0.25f, 0.5f, 0.75f, 1f), CoordinateHelper.GameUvToYak(0.25f, 0.5f, 0.75f, 1f));
    }
}
