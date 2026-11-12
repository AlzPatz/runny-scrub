using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>
/// The variable time step (normal play: one step per displayed frame with that frame's dt, capped at 1/30): the time
/// source, fixed runs unchanged byte for byte, the sites scaled by real time, the submission's mark, its consistency
/// check and the replay's refusal.
/// </summary>
public class VariableStepTests
{
    private static readonly StepInputState NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    // Effects.State as text: every field (the CRT tuples are fields) and NaN allowed.
    private static readonly JsonSerializerOptions StateJson = new()
    {
        IncludeFields = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    [Fact]
    public void StepTime_FixedIsExactlyTheOldStep()
    {
        Assert.True(StepTime.Fixed.IsFixed);
        Assert.Equal(
            BitConverter.DoubleToInt64Bits((double)FixedStepClock.StepSeconds),
            BitConverter.DoubleToInt64Bits(StepTime.Fixed.Seconds));
        Assert.Equal(FixedStepClock.StepSeconds, (float)StepTime.Fixed.Seconds);

        Assert.Throws<InvalidOperationException>(() => StepTime.Fixed.Set(1f / 144f));
        Assert.Equal((double)FixedStepClock.StepSeconds, StepTime.Fixed.Seconds);
    }

    [Fact]
    public void StepTime_VariableCapsAtOneThirtieth()
    {
        Assert.Equal(1.0 / 30.0, StepTime.MaxSeconds);
        var time = StepTime.Variable();
        Assert.False(time.IsFixed);
        Assert.NotSame(time, StepTime.Variable());

        Assert.True(time.Set(1f / 144f));
        Assert.Equal((double)(1f / 144f), time.Seconds);
        Assert.True(time.Set(0.05f));
        Assert.Equal(1.0 / 30.0, time.Seconds);

        // A non-finite or non-positive dt is refused and leaves the time as it was.
        foreach (var bad in new[] { 0f, -0.01f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.False(time.Set(bad));
            Assert.Equal(1.0 / 30.0, time.Seconds);
        }
    }

    [Fact]
    public void FixedRun_IsByteIdentical()
    {
        // One built as today (no StepTime anywhere), one given StepTime.Fixed explicitly everywhere; the Default
        // tuning, so the ramp (RampTime's fixed branch) runs too.
        var today = new HeadlessGame(Tuning.Default, 4242u) { RunEffects = true };
        var given = new HeadlessGame(Tuning.Default, 4242u, StepTime.Fixed) { RunEffects = true };
        var startedAt = new DateTimeOffset(2026, 11, 12, 0, 0, 0, TimeSpan.Zero);
        today.Logic.Clock = () => startedAt;
        given.Logic.Clock = () => startedAt;

        // Up to 3000 steps, stopping once the submitted message starts going out: the headless game (as ReplayDriver
        // builds it) never initialises the menu, so it has no Director.TitleText, which the end-stats screen after that
        // message needs. By then the run has died, been submitted and had its reply shown.
        for (var i = 0; i < 3000 && today.Logic.State != "game_end_remove_submitted_msg"; i++)
        {
            // Scripted: held for 9 steps out of every 53.
            var held = i % 53 < 9;
            today.Step(held);
            given.Step(held);

            Assert.Equal(today.Draw.Requests, given.Draw.Requests);
            Assert.Equal(CharacterState(today.Character), CharacterState(given.Character));
            Assert.Equal(today.Camera.Position, given.Camera.Position);
            Assert.Equal(today.Camera.Zoom, given.Camera.Zoom);
            Assert.Equal(
                (today.Director.CameraFocusX, today.Director.CameraFocusY, today.Director.StageTimer),
                (given.Director.CameraFocusX, given.Director.CameraFocusY, given.Director.StageTimer));
            Assert.Equal(
                JsonSerializer.Serialize(today.Fx.State, StateJson),
                JsonSerializer.Serialize(given.Fx.State, StateJson));
            Assert.Equal(today.Logic.State, given.Logic.State);
        }

        // The run died and was submitted within the 3000 steps; the submissions are the same bytes.
        Assert.NotNull(today.Logic.LastSubmission);
        Assert.Null(today.Logic.LastSubmission!.TimeStep);
        Assert.Equal(
            JsonSerializer.Serialize(today.Logic.LastSubmission, ScoreJson.Options),
            JsonSerializer.Serialize(given.Logic.LastSubmission, ScoreJson.Options));
    }

    private static object CharacterState(Character c) => (
        c.PositionX, c.PositionY, c.SpeedX, c.SpeedY, c.State, c.StateJump, c.AnimationFrame,
        c.AnimationFrametimecount, c.PlatformCurrent, c.PlatformNext, c.IsDead, c.JumpHeldInAir, c.Seconds,
        c.PlatformsLanded);

    [Theory]
    [InlineData(1f / 144f)]
    [InlineData(1f / 30f)]
    public void Intro_LastsFiveSecondsAtAnyRate(float dt)
    {
        var time = StepTime.Variable();
        var game = new HeadlessGame(Tuning.Original, 12345u, time);
        var introFrames = 0;
        for (var i = 0; i < 10_000 && game.Logic.State != "game"; i++)
        {
            var before = game.Logic.State;
            Assert.True(game.Step(false, dt));
            if (before == "game_intro")
            {
                introFrames++;
            }
        }

        Assert.Equal("game", game.Logic.State);
        var expected = MainWorld.GIntroTime / time.Seconds;
        Assert.InRange(introFrames, expected - 1.0, expected + 1.0);
    }

    [Fact]
    public void RampTime_IsSummedSeconds()
    {
        var time = StepTime.Variable();
        var game = new HeadlessGame(Tuning.Default, 4242u, time);
        var ramp = new DifficultyRamp(Tuning.Default);
        var sum = 0.0;
        var gameFrames = 0;
        for (var i = 0; gameFrames < 2000; i++)
        {
            Assert.True(i < 100_000, "the game never started");
            var dt = i % 2 == 0 ? 1f / 144f : 1f / 100f;
            var before = game.Logic.State;
            Assert.True(game.Step(false, dt));
            if (before == "game_intro" && game.Logic.State == "game")
            {
                // The hand-off step is game step 1.
                sum = time.Seconds;
                gameFrames = 1;
            }
            else if (before == "game")
            {
                sum += time.Seconds;
                gameFrames++;
            }
            else if (gameFrames > 0)
            {
                // The runner died (no input): the game state is over.
                break;
            }

            if (gameFrames > 0)
            {
                Assert.Equal(gameFrames, game.Logic.GameSteps);
                Assert.True(Math.Abs(game.Logic.GameSeconds - sum) <= 1e-9, $"{game.Logic.GameSeconds} vs {sum}");
            }

            if (game.Logic.State == "game")
            {
                Assert.Equal(ramp.Speed(game.Logic.GameSeconds), game.World.CharacterSpeedTarget);
            }
        }

        Assert.True(gameFrames >= 30, $"only {gameFrames} game frames");
    }

    [Theory]
    [InlineData(1f / 144f, 144)]
    [InlineData(1f / 30f, 30)]
    public void MenuScroll_IsTwoThousandPxPerSecond(float dt, int frames)
    {
        var time = StepTime.Variable();
        var director = new Director(new Effects(), new Mulberry32(1), Directors.Measure(), time);
        var world = new MainWorld { CharacterSpeedTarget = MainWorld.CharacterSpeedBase, DifficultyCurrentScalar = 0.3 };
        var platforms = new PlatformBuilder(world, director) { Rng = new Mulberry32(2) };
        platforms.Initialise();

        var x0 = director.CameraFocusX;
        for (var i = 0; i < frames; i++)
        {
            Assert.True(time.Set(dt));
            director.ApplyStandardMenuBackgroundScroll(platforms);
        }

        Assert.InRange(director.CameraFocusX - x0, 1999.0, 2001.0);
    }

    /// <summary>A runner on one long platform (slot 0, top 0, x −100 000..100 000), standing on it at x 0.</summary>
    private static Character OnLongPlatform()
    {
        var world = new MainWorld { CharacterSpeedTarget = MainWorld.CharacterSpeedBase, Tuning = Tuning.Original };
        var platforms = new PlatformBuilder(world, Directors.Create());
        for (var i = 0; i < MainWorld.PlatformMaxNumber; i++)
        {
            platforms.PlatformActive[i] = -1;
        }

        platforms.PlatformActive[0] = 1;
        platforms.PlatformLeft[0] = -100000f;
        platforms.PlatformRight[0] = 100000f;
        platforms.PlatformTop[0] = 0f;
        var c = new Character(world, platforms);
        c.Initialise(0.0, 0.5 * MainWorld.CharacterHeight, 0);
        c.Active = true;
        return c;
    }

    // A runner at the constant speed target, one second of frames of dt (Seconds set from a variable time).
    private static double DistanceInOneSecond(float dt, int frames)
    {
        var time = StepTime.Variable();
        Assert.True(time.Set(dt));
        var c = OnLongPlatform();
        c.Seconds = time.Seconds;
        c.State = "running";
        c.SpeedX = MainWorld.CharacterSpeedBase;
        var x0 = c.PositionX;
        for (var i = 0; i < frames; i++)
        {
            c.Update(false);
        }

        Assert.Equal("running", c.State);
        return c.PositionX - x0;
    }

    // A held jump from top speed at frames of dt: the apex above the start.
    private static double HeldApex(float dt)
    {
        var time = StepTime.Variable();
        Assert.True(time.Set(dt));
        var c = OnLongPlatform();
        c.Seconds = time.Seconds;
        c.State = "running";
        c.SpeedX = MainWorld.CharacterSpeedBase;
        var y0 = c.PositionY;
        var apex = 0.0;
        c.Update(true);
        Assert.Equal("jumping", c.State);
        for (var step = 0; c.State == "jumping"; step++)
        {
            Assert.True(step < 10_000);
            c.Update(true);
            apex = Math.Max(apex, c.PositionY - y0);
        }

        return apex;
    }

    [Fact]
    public void Runner_DistancePerSecond_MatchesAcrossRates()
    {
        var at60 = DistanceInOneSecond(1f / 60f, 60);
        var at144 = DistanceInOneSecond(1f / 144f, 144);
        Assert.True(Math.Abs(at60 - at144) <= 1.0, $"1/60: {at60} px, 1/144: {at144} px");
        Assert.True(Math.Abs(at60 - MainWorld.CharacterSpeedBase) <= 1.0, $"{at60}");

        // The ticket's bound: the Euler arc's apex differs by about v0·Δdt/2 between the rates (≈2 px here).
        var apex60 = HeldApex(1f / 60f);
        var apex144 = HeldApex(1f / 144f);
        Assert.True(Math.Abs(apex60 - apex144) <= 3.0, $"apex 1/60: {apex60} px, 1/144: {apex144} px");
    }

    private static WorldEnvironment MakeEnvironment(Tuning tuning, StepTime time)
    {
        var director = Directors.Create();
        var platforms = new PlatformBuilder(new MainWorld(), director) { Rng = new Mulberry32(3) };
        return new WorldEnvironment(director, platforms, new Effects()) { Rng = new Mulberry32(4), Tuning = tuning, Time = time };
    }

    [Fact]
    public void Chances_ScaleWithDt()
    {
        const double p = WorldEnvironment.SplashProbability;
        const double lightning = WorldEnvironment.StormIntensity * WorldEnvironment.LightningProb;
        var mean = Tuning.Default.LightningMeanSeconds!.Value;

        // Fixed: exactly today's per-step values.
        Assert.Equal(p, MakeEnvironment(Tuning.Original, StepTime.Fixed).SplashChance);
        Assert.Equal(lightning, MakeEnvironment(Tuning.Original, StepTime.Fixed).LightningChance);
        var fixedDefault = MakeEnvironment(Tuning.Default, StepTime.Fixed).LightningChance;
        Assert.Equal(1.0 - Math.Exp(-(double)FixedStepClock.StepSeconds / mean), fixedDefault);

        // Variable at 1/144.
        var time = StepTime.Variable();
        Assert.True(time.Set(1f / 144f));
        var s = time.Seconds;
        var original = MakeEnvironment(Tuning.Original, time);
        var tuned = MakeEnvironment(Tuning.Default, time);
        Assert.Equal(1.0 - Math.Pow(1.0 - p, s * 60.0), original.SplashChance);
        Assert.Equal(1.0 - Math.Pow(1.0 - lightning, s * 60.0), original.LightningChance);
        Assert.Equal(1.0 - Math.Exp(-s / mean), tuned.LightningChance);
        // Against the exact 60/144 exponent: s is the float 1/144 widened, so these differ by ~1e-9 at most.
        Assert.True(Math.Abs(original.SplashChance - (1.0 - Math.Pow(1.0 - p, 60.0 / 144.0))) <= 1e-6);
        Assert.True(Math.Abs(original.LightningChance - (1.0 - Math.Pow(1.0 - lightning, 60.0 / 144.0))) <= 1e-6);
        Assert.True(Math.Abs(tuned.LightningChance - (1.0 - Math.Exp(-(1.0 / 144.0) / mean))) <= 1e-6);
        // At 1/144 the per-step chance is smaller than the per-1/60 one.
        Assert.True(original.SplashChance < p);

        // At dt = 1/60 each matches the fixed per-step value. The power forms are taken at the exact 1/60 (with the
        // float 1/60 the exponent is 1 + 5e-8, which moves the chance by ~1e-8); the Default form at the float 1/60,
        // which is the step it was precomputed with.
        Assert.True(Math.Abs(WorldEnvironment.ChancePerSeconds(p, 1.0 / 60.0) - p) <= 1e-12);
        Assert.True(Math.Abs(WorldEnvironment.ChancePerSeconds(lightning, 1.0 / 60.0) - lightning) <= 1e-12);
        Assert.True(time.Set(1f / 60f));
        Assert.True(Math.Abs(tuned.LightningChance - fixedDefault) <= 1e-12);
    }

    /// <summary>A scene that does nothing (the splash's next screen, never reached here).</summary>
    private sealed class IdleScene : IScene
    {
        public string Name => "Idle";

        public void Enter() { }

        public void Update(StepContext ctx) { }

        public void Draw(SceneDrawContext ctx) { }

        public void Exit() { }
    }

    [Fact]
    public void Timers_AdvanceBySummedDt()
    {
        const float dt = 1f / 144f;

        // Director.StageTimer, through the intro of a variable-step game.
        var time = StepTime.Variable();
        var game = new HeadlessGame(Tuning.Original, 12345u, time);
        Assert.True(game.Step(false, dt));
        Assert.Equal("game_intro", game.Logic.State);
        var stage0 = game.Director.StageTimer;
        var sum = 0.0;
        for (var i = 0; i < 200; i++)
        {
            Assert.True(game.Step(false, i % 2 == 0 ? dt : 1f / 100f));
            sum += time.Seconds;
        }

        Assert.Equal("game_intro", game.Logic.State);
        Assert.True(Math.Abs(game.Director.StageTimer - stage0 - sum) <= 1e-6);

        // The splash's time count.
        var splashTime = StepTime.Variable();
        var fx = new Effects { Time = splashTime };
        var splash = new SplashScene(fx, new GameCamera(), new IdleScene(), splashTime);
        var scenes = new SceneManager([splash, new IdleScene()]);
        scenes.Start();
        Assert.Equal(0.0, splash.TimeCount);
        sum = 0.0;
        var draw = new StepDrawList();
        for (var i = 0; i < 200; i++)
        {
            Assert.True(splashTime.Set(dt));
            draw.Clear();
            splash.Update(new StepContext(NoInput, draw, scenes));
            sum += splashTime.Seconds;
        }

        Assert.True(Math.Abs(splash.TimeCount - sum) <= 1e-6);

        // An effects transition of duration D: its time count is the summed dt, and it ends after D s ± one frame.
        const double duration = 0.5;
        var fxTime = StepTime.Variable();
        var effects = new Effects { Time = fxTime };
        effects.SetAndTriggerEffectsTarget(true, duration, [0.0, 1.0, 0.0, 0.0], [1.0, 1.0, 1.0, 1.0], 100, 75, 0.6, false);
        sum = 0.0;
        var frames = 0;
        while (effects.IsEffectTransitioning)
        {
            Assert.True(frames++ < 10_000);
            Assert.True(fxTime.Set(dt));
            effects.Update();
            sum += fxTime.Seconds;
            if (effects.State.Transitioning)
            {
                Assert.True(Math.Abs((effects.State.TransitionPct!.Value * duration) - sum) <= 1e-6);
            }
        }

        Assert.True(sum >= duration - 1e-9 && sum < duration + fxTime.Seconds + 1e-9, $"ended after {sum} s");
    }

    [Fact]
    public void VariableRun_SubmissionIsMarkedAndConsistent()
    {
        var time = StepTime.Variable();
        var game = new HeadlessGame(Tuning.Default, 4242u, time);
        for (var i = 0; game.Logic.LastSubmission is null; i++)
        {
            Assert.True(i < 100_000, "the runner never died");
            game.Step(false, i % 3 == 0 ? 1f / 144f : 1f / 90f);
        }

        var s = game.Logic.LastSubmission!;
        Assert.Equal("variable", s.TimeStep);
        Assert.Equal(game.Logic.GameSteps, s.Steps);
        Assert.Equal(game.Logic.GameSeconds, s.Seconds);
        Assert.NotEqual(ScoreFormula.SecondsFromSteps(s.Steps), s.Seconds);
        Assert.True(SubmissionCheck.IsConsistent(s));
    }

    [Fact]
    public void SubmissionCheck_FixedAndVariable()
    {
        // The trace run's fixed-step submission.
        var traced = GameRunTraceTests.RecordedSubmission;
        Assert.Null(traced.TimeStep);
        Assert.True(SubmissionCheck.IsConsistent(traced));

        var variable = Variable(steps: 600, seconds: 4.2);
        Assert.True(SubmissionCheck.IsConsistent(variable));

        // Wrong score.
        var wrongScore = Variable(steps: 600, seconds: 4.2);
        wrongScore.Score++;
        Assert.False(SubmissionCheck.IsConsistent(wrongScore));

        // Seconds over Steps × 1/30.
        Assert.False(SubmissionCheck.IsConsistent(Variable(steps: 100, seconds: (100 / 30.0) + 0.001)));
        Assert.True(SubmissionCheck.IsConsistent(Variable(steps: 100, seconds: 100 / 30.0)));
        // No steps, or no time.
        Assert.False(SubmissionCheck.IsConsistent(Variable(steps: 0, seconds: 0.01)));
        Assert.False(SubmissionCheck.IsConsistent(Variable(steps: 10, seconds: 0.0)));

        // An unknown TimeStep.
        var unknown = Variable(steps: 600, seconds: 4.2);
        unknown.TimeStep = "fixed";
        Assert.False(SubmissionCheck.IsConsistent(unknown));

        // A fixed submission whose seconds aren't its steps × 1/60.
        var fixedWrong = Variable(steps: 600, seconds: 4.2);
        fixedWrong.TimeStep = null;
        Assert.False(SubmissionCheck.IsConsistent(fixedWrong));
    }

    private static ScoreSubmission Variable(int steps, double seconds) => new()
    {
        Name = "RUNNER",
        Distance = 2000.0,
        Seconds = seconds,
        Platforms = 3,
        Score = ScoreFormula.Compute(2000.0, seconds, 3),
        Steps = steps,
        TimeStep = "variable",
    };

    [Fact]
    public void SubmissionCheck_Json_TimeStepIsLastAndOnlyWhenVariable()
    {
        var fixedJson = JsonSerializer.Serialize(GameRunTraceTests.RecordedSubmission, ScoreJson.Options);
        Assert.DoesNotContain("timeStep", fixedJson, StringComparison.Ordinal);

        var variableJson = JsonSerializer.Serialize(Variable(steps: 600, seconds: 4.2), ScoreJson.Options);
        Assert.EndsWith("\"timeStep\":\"variable\"}", variableJson, StringComparison.Ordinal);
        using var doc = JsonDocument.Parse(variableJson);
        var last = doc.RootElement.EnumerateObject().Last();
        Assert.Equal("timeStep", last.Name);
        Assert.Equal("variable", last.Value.GetString());
    }

    [Fact]
    public void ReplayDriver_RefusesVariableRuns()
    {
        var s = GameRunTraceTests.RecordedSubmission;
        var marked = new ScoreSubmission
        {
            Name = s.Name,
            Distance = s.Distance,
            Seconds = s.Seconds,
            Platforms = s.Platforms,
            Score = s.Score,
            RunSeed = s.RunSeed,
            StartedAtUtc = s.StartedAtUtc,
            Steps = s.Steps,
            PlatformSnapshot = s.PlatformSnapshot?.DeepClone(),
            InputLog = new InputLog { Data = s.InputLog.Data },
            TimeStep = "variable",
        };

        Assert.Null(ReplayDriver.Replay(marked, Directors.Measure()));

        // The same run unmarked still replays (ReplayDriverTests checks it in full).
        var r = ReplayDriver.Replay(s, Directors.Measure());
        Assert.NotNull(r);
        Assert.Equal(s.Steps, r!.Steps);
        Assert.Equal(s.Score, r.Score);
    }
}
