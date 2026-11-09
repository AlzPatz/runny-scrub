using System.Numerics;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>Quad corners, rotation direction and UVs from SpriteBatch.</summary>
public class SpriteQuadTests
{
    // MathF.Cos(±π/2) is about -4.4e-8, not 0, so rotated corners of a 100×50 quad are off by ~1e-6; 1e-4 leaves margin.
    private const float RotTolerance = 1e-4f;

    private static SpriteBatch NewBatch() => new(new Dictionary<string, BitmapFont>());

    private static SpriteQuad Single(SpriteBatch batch) => Assert.Single(batch.Flush());

    private static void Near(Vector2 expected, Vector2 actual)
    {
        Assert.InRange(actual.X, expected.X - RotTolerance, expected.X + RotTolerance);
        Assert.InRange(actual.Y, expected.Y - RotTolerance, expected.Y + RotTolerance);
    }

    [Fact]
    public void UnrotatedWorld_CornersAndUvsExact()
    {
        var batch = NewBatch();
        batch.Draw("t", 10f, 20f, 100f, 50f, 0f, 0.5f, 1f, 1f, 1f, 1f, 0.1f, 0.2f, 0.7f, 0.9f);
        var q = Single(batch);

        Assert.Equal(SpriteSpace.World, q.Space);
        Assert.Equal(new Vector2[] { new(-40f, 45f), new(60f, 45f), new(-40f, -5f), new(60f, -5f) }, q.Positions);
        Assert.Equal(
            new Vector2[] { new(0.1f, 0.2f), new(0.7f, 0.2f), new(0.1f, 0.9f), new(0.7f, 0.9f) },
            q.TexCoords);
    }

    [Fact]
    public void WorldPlus90_TurnsCounterClockwise()
    {
        var batch = NewBatch();
        batch.Draw("t", 0f, 0f, 100f, 50f, 90f, 0.5f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
        var q = Single(batch);

        // Local corner 1 (+50,+25): the +x side moves to +y.
        Near(new Vector2(-25f, 50f), q.Positions[1]);
        Near(new Vector2(-25f, -50f), q.Positions[0]);
        Near(new Vector2(25f, -50f), q.Positions[2]);
        Near(new Vector2(25f, 50f), q.Positions[3]);
    }

    [Fact]
    public void GuiPlus90_LooksClockwise()
    {
        var batch = NewBatch();
        batch.DrawGui("t", 400f, 300f, 100f, 50f, 90f, 0.5f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
        var q = Single(batch);

        Assert.Equal(SpriteSpace.Gui, q.Space);
        // GUI centre (400,300) is screen (0,0); corner 1 (top-right, +50,+25 y-up) moves to -y.
        Near(new Vector2(25f, -50f), q.Positions[1]);
    }

    [Fact]
    public void UnrotatedGui_AtOrigin_CornersExact()
    {
        var batch = NewBatch();
        batch.DrawGui("t", 0f, 0f, 100f, 50f, 0f, 0.5f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
        var q = Single(batch);

        // GUI (0,0) is screen (-400, 300); corner 0 is the top-left with (u0,v0).
        Assert.Equal(new Vector2(-450f, 325f), q.Positions[0]);
        Assert.Equal(new Vector2(-350f, 325f), q.Positions[1]);
        Assert.Equal(new Vector2(-450f, 275f), q.Positions[2]);
        Assert.Equal(new Vector2(-350f, 275f), q.Positions[3]);
        Assert.Equal(new Vector2(0f, 0f), q.TexCoords[0]);
        Assert.Equal(new Vector2(1f, 1f), q.TexCoords[3]);
    }

    [Fact]
    public void ScreenToWorld_Raindrop_AtZoom07()
    {
        var batch = NewBatch();
        batch.SetCamera(new Vector2(45768f, 64f), 0.7f);
        batch.DrawScreenToWorld("raindrop", 100f, 50f, 2f, 32f, 0f, 0.5f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
        var q = Single(batch);

        // graphics.js:200-210 (returnWorldPoint) and :2550-2557 (size × camera_one_over_zoom), computed here.
        var inv = 1f / 0.7f;
        var cx = 45768f + (100f - 400f) * inv;
        var cy = 64f - (50f - 300f) * inv;
        var hw = 0.5f * 2f * inv;
        var hh = 0.5f * 32f * inv;
        // A float at magnitude 45768 has an ulp of about 0.004, so compare world corners within 1e-2.
        const float tol = 1e-2f;
        Vector2[] expected = [new(cx - hw, cy + hh), new(cx + hw, cy + hh), new(cx - hw, cy - hh), new(cx + hw, cy - hh)];

        Assert.Equal(SpriteSpace.World, q.Space);
        for (var i = 0; i < 4; i++)
        {
            Assert.InRange(q.Positions[i].X, expected[i].X - tol, expected[i].X + tol);
            Assert.InRange(q.Positions[i].Y, expected[i].Y - tol, expected[i].Y + tol);
        }

        Assert.Equal(new Vector2(0f, 0f), q.TexCoords[0]);
        Assert.Equal(new Vector2(1f, 1f), q.TexCoords[3]);
    }

    [Fact]
    public void Mirrored_SwapsLeftAndRightUvs()
    {
        var batch = NewBatch();
        batch.Draw("speechbubble", -75f, 138f, 610f, 300f, 0f, 0.5f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 1f);
        var q = Single(batch);

        Assert.Equal(new Vector2(1f, 0f), q.TexCoords[0]);
        Assert.Equal(new Vector2(0f, 0f), q.TexCoords[1]);
        Assert.Equal(new Vector2(1f, 1f), q.TexCoords[2]);
        Assert.Equal(new Vector2(0f, 1f), q.TexCoords[3]);
        // Positions are not mirrored: corner 0 is still the left edge.
        Assert.True(q.Positions[0].X < q.Positions[1].X);
    }
}
