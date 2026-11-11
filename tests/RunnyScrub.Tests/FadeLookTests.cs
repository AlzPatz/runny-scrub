using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="FadeLook"/>, the look-matching layer (decisions da5afe91, 56e1bc8b): the fitted constants and the three
/// curves, with the rest values (k = 1, b = 0 or 1, no NEG, no flicker) passing through unchanged.
/// </summary>
public class FadeLookTests
{
    // Math.Pow and the dip are within a few ulps of the decimal value; 1e-12 only absorbs that.
    private const double Tolerance = 1e-12;

    [Fact]
    public void Constants_AreTheFittedValues()
    {
        Assert.Equal(1.5f, FadeLook.FadeExponent);
        Assert.Equal(0.5f, FadeLook.CrossFadeDip);
        Assert.Equal(3f, FadeLook.FeedbackFadeExponent);
        Assert.Equal(0.95f, FadeLook.NegativeFeedbackGain);
    }

    [Fact]
    public void Fade_ShapesOnlyTheOpenUnitInterval()
    {
        Assert.Equal(1.0, FadeLook.Fade(1.0));
        Assert.Equal(7.5, FadeLook.Fade(7.5));
        Assert.Equal(0.0, FadeLook.Fade(0.0));
        Assert.Equal(0.125, FadeLook.Fade(0.25), Tolerance);
    }

    [Fact]
    public void Dip_IsHalfAtMidBlendAndOneOutside()
    {
        Assert.Equal(1.0, FadeLook.Dip(0.0));
        Assert.Equal(1.0, FadeLook.Dip(1.0));
        Assert.Equal(0.5, FadeLook.Dip(0.5), Tolerance);
        Assert.Equal(1.0, FadeLook.Dip(1.2));
    }

    [Fact]
    public void FeedbackGain_NegativeAndFadeButNotDuringFlicker()
    {
        Assert.Equal(1.0, FadeLook.FeedbackGain(false, 1.0, false));
        Assert.Equal(1.0, FadeLook.FeedbackGain(false, 0.5, true));
        // 0.95 · 0.5³
        Assert.Equal(0.11875, FadeLook.FeedbackGain(true, 0.5, false), Tolerance);
        Assert.Equal(0.95, FadeLook.FeedbackGain(true, 1.0, true), Tolerance);
    }
}
