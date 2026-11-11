using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>The premultiplied-colour to straight-tint rule (correct alpha).</summary>
public class SpriteColourTests
{
    // Float division of values like 0.4f / 0.5f lands within a few ulps of 0.8; 1e-6 covers that.
    private const float Tolerance = 1e-6f;

    private static void Near(float expected, float actual) =>
        Assert.InRange(actual, expected - Tolerance, expected + Tolerance);

    [Fact]
    public void Fade_OOOO_GivesWhiteTintWithAlphaO()
    {
        Assert.True(SpriteBatch.TryMakeTint(0.3f, 0.3f, 0.3f, 0.3f, out var t));
        Assert.Equal(new Tint(1f, 1f, 1f, 0.3f), t);
    }

    [Fact]
    public void BlackFade_StaysBlack()
    {
        Assert.True(SpriteBatch.TryMakeTint(0f, 0f, 0f, 0.5f, out var t));
        Assert.Equal(new Tint(0f, 0f, 0f, 0.5f), t);
    }

    [Fact]
    public void ScaledTextColour_RecoversStraightColour()
    {
        const float f = 0.5f;
        Assert.True(SpriteBatch.TryMakeTint(0.8f * f, 0f, 0.4f * f, f, out var t));
        Near(0.8f, t.R);
        Near(0f, t.G);
        Near(0.4f, t.B);
        Near(f, t.A);
    }

    [Fact]
    public void ChannelsClampToOne()
    {
        Assert.True(SpriteBatch.TryMakeTint(0.9f, 0.2f, 0.1f, 0.5f, out var t));
        Assert.Equal(1f, t.R);
        Near(0.4f, t.G);
        Near(0.2f, t.B);
        Assert.True(SpriteBatch.TryMakeTint(2f, 2f, 2f, 2f, out var t2));
        Assert.Equal(new Tint(1f, 1f, 1f, 1f), t2);
    }

    [Fact]
    public void AlphaZero_DrawsNothing()
    {
        Assert.False(SpriteBatch.TryMakeTint(0f, 0f, 0f, 0f, out _));

        var batch = new SpriteBatch(new Dictionary<string, BitmapFont>());
        batch.Draw("t", 0f, 0f, 10f, 10f, 0f, 0.5f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f);
        batch.DrawGui("t", 0f, 0f, 10f, 10f, 0f, 0.5f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f);

        Assert.Empty(batch.Flush());
    }

    private static void NearTint(Tint expected, Tint actual)
    {
        Near(expected.R, actual.R);
        Near(expected.G, actual.G);
        Near(expected.B, actual.B);
        Near(expected.A, actual.A);
    }

    [Fact]
    public void TranslucentGuiSprite_DarkensByItsAlpha_GameSpriteKeepsTheStraightTint()
    {
        // FadeLook option B (decision 56e1bc8b): only GUI sprites take the original's rgb·a tint.
        var batch = new SpriteBatch(new Dictionary<string, BitmapFont>());
        batch.Draw("t", 0f, 0f, 10f, 10f, 0f, 0.5f, 0.4f, 0.4f, 0.4f, 0.5f, 0f, 0f, 1f, 1f);
        batch.DrawGui("t", 0f, 0f, 10f, 10f, 0f, 0.5f, 0.4f, 0.4f, 0.4f, 0.5f, 0f, 0f, 1f, 1f);

        var quads = batch.Flush();
        Assert.Equal(2, quads.Count);
        var world = Assert.Single(quads, q => q.Space == SpriteSpace.World);
        var gui = Assert.Single(quads, q => q.Space == SpriteSpace.Gui);

        // TryMakeTint's straight colour, unchanged for the game sprite.
        NearTint(new Tint(0.8f, 0.8f, 0.8f, 0.5f), world.Tint);
        // The GUI sprite's rgb halved by its alpha 0.5.
        NearTint(new Tint(0.4f, 0.4f, 0.4f, 0.5f), gui.Tint);
    }

    [Fact]
    public void OpaqueGuiSprite_KeepsItsTint()
    {
        var batch = new SpriteBatch(new Dictionary<string, BitmapFont>());
        batch.DrawGui("t", 0f, 0f, 10f, 10f, 0f, 0.5f, 0.8f, 0.2f, 0.4f, 1f, 0f, 0f, 1f, 1f);

        var gui = Assert.Single(batch.Flush());
        Assert.Equal(SpriteSpace.Gui, gui.Space);
        NearTint(new Tint(0.8f, 0.2f, 0.4f, 1f), gui.Tint);
    }

    [Fact]
    public void TranslucentGuiString_GlyphsDarkenByTheirAlpha_WorldStringDoesNot()
    {
        // A tiny font, built as BitmapFontTests does.
        const string text =
            "info face=\"X\" size=8\r\n" +
            "common lineHeight=8 base=7 scaleW=256 scaleH=256 pages=1\r\n" +
            "page id=0 file=\"x_0.png\"\r\n" +
            "chars count=2\r\n" +
            "char id=35 x=2 y=3 width=4 height=5 xoffset=6 yoffset=7 xadvance=8 page=0 chnl=15\r\n" +
            "char id=65 x=10 y=11 width=12 height=13 xoffset=-1 yoffset=2 xadvance=14 page=0 chnl=15\r\n";
        var font = BitmapFont.Parse("x", 8f, text);
        var batch = new SpriteBatch(new Dictionary<string, BitmapFont> { ["x"] = font });

        batch.DrawGuiString("AA", "x", 8f, 10f, 10f, 0.5f, Justify.Left, 0.4f, 0.4f, 0.4f, 0.5f);
        batch.DrawString("AA", "x", 8f, 10f, 10f, 0.5f, Justify.Left, 0.4f, 0.4f, 0.4f, 0.5f);

        var quads = batch.Flush();
        var gui = quads.Where(q => q.Space == SpriteSpace.Gui).ToArray();
        var world = quads.Where(q => q.Space == SpriteSpace.World).ToArray();
        Assert.Equal(2, gui.Length);
        Assert.Equal(2, world.Length);
        foreach (var q in gui)
        {
            NearTint(new Tint(0.4f, 0.4f, 0.4f, 0.5f), q.Tint);
        }

        foreach (var q in world)
        {
            NearTint(new Tint(0.8f, 0.8f, 0.8f, 0.5f), q.Tint);
        }
    }
}
