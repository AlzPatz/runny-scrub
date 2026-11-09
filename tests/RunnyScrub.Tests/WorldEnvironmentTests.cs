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
    private static World MakeWorld(IRandomSource rng)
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
        var environment = new WorldEnvironment(director, platforms, fx) { Rng = rng };
        return new World(director, platforms, fx, environment);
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
