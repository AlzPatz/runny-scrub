using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="ShockwaveQuads"/>: the swDraw quads of <c>graphics.js:2079-2167</c> (updateShockWaveBuffer), placed with
/// the JS's own conversion (<c>returnWorldPoint</c>, <c>graphics.js:200-210</c>) for screen-space waves.
/// </summary>
public class ShockwaveQuadsTests
{
    private static readonly Vector2[] FullUvs = [new(0f, 0f), new(1f, 0f), new(0f, 1f), new(1f, 1f)];

    private static SpriteBatch NewBatch() => new(new Dictionary<string, BitmapFont>());

    private static RenderState WithWaves(bool on, params LiveWave[] waves) =>
        new Effects().State with { ShockwaveOn = on, Waves = waves };

    private static void AssertCorners(Vector2[] expected, Vector2[] actual)
    {
        Assert.Equal(4, actual.Length);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(expected[i].X, actual[i].X, 1e-3f);
            Assert.Equal(expected[i].Y, actual[i].Y, 1e-3f);
        }
    }

    [Fact]
    public void ScreenSpaceWave_401_373_Size400_Zoom07_MatchesTheJsConversion()
    {
        var state = WithWaves(true, new LiveWave(0, 401f, 373f, 400f, 1f, true));
        var batch = NewBatch();
        batch.SetCamera(new Vector2(120f, -40f), 0.7f);

        ShockwaveQuads.Record(state, batch);
        var quad = Assert.Single(batch.Flush());

        // graphics.js:200-210 returnWorldPoint: x = (sx − 400)·(1/zoom) + camX, y = −(sy − 300)·(1/zoom) + camY.
        // graphics.js:2093-2104: halfs = 0.5·swav_s, then halfs *= camera_one_over_zoom; corners 0 (−,+) 1 (+,+)
        // 2 (−,−) 3 (+,−).
        var inv = 1f / 0.7f;
        var cx = 120f + ((401f - 400f) * inv);
        var cy = -40f - ((373f - 300f) * inv);
        var half = 0.5f * 400f * inv;
        Vector2[] expected =
        [
            new(cx - half, cy + half), new(cx + half, cy + half), new(cx - half, cy - half), new(cx + half, cy - half),
        ];
        AssertCorners(expected, quad.Positions);

        Assert.Equal("shockwave", quad.Texture);
        Assert.Equal(ShockwaveQuads.Texture, quad.Texture);
        Assert.Equal(SpriteSpace.World, quad.Space);
        Assert.Equal(FullUvs, quad.TexCoords);
        Assert.Equal(new Tint(1f, 1f, 1f, 1f), quad.Tint);
    }

    [Fact]
    public void WorldSpaceWave_IsNotConverted_IntensityIsTheTint()
    {
        var state = WithWaves(true, new LiveWave(4, 100f, -50f, 60f, 0.25f, false));
        var batch = NewBatch();
        batch.SetCamera(new Vector2(120f, -40f), 0.7f);

        ShockwaveQuads.Record(state, batch);
        var quad = Assert.Single(batch.Flush());

        Vector2[] expected = [new(70f, -20f), new(130f, -20f), new(70f, -80f), new(130f, -80f)];
        AssertCorners(expected, quad.Positions);
        Assert.Equal(SpriteSpace.World, quad.Space);
        Assert.Equal(FullUvs, quad.TexCoords);
        // Premultiplied (i, i, i, i) → straight (1, 1, 1, i) (correct alpha, Q27).
        Assert.Equal(new Tint(1f, 1f, 1f, 0.25f), quad.Tint);
    }

    [Fact]
    public void Slots_DrawInSlotOrder()
    {
        Assert.True(ShockwaveQuads.DepthFor(3) > ShockwaveQuads.DepthFor(7));
        Assert.Equal(Effects.SwavMaxNumber - 3f, ShockwaveQuads.DepthFor(3));

        // Both submission orders: the slot decides, not the order of the list.
        foreach (var waves in new[]
                 {
                     new[] { new LiveWave(3, 10f, 0f, 20f, 1f, false), new LiveWave(7, 200f, 0f, 20f, 1f, false) },
                     new[] { new LiveWave(7, 200f, 0f, 20f, 1f, false), new LiveWave(3, 10f, 0f, 20f, 1f, false) },
                 })
        {
            var batch = NewBatch();
            ShockwaveQuads.Record(WithWaves(true, waves), batch);
            var quads = batch.Flush();
            Assert.Equal(2, quads.Count);

            var slot3 = Assert.Single(quads, q => Math.Abs(q.Positions[0].X - 0f) < 1e-3f);
            var slot7 = Assert.Single(quads, q => Math.Abs(q.Positions[0].X - 190f) < 1e-3f);
            // Larger yak2d depth = further back = drawn first.
            Assert.True(slot3.Depth > slot7.Depth);
        }
    }

    [Fact]
    public void NoQuads_WhenShockwavesOff_OrNoWaves()
    {
        var off = NewBatch();
        ShockwaveQuads.Record(WithWaves(false, new LiveWave(0, 400f, 300f, 400f, 1f, true)), off);
        Assert.Empty(off.Flush());

        var none = NewBatch();
        ShockwaveQuads.Record(WithWaves(true), none);
        Assert.Empty(none.Flush());
    }
}
