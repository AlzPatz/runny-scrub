using RunnyScrub.Engine;

namespace RunnyScrub.Score;

/// <summary>
/// The consistency check a submission must pass (<c>docs/online-highscores.md</c>, stage 1). Variable-step runs
/// (<see cref="ScoreSubmission.TimeStep"/> "variable") are not replayed, so this is the whole check for them.
/// </summary>
public static class SubmissionCheck
{
    /// <summary>
    /// True when the score is <see cref="ScoreFormula.Compute"/> of the submission's d, t and p, and its time fits its
    /// step count: a fixed-step run (no <see cref="ScoreSubmission.TimeStep"/>) has exactly
    /// <see cref="ScoreFormula.SecondsFromSteps"/> of its steps; a "variable" run has at least one step and
    /// 0 &lt; seconds ≤ steps × <see cref="StepTime.MaxSeconds"/> (no lower bound per frame: the loop takes any dt &gt; 0).
    /// Any other <see cref="ScoreSubmission.TimeStep"/> is false.
    /// </summary>
    public static bool IsConsistent(ScoreSubmission s)
    {
        if (s.Score != ScoreFormula.Compute(s.Distance, s.Seconds, s.Platforms))
        {
            return false;
        }

        return s.TimeStep switch
        {
            null => s.Seconds == ScoreFormula.SecondsFromSteps(s.Steps),
            "variable" => s.Steps >= 1 && s.Seconds > 0 && s.Seconds <= (s.Steps * StepTime.MaxSeconds) + 1e-9,
            _ => false,
        };
    }
}
