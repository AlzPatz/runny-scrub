namespace RunnyScrub.Engine;

/// <summary>
/// The length of the step being run. <see cref="Fixed"/> is today's fixed 1/60 step (check runs, capture, lockstep,
/// tests and anything built without a time), immutable and bitwise <c>(double)FixedStepClock.StepSeconds</c>.
/// <see cref="Variable"/> is normal play: the sim runs once per displayed frame and <see cref="GameLoop"/> sets the
/// frame's real dt, capped at <see cref="MaxSeconds"/>, before each step.
/// </summary>
public sealed class StepTime
{
    /// <summary>The largest step a variable time accepts: 1/30 s.</summary>
    public const double MaxSeconds = 1.0 / 30.0;

    /// <summary>The fixed 1/60 step; <see cref="Set"/> on it throws.</summary>
    public static readonly StepTime Fixed = new(true, (double)FixedStepClock.StepSeconds);

    private StepTime(bool isFixed, double seconds)
    {
        IsFixed = isFixed;
        Seconds = seconds;
    }

    /// <summary>True for <see cref="Fixed"/>.</summary>
    public bool IsFixed { get; }

    /// <summary>This step's length in seconds.</summary>
    public double Seconds { get; private set; }

    /// <summary>A new mutable time for normal play. Its Seconds is the fixed step until the first <see cref="Set"/>.</summary>
    public static StepTime Variable() => new(false, Fixed.Seconds);

    /// <summary>
    /// Sets this step's length to <c>min(dt, MaxSeconds)</c> and returns true; a non-finite or non-positive
    /// <paramref name="dt"/> leaves it unchanged and returns false (no step runs). Throws on <see cref="Fixed"/>.
    /// </summary>
    internal bool Set(float dt)
    {
        if (IsFixed)
        {
            throw new InvalidOperationException("StepTime.Fixed is immutable.");
        }

        if (!float.IsFinite(dt) || dt <= 0f)
        {
            return false;
        }

        Seconds = Math.Min((double)dt, MaxSeconds);
        return true;
    }
}
