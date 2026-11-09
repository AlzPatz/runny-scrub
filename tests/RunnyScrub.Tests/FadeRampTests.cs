using RunnyScrub.Audio;
using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

public class FadeRampTests
{
    private static FadeRamp StepRamp(FadeRamp ramp, int steps)
    {
        for (var i = 0; i < steps; i++)
        {
            ramp.Advance(FixedStepClock.StepSeconds);
        }

        return ramp;
    }

    [Fact]
    public void StartsAtFrom_BeforeStepping()
    {
        var ramp = new FadeRamp(0.9f, 0f, 3000f);

        Assert.Equal(0.9f, ramp.Current);
        Assert.False(ramp.IsComplete);
    }

    [Fact]
    public void IsHalfwayAfterNinetySteps()
    {
        var ramp = StepRamp(new FadeRamp(0.9f, 0f, 3000f), 90);

        Assert.Equal(0.45, ramp.Current, 1e-3);
        Assert.False(ramp.IsComplete);
    }

    [Fact]
    public void LandsExactlyOnTarget_AfterOneHundredEightySteps()
    {
        var ramp = StepRamp(new FadeRamp(0.9f, 0f, 3000f), 180);

        Assert.Equal(0f, ramp.Current);
        Assert.True(ramp.IsComplete);

        // Further steps hold the target.
        ramp.Advance(FixedStepClock.StepSeconds);
        Assert.Equal(0f, ramp.Current);
    }

    [Fact]
    public void ZeroDuration_LandsOnTargetImmediately()
    {
        var ramp = new FadeRamp(0.9f, 0.2f, 0f);

        Assert.Equal(0.2f, ramp.Advance(FixedStepClock.StepSeconds));
        Assert.True(ramp.IsComplete);
    }

    [Fact]
    public void RampsUpAsWellAsDown()
    {
        var ramp = StepRamp(new FadeRamp(0f, 1f, 1000f), 30);

        Assert.Equal(0.5, ramp.Current, 1e-3);
    }
}
