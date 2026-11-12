using RunnyScrub.Engine;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="JumpChecker"/>'s optional step: at the fixed step it is today's checker (the same counts, the same plans),
/// and at another dt its search holds keep today's held times in seconds.
/// </summary>
public class JumpCheckerTests(ITestOutputHelper output)
{
    private const int Pairs = 20;

    // Today's search grid: 0, −1, 60, 50, 40, 30, 20, 10 (8 entries), then 1..59 less the five already listed (54):
    // 62 holds. (The ticket said 61; the first check pass printed 62 at both 1/60 and 1/144.)
    private const int TodayHoldCount = 62;

    // A builder on seed 1 under Original, set up as ReachabilityTests.Sweep sets one up (the real planner on a clock at
    // t 0), with the director whose camera drives it.
    private static (PlatformBuilder Builder, Director Director) Build(Tuning tuning, uint seed)
    {
        var ramp = new DifficultyRamp(tuning);
        var world = new MainWorld
        {
            Tuning = tuning, CharacterSpeedTarget = ramp.Speed(0.0), DifficultyCurrentScalar = ramp.Difficulty(0.0),
        };
        var director = Directors.Create();
        var builder = new PlatformBuilder(world, director) { Rng = new Mulberry32(seed) };
        builder.Initialise();
        director.CameraFocusX = 128.0 + CoordinateHelper.HalfWidth;
        Func<double> runnerX = () => director.CameraFocusX - CoordinateHelper.HalfWidth;
        builder.Planner = new RampPlanner(ramp, () => 0.0, runnerX);
        return (builder, director);
    }

    [Fact]
    public void DtSixtyIsToday()
    {
        var tuning = Tuning.Original;
        var (builder, director) = Build(tuning, 1);
        var today = new JumpChecker(builder, tuning);
        var atStep = new JumpChecker(builder, tuning, (double)FixedStepClock.StepSeconds);
        foreach (var checker in new[] { today, atStep })
        {
            Assert.Equal(600, checker.Cap);
            Assert.True(checker.HoldOrder.SequenceEqual(JumpChecker.HoldOrderAtStep));
        }

        Assert.Equal(TodayHoldCount, JumpChecker.HoldOrderAtStep.Length);
        Assert.Equal(2, JumpChecker.MinWindowSteps((double)FixedStepClock.StepSeconds));

        // Original's speed is constant (475 px/s throughout).
        var speed = tuning.SpeedStart;
        var h = (double)FixedStepClock.StepSeconds;
        const int max = MainWorld.PlatformMaxNumber;
        var active = new sbyte[max];
        var left = new float[max];
        var right = new float[max];
        var top = new float[max];
        var fresh = new List<int>();
        var prev = 0;
        var x = 128.0;
        var compared = 0;
        var found = 0;
        for (var step = 0; step < 100_000 && compared < Pairs; step++)
        {
            director.CameraFocusX += speed * h;
            Array.Copy(builder.PlatformActive, active, max);
            Array.Copy(builder.PlatformLeft, left, max);
            Array.Copy(builder.PlatformRight, right, max);
            Array.Copy(builder.PlatformTop, top, max);
            builder.Update();

            fresh.Clear();
            for (var i = 0; i < max; i++)
            {
                if (builder.PlatformActive[i] == 1 &&
                    (active[i] != 1 || left[i] != builder.PlatformLeft[i] || right[i] != builder.PlatformRight[i] ||
                     top[i] != builder.PlatformTop[i]))
                {
                    fresh.Add(i);
                }
            }

            fresh.Sort((a, b) => builder.PlatformLeft[a].CompareTo(builder.PlatformLeft[b]));
            foreach (var next in fresh)
            {
                if (compared >= Pairs)
                {
                    break;
                }

                var planToday = today.Search(RunnerStart.RunningOn(builder, prev, x, speed), _ => speed, next, 2);
                var planAtStep = atStep.Search(RunnerStart.RunningOn(builder, prev, x, speed), _ => speed, next, 2);
                Assert.Equal(planToday, planAtStep);
                var anyToday = today.AnyWay(prev, speed, next);
                var anyAtStep = atStep.AnyWay(prev, speed, next);
                Assert.Equal(anyToday, anyAtStep);
                output.WriteLine($"#{compared} {prev} → {next}: {planToday?.ToString() ?? "no plan"}, AnyWay {anyToday}");
                if (planToday is not null)
                {
                    found++;
                }

                x = planToday?.LandingX ?? builder.PlatformLeft[next] + (0.5 * MainWorld.CharacterWidth);
                prev = next;
                compared++;
            }
        }

        Assert.Equal(Pairs, compared);
        // Not a vacuous comparison: some of the pairs have a plan to compare.
        Assert.True(found > 0, "no pair had a plan");
    }

    [Fact]
    public void HoldGridInSeconds()
    {
        var tuning = Tuning.Original;
        var (builder, _) = Build(tuning, 1);
        const double dt = 1.0 / 144.0;
        var checker = new JumpChecker(builder, tuning, dt);
        var today = JumpChecker.HoldOrderAtStep;
        output.WriteLine($"dt 1/144: Cap {checker.Cap}, holds {string.Join(", ", checker.HoldOrder)}");
        Assert.Equal(TodayHoldCount, today.Length);
        Assert.Equal(today.Length, checker.HoldOrder.Length);
        for (var i = 0; i < today.Length; i++)
        {
            var h0 = today[i];
            var h = checker.HoldOrder[i];
            if (h0 is -1 or 0)
            {
                Assert.Equal(h0, h);
                continue;
            }

            var held = (h + 1) * dt;
            var heldToday = (h0 + 1) / 60.0;
            Assert.True(Math.Abs(held - heldToday) <= dt / 2,
                $"hold {h0} at 1/60 ({heldToday:F4} s) became {h} at 1/144 ({held:F4} s)");
        }

        Assert.True(Math.Abs((checker.Cap * dt) - 10.0) <= dt, $"Cap {checker.Cap} × dt = {checker.Cap * dt} s");
        Assert.Equal(5, JumpChecker.MinWindowSteps(dt));
        Assert.Equal(1, JumpChecker.MinWindowSteps(1.0 / 30.0));
    }
}
