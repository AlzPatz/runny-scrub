using System.Numerics;
using System.Text.Json;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>
/// The ported Click To Play, Splash and stub Main screens (<see cref="RunnyGame.Create"/>) driven through a
/// <see cref="GameLoop"/> with the effects hook, against the reference capture (asset a-f1b0c32f32aa0209, repo copy
/// <c>reference/p0/manifest.json</c>; manifest frame N = port tick N). The scripted click is a press at tick 2 and a
/// release at tick 3 (the inputLog's mousedown/mouseup frames 1 and 2, + 1).
/// </summary>
public class ClickToPlaySplashTests
{
    private const int ReleaseTick = 3;

    private static readonly FrameInput NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    private sealed record Snapshot(
        RenderState Fx, string Scene, float CameraZoom, float ListCameraZoom, Vector2 ListCameraPosition,
        SceneRequest[] Requests);

    private sealed record Shot(int Frame, double[] BasePP, int ShockwavesLive);

    /// <summary>Runs <paramref name="lastTick"/> steps, one per frame, and snapshots the state after every tick.</summary>
    private static Dictionary<int, Snapshot> Run(int lastTick)
    {
        Effects fx = new();
        GameCamera cam = new();
        // RUNNY_SEED=12345: the global stream the reference capture seeded.
        var scenes = new SceneManager(RunnyGame.Create(fx, cam, new Mulberry32(12345)));
        scenes.Start();
        var snapshots = new Dictionary<int, Snapshot>();
        GameLoop? loop = null;
        var script = new[]
        {
            new InputScriptEvent(ReleaseTick - 1, InputScriptKind.Press, Vector2.Zero),
            new InputScriptEvent(ReleaseTick, InputScriptKind.Release, Vector2.Zero),
        };
        loop = new GameLoop(
            scenes, new SoundManager(new FakeSoundBackend()), cam, new StepInput([], script),
            tick => snapshots[tick] = new Snapshot(
                fx.State, scenes.Current.Name, cam.Zoom, loop!.Requests.CameraZoom, loop.Requests.CameraPosition,
                loop.Requests.Requests.ToArray()));
        loop.Effects = fx.Update;

        while (loop.Tick < lastTick)
        {
            Assert.Equal(1, loop.Frame(1f / 60f, NoInput));
        }

        return snapshots;
    }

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
            return new Shot(
                state.GetProperty("frame").GetInt32(),
                fx.GetProperty("basePPColour").EnumerateArray().Select(e => e.GetDouble()).ToArray(),
                fx.GetProperty("shockwavesLive").GetInt32());
        }

        throw new InvalidOperationException($"{file} not in manifest.json");
    }

    /// <summary>
    /// The tick on which the splash first sees an accumulated time meeting <paramref name="reached"/>: the splash's first
    /// Update is the step after the release, and before the check on its (k+1)-th Update it has added StepSeconds k times.
    /// </summary>
    private static int SplashTick(Func<double, bool> reached)
    {
        double t = 0.0;
        var k = 0;
        while (!reached(t))
        {
            t += FixedStepClock.StepSeconds;
            k++;
        }

        return ReleaseTick + 1 + k;
    }

    [Fact]
    public void Manifest_ReleaseIsTick3()
    {
        var mouseUp = Manifest().GetProperty("inputLog").EnumerateArray()
            .First(e => e.GetProperty("type").GetString() == "mouseup");
        Assert.Equal(ReleaseTick, mouseUp.GetProperty("frame").GetInt32() + 1);
    }

    [Fact]
    public void DrawList_Step1_OneClickToPlayString_ReleaseStepStillHasIt_Step4IsSplashSprite()
    {
        var s = Run(4);
        var clickToPlay = new TextRequest(
            true, "Click To Play", "minstrel_96", 96f, 400f, 232f, 0.1f, Justify.Centre, 0f, 0.8f, 0.95f, 1f);

        Assert.Equal(clickToPlay, Assert.Single(s[1].Requests));
        Assert.Equal(clickToPlay, Assert.Single(s[2].Requests));
        Assert.Equal(clickToPlay, Assert.Single(s[ReleaseTick].Requests));
        Assert.Equal(
            new SpriteRequest(false, "ppsplash", 0f, 0f, 800f, 600f, 0f, 0.5f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f),
            Assert.Single(s[4].Requests));
    }

    [Fact]
    public void Timeline_SplashOnRelease_ShockwaveAt58_MainAt184()
    {
        var shockwaveTick = SplashTick(t => t / RunnyGame.SplashTime >= 0.3);
        var mainTick = SplashTick(t => t >= RunnyGame.SplashTime);
        // trace.jsonl: f=58 is the first swLive:1, f=184 the first screen:main.
        Assert.Equal(58, shockwaveTick);
        Assert.Equal(184, mainTick);

        var s = Run(mainTick);

        Assert.Equal("ClickToPlay", s[1].Scene);
        Assert.Equal("ClickToPlay", s[2].Scene);
        Assert.Equal("Splash", s[ReleaseTick].Scene);

        // trace f=3: SplashScreen_Start has run before that step's effects update.
        var atRelease = s[ReleaseTick].Fx;
        Assert.Equal(0.7, atRelease.Current.Blur);
        Assert.True(atRelease.ShockwaveOn);
        Assert.False(atRelease.CrtOn);
        Assert.Equal(1f, s[ReleaseTick].CameraZoom);

        Assert.Empty(s[shockwaveTick - 1].Fx.Waves);
        Assert.True(Assert.Single(s[shockwaveTick].Fx.Waves).IsScreenSpace);

        Assert.Equal("Splash", s[mainTick - 1].Scene);
        Assert.Equal("Main", s[mainTick].Scene);
        var atMain = s[mainTick];
        Assert.Equal(0.7f, atMain.CameraZoom);
        // The main screen's zoom is in the change step's list too (setCameraZoom(0.7) before the render).
        Assert.Equal(0.7f, atMain.ListCameraZoom);
        Assert.True(atMain.Fx.Transitioning);
        Assert.NotNull(atMain.Fx.TransitionPct);
        // trace f=184 trans 0.011: one step of the 1.5 s transition (0.0111); 0.002 is the manifest's 3-decimal rounding
        // plus margin.
        Assert.True(
            Math.Abs(atMain.Fx.TransitionPct!.Value - 0.011) <= 0.002, $"pct {atMain.Fx.TransitionPct}");
        Assert.Equal(new[] { 0.0, 0.0, 0.0, 0.0 }, atMain.Fx.BaseColour);
        // The change step's list is the splash's last draw: Main is entered after that step's Update, and its first
        // Update (the first to record anything) is tick 185.
        Assert.IsType<SpriteRequest>(Assert.Single(atMain.Requests));
    }

    [Fact]
    public void Main_Tick185_FirstUpdate_CameraScrolled33_BaseColourWhite_WorldDraws()
    {
        var s = Run(186);

        // trace f=185: screen main, cam [33,0], basePP [1,1,1,1].
        var first = s[185];
        Assert.Equal("Main", first.Scene);
        Assert.Equal(new Vector2(33f, 0f), first.ListCameraPosition);
        Assert.Equal(0.7f, first.ListCameraZoom);
        Assert.Equal(new[] { 1.0, 1.0, 1.0, 1.0 }, first.Fx.BaseColour);

        var sprites185 = first.Requests.OfType<SpriteRequest>().ToArray();
        Assert.All(sprites185, r => Assert.False(r.Gui));
        // platformBuilder.draw (mainscreen.js:185) runs after updateCameraBounds (:179): slot 0 ([0,256], top 0,
        // visualtype 0) is in view. (The later slots' values differ from the trace here: until T11 the environment
        // and additional-scenery draws are stubs, so this stream is not sliced as in the capture.)
        Assert.Contains(
            sprites185,
            r => r.Tex == "platform_1" && r.X == 128f && r.Y == -2500f && r.W == 256f && r.H == 5000f
                 && r.Depth == 0.6f);
        // On the main screen's first update the scenery update (:176) runs before the first updateCameraBounds
        // (:179), so it reads the director's still-undefined bounds (director.js:10-13): every start x is NaN and no
        // scenery tile is drawn in that update, as in the JS.
        Assert.DoesNotContain(sprites185, r => r.Tex == "spritesheet_1");

        // trace f=186: cam [66,0]; the scenery now has bounds and draws.
        var second = s[186];
        Assert.Equal(new Vector2(66f, 0f), second.ListCameraPosition);
        var sprites186 = second.Requests.OfType<SpriteRequest>().ToArray();
        Assert.Contains(sprites186, r => r.Tex == "spritesheet_1");
        Assert.Contains(sprites186, r => r.Tex.StartsWith("platform_", StringComparison.Ordinal));
    }

    [Fact]
    public void Manifest_Shots02to08_SplashBaseColourAndWaves()
    {
        var manifest = Manifest();
        var shots = new[]
        {
            (Shot: ReadShot(manifest, "02_splash_t0.25.png"), Tick: 17, Base: 0.217, Live: 0),
            (Shot: ReadShot(manifest, "03_splash_t0.50.png"), Tick: 32, Base: 0.467, Live: 0),
            (Shot: ReadShot(manifest, "04_splash_t0.95.png"), Tick: 59, Base: 0.918, Live: 1),
            (Shot: ReadShot(manifest, "08_splash_t2.70.png"), Tick: 164, Base: 0.334, Live: 0),
        };

        foreach (var (shot, tick, basePP, live) in shots)
        {
            Assert.Equal(tick, shot.Frame);
            Assert.All(shot.BasePP, v => Assert.Equal(basePP, v));
            Assert.Equal(live, shot.ShockwavesLive);
        }

        var s = Run(shots.Max(x => x.Shot.Frame));

        foreach (var (shot, _, _, _) in shots)
        {
            var fx = s[shot.Frame].Fx;
            Assert.Equal("Splash", s[shot.Frame].Scene);
            Assert.Equal(4, fx.BaseColour.Length);
            for (var i = 0; i < 4; i++)
            {
                // 0.002: the ticket's tolerance; the manifest rounds to 3 decimals (port 0.2169/0.4671/0.9176/0.3337).
                Assert.True(
                    Math.Abs(fx.BaseColour[i] - shot.BasePP[i]) <= 0.002,
                    $"tick {shot.Frame}: base[{i}] {fx.BaseColour[i]} vs {shot.BasePP[i]}");
            }

            Assert.Equal(shot.ShockwavesLive, fx.Waves.Count);
            if (shot.ShockwavesLive == 1)
            {
                Assert.True(fx.Waves[0].IsScreenSpace);
            }
        }
    }
}
