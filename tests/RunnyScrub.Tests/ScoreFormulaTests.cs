using RunnyScrub.Engine;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>The decided score formula (Q8), calibrated in reference a-f1b0c32f32aa0209 README "Deliverable 3".</summary>
public class ScoreFormulaTests
{
    [Fact]
    public void Constants_AreTheDecentMedians()
    {
        Assert.Equal(16000.0, ScoreFormula.D);
        Assert.Equal(34.0, ScoreFormula.T);
        Assert.Equal(20.0, ScoreFormula.P);
    }

    [Fact]
    public void AtDTP_IsThreeLnTwo() => Assert.Equal(2079, ScoreFormula.Compute(16000, 34, 20));

    [Fact]
    public void AtZero_IsZero() => Assert.Equal(0, ScoreFormula.Compute(0, 0, 0));

    [Fact]
    public void RandomPolicyMedians_Give64()
    {
        // README table, random policy: d median 483 px, t median 1.2 s, platforms median 0 → 64.
        Assert.InRange(ScoreFormula.Compute(483, 1.2, 0), 63, 65);
    }

    [Fact]
    public void NegativeInputs_CountAsZero() => Assert.Equal(0, ScoreFormula.Compute(-5, -1, -3));

    [Fact]
    public void SecondsFromSteps_UsesTheClockStep()
    {
        Assert.Equal(60 * (double)FixedStepClock.StepSeconds, ScoreFormula.SecondsFromSteps(60));
        Assert.Equal(0.0, ScoreFormula.SecondsFromSteps(0));
    }
}
