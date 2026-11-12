using RunnyScrub.Engine;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="RampCurve"/> and <see cref="DifficultyRamp"/>: the front-loaded curve's values, the linear exponent, the
/// stepped arrival time against a fine integration, and no ramp at RampSeconds 0.
/// </summary>
public class DifficultyRampTests
{
    // RampSeconds 480, exponent 0.5, difficulty 0.3 → 0.8, speed 475 → 600 (the Default tuning's ramp, written out).
    private static readonly Tuning Shaped = Tuning.Default with
    {
        RampSeconds = 480, RampExponent = 0.5, DifficultyStart = 0.3, DifficultyMax = 0.8, SpeedStart = 475,
        SpeedMax = 600,
    };

    [Theory]
    [InlineData(0.0, 475.0, 0.3)]
    [InlineData(30.0, 506.25, 0.425)]
    [InlineData(120.0, 537.5, 0.55)]
    [InlineData(240.0, 563.39, 0.6536)]
    [InlineData(480.0, 600.0, 0.8)]
    [InlineData(1000.0, 600.0, 0.8)]
    public void SquareRootCurve_SpeedAndDifficulty(double t, double speed, double difficulty)
    {
        var ramp = new DifficultyRamp(Shaped);
        Assert.Equal(speed, ramp.Speed(t), 1e-2);
        Assert.Equal(difficulty, ramp.Difficulty(t), 1e-2);
    }

    [Fact]
    public void ExponentOne_IsLinear()
    {
        var ramp = new DifficultyRamp(Shaped with { RampExponent = 1.0 });
        Assert.Equal(537.5, ramp.Speed(240), 1e-2);
        Assert.Equal(0.55, ramp.Difficulty(240), 1e-2);
    }

    [Fact]
    public void Curve_IsZeroBeforeTheStart_OneAfterTheKnee_AndZeroWithoutARamp()
    {
        Assert.Equal(0.0, RampCurve.U(-5.0, 480, 0.5));
        Assert.Equal(0.0, RampCurve.U(0.0, 480, 0.5));
        Assert.Equal(0.25, RampCurve.U(30.0, 480, 0.5), 1e-12);
        Assert.Equal(1.0, RampCurve.U(480.0, 480, 0.5));
        Assert.Equal(1.0, RampCurve.U(1e6, 480, 0.5));
        Assert.Equal(0.0, RampCurve.U(100.0, 0, 0.5));
    }

    [Fact]
    public void ArrivalTime_4100pxFromTheStart_AgreesWithAFineIntegration()
    {
        var ramp = new DifficultyRamp(Shaped);
        var stepped = ramp.ArrivalTime(0.0, 4100.0);
        var fine = FineArrival(ramp, 0.0, 4100.0);
        // Within one 1/60 s step (the stepped integration's own resolution).
        Assert.True(Math.Abs(stepped - fine) <= 1.0 / 60.0, $"stepped {stepped}, fine {fine}");
        // About 8.4 s at 475..~495 px/s (a sanity bound, not the check).
        Assert.InRange(stepped, 7.5, 8.7);
    }

    [Fact]
    public void ArrivalTime_CrossingTheKnee_AgreesWithAFineIntegration()
    {
        var ramp = new DifficultyRamp(Shaped);
        var stepped = ramp.ArrivalTime(470.0, 10000.0);
        var fine = FineArrival(ramp, 470.0, 10000.0);
        Assert.True(stepped > 480.0, $"arrival {stepped} does not cross the knee");
        Assert.True(Math.Abs(stepped - fine) <= 1.0 / 60.0, $"stepped {stepped}, fine {fine}");
    }

    [Fact]
    public void ArrivalTime_ANonPositiveDistanceArrivesNow()
    {
        var ramp = new DifficultyRamp(Shaped);
        Assert.Equal(12.5, ramp.ArrivalTime(12.5, 0.0));
        Assert.Equal(12.5, ramp.ArrivalTime(12.5, -100.0));
        Assert.Equal(12.5, ramp.ArrivalTime(12.5, double.NaN));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    [InlineData(480.0)]
    [InlineData(1e6)]
    public void RampSecondsZero_GivesTheStartValuesForEveryT(double t)
    {
        foreach (var tuning in new[] { Tuning.Original, Shaped with { RampSeconds = 0 } })
        {
            var ramp = new DifficultyRamp(tuning);
            Assert.Equal(tuning.SpeedStart, ramp.Speed(t));
            Assert.Equal(tuning.DifficultyStart, ramp.Difficulty(t));
            Assert.Equal(t + (3400.0 / tuning.SpeedStart), ramp.ArrivalTime(t, 3400.0));
        }

        Assert.Equal(475.0, new DifficultyRamp(Tuning.Original).Speed(t));
        Assert.Equal(0.3, new DifficultyRamp(Tuning.Original).Difficulty(t));
    }

    // The same curve integrated at 1/6000 s (speed at each fine step's end), with interpolation in the last fine step.
    // Capped at 10^7 fine steps (about 28 minutes of ramp time; the cases here need under 10^5).
    private static double FineArrival(DifficultyRamp ramp, double tNow, double distance)
    {
        const double h = 1.0 / 6000.0;
        var t = tNow;
        var d = 0.0;
        for (var i = 0; i < 10_000_000; i++)
        {
            t += h;
            var step = ramp.Speed(t) * h;
            if (d + step >= distance)
            {
                return t - h + (h * (distance - d) / step);
            }

            d += step;
        }

        throw new InvalidOperationException("fine integration did not arrive within its step cap");
    }
}
