using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using StbImageSharp;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="ShockwaveQuads"/>: the swDraw quads of <c>graphics.js:2079-2167</c> (updateShockWaveBuffer), placed with
/// the JS's own conversion (<c>returnWorldPoint</c>, <c>graphics.js:200-210</c>) for screen-space waves.
/// </summary>
public class ShockwaveQuadsTests
{
    // TL, TR, BL, BR: the map flipped vertically, as updateShockWaveBuffer draws it (graphics.js:2131-2147, :357).
    private static readonly Vector2[] FlippedUvs = [new(0f, 1f), new(1f, 1f), new(0f, 0f), new(1f, 0f)];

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
        Assert.Equal(FlippedUvs, quad.TexCoords);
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
        Assert.Equal(FlippedUvs, quad.TexCoords);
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
    public void RingCardinals_DisplaceWithTheJsSigns()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "textures", "system", "explode_displace.png");
        Assert.True(File.Exists(path), $"missing {path}");
        var image = ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
        var w = image.Width;
        var h = image.Height;

        var batch = NewBatch();
        ShockwaveQuads.Record(WithWaves(true, new LiveWave(0, 0f, 0f, 200f, 1f, false)), batch);
        var quad = Assert.Single(batch.Flush());
        // Corner 0 is the screen top-left (yak2d world is y-up), 1 the top-right, 2 the bottom-left.
        Assert.True(quad.Positions[0].X < quad.Positions[1].X);
        Assert.True(quad.Positions[0].Y > quad.Positions[2].Y);
        var t = quad.TexCoords;

        // Screen fractions across the quad (x from the left, y from the top), landing on texel centres 32 px in from
        // each edge on the centre lines.
        var inX = 32.5 / w;
        var inY = 32.5 / h;
        var cardinals = new (string Name, double Fx, double Fy)[]
        {
            ("above", 0.5, inY), ("below", 0.5, 1.0 - inY), ("left", inX, 0.5), ("right", 1.0 - inX, 0.5),
        };

        foreach (var (name, fx, fy) in cardinals)
        {
            // Port: the screen point through the recorded quad's UVs (bilinear over an axis-aligned quad) to a texel
            // of the decoded (top-down) image, then ShockwaveMath.Displace; the result is in FTex (top-down) space.
            var u = t[0].X + (fx * (t[1].X - t[0].X));
            var v = t[0].Y + (fy * (t[2].Y - t[0].Y));
            var port = Texel(image, (int)Math.Floor(u * w), (int)Math.Floor(v * h));
            Assert.True(port.A > 0, $"{name}: texel outside the ring");
            var (du, dv) = ShockwaveMath.Displace(0.5, 0.5, port);
            var portDx = du - 0.5;
            var portDy = dv - 0.5;

            // JS, computed independently: the map is uploaded with UNPACK_FLIP_Y and the top-left vertex has
            // texcoord (0,0), so the screen point reads the vertically flipped image at the same fractions. The JS
            // adds (b·2−1, g·2−1)·0.01 in GL's bottom-up space; in top-down FTex space y is negated.
            var flippedRow = (int)Math.Floor(fy * h);
            var js = Texel(image, (int)Math.Floor(fx * w), h - 1 - flippedRow);
            var jsDx = ((js.B * 2.0) - 1.0) * ShockwaveMath.Strength;
            var jsDy = -(((js.G * 2.0) - 1.0) * ShockwaveMath.Strength);

            Assert.True(Math.Sign(jsDx) == Math.Sign(portDx), $"{name}: dx sign js {jsDx} port {portDx}");
            Assert.True(Math.Sign(jsDy) == Math.Sign(portDy), $"{name}: dy sign js {jsDy} port {portDy}");
        }
    }

    private static (double R, double G, double B, double A) Texel(ImageResult image, int x, int y)
    {
        x = Math.Clamp(x, 0, image.Width - 1);
        y = Math.Clamp(y, 0, image.Height - 1);
        var o = ((y * image.Width) + x) * 4;
        return (image.Data[o] / 255.0, image.Data[o + 1] / 255.0, image.Data[o + 2] / 255.0, image.Data[o + 3] / 255.0);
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
