using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>The render camera (graphics.camera_x/y and zoom): no per-step reset, recorded with each step's list.</summary>
public class GameCameraTests
{
    [Fact]
    public void Defaults_PositionZero_ZoomOne()
    {
        var camera = new GameCamera();

        Assert.Equal(Vector2.Zero, camera.Position);
        Assert.Equal(1f, camera.Zoom);
    }

    [Fact]
    public void StepDrawListClear_ResetsCameraPositionAndZoom()
    {
        var list = new StepDrawList { CameraPosition = new Vector2(3f, 4f), CameraZoom = 0.7f };
        list.Clear();

        Assert.Equal(Vector2.Zero, list.CameraPosition);
        Assert.Equal(1f, list.CameraZoom);
    }
}
