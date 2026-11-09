using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// The per-step draw list records convert-to-world draws (graphics.js:2550-2558) and converts them on replay with the
/// camera position and zoom the step left on the list.
/// </summary>
public class StepDrawListTests
{
    // A float at magnitude 45768 has an ulp of about 0.004; 1e-2 covers the conversion and the corner mean.
    private const float WorldTolerance = 1e-2f;

    private static SpriteBatch NewBatch() => new(new Dictionary<string, BitmapFont>());

    private static Vector2 Centre(SpriteQuad q) =>
        (q.Positions[0] + q.Positions[1] + q.Positions[2] + q.Positions[3]) / 4f;

    private static void Near(Vector2 expected, Vector2 actual, float tol)
    {
        Assert.InRange(actual.X, expected.X - tol, expected.X + tol);
        Assert.InRange(actual.Y, expected.Y - tol, expected.Y + tol);
    }

    private static void DrawRaindrop(StepDrawList list) =>
        list.DrawScreenToWorld("raindrop", 100f, 50f, 2f, 32f, 0f, 0.5f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);

    [Fact]
    public void DrawScreenToWorld_RecordsFromScreenRequest()
    {
        var list = new StepDrawList();
        DrawRaindrop(list);

        var request = Assert.IsType<SpriteRequest>(Assert.Single(list.Requests));
        Assert.False(request.Gui);
        Assert.True(request.FromScreen);
        Assert.Equal(100f, request.X);
        Assert.Equal(50f, request.Y);
        Assert.Equal(2f, request.W);
        Assert.Equal(32f, request.H);
    }

    [Fact]
    public void ReplayInto_AppliesCarriedCameraAndZoom()
    {
        var list = new StepDrawList
        {
            CameraPosition = new Vector2(45768f, 64f),
            CameraZoom = 0.7f,
        };
        DrawRaindrop(list);
        list.Draw("t", 45768f, 64f, 10f, 10f, 0f, 0.4f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
        list.DrawGui("t", 400f, 300f, 10f, 10f, 0f, 0.3f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);

        var batch = NewBatch();
        list.ReplayInto(batch);
        var quads = batch.Flush();

        Assert.Equal(3, quads.Count);
        // Flush sorts world by JS depth descending: the raindrop (0.5) first, then the plain world sprite, then GUI.
        var drop = quads[0];
        Assert.Equal("raindrop", drop.Texture);
        Assert.Equal(SpriteSpace.World, drop.Space);
        Near(CoordinateHelper.ScreenTopLeftToWorld(100f, 50f, new Vector2(45768f, 64f), 0.7f), Centre(drop), WorldTolerance);
        var width = drop.Positions[1].X - drop.Positions[0].X;
        var height = drop.Positions[0].Y - drop.Positions[2].Y;
        Assert.InRange(width, 2f / 0.7f - WorldTolerance, 2f / 0.7f + WorldTolerance);
        Assert.InRange(height, 32f / 0.7f - WorldTolerance, 32f / 0.7f + WorldTolerance);

        // Plain world and GUI draws are not converted.
        Assert.Equal(SpriteSpace.World, quads[1].Space);
        Near(new Vector2(45768f, 64f), Centre(quads[1]), WorldTolerance);
        Assert.Equal(SpriteSpace.Gui, quads[2].Space);
        Near(Vector2.Zero, Centre(quads[2]), 1e-4f);
    }

    [Fact]
    public void Clear_ThenReplay_MapsAtZoom1FromOrigin()
    {
        var list = new StepDrawList
        {
            CameraPosition = new Vector2(45768f, 64f),
            CameraZoom = 0.7f,
        };
        DrawRaindrop(list);
        var batch = NewBatch();
        list.ReplayInto(batch);
        batch.Flush();

        list.Clear();
        DrawRaindrop(list);
        list.ReplayInto(batch);
        var drop = Assert.Single(batch.Flush());

        // Zoom 1, camera (0,0): the same as MouseToWorld(100, 50) = (−300, 250).
        Assert.Equal(new Vector2(-300f, 250f), CoordinateHelper.MouseToWorld(100f, 50f));
        Near(new Vector2(-300f, 250f), Centre(drop), 1e-4f);
        Assert.Equal(2f, drop.Positions[1].X - drop.Positions[0].X);
        Assert.Equal(32f, drop.Positions[0].Y - drop.Positions[2].Y);
    }
}
