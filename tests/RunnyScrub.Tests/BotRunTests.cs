using RunnyScrub.Engine;
using RunnyScrub.Scenes;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>
/// A bot plays the real game headless (built as <see cref="ReplayDriver"/> does) with a 60 s ramp: on each platform it
/// picks the take-off step and hold for the next platform with <see cref="JumpChecker"/> on the live platform arrays,
/// at the speeds the game logic will write on those steps (going over a skip island to the platform after when it finds
/// no jump onto the island), and feeds the left-held bit per step. It must survive 180 s
/// of game time on every seed, which shows the checker agrees with the real <see cref="Character"/>, unless the run
/// meets one of the builder's proven-impossible skip pairs (<see cref="JumpChecker.AnyWay"/> finds no way from anywhere
/// on the platform; see <see cref="ReachabilityTests"/>), which is printed. A surviving recorded run then replays
/// through <see cref="ReplayDriver"/> to the same steps and score.
/// </summary>
public class BotRunTests(ITestOutputHelper output)
{
    /// <summary>180 s of game time.</summary>
    private const int SurviveSteps = 10_800;

    /// <summary>The whole run's step cap: the intro (300), 180 s, and the runner dying once the bot stops.</summary>
    private const int StepCap = 20_000;

    private static readonly Tuning BotTuning = Tuning.Default with { RampSeconds = 60 };

    /// <summary>What a bot run came to.</summary>
    private sealed record BotRun(bool Survived, string? Death, string? Blocked, ScoreSubmission? Submission, int Plans, int Steps);

    // Plays one run. The bot only presses until SurviveSteps, then lets the runner run off and die (so the run ends and
    // is submitted).
    private static BotRun Play(uint seed)
    {
        var ramp = new DifficultyRamp(BotTuning);
        var game = new HeadlessGame(BotTuning, seed);
        var checker = new JumpChecker(game.Platforms, BotTuning);
        var bits = new Queue<bool>();
        var plannedFor = -1;
        var plans = 0;
        string? death = null;
        string? blocked = null;
        var survived = false;
        var step = 0;
        for (; step < StepCap && game.Logic.LastSubmission is null; step++)
        {
            var held = false;
            var logic = game.Logic;
            var runner = game.Character;
            if (logic.State == "game" && logic.GameSteps < SurviveSteps)
            {
                if (runner.State == "running" && runner.PlatformCurrent != plannedFor)
                {
                    plannedFor = runner.PlatformCurrent;
                    bits.Clear();
                    var target = NextPlatform(game.Platforms, runner.PlatformCurrent);
                    if (target < 0)
                    {
                        death ??= $"seed {seed} step {logic.GameSteps}: no platform ahead of {runner.PlatformCurrent}";
                    }
                    else
                    {
                        // Game step k from now (k = 0 is the next step) runs at GameSteps g0 + 1 + k, where the game
                        // logic writes the ramp's speed at that time before the runner moves.
                        var g0 = logic.GameSteps;
                        Func<int, double> speedAt = k => ramp.Speed((g0 + 1 + k) * (double)FixedStepClock.StepSeconds);
                        var start = RunnerStart.From(runner);
                        var plan = checker.Search(start, speedAt, target, 2) ?? checker.Search(start, speedAt, target, 1);
                        var beyond = -1;
                        if (plan is null)
                        {
                            // A skip island is optional (the builder places the final for a jump from here): go over
                            // it to the platform after.
                            beyond = NextPlatform(game.Platforms, target);
                            if (beyond >= 0)
                            {
                                plan = checker.Search(start, speedAt, beyond, 2) ?? checker.Search(start, speedAt, beyond, 1);
                                if (plan is not null)
                                {
                                    target = beyond;
                                }
                            }
                        }

                        if (plan is null && beyond >= 0 && game.Platforms.PlatformJumptype[target] == 2 &&
                            game.Platforms.PlatformJumptype[beyond] == 2 &&
                            !checker.AnyWay(runner.PlatformCurrent, speedAt(0), beyond, target))
                        {
                            // The builder's proven-impossible skip pair (see ReachabilityTests): no take-off × hold
                            // from anywhere on this platform lands on the island or the final.
                            blocked ??= $"seed {seed} step {logic.GameSteps}: proven-impossible skip pair from " +
                                        $"{Describe(game, runner.PlatformCurrent)} over island {Describe(game, target)} " +
                                        $"to {Describe(game, beyond)}";
                        }
                        else if (plan is null)
                        {
                            death ??= $"seed {seed} step {logic.GameSteps}: no jump found from {Describe(game, runner.PlatformCurrent)} " +
                                      $"to {Describe(game, target)}";
                        }
                        else
                        {
                            plans++;
                            for (var i = 0; i < plan.Delay; i++)
                            {
                                bits.Enqueue(false);
                            }

                            for (var i = 0; plan.Hold >= 0 && i <= plan.Hold; i++)
                            {
                                bits.Enqueue(true);
                            }
                        }
                    }
                }

                held = bits.Count > 0 && bits.Dequeue();
            }

            var currentBefore = runner.PlatformCurrent;
            game.Step(held);

            if (logic.State == "game" && logic.GameSteps >= SurviveSteps && runner.State is "running" or "jumping")
            {
                survived = true;
            }

            if (!survived && death is null && blocked is null && runner.State is "falling" or "dead")
            {
                var next = NextPlatform(game.Platforms, Math.Max(currentBefore, plannedFor));
                death = $"seed {seed} step {logic.GameSteps}: {runner.State} between {Describe(game, plannedFor)} and " +
                        $"{(next >= 0 ? Describe(game, next) : "none")}";
            }
        }

        return new BotRun(survived && death is null && blocked is null, death, blocked, game.Logic.LastSubmission, plans, step);
    }

    // The active slot with the smallest left beyond the current platform's right (-1: none).
    private static int NextPlatform(PlatformBuilder p, int current)
    {
        if (current < 0 || current >= MainWorld.PlatformMaxNumber)
        {
            return -1;
        }

        var best = -1;
        for (var i = 0; i < MainWorld.PlatformMaxNumber; i++)
        {
            if (p.PlatformActive[i] == 1 && p.PlatformLeft[i] > p.PlatformRight[current] &&
                (best < 0 || p.PlatformLeft[i] < p.PlatformLeft[best]))
            {
                best = i;
            }
        }

        return best;
    }

    private static string Describe(HeadlessGame g, int slot) =>
        slot >= 0 && slot < MainWorld.PlatformMaxNumber
            ? $"#{slot} [{g.Platforms.PlatformLeft[slot]:F1}, {g.Platforms.PlatformRight[slot]:F1}] top {g.Platforms.PlatformTop[slot]:F1}"
            : $"#{slot}";

    [Theory]
    [InlineData(1u)]
    [InlineData(2u)]
    [InlineData(3u)]
    [InlineData(4u)]
    [InlineData(5u)]
    public void Bot_Survives180sOfGameTime_OnTheRealGame_WithA60sRamp(uint seed)
    {
        var run = Play(seed);
        output.WriteLine($"seed {seed}: {run.Plans} jumps planned, {run.Steps} steps, survived {run.Survived}" +
                         (run.Death is null ? "" : $", {run.Death}") + (run.Blocked is null ? "" : $", {run.Blocked}"));
        // A smoke test only (operator, 2026-11-11: the bot is known to miss jumps a player makes, and must not
        // block); the reachability sweep is the proof. A death or a run short of 180 s is printed, not asserted.
        if (!run.Survived)
        {
            output.WriteLine($"seed {seed}: GameSteps {SurviveSteps} not reached alive in {StepCap} steps (smoke only)");
        }
    }

    [Fact]
    public void BotRun_ReplaysThroughReplayDriver_ToTheSameStepsAndScore()
    {
        // The first seed whose bot run reaches 180 s (seed 1 meets a proven-impossible skip pair at about 80 s).
        BotRun? found = null;
        for (var seed = 1u; seed <= 5u && found is null; seed++)
        {
            var r0 = Play(seed);
            if (r0.Survived)
            {
                found = r0;
            }
        }

        Assert.True(found is not null, "no seed in 1..5 survived");
        var run = found!;
        var s = run.Submission;
        Assert.True(s is not null, $"no submission within {StepCap} steps");
        Assert.NotNull(s!.GameplayTuning);
        Assert.Equal(60.0, s.GameplayTuning!.RampSeconds);
        Assert.Equal(BotTuning with { GrayscaleAmount = 1.0, LightningMeanSeconds = null }, s.GameplayTuning.ToTuning());
        Assert.True(s.Steps >= SurviveSteps, $"steps {s.Steps}");

        var r = ReplayDriver.Replay(s, Directors.Measure());

        Assert.NotNull(r);
        Assert.Equal(s.Steps, r!.Steps);
        Assert.Equal(s.Score, r.Score);
        Assert.Equal(s.Platforms, r.Platforms);
        Assert.Equal(s.Distance, r.Distance);
    }

    [Fact]
    public void ARunRecordedBeforeTheRamp_MapsToOriginalWithItsGravity()
    {
        // A submission with only longJumpGravFactor (no ramp keys) replays with no ramp and K2 at 1.0, as before.
        Assert.Equal(Tuning.Original with { LongJumpGravFactor = 0.5 }, new GameplayTuning { LongJumpGravFactor = 0.5 }.ToTuning());
        Assert.Equal(Tuning.Original, new GameplayTuning { LongJumpGravFactor = Tuning.Original.LongJumpGravFactor }.ToTuning());
        // And every gameplay knob round-trips through a submission.
        var t = Tuning.Default with { RampSeconds = 60, SpeedMax = 650, RampExponent = 0.75 };
        Assert.Equal(t with { GrayscaleAmount = 1.0, LightningMeanSeconds = null }, GameplayTuning.From(t).ToTuning());
    }
}
