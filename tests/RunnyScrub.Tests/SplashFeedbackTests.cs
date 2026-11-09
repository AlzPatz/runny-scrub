using System.Numerics;
using StbImageSharp;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Tools;
using Rgba = (double R, double G, double B, double A);

namespace RunnyScrub.Tests;

/// <summary>
/// The splash's frame feedback replayed on one background texel: the real Click To Play → Splash timeline (seed 12345,
/// press tick 2, release tick 3, as <see cref="ClickToPlaySplashTests"/>) gives each step's <see cref="RenderState"/>
/// and draw list; <see cref="FeedbackClock"/> turns renders into <see cref="PassPlanner"/> plans; the plans run through
/// the CPU twins <see cref="PpMath"/> and <see cref="CombineMath"/>. The presented background at ticks 17 and 74 is
/// compared with the reference frames 02 and 05 (asset a-f1b0c32f32aa0209, repo copies under reference/p0/frames).
/// Tick 74 (alpha ≈ 1) is compared as the port computes it; tick 17 (alpha ≈ 0.2) with the original's SRC_ALPHA blend
/// modelled on the same plans, because the port's decided AlphaModel.Correct differs there by E1.
/// </summary>
/// <remarks>
/// The reference advances the feedback once per rAF and steps one rAF per 1/60 s (harness.js); yak2d draws on its own
/// loop. Before <see cref="FeedbackClock"/>, RunnyApp advanced the feedback once per rendered frame, so the trail built
/// up by draw count (<see cref="SlowPresents_OneAdvancePerRender_MissesTheTick74Reference"/> is that behaviour).
/// </remarks>
public class SplashFeedbackTests
{
    private const int ReleaseTick = 3;
    private const int LastTick = 74;

    // The block measured in splash1.png and in the reference frames: clear of the logo, the major grid lines and the
    // shockwave ring's reach at tick 74, so the gradient there is 0.5 grey and the displacement 0.
    private const int BlockX0 = 40;
    private const int BlockY0 = 40;
    private const int BlockSize = 16;

    // The ticket's tolerance per channel against the reference frames.
    private const double RefTolerance = 0.05;

    private static readonly FrameInput NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    // graphics.js:130: gameRT (OFF1) cleared black, a = 1; the alt pair starts black too.
    private static readonly Rgba Black = (0.0, 0.0, 0.0, 1.0);

    private sealed record Step(RenderState Fx, bool SplashDrawn);

    private static readonly Lazy<Dictionary<int, Step>> Steps = new(RunSteps);

    /// <summary>The real screens, one step per frame, snapshotting the state and the ppsplash draw after every tick.</summary>
    private static Dictionary<int, Step> RunSteps()
    {
        Effects fx = new();
        GameCamera cam = new();
        var scenes = new SceneManager(RunnyGame.Create(fx, cam, new Mulberry32(12345), Directors.Measure()));
        scenes.Start();
        var steps = new Dictionary<int, Step>();
        GameLoop? loop = null;
        var script = new[]
        {
            new InputScriptEvent(ReleaseTick - 1, InputScriptKind.Press, Vector2.Zero),
            new InputScriptEvent(ReleaseTick, InputScriptKind.Release, Vector2.Zero),
        };
        loop = new GameLoop(
            scenes, new SoundManager(new FakeSoundBackend()), cam, new StepInput([], script),
            tick => steps[tick] = new Step(
                fx.State,
                loop!.Requests.Requests.Any(r => r is SpriteRequest { Tex: "ppsplash", Gui: false })));
        loop.Effects = fx.Update;

        while (loop.Tick < LastTick)
        {
            Assert.Equal(1, loop.Frame(1f / 60f, NoInput));
        }

        return steps;
    }

    /// <summary>Per-channel median of the 16×16 block, RGBA 0..1, of a decoded image (row-major RGBA, top row first).</summary>
    private static Rgba BlockMedian(ImageResult image)
    {
        var median = new double[4];
        for (var c = 0; c < 4; c++)
        {
            var values = new List<double>(BlockSize * BlockSize);
            for (var y = BlockY0; y < BlockY0 + BlockSize; y++)
            {
                for (var x = BlockX0; x < BlockX0 + BlockSize; x++)
                {
                    values.Add(image.Data[(((y * image.Width) + x) * 4) + c] / 255.0);
                }
            }

            // 256 values: the mean of the two middle ones.
            values.Sort();
            median[c] = (values[(values.Count / 2) - 1] + values[values.Count / 2]) / 2.0;
        }

        return (median[0], median[1], median[2], median[3]);
    }

    private static ImageResult Decode(string path)
    {
        Assert.True(File.Exists(path), $"missing {path}");
        return ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
    }

    /// <summary>The splash picture's background texel (game.js:26, ppsplash), measured.</summary>
    private static Rgba SplashTexel()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "textures", "system", "splash1.png");
        return BlockMedian(Decode(path));
    }

    /// <summary>
    /// A reference frame's background as the page showed it: the canvas over the black page (pagestyle.css:1), i.e. rgb
    /// × alpha (a no-op where the png is opaque).
    /// </summary>
    private static (double R, double G, double B) ReferenceBackground(string file)
    {
        var m = BlockMedian(Decode(Path.Combine(RepoRoot.Find(), "reference", "p0", "frames", file)));
        return (m.R * m.A, m.G * m.A, m.B * m.A);
    }

    private static Rgba Saturate(Rgba c) =>
        (Math.Clamp(c.R, 0.0, 1.0), Math.Clamp(c.G, 0.0, 1.0), Math.Clamp(c.B, 0.0, 1.0), Math.Clamp(c.A, 0.0, 1.0));

    private static Rgba[,] Uniform4x4(Rgba c)
    {
        var image = new Rgba[4, 4];
        for (var x = 0; x < 4; x++)
        {
            for (var y = 0; y < 4; y++)
            {
                image[x, y] = c;
            }
        }

        return image;
    }

    /// <summary>
    /// The original's alpha arithmetic (E1, <see cref="AlphaModel.JsSourceAlpha"/>), modelled here in the test only:
    /// every pass draws into a target cleared to black a = 1 (graphics.js:1467-1468, 1654-1655, 1786-1787, 1829-1830)
    /// with blendFunc(SRC_ALPHA, ONE_MINUS_SRC_ALPHA) on all four channels (graphics.js:362-365), so the stored texel is
    /// (rgb·a, a·a + (1 − a)) of the clamped shader output. The canvas is premultipliedAlpha:true (graphics.js:339) over
    /// the black page (pagestyle.css:1), so the page shows the back buffer's rgb as stored.
    /// </summary>
    private static Rgba SourceAlphaOverBlack(Rgba shaderOut)
    {
        var s = Saturate(shaderOut);
        return Saturate((s.R * s.A, s.G * s.A, s.B * s.A, (s.A * s.A) + (1.0 - s.A)));
    }

    /// <summary>The background texel of every target, through the passes of one plan.</summary>
    /// <param name="splash">The measured splash1.png texel (straight alpha, as decoded).</param>
    /// <param name="jsAlpha">
    /// false: the port (<see cref="AlphaModel.Correct"/>, the twins as they are). true: the same plans with the
    /// original's blend after every pass (<see cref="SourceAlphaOverBlack"/>), the reference's arithmetic.
    /// </param>
    private sealed class TexelPipeline(Rgba splash, bool jsAlpha)
    {
        private Rgba Store(Rgba shaderOut) => jsAlpha ? SourceAlphaOverBlack(shaderOut) : shaderOut;

        // UNPACK_PREMULTIPLY_ALPHA (graphics.js:359): the sprite's colour is premultiplied before the blend.
        private Rgba SplashOverBlack =>
            jsAlpha ? SourceAlphaOverBlack((splash.R * splash.A, splash.G * splash.A, splash.B * splash.A, splash.A)) : splash;

        private readonly Dictionary<PassTarget, Rgba> _t = new()
        {
            [PassTarget.GameRT] = Black,
            [PassTarget.PpRT] = Black,
            [PassTarget.Alt0] = Black,
            [PassTarget.Alt1] = Black,
            [PassTarget.OutRT] = Black,
        };

        public Rgba Presented => _t[PassTarget.OutRT];

        public void Execute(PassPlan plan, Step step)
        {
            foreach (var pass in plan.Passes)
            {
                switch (pass)
                {
                    case RenderPass.ClearGradient:
                        // Only the gradient buffer; 0.5 grey at the block, so no displacement there.
                        break;
                    case RenderPass.World:
                        _t[PassTarget.GameRT] = step.SplashDrawn ? SplashOverBlack : Black;
                        break;
                    case RenderPass.PostProcess:
                        // The UNORM ppRT clamps on write.
                        _t[PassTarget.PpRT] = Store(Saturate(PpMath.Shade(_t[PassTarget.GameRT], step.Fx)));
                        break;
                    case RenderPass.Combine combine:
                        _t[combine.Write] = Store(CombineMath.Step(
                            Uniform4x4(_t[PassTarget.PpRT]), Uniform4x4(_t[combine.Read]), step.Fx.CombineBlur,
                            step.Fx.Crt.BlurIsTint)[1, 1]);
                        break;
                    case RenderPass.Gui:
                        // The splash draws no GUI; Click To Play's text is not over the block.
                        break;
                    case RenderPass.Copy copy:
                        _t[copy.Target] = Store(_t[copy.Source]);
                        break;
                    case RenderPass.ShockwaveOnly sw:
                        // Displacement 0 at the block: the source texel itself.
                        _t[sw.Target] = Store(_t[sw.Source]);
                        break;
                    default:
                        throw new InvalidOperationException($"{pass} is not on the splash path");
                }
            }
        }
    }

    /// <summary>A render schedule: the ticks at which a render happens, in order (a tick listed twice renders twice).</summary>
    private static List<int> OneRenderPerTick() => Enumerable.Range(1, LastTick).ToList();

    /// <summary>
    /// Three renders per tick (k = 1, 0, 0) through the fade-in, then over the constant stretch (base colour 1 from tick
    /// 64) renders only at 68, 72 and 74 (k = 4, 4, 2), each with a zero-step re-render after it.
    /// </summary>
    private static List<int> IrregularRenders()
    {
        var ticks = new List<int> { 1, 2, 3 };
        for (var t = 4; t <= 64; t++)
        {
            ticks.AddRange(new[] { t, t, t });
        }

        foreach (var t in new[] { 68, 72, 74 })
        {
            ticks.AddRange(new[] { t, t });
        }

        return ticks;
    }

    /// <summary>Slow presents (the reported symptom): ticks 1..3, then one render every 10 ticks, 4, 14, ..., 64, 74.</summary>
    private static List<int> SlowRenders()
    {
        var ticks = new List<int> { 1, 2, 3 };
        for (var t = 4; t <= LastTick; t += 10)
        {
            ticks.Add(t);
        }

        return ticks;
    }

    /// <summary>
    /// Runs <paramref name="renders"/> with the app's clock (<see cref="FeedbackClock"/>), or with the pre-fix one
    /// advance per render (<paramref name="perRender"/>), and returns the presented background after the last render of
    /// each rendered tick. <paramref name="jsAlpha"/> runs the same plans with the original's blend (E1 modelled).
    /// </summary>
    private static Dictionary<int, Rgba> Simulate(List<int> renders, bool perRender = false, bool jsAlpha = false)
    {
        var steps = Steps.Value;
        var pipeline = new TexelPipeline(SplashTexel(), jsAlpha);
        var clock = new FeedbackClock();
        var ping = 0;
        var presented = new Dictionary<int, Rgba>();
        foreach (var tick in renders)
        {
            var step = steps[tick];
            if (perRender)
            {
                // The pre-fix RunnyApp.Rendering: plan, execute, flip on every rendered frame.
                var plan = PassPlanner.Plan(step.Fx, ping);
                pipeline.Execute(plan, step);
                ping = plan.NextPing;
            }
            else
            {
                foreach (var plan in clock.PlansForRender(step.Fx, tick))
                {
                    pipeline.Execute(plan, step);
                }
            }

            presented[tick] = pipeline.Presented;
        }

        return presented;
    }

    private static bool Within(Rgba port, (double R, double G, double B) reference, double tolerance) =>
        Math.Abs(port.R - reference.R) <= tolerance
        && Math.Abs(port.G - reference.G) <= tolerance
        && Math.Abs(port.B - reference.B) <= tolerance;

    private static void AssertWithin(Rgba port, (double R, double G, double B) reference, string what) =>
        Assert.True(
            Within(port, reference, RefTolerance),
            $"{what}: port ({port.R:F4}, {port.G:F4}, {port.B:F4}) vs reference ({reference.R:F4}, {reference.G:F4}, "
            + $"{reference.B:F4}), tolerance {RefTolerance}");

    [Fact]
    public void Timeline_SplashDrawnFromTick4_ConstantStateFromTick64()
    {
        var steps = Steps.Value;
        Assert.False(steps[ReleaseTick].SplashDrawn);
        Assert.All(Enumerable.Range(4, LastTick - 3), t => Assert.True(steps[t].SplashDrawn, $"tick {t}"));
        Assert.All(Enumerable.Range(1, LastTick), t => Assert.False(steps[t].Fx.CrtOn));

        // IrregularRenders' 4-step gaps are exact only if every advance in them sees the same state.
        var at64 = steps[64].Fx;
        Assert.Equal(new[] { 1.0, 1.0, 1.0, 1.0 }, at64.BaseColour);
        for (var t = 65; t <= LastTick; t++)
        {
            var s = steps[t].Fx;
            Assert.Equal(at64.BaseColour, s.BaseColour);
            Assert.Equal(at64.CombineBlur, s.CombineBlur);
            Assert.Equal(at64.CombineOn, s.CombineOn);
            Assert.Equal(at64.Blend, s.Blend);
            Assert.Equal(at64.Current.Effects, s.Current.Effects);
            Assert.Equal(at64.Current.MixColour, s.Current.MixColour);
            Assert.Equal(PassPlanner.WavesLive(at64), PassPlanner.WavesLive(s));
        }

        Assert.Equal(0.7, at64.CombineBlur, 12);
    }

    [Fact]
    public void SplashPicture_BackgroundBlockIsWhite()
    {
        var splash = SplashTexel();
        Assert.True(splash.R >= 0.98 && splash.G >= 0.98 && splash.B >= 0.98, $"splash block {splash}");
    }

    [Fact]
    public void PresentedBackground_MatchesReferenceFrames_OnTheReferenceAndAnIrregularSchedule()
    {
        var ref02 = ReferenceBackground("02_splash_t0.25.png");
        var ref05 = ReferenceBackground("05_splash_t1.20.png");
        var s1 = Simulate(OneRenderPerTick());
        var s2 = Simulate(IrregularRenders());
        var js1 = Simulate(OneRenderPerTick(), jsAlpha: true);
        var js2 = Simulate(IrregularRenders(), jsAlpha: true);

        // Tick 74: base colour 1, every alpha ≈ 1, so the alpha model doesn't matter and the port itself must match.
        AssertWithin(s1[74], ref05, "tick 74, one render per tick");
        AssertWithin(s2[74], ref05, "tick 74, irregular renders");

        // Tick 17: base colour 0.217 on all four channels, so alpha ≈ 0.2 and E1 decides the colour. The reference
        // measures ≈ (0.025, 0.025, 0.021): the original's SRC_ALPHA blend multiplies rgb by that alpha again on every
        // pass. The port (AlphaModel.Correct, decided) presents ≈ (0.19, 0.16, 0.14) there, which is E1 and not this
        // ticket's drift. So at tick 17 the same plans, schedules and twins are checked with the original's blend put
        // back (SourceAlphaOverBlack): the pass graph and the step clock reproduce the reference once E1 is removed.
        AssertWithin(js1[17], ref02, "tick 17, original's alpha blend (E1 modelled), one render per tick");
        AssertWithin(js2[17], ref02, "tick 17, original's alpha blend (E1 modelled), irregular renders");

        // The clock makes the result independent of the draw schedule, in both alpha models.
        foreach (var tick in new[] { 17, 74 })
        {
            foreach (var (a, b) in new[] { (s1[tick], s2[tick]), (js1[tick], js2[tick]) })
            {
                Assert.Equal(a.R, b.R, 1e-9);
                Assert.Equal(a.G, b.G, 1e-9);
                Assert.Equal(a.B, b.B, 1e-9);
            }
        }
    }

    [Fact]
    public void SlowPresents_FeedbackClockReachesTheTick74Reference()
    {
        // Six renders after the release instead of 71: the clock still runs one advance per step (capped at 10 per
        // render, all at the constant base colour from tick 64 on), so the warm trail is there at tick 74.
        AssertWithin(Simulate(SlowRenders())[74], ReferenceBackground("05_splash_t1.20.png"), "tick 74, slow renders");
    }

    [Fact]
    public void SlowPresents_OneAdvancePerRender_MissesTheTick74Reference()
    {
        // The pre-fix clock on the same slow schedule: the trail has advanced once per draw, not once per step, so the
        // background at tick 74 is still far from the reference's warm peach. This is the drift the GPU check saw.
        var prefix = Simulate(SlowRenders(), perRender: true)[74];
        var reference = ReferenceBackground("05_splash_t1.20.png");
        Assert.False(
            Within(prefix, reference, RefTolerance),
            $"one advance per render: ({prefix.R:F4}, {prefix.G:F4}, {prefix.B:F4}) unexpectedly within {RefTolerance} "
            + $"of ({reference.R:F4}, {reference.G:F4}, {reference.B:F4})");

        // And the draw clock makes the result depend on the schedule: one advance per render on the irregular schedule
        // differs from the reference schedule at tick 17.
        var s1 = Simulate(OneRenderPerTick())[17];
        var drawClock = Simulate(IrregularRenders(), perRender: true)[17];
        Assert.True(Math.Abs(drawClock.R - s1.R) > 1e-3, $"draw clock {drawClock.R} vs step clock {s1.R}");
    }
}
