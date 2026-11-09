using System.Numerics;
using System.Text.Json;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="Effects"/> against the reference capture (asset a-f1b0c32f32aa0209, repo copy
/// <c>reference/p0/manifest.json</c>): a <see cref="GameLoop"/> with <c>loop.Effects = effects.Update</c> drives a
/// test scene that replays the click-to-play release, the splash (<c>splashscreen.js:20-54</c>) and the hand-over to
/// the main screen; the effect state is read at the shots' frames (manifest frame N = port tick N). No RNG involved.
/// </summary>
public class EffectsReferenceTests
{
    // game.js:8-9
    private const double SplashTime = 3.0;
    private const double SplashFadePercent = 0.333;

    private static readonly FrameInput NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    /// <summary>
    /// Click to play → splash → main, for the effects only. At <c>releaseTick</c> the click-to-play release starts the
    /// splash (<c>game.js:63-65</c> → <c>splashscreen.js:17</c>, SplashScreen_Start); the splash's first Update is the
    /// next step. Each splash step is <c>splashscreen.js:20-54</c> transcribed, then <c>timeCount += seconds</c>
    /// (<c>:72</c>); at <c>timeCount &gt;= 3.0</c> the main screen's initialise triggers MainScreen_Start in that step.
    /// </summary>
    private sealed class SplashDriverScene(Effects fx, int releaseTick) : IScene
    {
        private int _tick;
        private bool _inSplash;
        private bool _shockwaveTriggered;
        private double _timeCount;

        public int? SplashEndTick { get; private set; }

        public string Name => "SplashDriver";

        public void Enter() { }

        public void Update(StepContext ctx)
        {
            _tick++;
            if (_tick == releaseTick)
            {
                // splashscreen.js:9-18 (initialise)
                _timeCount = 0.0;
                _shockwaveTriggered = false;
                _inSplash = true;
                EffectsController.Trigger(fx, EffectsPreset.SplashScreenStart);
                return;
            }

            if (!_inSplash)
            {
                return;
            }

            double alpha;
            if (_timeCount >= SplashTime)
            {
                // splashscreen.js:21-26: the main screen is created and initialised in this step
                // (mainscreen initialise → MainScreen_Start).
                _timeCount = SplashTime;
                EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
                alpha = 0.0;
                SplashEndTick = _tick;
                _inSplash = false;
            }
            else
            {
                var percent = _timeCount / SplashTime;
                if (!_shockwaveTriggered && percent >= 0.3)
                {
                    _shockwaveTriggered = true;
                    // splashscreen.js:33-38: centre of the 800x600 canvas, 25 → 1600 px over half the splash time.
                    fx.TriggerShockWave(true, 0.5 * 800.0, 0.5 * 600.0, 25.0, 1600.0, 0.5 * SplashTime, 1.0);
                }

                if (percent <= SplashFadePercent)
                {
                    alpha = percent / SplashFadePercent;
                }
                else if (percent >= (1.0 - SplashFadePercent))
                {
                    alpha = 1.0 - ((percent - (1.0 - SplashFadePercent)) / SplashFadePercent);
                }
                else
                {
                    alpha = 1.0;
                }
            }

            // splashscreen.js:54, 72
            fx.SetBasePostProcessColour(alpha, alpha, alpha, alpha);
            _timeCount += FixedStepClock.StepSeconds;
        }

        public void Draw(SceneDrawContext ctx) { }

        public void Exit() { }
    }

    private sealed record Shot(int Frame, double? TransitionPct, double Blur, double[] BasePP, int ShockwavesLive);

    private static JsonElement Manifest()
    {
        var path = Path.Combine(RepoRoot.Find(), "reference", "p0", "manifest.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.Clone();
    }

    private static Shot ReadShot(JsonElement manifest, string file)
    {
        foreach (var shot in manifest.GetProperty("shots").EnumerateArray())
        {
            if (shot.GetProperty("file").GetString() != file)
            {
                continue;
            }

            var state = shot.GetProperty("state");
            var fx = state.GetProperty("fx");
            var pct = fx.GetProperty("transitionPct");
            return new Shot(
                state.GetProperty("frame").GetInt32(),
                pct.ValueKind == JsonValueKind.Null ? null : pct.GetDouble(),
                fx.GetProperty("blur").GetDouble(),
                fx.GetProperty("basePPColour").EnumerateArray().Select(e => e.GetDouble()).ToArray(),
                fx.GetProperty("shockwavesLive").GetInt32());
        }

        throw new InvalidOperationException($"{file} not in manifest.json");
    }

    /// <summary>The click-to-play release tick: the inputLog's first mouseup frame + 1 (frameNote).</summary>
    private static int ReleaseTick(JsonElement manifest)
    {
        var mouseUp = manifest.GetProperty("inputLog").EnumerateArray()
            .First(e => e.GetProperty("type").GetString() == "mouseup");
        return mouseUp.GetProperty("frame").GetInt32() + 1;
    }

    /// <summary>Runs the driver to the last of <paramref name="ticks"/> and returns the effect state after each one.</summary>
    private static (Dictionary<int, RenderState> States, SplashDriverScene Scene) Drive(
        int releaseTick, IReadOnlyCollection<int> ticks)
    {
        var fx = new Effects();
        var scene = new SplashDriverScene(fx, releaseTick);
        var scenes = new SceneManager([scene]);
        scenes.Start();
        var states = new Dictionary<int, RenderState>();
        var loop = new GameLoop(
            scenes, new SoundManager(new FakeSoundBackend()), new GameCamera(), new StepInput([]),
            tick =>
            {
                if (ticks.Contains(tick))
                {
                    states[tick] = fx.State;
                }
            });
        loop.Effects = fx.Update;

        var lastTick = ticks.Max();
        while (loop.Tick < lastTick)
        {
            Assert.Equal(1, loop.Frame(1f / 60f, NoInput));
        }

        Assert.Equal(ticks.Count, states.Count);
        return (states, scene);
    }

    [Fact]
    public void Manifest_Shots09to11_Transition()
    {
        var manifest = Manifest();
        var releaseTick = ReleaseTick(manifest);
        Assert.Equal(3, releaseTick);

        var s09 = ReadShot(manifest, "09_main_t0.10_bg_grayborder_in.png");
        var s10 = ReadShot(manifest, "10_main_t0.75_bg_grayborder_in.png");
        var s11 = ReadShot(manifest, "11_main_t1.50_bg_grayborder_in.png");
        Assert.Equal((190, 0.078), (s09.Frame, s09.TransitionPct!.Value));
        Assert.Equal((229, 0.511), (s10.Frame, s10.TransitionPct!.Value));
        Assert.Equal(274, s11.Frame);
        Assert.Null(s11.TransitionPct);

        var (states, scene) = Drive(releaseTick, [s09.Frame, s10.Frame, s11.Frame]);

        // The splash end is found by the accumulation itself, before shot 09.
        Assert.NotNull(scene.SplashEndTick);
        Assert.True(scene.SplashEndTick < s09.Frame, $"splash ended at tick {scene.SplashEndTick}");

        foreach (var shot in new[] { s09, s10 })
        {
            var state = states[shot.Frame];
            Assert.True(state.Transitioning, $"tick {shot.Frame} not transitioning");
            Assert.NotNull(state.TransitionPct);
            Assert.True(
                Math.Abs(state.TransitionPct!.Value - shot.TransitionPct!.Value) <= 0.002,
                $"tick {shot.Frame}: pct {state.TransitionPct} vs {shot.TransitionPct}");
            // The manifest's blur is effectState_Init.blur (capture.js:58).
            Assert.Equal(0.9, shot.Blur);
            Assert.Equal(shot.Blur, state.Current.Blur);
        }

        var done = states[s11.Frame];
        Assert.False(done.Transitioning);
        Assert.Null(done.TransitionPct);
        Assert.Equal(0.5, s11.Blur);
        Assert.Equal(s11.Blur, done.Current.Blur);
        Assert.Equal(new[] { 0.0, 1.0, 0.0, 0.0 }, done.Current.Effects);
        Assert.True(done.CrtOn);
    }

    [Fact]
    public void Manifest_Shots02to08_SplashBaseColour()
    {
        var manifest = Manifest();
        var releaseTick = ReleaseTick(manifest);

        var shots = new[]
        {
            (Shot: ReadShot(manifest, "02_splash_t0.25.png"), Tick: 17, Base: 0.217, Live: 0),
            (Shot: ReadShot(manifest, "03_splash_t0.50.png"), Tick: 32, Base: 0.467, Live: 0),
            (Shot: ReadShot(manifest, "04_splash_t0.95.png"), Tick: 59, Base: 0.918, Live: 1),
            (Shot: ReadShot(manifest, "08_splash_t2.70.png"), Tick: 164, Base: 0.334, Live: 0),
        };

        // The manifest holds the values the ticket names.
        foreach (var (shot, tick, basePP, live) in shots)
        {
            Assert.Equal(tick, shot.Frame);
            Assert.All(shot.BasePP, v => Assert.Equal(basePP, v));
            Assert.Equal(live, shot.ShockwavesLive);
        }

        var (states, _) = Drive(releaseTick, shots.Select(s => s.Shot.Frame).ToArray());

        foreach (var (shot, _, _, _) in shots)
        {
            var state = states[shot.Frame];
            Assert.Equal(4, state.BaseColour.Length);
            for (var i = 0; i < 4; i++)
            {
                Assert.True(
                    Math.Abs(state.BaseColour[i] - shot.BasePP[i]) <= 0.002,
                    $"tick {shot.Frame}: base[{i}] {state.BaseColour[i]} vs {shot.BasePP[i]}");
            }

            Assert.Equal(shot.ShockwavesLive, state.Waves.Count);
            Assert.Equal(0.7, state.Current.Blur);
            Assert.False(state.CrtOn);
            Assert.True(state.ShockwaveOn);
        }
    }
}
