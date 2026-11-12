using RunnyScrub.Engine;

namespace RunnyScrub.Score;

/// <summary>
/// The run score (Q8 fix: the original had none and sent <c>score=999</c>, <c>gamelogic.js:321,348</c>):
/// <c>score = round(1000·[ln(1 + d/16000) + ln(1 + t/34) + ln(1 + p/20)])</c>.
/// </summary>
/// <remarks>
/// <para>d = world px from the run's start x to the death point; t = seconds from the first <c>game</c> step to death
/// (steps × <see cref="FixedStepClock.StepSeconds"/>, see <see cref="SecondsFromSteps"/>); p = distinct platforms
/// landed on.</para>
/// <para>D, T and P are the decent bot's medians from the P0 sim (reference a-f1b0c32f32aa0209, README
/// "Deliverable 3: calibration" and "Operator decisions"), so (D, T, P) itself scores 3·ln 2·1000 ≈ 2079, calibrated at
/// the constant 475 px/s of the Original tuning. The operator kept t, which under Original is redundant with d (constant
/// run speed); under a ramp (the Default tuning, <see cref="Tuning.RampSeconds"/>) the run speed rises with t, so t is
/// no longer redundant with d. The near-miss term is not adopted.</para>
/// <para>What the Default ramp (480 s, square root, 475 → 600 px/s) adds through the d term for the same survival time
/// T, against constant 475 px/s: Δ = 1000·ln((16000 + d_ramp) / (16000 + 475·T)), with
/// d_ramp = 475·T + 125·(2/3)·T^1.5/√480 for T ≤ 480 s and + 125·(T − 480) after:
/// 34 s +23 (754 px more), 2 min +66 (5000 px), 4 min +103 (14,142 px), 8 min +152 (40,000 px), 10 min +168
/// (55,000 px). For reference, a linear ramp (d_ramp = 475·T + 125·T²/960) gives +5 / +25 / +56 / +116 / +139 by the
/// same method. The formula and D, T, P are unchanged; harder layouts under Default should shorten runs, so Original and
/// Default scores are not comparable for long runs.</para>
/// </remarks>
public static class ScoreFormula
{
    /// <summary>Distance scale in world px.</summary>
    public const double D = 16000;

    /// <summary>Time scale in seconds.</summary>
    public const double T = 34;

    /// <summary>Platform-count scale.</summary>
    public const double P = 20;

    /// <summary>
    /// The score for distance <paramref name="distancePx"/>, time <paramref name="seconds"/> and
    /// <paramref name="platforms"/> landed. Negative inputs count as 0 (assumption, keeps each log real and ≥ 0).
    /// Rounds half away from zero, which equals JS <c>Math.round</c> for these non-negative values.
    /// </summary>
    public static int Compute(double distancePx, double seconds, int platforms)
    {
        var d = Math.Max(0.0, distancePx);
        var t = Math.Max(0.0, seconds);
        var p = Math.Max(0, platforms);
        var sum = Math.Log(1 + d / D) + Math.Log(1 + t / T) + Math.Log(1 + p / P);
        return (int)Math.Round(1000.0 * sum, MidpointRounding.AwayFromZero);
    }

    /// <summary>Seconds for a count of fixed steps, with the landed clock's float step widened to double.</summary>
    public static double SecondsFromSteps(int steps) => steps * (double)FixedStepClock.StepSeconds;
}
