using RunnyScrub.Engine;

namespace RunnyScrub.Scenes;

/// <summary>The ramp's shape as one pure function (<see cref="Tuning.RampExponent"/>).</summary>
public static class RampCurve
{
    /// <summary>
    /// u = clamp(<paramref name="t"/> / <paramref name="rampSeconds"/>, 0, 1)^<paramref name="exponent"/>: 0 at t ≤ 0, 1
    /// at and after the knee. 0 for every t when <paramref name="rampSeconds"/> ≤ 0 (no ramp). Only the value is ever
    /// evaluated, never the slope, so t = 0 (where the square root's slope is unbounded) needs no guard beyond the clamp:
    /// Math.Pow(0, exponent) is 0 for every exponent &gt; 0.
    /// </summary>
    public static double U(double t, double rampSeconds, double exponent)
    {
        if (!(rampSeconds > 0.0))
        {
            return 0.0;
        }

        return Math.Pow(Math.Clamp(t / rampSeconds, 0.0, 1.0), exponent);
    }
}

/// <summary>
/// The difficulty and speed ramp of a <see cref="Tuning"/> (pure, no state beyond the tuning):
/// speed = SpeedStart + u·(SpeedMax − SpeedStart), difficulty = DifficultyStart + u·(DifficultyMax − DifficultyStart),
/// with u = <see cref="RampCurve.U"/> of the ramp time t (game steps × <see cref="FixedStepClock.StepSeconds"/>, the
/// intro excluded). With <see cref="Tuning.RampSeconds"/> 0 both are the start values for every t.
/// </summary>
public sealed class DifficultyRamp(Tuning tuning)
{
    /// <summary>The tuning the ramp reads.</summary>
    public Tuning Tuning { get; } = tuning;

    /// <summary>The curve's u at ramp time <paramref name="t"/>.</summary>
    public double U(double t) => RampCurve.U(t, Tuning.RampSeconds, Tuning.RampExponent);

    /// <summary>The run speed target (px/s) at ramp time <paramref name="t"/>.</summary>
    public double Speed(double t) => Tuning.SpeedStart + (U(t) * (Tuning.SpeedMax - Tuning.SpeedStart));

    /// <summary>The difficulty (0..1) at ramp time <paramref name="t"/>.</summary>
    public double Difficulty(double t) =>
        Tuning.DifficultyStart + (U(t) * (Tuning.DifficultyMax - Tuning.DifficultyStart));

    /// <summary>
    /// The ramp time at which <paramref name="distance"/> px are covered starting at ramp time <paramref name="tNow"/>,
    /// running at the ramp's speed. Numeric: stepped at the fixed step h = <see cref="FixedStepClock.StepSeconds"/>, the
    /// step from t − h to t covering Speed(t)·h (the game writes the ramp for step k before the runner moves by it), with
    /// linear interpolation inside the last step; past <see cref="Tuning.RampSeconds"/> the speed is
    /// <see cref="Tuning.SpeedMax"/> and the rest is distance / SpeedMax from the knee. A distance ≤ 0 (or NaN) arrives
    /// at <paramref name="tNow"/>; no ramp is distance / SpeedStart. The loop runs at most RampSeconds / h steps.
    /// </summary>
    public double ArrivalTime(double tNow, double distance)
    {
        if (!(distance > 0.0))
        {
            return tNow;
        }

        if (!(Tuning.RampSeconds > 0.0))
        {
            return tNow + (distance / Tuning.SpeedStart);
        }

        var h = (double)FixedStepClock.StepSeconds;
        var t = tNow;
        var d = 0.0;
        while (t < Tuning.RampSeconds)
        {
            t += h;
            var step = Speed(t) * h;
            if (d + step >= distance)
            {
                return t - h + (h * (distance - d) / step);
            }

            d += step;
        }

        return t + ((distance - d) / Tuning.SpeedMax);
    }
}
