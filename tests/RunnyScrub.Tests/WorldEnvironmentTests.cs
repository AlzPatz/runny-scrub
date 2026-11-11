using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="WorldEnvironment"/> (<c>environment.js</c>) and <see cref="AdditionalScenary"/>
/// (<c>additionalscenary.js</c>) in isolation, and their wiring into <see cref="MainScene"/>.
/// </summary>
public class WorldEnvironmentTests
{
    private sealed record World(Director Director, PlatformBuilder Platforms, Effects Fx, WorldEnvironment Environment);

    /// <summary>
    /// The camera at (0,0) with the main screen's 0.7 zoom, the platform builder's first platform (slot 0 = [0, 256],
    /// top 0) and shockwaves on.
    /// </summary>
    private static World MakeWorld(IRandomSource rng, Tuning? tuning = null)
    {
        var director = Directors.Create();
        director.CameraFocusX = 0.0;
        director.CameraFocusY = 0.0;
        director.UpdateCameraBounds(new GameCamera { Zoom = 0.7f });
        var main = new MainWorld { DifficultyCurrentScalar = 0.3, CharacterSpeedTarget = MainWorld.CharacterSpeedBase };
        var platforms = new PlatformBuilder(main, director);
        platforms.Initialise();
        var fx = new Effects();
        fx.SetShockWaveActive(true);
        var environment = new WorldEnvironment(director, platforms, fx) { Rng = rng, Tuning = tuning ?? Tuning.Original };
        return new World(director, platforms, fx, environment);
    }

    [Fact]
    public void Lightning_DefaultsToTheOriginalRoll()
    {
        var environment = new WorldEnvironment(Directors.Create(), new PlatformBuilder(new MainWorld(), Directors.Create()), new Effects());
        Assert.Same(Tuning.Original, environment.Tuning);
        Assert.Null(environment.Tuning.LightningMeanSeconds);
    }

    /// <summary>
    /// Lightning by time (Default, mean 6.4 s): the idle gap, from one bolt's end to the next start (the steps entered
    /// idle, up to and including the triggering step), is memoryless with mean 6.4 s. Each seed runs the real
    /// UpdateStorm for 1,000,000 steps with rain off; eight seeds are pooled (about 18,000 gaps) so the ticket's
    /// tolerances sit at about 4 standard errors of the mean and 5 of the share, not at one seed's luck (one seed alone
    /// gives about 2,300 gaps, where ±3 % on the mean is only about 1.4 standard errors).
    /// </summary>
    [Fact]
    public void Lightning_MeanSeconds6Point4_IdleGapsAreMemorylessWithThatMean()
    {
        var gaps = new List<double>();
        foreach (var seed in new uint[] { 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var env = MakeWorld(new Mulberry32(seed), Tuning.Default).Environment;
            env.IsRaining = false;
            Assert.Equal(6.4, env.Tuning.LightningMeanSeconds);

            var idle = 0;
            var sawBoltEnd = false;
            for (var step = 0; step < 1_000_000; step++)
            {
                var wasIdle = !env.LightningActive;
                env.Update();
                if (!wasIdle)
                {
                    if (!env.LightningActive)
                    {
                        // A bolt ended this step: the next gap starts with the next step.
                        sawBoltEnd = true;
                        idle = 0;
                    }

                    continue;
                }

                idle++;
                if (env.LightningActive)
                {
                    // Bolt started; the leading gap (before any bolt ended) is dropped.
                    if (sawBoltEnd)
                    {
                        gaps.Add(idle * (double)FixedStepClock.StepSeconds);
                    }

                    idle = 0;
                }
            }
        }

        Assert.True(gaps.Count > 15_000, $"only {gaps.Count} gaps");
        var mean = gaps.Average();
        var sd = Math.Sqrt(gaps.Sum(g => (g - mean) * (g - mean)) / (gaps.Count - 1));
        var under1 = gaps.Count(g => g < 1.0) / (double)gaps.Count;

        // Ticket tolerances: mean 6.4 s ± 3 %, share under 1 s 1 - e^(-1/6.4) = 14.5 % ± 1.5 %, sd within 10 % of the
        // mean (memoryless).
        Assert.InRange(mean, 6.4 * 0.97, 6.4 * 1.03);
        Assert.InRange(under1, 0.145 - 0.015, 0.145 + 0.015);
        Assert.InRange(sd, mean * 0.9, mean * 1.1);
    }

    /// <summary>
    /// Lightning with LightningMeanSeconds null (Original): exactly one draw per idle step that starts no bolt, and a
    /// bolt starts exactly when RndLightning is below today's expression, over 100,000 steps; a second Original-roll
    /// instance on the same seed draws the same count and triggers on the same steps.
    /// </summary>
    [Fact]
    public void Lightning_NullMean_IsTodaysRoll_OneDrawPerIdleStep()
    {
        static (List<int> Triggers, int Calls) Run(Tuning tuning)
        {
            var rng = new CountingRandom(new Mulberry32(424242));
            var env = MakeWorld(rng, tuning).Environment;
            env.IsRaining = false;
            var triggers = new List<int>();
            for (var step = 0; step < 100_000; step++)
            {
                var wasIdle = !env.LightningActive;
                var before = rng.Calls;
                env.Update();
                if (!wasIdle)
                {
                    continue;
                }

                // A copy of today's expression (environment.js:158-159).
                var expected = env.RndLightning < (WorldEnvironment.StormIntensity * WorldEnvironment.LightningProb);
                Assert.Equal(expected, env.LightningActive);
                if (env.LightningActive)
                {
                    triggers.Add(step);
                }
                else
                {
                    Assert.Equal(before + 1, rng.Calls);
                }
            }

            return (triggers, rng.Calls);
        }

        var original = Run(Tuning.Original);
        var nullMean = Run(Tuning.Default with { LightningMeanSeconds = null, GrayscaleAmount = 1.0 });

        // About 2 % of idle steps start a bolt.
        Assert.True(original.Triggers.Count > 100, $"only {original.Triggers.Count} bolts");
        Assert.Equal(original.Triggers, nullMean.Triggers);
        Assert.Equal(original.Calls, nullMean.Calls);
    }

    /// <summary>
    /// Q29: a bolt whose segment fractions hold equal neighbours still gets built. The JS's <c>sortFracs</c> swapped
    /// equal values on <c>&gt;=</c> forever (the live game froze on such a bolt); the port swaps on <c>&gt;</c>.
    /// The script: lightning roll 0 (a bolt starts), bolt time, bolt type, start x 0.5, end x cos(π/2) ≈ 0 off the
    /// start, end y cos(π/2) ≈ 0 off the floor, segment count floor(0.99·20) = 19; then the first four fractions
    /// 0.3, 0.3 (equal) and 0, 0 (both replaced by 0.5, equal). Every later draw comes from a seeded stream. The
    /// generation runs on a worker so the old hang fails the test instead of stalling the suite.
    /// </summary>
    [Fact]
    public async Task Lightning_EqualAdjacentFractions_BoltStillGetsBuilt()
    {
        var rng = new PrefixedRandom([0.0, 0.5, 0.5, 0.5, 0.25, 0.25, 0.99, 0.3, 0.3, 0.0, 0.0], new Mulberry32(777));
        var environment = MakeWorld(rng).Environment;
        environment.IsRaining = false;

        var update = Task.Run(environment.Update, TestContext.Current.CancellationToken);
        var finished = await Task.WhenAny(update, Task.Delay(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
        Assert.True(finished == update, "the bolt generation never returned (sortFracs hang)");
        await update;

        Assert.Equal(0, rng.Remaining);
        Assert.True(environment.LightningActive);
        Assert.True(environment.Fcount >= 1);
        Assert.True(environment.Pcount > 0);
    }

    /// <summary>A fixed prefix of values, then a seeded stream.</summary>
    private sealed class PrefixedRandom(IEnumerable<double> prefix, Mulberry32 rest) : IRandomSource
    {
        private readonly Queue<double> _prefix = new(prefix);

        public int Remaining => _prefix.Count;

        public uint State
        {
            get => rest.State;
            set => rest.State = value;
        }

        public double NextDouble() => _prefix.Count > 0 ? _prefix.Dequeue() : rest.NextDouble();
    }

    [Fact]
    public void Draw_Records60Raindrops_AsConvertToWorldRequests()
    {
        // environment.js:682-686: x = r·c_width, y = r·c_height, length = 100 + r·100, then
        // requestDraw(false, true, "raindrop", x, y, 1, length, -40, depth_rain, 1,1,1,1, 0,0,1,1).
        var values = new List<double> { 0.5, 0.25, 0.5 };
        values.AddRange(Enumerable.Repeat(0.1, 177));
        var rng = new ScriptedRandomSource(values);
        var environment = new WorldEnvironment(Directors.Create(), new PlatformBuilder(new MainWorld(), Directors.Create()), new Effects())
        {
            Rng = rng,
        };

        var list = new StepDrawList();
        environment.Draw(list);

        Assert.Equal(0, rng.Remaining);
        Assert.Equal(60, list.Requests.Count);
        var drops = list.Requests.Select(r => Assert.IsType<SpriteRequest>(r)).ToArray();
        Assert.All(drops, d =>
        {
            Assert.False(d.Gui);
            Assert.True(d.FromScreen);
            Assert.Equal("raindrop", d.Tex);
            Assert.Equal(1f, d.W);
            Assert.Equal(-40f, d.RotDeg);
            Assert.Equal(0.4f, d.Depth);
            Assert.Equal(new[] { 1f, 1f, 1f, 1f }, new[] { d.R, d.G, d.B, d.A });
            Assert.Equal(new[] { 0f, 0f, 1f, 1f }, new[] { d.U0, d.V0, d.U1, d.V1 });
        });

        Assert.Equal(400f, drops[0].X);
        Assert.Equal(150f, drops[0].Y);
        Assert.Equal(150f, drops[0].H);
    }

    // Draws for one Update with an empty storm: spawn roll 0.5 (<= 0.9, :548), platform r 0.0 (plat 1 = slot 0,
    // :565), type r 0.0 (top splash, :587), x 0.5 (:608), then the lightning roll 0.9 (>= 0.02, no bolt, :158).
    private static readonly double[] OneTopSplash = [0.5, 0.0, 0.0, 0.5, 0.9];

    [Fact]
    public void Splash_WithoutDropletWarp_AddsNoShockwave()
    {
        var rng = new ScriptedRandomSource(OneTopSplash);
        var world = MakeWorld(rng);
        Assert.False(world.Environment.DropletsGenerateWarp);

        world.Environment.Update();

        Assert.Equal(0, rng.Remaining);
        Assert.Equal(1, world.Environment.NumActiveSplashes);
        Assert.Equal(1, (int)world.Environment.SplashActive[0]);
        Assert.Equal(0, (int)world.Environment.SplashType[0]);
        // :597-609: min = platform_left 0 (inside the camera's left), x = 0 + 0.5·(256 − 0), y = top 0 + half side 5.
        Assert.Equal(128f, world.Environment.SplashX[0]);
        Assert.Equal(5f, world.Environment.SplashY[0]);
        Assert.False(world.Environment.LightningActive);
        Assert.Equal(0, world.Fx.NumActiveShockWaves);
        world.Fx.Update();
        Assert.Empty(world.Fx.State.Waves);
    }

    [Fact]
    public void Splash_WithDropletWarp_AddsOne20To60WaveOver0_4s()
    {
        var rng = new ScriptedRandomSource(OneTopSplash);
        var world = MakeWorld(rng);
        world.Environment.DropletsGenerateWarp = true;

        world.Environment.Update();

        Assert.Equal(0, rng.Remaining);
        Assert.Equal(1, world.Fx.NumActiveShockWaves);

        world.Fx.Update();
        var wave = Assert.Single(world.Fx.State.Waves);
        Assert.Equal(128f, wave.X);
        Assert.Equal(5f, wave.Y);
        Assert.False(wave.IsScreenSpace);

        // effects.js:449-461 after one step, with Effects.UpdateShockWave's float slots: rain_sw_size_min 20 →
        // rain_sw_size_max 60 over rain_sw_time 0.4 s, intensity 1 → 0 (environment.js:26-28, :627).
        var count = (float)(0f + FixedStepClock.StepSeconds);
        Assert.Equal((float)(20f + ((count / (double)0.4f) * (60f - (double)20f))), wave.Size);
        Assert.Equal((float)((1.0 - (count / (double)0.4f)) * 1.0f), wave.Intensity);
    }

    [Fact]
    public void Lightning_TriggersFlickerAtIntensity15_DrawsTheBoltInItsDepthBand_ThenEnds()
    {
        var world = MakeWorld(new Mulberry32(12345));
        var environment = world.Environment;
        var fx = world.Fx;

        var steps = 0;
        // Step as the game does (environment update, then the effects hook) until the step that triggers a bolt,
        // stopping before that step's effects update.
        while (true)
        {
            Assert.True(++steps <= 3000, "no lightning in 3000 steps");
            environment.Update();
            if (environment.LightningActive)
            {
                break;
            }

            fx.Update();
        }

        // environment.js:165: triggerOverExposureFlicker(0.75·boltTime, 4, 15).
        Assert.True(fx.IsOverExposureFlickering);
        fx.Update();
        // effects.js:477-490 at count 0: 15 · ½(sin 0 + 1) · (1 − 0) · base 1 = 7.5 (trace f190 shows basePP 7.5).
        Assert.Equal(new[] { 7.5, 7.5, 7.5, 7.5 }, fx.BasePPColour);

        var list = new StepDrawList();
        environment.Draw(list);
        var bolt = list.Requests.OfType<SpriteRequest>()
            .Where(r => r.Tex is "lightning_seg" or "lightning_point").ToArray();
        Assert.Contains(bolt, r => r.Tex == "lightning_seg");
        Assert.Contains(bolt, r => r.Tex == "lightning_point");
        Assert.Equal(environment.NumSegmentsToDraw + environment.Pcount, bolt.Length);
        Assert.All(bolt, r =>
        {
            Assert.False(r.Gui);
            Assert.InRange(r.Depth, (float)MainWorld.DepthLightningCloseMin, (float)MainWorld.DepthLightningCloseMax);
        });

        // :169-172 the bolt ends on the step its count passes its time (clamp, then off).
        while (environment.LightningActive)
        {
            Assert.True(++steps <= 6000, "the bolt never ended");
            environment.Update();
            fx.Update();
        }

        // Clamped to boltTime, then :183 still adds the step.
        Assert.Equal(environment.BoltTime + FixedStepClock.StepSeconds, environment.BoltCount);
        var after = new StepDrawList();
        environment.Draw(after);
        Assert.DoesNotContain(
            after.Requests.OfType<SpriteRequest>(), r => r.Tex is "lightning_seg" or "lightning_point");
    }

    [Fact]
    public void AdditionalScenary_WithUndefinedBounds_StillDraws4_AndDrawsNothing()
    {
        // additionalscenary.js:58 and :96 compare numbers with strings (always false): no early return, so the main
        // screen's first update (tick 185, bounds undefined) spawns a spotlight from 4 draws (:101, :118, :129, :138).
        var director = Directors.Create();
        var scenary = new ScenaryBuilder(director);
        var rng = new ScriptedRandomSource(new[] { 0.5, 0.5, 0.5, 0.5 });
        var additional = new AdditionalScenary(scenary, director) { Rng = rng };

        additional.Update();

        Assert.Equal(0, rng.Remaining);
        Assert.Equal(1, additional.NumSpotLightActive);
        Assert.Equal(1, (int)additional.SlActive[0]);
        Assert.True(float.IsNaN(additional.SlX[0]));

        var list = new StepDrawList();
        additional.Draw(list);
        Assert.Empty(list.Requests);
    }

    [Fact]
    public void AdditionalScenary_WithBounds_PlacesASkySpotlight()
    {
        var director = Directors.Create();
        director.UpdateCameraBounds(new GameCamera { Zoom = 0.7f });
        var scenary = new ScenaryBuilder(director);
        scenary.Update();
        Assert.False(double.IsNaN(scenary.BgFarStartX));

        // 0.0 < 1.0 spawns (:101); 0.9 > 0.5 is type 0, sky (:118); x = bgFar_start_x + 1.5·width (:129);
        // speed = 1 + 0.5·3 (:138).
        var rng = new ScriptedRandomSource(new[] { 0.0, 0.9, 0.5, 0.5 });
        var additional = new AdditionalScenary(scenary, director) { Rng = rng };

        additional.Update();

        Assert.Equal(0, rng.Remaining);
        Assert.Equal(0, (int)additional.SlType[0]);
        Assert.Equal(
            (float)(scenary.BgFarStartX + (1.5 * (director.CameraWorldRight - director.CameraWorldLeft))),
            additional.SlX[0]);
        Assert.Equal(2.5f, additional.SlSpeed[0]);
    }

    [Fact]
    public void MainScene_Enter_LeavesWarpOff_AndAnUpdateDraws60Raindrops()
    {
        var random = new Mulberry32(12345);
        var scene = new MainScene(new Effects(), new GameCamera(), random, Directors.Measure());
        scene.Enter();
        Assert.False(scene.Environment.DropletsGenerateWarp);

        var list = new StepDrawList();
        var input = new StepInputState(false, false, false, false, false, false, Vector2.Zero);
        scene.Update(new StepContext(input, list, new SceneManager([scene])));

        Assert.Equal(
            60,
            list.Requests.OfType<SpriteRequest>().Count(r => r is { Tex: "raindrop", FromScreen: true }));
        // The first update spawned the spotlight (mainscreen.js:177, Q15: never drawn).
        Assert.Equal(1, scene.Additional.NumSpotLightActive);
        Assert.DoesNotContain(list.Requests.OfType<SpriteRequest>(), r => r.Tex == "searchlight");

        // Trace f185 (the main screen's first update): additionalscenary 4 + platformbuilder 3 + environment 185 = 192
        // draws, leaving the global stream at state 3768297465.
        Assert.Equal(3768297465u, random.State);
    }
}
