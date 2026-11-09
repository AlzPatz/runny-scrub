using System.Numerics;
using System.Text.Json;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Score;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>
/// The whole game (<see cref="RunnyGame.Create"/>) replayed headless from the click to the first game_end frame (2865)
/// against the reference capture (asset a-f1b0c32f32aa0209 v3: <c>frames/manifest.json</c> and
/// <c>trace/trace.jsonl</c>, repo copies <c>reference/p0/</c>): RUNNY_SEED 12345, the manifest inputLog up to frame
/// 2865 with each event at tick frame + 1. Every tick: the global stream's call count and state, from game_init the
/// platform builder's own stream, the director and gamelogic states, the camera focus, and the character. At the
/// shots 28–42 the manifest's gamelogic/character state and camera. Then the recorder's bits against the inputLog.
/// </summary>
public class GameRunTraceTests
{
    private const int LastFrame = 2865;

    // The reference run (manifest rngSplit.runSeeds, trace f=1118) and its first game frame (bot.gameStartFrame).
    private const uint RunSeed = 4058110442;
    private const int GameInitTick = 1118;
    private const int GameStartTick = 1418;

    // The manifest shots 28–42: intro 0.5..4.5 s, play, the wall hit (41) and the dead runner on the floor (42).
    private static readonly int[] ShotFrames =
        [1148, 1208, 1268, 1328, 1388, 1433, 1448, 1492, 1538, 1718, 2018, 2318, 2588, 2708, 2823];

    // The reference capture's frameTimer.seconds. harness.js:106,142 starts the virtual clock at vnow = 1600000000000 ms
    // and adds 1000/60 per step. 1.6e12 lies in [2^40, 2^41), where a double's ulp is 2^-12 ms; 1000/60 is 68266.667
    // ulps and the sum rounds up to 68267 ulps every step, so rawDelta (frametimer.js:24) is 16.666748046875 ms on every
    // frame and seconds = rawDelta * 0.001 (frametimer.js:29), computed here the same way so the double is identical.
    // That is 8.05e-8 s longer than the port's float 1/60, ≈3.8e-5 px per step at 475 px/s in x (which the runner
    // never snaps back): 0.01 px by f1672 and ≈0.05 px by the wall hit at f2708 if the port's step were used.
    private static readonly double ReferenceStepSeconds = 16.666748046875 * 0.001;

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

    /// <summary>The left button held per tick from the inputLog: mousedown at frame d, mouseup at u → ticks d+1..u.</summary>
    private static bool HeldAtTick(JsonElement manifest, int tick)
    {
        var held = false;
        foreach (var e in manifest.GetProperty("inputLog").EnumerateArray())
        {
            if (e.GetProperty("frame").GetInt32() + 1 > tick)
            {
                break;
            }

            switch (e.GetProperty("type").GetString())
            {
                case "mousedown":
                    held = true;
                    break;
                case "mouseup":
                    held = false;
                    break;
            }
        }

        return held;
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

    private sealed record Run(
        MainScene Main,
        CountingRandom Global,
        CountingRandom? Platform,
        List<string> Failures,
        JsonElement Manifest,
        List<string> Lines);

    // The run is made once and shared by the facts below (it steps 2865 ticks and parses every trace line).
    private static readonly Lazy<Run> Replay = new(RunReplay);

    private static Run RunReplay()
    {
        var manifest = Manifest();
        var tracePath = Path.Combine(RepoRoot.Find(), "reference", "p0", "trace.jsonl");
        var lines = File.ReadLines(tracePath).Take(LastFrame).ToList();
        Assert.Equal(LastFrame, lines.Count);

        Effects fx = new();
        GameCamera cam = new();
        var rng = new CountingRandom(new Mulberry32(12345));
        var list = RunnyGame.Create(fx, cam, rng, new SpriteBatch(GameFonts.Load(AppContext.BaseDirectory)));
        var main = Assert.IsType<MainScene>(list[2]);
        main.Character.Seconds = ReferenceStepSeconds;
        CountingRandom? pb = null;
        main.GameLogic.RunStreamFactory = seed => pb = new CountingRandom(new Mulberry32(seed));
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
                Check(tick, frame, main, rng, pb, failures);
                if (Array.IndexOf(ShotFrames, tick) >= 0)
                {
                    CheckShot(tick, ShotState(manifest, tick), main, loop!.Requests.CameraPosition, failures);
                }
            });
        loop.Effects = fx.Update;
        loop.OnInput = main.Recorder.Record;

        while (loop.Tick < LastFrame)
        {
            Assert.Equal(1, loop.Frame(1f / 60f, NoInput));
        }

        return new Run(main, rng, pb, failures, manifest, lines);
    }

    private static void Check(
        int tick, JsonElement frame, MainScene main, CountingRandom rng, CountingRandom? pb, List<string> failures)
    {
        var trace = frame.GetProperty("rng");
        var gCalls = trace.GetProperty("gCalls").GetInt64();
        var g = trace.GetProperty("g").GetUInt32();
        if (rng.Calls != gCalls || rng.State != g)
        {
            failures.Add($"f{tick}: global calls {rng.Calls} vs {gCalls}, state {rng.State} vs {g}");
        }

        if (trace.GetProperty("pb").ValueKind != JsonValueKind.Null)
        {
            var pbCalls = trace.GetProperty("pbCalls").GetInt64();
            var pbState = trace.GetProperty("pb").GetUInt32();
            if (pb is null || pb.Calls != pbCalls || pb.State != pbState)
            {
                failures.Add($"f{tick}: platform stream calls {pb?.Calls} vs {pbCalls}, state {pb?.State} vs {pbState}");
            }
        }
        else if (pb is not null)
        {
            failures.Add($"f{tick}: platform stream exists before game_init");
        }

        if (frame.TryGetProperty("director", out var director) && director.GetString() != main.Director.State)
        {
            failures.Add($"f{tick}: director {main.Director.State} vs {director.GetString()}");
        }

        if (frame.TryGetProperty("gamelogic", out var gamelogic) && gamelogic.GetString() != main.GameLogic.State)
        {
            failures.Add($"f{tick}: gamelogic {main.GameLogic.State} vs {gamelogic.GetString()}");
        }

        // The focus is whole pixels in these states; the trace rounds floats to 3 decimals. Lines before the main
        // screen exists (clicktoplay, splash: f < 184) carry no "cam".
        if (frame.TryGetProperty("cam", out var camTrace)
            && (Math.Abs(main.Director.CameraFocusX - camTrace[0].GetDouble()) > 1e-3
                || Math.Abs(main.Director.CameraFocusY - camTrace[1].GetDouble()) > 1e-3))
        {
            failures.Add($"f{tick}: cam [{main.Director.CameraFocusX}, {main.Director.CameraFocusY}] vs {camTrace}");
        }

        var c = main.Character;
        if (frame.TryGetProperty("ch", out var ch))
        {
            // 0.01 px: the ticket's position tolerance (the trace rounds to 3 decimals).
            if (!c.Active
                || Math.Abs(c.PositionX - ch.GetProperty("x").GetDouble()) > 0.01
                || Math.Abs(c.PositionY - ch.GetProperty("y").GetDouble()) > 0.01
                || Math.Abs(c.SpeedX - ch.GetProperty("vx").GetDouble()) > 0.01
                || Math.Abs(c.SpeedY - ch.GetProperty("vy").GetDouble()) > 0.01
                || c.State != ch.GetProperty("state").GetString())
            {
                failures.Add($"f{tick}: ch active={c.Active} ({c.PositionX}, {c.PositionY}, {c.SpeedX}, {c.SpeedY}, {c.State}) vs {ch}");
            }
        }
        else if (c.Active)
        {
            failures.Add($"f{tick}: character active, trace has no ch");
        }
    }

    private static void CheckShot(int tick, JsonElement state, MainScene main, Vector2 camera, List<string> failures)
    {
        var c = main.Character;
        var expectedLogic = state.GetProperty("gamelogic").GetString();
        if (expectedLogic != main.GameLogic.State)
        {
            failures.Add($"shot f{tick}: gamelogic {main.GameLogic.State} vs {expectedLogic}");
        }

        var ch = state.GetProperty("character");
        // The manifest rounds to 2 decimals (±0.005); 0.01 px is the ticket's tolerance.
        if (c.State != ch.GetProperty("state").GetString()
            || c.StateJump != ch.GetProperty("jump").GetString()
            || Math.Abs(c.PositionX - ch.GetProperty("x").GetDouble()) > 0.01
            || Math.Abs(c.PositionY - ch.GetProperty("y").GetDouble()) > 0.01
            || Math.Abs(c.SpeedX - ch.GetProperty("vx").GetDouble()) > 0.01
            || Math.Abs(c.SpeedY - ch.GetProperty("vy").GetDouble()) > 0.01)
        {
            failures.Add($"shot f{tick}: character ({c.State}/{c.StateJump}, {c.PositionX}, {c.PositionY}, {c.SpeedX}, {c.SpeedY}) vs {ch}");
        }

        var expected = state.GetProperty("camera");
        // 0.5 px: the ticket's camera tolerance.
        if (Math.Abs(camera.X - expected[0].GetDouble()) > 0.5 || Math.Abs(camera.Y - expected[1].GetDouble()) > 0.5)
        {
            failures.Add($"shot f{tick}: camera {camera} vs {expected}");
        }
    }

    [Fact]
    public void Frames1To2865_StreamsStatesCameraAndCharacterMatchTheTrace_Shots28To42MatchTheManifest()
    {
        var run = Replay.Value;
        Assert.True(run.Failures.Count == 0, string.Join("\n", run.Failures.Take(30)));

        // A3: the run seed, drawn as (uint)floor(global()·2^32) first thing in the game_init case.
        Assert.Equal(RunSeed, run.Main.GameLogic.RunSeed);
        Assert.NotNull(run.Platform);
        // The last frame is the first game_end frame (the stub holds there).
        Assert.Equal("game_end", run.Main.GameLogic.State);
        Assert.True(run.Main.Character.IsDead);
    }

    [Fact]
    public void Recorder_BitsRunFromTheFirstGameStepToGameEnd_AndEqualTheInputLog()
    {
        var run = Replay.Value;
        var recorder = run.Main.Recorder;
        var bits = recorder.Bits;

        Assert.False(recorder.Recording);
        Assert.Equal(LastFrame - GameStartTick + 1, bits.Count);
        Assert.Equal(run.Main.GameLogic.GameSteps, bits.Count);

        var mismatches = new List<int>();
        for (var i = 0; i < bits.Count; i++)
        {
            if (bits[i] != HeldAtTick(run.Manifest, GameStartTick + i))
            {
                mismatches.Add(GameStartTick + i);
            }
        }

        Assert.True(mismatches.Count == 0, "bit mismatch at ticks " + string.Join(",", mismatches.Take(20)));
        // The first hold: mousedown at frame 1431, mouseup at 1468 → held on ticks 1432..1468.
        Assert.False(bits[1431 - GameStartTick]);
        Assert.True(bits[1432 - GameStartTick]);
        Assert.True(bits[1468 - GameStartTick]);
        Assert.False(bits[1469 - GameStartTick]);
        Assert.Equal(bits.ToArray(), InputLogCodec.Decode(recorder.Encode()));
    }

    [Fact]
    public void Snapshot_IsTheBuilderStateOfTheFrameBeforeGameInit()
    {
        var run = Replay.Value;
        var snapshot = run.Main.GameLogic.Snapshot;
        Assert.NotNull(snapshot);
        Assert.Equal(25, snapshot!.Slots.Count);

        // Taken before game_init's scroll: the focus and platforms are those of frame 1117.
        using var doc = JsonDocument.Parse(run.Lines[GameInitTick - 2]);
        var frame = doc.RootElement;
        Assert.Equal(GameInitTick - 1, frame.GetProperty("f").GetInt32());
        Assert.Equal(frame.GetProperty("cam")[0].GetDouble(), snapshot.CameraFocusX);
        Assert.Equal(frame.GetProperty("cam")[1].GetDouble(), snapshot.CameraFocusY);
        Assert.Equal(frame.GetProperty("trend").GetString(), snapshot.Trend);
        Assert.Equal(frame.GetProperty("furthest")[0].GetDouble(), snapshot.FurthestRight, 1e-3);
        Assert.Equal(frame.GetProperty("furthest")[1].GetDouble(), snapshot.FurthestTop, 1e-3);

        var active = frame.GetProperty("plat").EnumerateArray().ToList();
        // The capture lists a slot when `if (P.platform_active[i])`: -1 (freed) is truthy in JS, so non-zero slots count.
        Assert.Equal(active.Count, snapshot.Slots.Count(s => s.Active != 0));
        foreach (var p in active)
        {
            var slot = snapshot.Slots[p[0].GetInt32()];
            Assert.True(slot.Active != 0);
            // Float32 values printed with 3 decimals.
            Assert.Equal(p[1].GetDouble(), slot.Left, 1e-3);
            Assert.Equal(p[2].GetDouble(), slot.Right, 1e-3);
            Assert.Equal(p[3].GetDouble(), slot.Top, 1e-3);
            Assert.Equal(p[4].GetInt32(), slot.Visualtype);
            Assert.Equal(p[5].GetInt32(), slot.Jumptype);
        }
    }
}
