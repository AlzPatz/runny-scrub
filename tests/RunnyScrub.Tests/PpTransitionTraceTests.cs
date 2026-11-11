using System.Numerics;
using System.Text.Json;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>
/// The pp shader's uniform block (<see cref="PpUniforms.From"/>) on the real screens (<see cref="RunnyGame.Create"/>,
/// seed 12345) at the two shots of the main screen's colour-effect transition (bg_grayborder_in), against the
/// reference capture (asset a-f1b0c32f32aa0209 v3: <c>frames/manifest.json</c> shots
/// 09_main_t0.10_bg_grayborder_in.png (frame 190) and 10_main_t0.75_bg_grayborder_in.png (frame 229), and
/// <c>trace/trace.jsonl</c> lines 190 and 229; repo copies <c>reference/p0/</c>). The trace's colourFx
/// (NEG, GRAY, COL, PIX) [1,0,1,1] reaches EffectsCurrent, the target [0,1,0,0] EffectsNext, the blend Params.x, the
/// live pixellate divisions (<c>effects.js:523-524</c>, 4 → 400 and 3 → 300) Params.y/z, and the lightning flicker's
/// base colour 7.5 BaseColour unclamped (<c>graphics.js:1481-1488</c>, <c>ppMax.frag:104-163</c>), shaped by
/// <see cref="FadeLook"/>: alpha Fade(7.5) = 7.5, rgb 7.5·Dip(blend) ≈ 6.424 in shot 09; rgb Dip(0.511) ≈ 0.5 in shot
/// 10. The flicker flag reaches <see cref="RenderState.Flickering"/>.
/// </summary>
public class PpTransitionTraceTests
{
    private const int Shot09Tick = 190;
    private const int Shot10Tick = 229;

    private static readonly FrameInput NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    private sealed record Shot(
        int Frame, double[] ColourFx, double[] TransitionTarget, double TransitionPct, double[] BasePP,
        int ShockwavesLive, string ShockwaveTarget, bool Flicker, bool Lightning);

    private sealed record TraceFx(double Trans, double[] BasePP, bool Flicker, bool Lightning);

    private static JsonElement Manifest()
    {
        var path = Path.Combine(RepoRoot.Find(), "reference", "p0", "manifest.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.Clone();
    }

    private static double[] Doubles(JsonElement array) => array.EnumerateArray().Select(e => e.GetDouble()).ToArray();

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
                Doubles(fx.GetProperty("colourFx_NEG_GRAY_COL_PIX")),
                Doubles(fx.GetProperty("transitionTarget")),
                fx.GetProperty("transitionPct").GetDouble(),
                Doubles(fx.GetProperty("basePPColour")),
                fx.GetProperty("shockwavesLive").GetInt32(),
                fx.GetProperty("shockwaveTarget").GetString()!,
                fx.GetProperty("flicker").GetBoolean(),
                state.GetProperty("lightning").GetBoolean());
        }

        throw new InvalidOperationException($"{file} not in manifest.json");
    }

    /// <summary>Line <paramref name="frame"/> of trace.jsonl (line f is frame f).</summary>
    private static TraceFx ReadTrace(int frame)
    {
        var path = Path.Combine(RepoRoot.Find(), "reference", "p0", "trace.jsonl");
        var line = File.ReadLines(path).Skip(frame - 1).First();
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;
        Assert.Equal(frame, root.GetProperty("f").GetInt32());
        var fx = root.GetProperty("fx");
        return new TraceFx(
            fx.GetProperty("trans").GetDouble(),
            Doubles(fx.GetProperty("basePP")),
            fx.GetProperty("flicker").GetBoolean(),
            root.GetProperty("lightning").GetBoolean());
    }

    /// <summary>
    /// The click to play from the manifest's inputLog, each event at tick frame + 1 (the press at tick 2, the release
    /// at tick 3), as DirectorMenuTraceTests builds it; only events before <paramref name="lastTick"/>.
    /// </summary>
    private static List<InputScriptEvent> Script(JsonElement manifest, int lastTick)
    {
        var script = new List<InputScriptEvent>();
        foreach (var e in manifest.GetProperty("inputLog").EnumerateArray())
        {
            var tick = e.GetProperty("frame").GetInt32() + 1;
            if (tick > lastTick)
            {
                continue;
            }

            var position = new Vector2((float)e.GetProperty("x").GetDouble(), (float)e.GetProperty("y").GetDouble());
            var kind = e.GetProperty("type").GetString() switch
            {
                "mousemove" => InputScriptKind.Move,
                "mousedown" => InputScriptKind.Press,
                "mouseup" => InputScriptKind.Release,
                var t => throw new InvalidOperationException($"unexpected inputLog type {t}"),
            };
            script.Add(new InputScriptEvent(tick, kind, position));
        }

        return script;
    }

    /// <summary>Runs the real screens one step per frame to the last of <paramref name="ticks"/>; the effect state after each.</summary>
    private static Dictionary<int, RenderState> Run(JsonElement manifest, int[] ticks)
    {
        Effects fx = new();
        GameCamera cam = new();
        // RUNNY_SEED=12345: the global stream the reference capture seeded.
        var scenes = new SceneManager(RunnyGame.Create(fx, cam, new Mulberry32(12345), Directors.Measure()));
        scenes.Start();
        var lastTick = ticks.Max();
        var script = Script(manifest, lastTick);
        Assert.Contains(script, e => e.Tick == 2 && e.Kind == InputScriptKind.Press);
        Assert.Contains(script, e => e.Tick == 3 && e.Kind == InputScriptKind.Release);

        var states = new Dictionary<int, RenderState>();
        var loop = new GameLoop(
            scenes, new SoundManager(new FakeSoundBackend()), cam, new StepInput([], script),
            tick =>
            {
                if (Array.IndexOf(ticks, tick) >= 0)
                {
                    states[tick] = fx.State;
                }
            });
        loop.Effects = fx.Update;

        while (loop.Tick < lastTick)
        {
            Assert.Equal(1, loop.Frame(1f / 60f, NoInput));
        }

        Assert.Equal("Main", scenes.Current.Name);
        Assert.Equal(ticks.Length, states.Count);
        return states;
    }

    private static string ReadShader(string name)
    {
        var assembly = typeof(RunnyApp).Assembly;
        var resource = Assert.Single(
            assembly.GetManifestResourceNames(),
            n => n.EndsWith(".Shaders." + name + ".glsl", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static Vector4 ToVector(double[] v) => new((float)v[0], (float)v[1], (float)v[2], (float)v[3]);

    [Fact]
    public void Shots09And10_ColourFxFlagsBlendDivisionsAndFlicker_ReachThePpUniforms()
    {
        var manifest = Manifest();
        var s09 = ReadShot(manifest, "09_main_t0.10_bg_grayborder_in.png");
        var s10 = ReadShot(manifest, "10_main_t0.75_bg_grayborder_in.png");
        Assert.Equal(Shot09Tick, s09.Frame);
        Assert.Equal(Shot10Tick, s10.Frame);
        var t09 = ReadTrace(Shot09Tick);
        var t10 = ReadTrace(Shot10Tick);

        // The reference values the ticket names: negative + colourise + pixellate → grayscale, 7.8 % and 51.1 %,
        // the lightning flicker at base 7.5 in shot 09 only.
        foreach (var shot in new[] { s09, s10 })
        {
            Assert.Equal(new[] { 1.0, 0.0, 1.0, 1.0 }, shot.ColourFx);
            Assert.Equal(new[] { 0.0, 1.0, 0.0, 0.0 }, shot.TransitionTarget);
            Assert.Equal("ALL", shot.ShockwaveTarget);
            Assert.Equal(0, shot.ShockwavesLive);
        }

        Assert.Equal(0.078, s09.TransitionPct);
        Assert.Equal(0.511, s10.TransitionPct);
        Assert.Equal(s09.TransitionPct, t09.Trans);
        Assert.Equal(s10.TransitionPct, t10.Trans);
        Assert.All(s09.BasePP, v => Assert.Equal(7.5, v));
        Assert.Equal(s09.BasePP, t09.BasePP);
        Assert.All(s10.BasePP, v => Assert.Equal(1.0, v));
        Assert.Equal(s10.BasePP, t10.BasePP);
        Assert.True(s09.Flicker && t09.Flicker && s09.Lightning && t09.Lightning);
        Assert.False(s10.Flicker || t10.Flicker);
        Assert.Equal(s10.Lightning, t10.Lightning);

        var states = Run(manifest, [Shot09Tick, Shot10Tick]);

        foreach (var shot in new[] { s09, s10 })
        {
            var state = states[shot.Frame];
            Assert.True(state.Transitioning, $"tick {shot.Frame} not transitioning");
            var u = PpUniforms.From(state);

            // The flags (NEG, GRAY, COL, PIX): negative .X and pixellate .W on in the current state.
            Assert.Equal(ToVector(shot.ColourFx), u.EffectsCurrent);
            Assert.True(u.EffectsCurrent.X > 0.5f && u.EffectsCurrent.W > 0.5f);
            Assert.Equal(ToVector(shot.TransitionTarget), u.EffectsNext);
            // effectscontroller.js:28-29
            Assert.Equal(new Vector4(0.5f, 0.9f, 0.7f, 1f), u.MixColourCurrent);
            Assert.Equal(new Vector4(1f, 1f, 1f, 1f), u.MixColourNext);

            // Blend: 0.002 is the trace's 3-decimal rounding plus margin (port 0.0778 / 0.5111).
            Assert.Equal((float)state.Blend, u.Params.X);
            Assert.True(
                Math.Abs(u.Params.X - shot.TransitionPct) <= 0.002,
                $"tick {shot.Frame}: blend {u.Params.X} vs {shot.TransitionPct}");

            // The live divisions, lerped with the blend (effects.js:523-524).
            Assert.Equal((float)(4.0 + (state.Blend * (400.0 - 4.0))), u.Params.Y);
            Assert.Equal((float)(3.0 + (state.Blend * (300.0 - 3.0))), u.Params.Z);

            // shockwaveTarget ALL with no live wave: no GAMEONLY wave in pp.
            Assert.Equal(0f, u.Params.W);

            // FadeLook: the reference base colour shaped as Fade(k)·Dip(blend) on rgb and Fade(k_a) on alpha. 1e-5
            // relative absorbs only the float cast (the port's base colour equals the manifest's 7.5 / 1.0 as floats).
            var dip = FadeLook.Dip(state.Blend);
            var expected = new[]
            {
                FadeLook.Fade(shot.BasePP[0]) * dip, FadeLook.Fade(shot.BasePP[1]) * dip,
                FadeLook.Fade(shot.BasePP[2]) * dip, FadeLook.Fade(shot.BasePP[3]),
            };
            var actual = new[] { u.BaseColour.X, u.BaseColour.Y, u.BaseColour.Z, u.BaseColour.W };
            for (var i = 0; i < 4; i++)
            {
                Assert.True(
                    Math.Abs(actual[i] - expected[i]) <= 1e-5 * Math.Max(1.0, Math.Abs(expected[i])),
                    $"tick {shot.Frame}: BaseColour[{i}] {actual[i]} vs {expected[i]}");
            }
        }

        // Shot 09: the divisions near 4 + 0.078·396 and 3 + 0.078·297 (1.0: a 0.002 blend error is 0.8 divisions).
        var u09 = PpUniforms.From(states[Shot09Tick]);
        Assert.True(Math.Abs(u09.Params.Y - (4.0 + (0.078 * 396.0))) <= 1.0, $"divX {u09.Params.Y}");
        Assert.True(Math.Abs(u09.Params.Z - (3.0 + (0.078 * 297.0))) <= 1.0, $"divY {u09.Params.Z}");

        // The flicker reaches the block unclamped: alpha 7.5 (Fade leaves k > 1), rgb 7.5·Dip(0.078) ≈ 6.424, each
        // still > 1. 0.05 covers the trace's 3-decimal blend rounding (a 0.002 blend error moves Dip by ~0.0034,
        // rgb by ~0.026).
        Assert.Equal(7.5f, u09.BaseColour.W);
        foreach (var c in new[] { u09.BaseColour.X, u09.BaseColour.Y, u09.BaseColour.Z })
        {
            Assert.True(Math.Abs(c - 6.424) <= 0.05, $"shot 09 rgb {c}");
            Assert.True(c > 1f, $"shot 09 rgb {c}");
        }

        // Shot 10: no flicker, base 1, mid-blend dip Dip(0.511) ≈ 0.5 on rgb (0.01: a 0.002 blend error moves Dip by
        // < 1e-4), alpha 1.
        var u10 = PpUniforms.From(states[Shot10Tick]);
        Assert.Equal(1f, u10.BaseColour.W);
        foreach (var c in new[] { u10.BaseColour.X, u10.BaseColour.Y, u10.BaseColour.Z })
        {
            Assert.True(Math.Abs(c - 0.5) <= 0.01, $"shot 10 rgb {c}");
        }

        // The manifest's flicker flags reach RenderState.Flickering (read by FadeLook.FeedbackGain).
        Assert.True(states[Shot09Tick].Flickering);
        Assert.False(states[Shot10Tick].Flickering);

        // The shader reads the block as above: pixellate gated on the state's PIX flag with Params.y/z, the current
        // state shaded with its own flags and colour, the transition a mix() (not the alpha-over), then x BaseColour.
        var pp = ReadShader("pp");
        Assert.Contains("if (effects.w > 0.5)", pp);
        Assert.Contains("1.0 / Params.y", pp);
        Assert.Contains("1.0 / Params.z", pp);
        Assert.Contains("shade(uv, EffectsCurrent, MixColourCurrent)", pp);
        Assert.Contains("mix(", pp);
    }
}
