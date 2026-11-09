using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

public class FixedStepClockTests
{
    [Fact]
    public void SixtyFramesOfOneSixtieth_GiveSixtySteps()
    {
        var clock = new FixedStepClock();
        var total = 0;
        for (var i = 0; i < 60; i++)
        {
            total += clock.Advance(1f / 60f);
        }

        Assert.Equal(60, total);
    }

    [Fact]
    public void LongFrame_IsCappedAtOneHundredMilliseconds()
    {
        var clock = new FixedStepClock();

        // 0.5 s is capped to 0.1 s = 6 steps; the rest is discarded, not carried.
        Assert.Equal(6, clock.Advance(0.5f));
        Assert.Equal(0, clock.Advance(0f));
    }

    [Fact]
    public void SubStepFrames_AccumulateIntoOneStep()
    {
        var clock = new FixedStepClock();

        Assert.Equal(0, clock.Advance(0.008f));
        Assert.Equal(1, clock.Advance(0.009f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.05f)]
    [InlineData(float.NaN)]
    public void NonPositiveOrNaN_GivesNoSteps(float dt)
    {
        var clock = new FixedStepClock();

        Assert.Equal(0, clock.Advance(dt));
        Assert.Equal(0f, clock.Remainder);
    }

    [Fact]
    public void ThreeCappedFrames_GiveEighteenSteps()
    {
        var clock = new FixedStepClock();
        var total = 0;
        foreach (var dt in new[] { 0.1f, 0.1f, 0.1f })
        {
            total += clock.Advance(dt);
        }

        Assert.Equal(18, total);
    }

    [Fact]
    public void Remainder_StaysBelowOneStep()
    {
        var clock = new FixedStepClock();
        clock.Advance(0.025f);

        Assert.InRange(clock.Remainder, 0f, FixedStepClock.StepSeconds);
    }

    [Fact]
    public void Fps_IsTheFixedStepRate()
    {
        // The menus' FPS readout (Q21, A8) shows the fixed step rate.
        Assert.Equal(60, FixedStepClock.Fps);
        Assert.Equal(1f / FixedStepClock.StepSeconds, FixedStepClock.Fps, 1e-3);
    }
}
