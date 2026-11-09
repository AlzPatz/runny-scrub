using System.Numerics;
using System.Text.Json;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>
/// The whole game (<see cref="RunnyGame.Create"/>) replayed headless through a <see cref="GameLoop"/> with the effects
/// hook against the reference capture (asset a-f1b0c32f32aa0209 v3: <c>frames/manifest.json</c> and
/// <c>trace/trace.jsonl</c>, repo copies <c>reference/p0/</c>), up to Play pressed (frame 740). The input script is
/// the manifest's inputLog up to frame 740, each event at tick frame + 1 (the manifest's frameNote: "input events
/// apply to the next frame stepped"). Every tick the global stream's call count and mulberry32 state must equal the
/// trace; at the shots 09–24 the director state, the camera and the live shockwaves must equal the manifest.
/// </summary>
public class DirectorMenuTraceTests
{
    private const int LastFrame = 740;

    // The manifest shots 09–24 (main screen from bg_grayborder_in to Play pressed).
    private static readonly int[] ShotFrames =
        [190, 229, 274, 316, 328, 352, 382, 424, 485, 508, 529, 550, 609, 622, 733, 740];

    // Shots 17, 18, 21, 22, 23, 24: the button shockwaves (View Champions at 487, Back at 611, Play at 735).
    private static readonly int[] WaveShotFrames = [485, 508, 609, 622, 733, 740];

    private static readonly FrameInput NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    private static JsonElement Manifest()
    {
        var path = Path.Combine(RepoRoot.Find(), "reference", "p0", "manifest.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.Clone();
    }

    private static List<InputScriptEvent> Script(JsonElement manifest)
    {
        var script = new List<InputScriptEvent>();
        foreach (var e in manifest.GetProperty("inputLog").EnumerateArray())
        {
            var frame = e.GetProperty("frame").GetInt32();
            if (frame > LastFrame)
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
            script.Add(new InputScriptEvent(frame + 1, kind, position));
        }

        return script;
    }

    private static JsonElement ShotState(JsonElement manifest, int frame)
    {
        foreach (var shot in manifest.GetProperty("shots").EnumerateArray())
        {
            if (shot.TryGetProperty("state", out var state)
                && state.TryGetProperty("frame", out var f) && f.GetInt32() == frame)
            {
                return state;
            }
        }

        throw new InvalidOperationException($"no shot at frame {frame} in manifest.json");
    }

    [Fact]
    public void Script_IsTheInputLogShiftedByOne()
    {
        var script = Script(Manifest());
        // View Champions: press 486, release 487 at (197,412); Back: 610/611 at (197,530); Play: 734/735 at (401,373).
        Assert.Contains(new InputScriptEvent(486, InputScriptKind.Press, new Vector2(197f, 412f)), script);
        Assert.Contains(new InputScriptEvent(487, InputScriptKind.Release, new Vector2(197f, 412f)), script);
        Assert.Contains(new InputScriptEvent(611, InputScriptKind.Release, new Vector2(197f, 530f)), script);
        Assert.Contains(new InputScriptEvent(735, InputScriptKind.Release, new Vector2(401f, 373f)), script);
    }

    [Fact]
    public void Frames1To740_StreamStatesCameraAndWavesMatchTheReference()
    {
        var manifest = Manifest();
        var tracePath = Path.Combine(RepoRoot.Find(), "reference", "p0", "trace.jsonl");
        var lines = File.ReadLines(tracePath).Take(LastFrame).ToList();
        Assert.Equal(LastFrame, lines.Count);

        Effects fx = new();
        GameCamera cam = new();
        // RUNNY_SEED=12345: the one global stream.
        var rng = new CountingRandom(new Mulberry32(12345));
        var list = RunnyGame.Create(fx, cam, rng, new SpriteBatch(GameFonts.Load(AppContext.BaseDirectory)));
        var main = Assert.IsType<MainScene>(list[2]);
        var scenes = new SceneManager(list);
        scenes.Start();

        var failures = new List<string>();
        GameLoop? loop = null;
        loop = new GameLoop(
            scenes, new SoundManager(new FakeSoundBackend()), cam, new StepInput([], Script(manifest)),
            tick =>
            {
                using var doc = JsonDocument.Parse(lines[tick - 1]);
                var frame = doc.RootElement;
                Assert.Equal(tick, frame.GetProperty("f").GetInt32());
                var trace = frame.GetProperty("rng");
                var gCalls = trace.GetProperty("gCalls").GetInt64();
                var g = trace.GetProperty("g").GetUInt32();
                if (rng.Calls != gCalls || rng.State != g)
                {
                    failures.Add($"f{tick}: calls {rng.Calls} vs {gCalls}, state {rng.State} vs {g}");
                }

                if (frame.TryGetProperty("director", out var director) && director.GetString() != main.Director.State)
                {
                    failures.Add($"f{tick}: director {main.Director.State} vs {director.GetString()}");
                }

                if (Array.IndexOf(ShotFrames, tick) >= 0)
                {
                    var state = ShotState(manifest, tick);
                    var expectedDirector = state.GetProperty("director").GetString();
                    if (expectedDirector != main.Director.State)
                    {
                        failures.Add($"shot f{tick}: director {main.Director.State} vs {expectedDirector}");
                    }

                    var camera = state.GetProperty("camera");
                    var position = loop!.Requests.CameraPosition;
                    // 0.5 px: the ticket's camera tolerance.
                    if (Math.Abs(position.X - camera[0].GetDouble()) > 0.5
                        || Math.Abs(position.Y - camera[1].GetDouble()) > 0.5)
                    {
                        failures.Add($"shot f{tick}: camera {position} vs [{camera[0]}, {camera[1]}]");
                    }

                    if (Array.IndexOf(WaveShotFrames, tick) >= 0)
                    {
                        var live = state.GetProperty("fx").GetProperty("shockwavesLive").GetInt32();
                        if (fx.State.Waves.Count != live)
                        {
                            failures.Add($"shot f{tick}: waves {fx.State.Waves.Count} vs {live}");
                        }
                    }
                }
            });
        loop.Effects = fx.Update;

        while (loop.Tick < LastFrame)
        {
            Assert.Equal(1, loop.Frame(1f / 60f, NoInput));
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(20)));
        // Play pressed: the last frame is main_out with the Play button's wave live (shot 24).
        Assert.Equal("main_out", main.Director.State);
        Assert.Single(fx.State.Waves);
        // The wave values the manifest pins.
        Assert.Equal(0, ShotState(manifest, 733).GetProperty("fx").GetProperty("shockwavesLive").GetInt32());
        Assert.Equal(1, ShotState(manifest, 740).GetProperty("fx").GetProperty("shockwavesLive").GetInt32());
    }
}
