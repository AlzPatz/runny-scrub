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
}
