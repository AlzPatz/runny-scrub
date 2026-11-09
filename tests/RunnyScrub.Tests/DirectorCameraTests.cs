using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// The director's camera (<c>director.js:121-131</c>), its "start" reset (<c>:163-170</c>) and the menu background
/// scroll (<c>:1338-1357</c>), with <see cref="PlatformBuilder.FindNearestPlatformHeight"/> (<c>platformbuilder.js:341-371</c>).
/// </summary>
public class DirectorCameraTests
{
    private static readonly StepInputState NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    private static (Director Director, PlatformBuilder Platforms) Create()
    {
        var main = new MainWorld { DifficultyCurrentScalar = 0.3, CharacterSpeedTarget = MainWorld.CharacterSpeedBase };
        var director = Directors.Create();
        var platforms = new PlatformBuilder(main, director) { Rng = new ScriptedRandomSource() };
        platforms.Initialise();
        return (director, platforms);
    }

    [Fact]
    public void Scroll_33PerStep_FromStart_MatchesTraceF185To187()
    {
        var (director, platforms) = Create();
        director.CameraFocusX = 500.0;
        director.CameraFocusY = 77.0;
        director.InitialiseMenu();
        Assert.Equal("start", director.State);

        // trace f185-187: cam [33,0], [66,0], [99,0]. The first update resets to (0,0) and scrolls in the same update.
        var xs = new List<double>();
        for (var i = 0; i < 3; i++)
        {
            director.Update(platforms, NoInput, new StepDrawList());
            xs.Add(director.CameraFocusX);
            // The only platform (slot 0) has top 0: y stays 0.
            Assert.Equal(0.0, director.CameraFocusY);
        }

        Assert.Equal(new[] { 33.0, 66.0, 99.0 }, xs);
        Assert.Equal(33.0, Math.Floor(0.016666667 * MainWorld.WorldMenuScrollSpeed));
        Assert.Equal("bg_grayborder_in", director.State);
        Assert.Equal(760.0, director.MenuFrameWidth);
        Assert.Equal(560.0, director.MenuFrameHeight);
        // reset to 0 on the first update, then + the float step widened to double each update
        Assert.Equal(3 * (double)FixedStepClock.StepSeconds, director.StageTimer, 1e-12);
    }

    [Fact]
    public void Scroll_YEasesTenPercentTowardTheNearestTop_Floored()
    {
        var (director, platforms) = Create();
        platforms.PlatformTop[0] = 100f;
        director.CameraFocusX = 0.0;
        director.CameraFocusY = 0.0;

        var ys = new List<double>();
        for (var i = 0; i < 5; i++)
        {
            director.ApplyStandardMenuBackgroundScroll(platforms);
            ys.Add(director.CameraFocusY);
        }

        // floor(y + 0.1 (100 - y)): 10, 19, 27.1 -> 27, 34.3 -> 34, 40.6 -> 40
        Assert.Equal(new[] { 10.0, 19.0, 27.0, 34.0, 40.0 }, ys);
        Assert.Equal(165.0, director.CameraFocusX);
    }

    [Fact]
    public void UpdateCameraBounds_WritesCameraAndZoomedBounds()
    {
        var director = Directors.Create();
        director.CameraFocusX = 33.0;
        director.CameraFocusY = -12.0;
        var camera = new GameCamera { Zoom = 0.7f };

        director.UpdateCameraBounds(camera);

        Assert.Equal(new Vector2(33f, -12f), camera.Position);
        var oneOverZoom = 1.0 / 0.7f;
        Assert.Equal(33.0 - (400.0 * oneOverZoom), director.CameraWorldLeft, 1e-9);
        Assert.Equal(33.0 + (400.0 * oneOverZoom), director.CameraWorldRight, 1e-9);
        Assert.Equal(-12.0 + (300.0 * oneOverZoom), director.CameraWorldTop, 1e-9);
        Assert.Equal(-12.0 - (300.0 * oneOverZoom), director.CameraWorldBottom, 1e-9);
        // ~ ±571.43 × ±428.57 around the focus
        Assert.Equal(-538.43, director.CameraWorldLeft, 0.01);
        Assert.Equal(416.57, director.CameraWorldTop, 0.01);
    }

    [Fact]
    public void FindNearestPlatformHeight_SmallestEdgeDistance_ElseMidWorld()
    {
        var (_, platforms) = Create();
        // slot 0 = [0, 256] top 0 (initialise); slot 5 = [1000, 1200] top 300.
        platforms.PlatformActive[5] = 1;
        platforms.PlatformLeft[5] = 1000f;
        platforms.PlatformRight[5] = 1200f;
        platforms.PlatformTop[5] = 300f;

        Assert.Equal(0.0, platforms.FindNearestPlatformHeight(600.0));   // |600-256| = 344 < |600-1000| = 400
        Assert.Equal(300.0, platforms.FindNearestPlatformHeight(700.0)); // 444 > 300
        Assert.Equal(300.0, platforms.FindNearestPlatformHeight(5000.0));

        // None active: 0.5 (ceiling + floor) = 0.
        platforms.PlatformActive[0] = -1;
        platforms.PlatformActive[5] = -1;
        Assert.Equal(0.0, platforms.FindNearestPlatformHeight(600.0));
        Assert.Equal(0.5 * (MainWorld.CeilingY + MainWorld.FloorY), platforms.FindNearestPlatformHeight(600.0));
    }
}
