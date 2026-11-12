using System.Numerics;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

public class GameLoopTests
{
    private const float OneStep = 1f / 60f;

    /// <summary>Logs its calls, checks each step starts with an empty list, and draws one request tagged with its step.</summary>
    private sealed class StepScene(string name, List<string> log) : IScene
    {
        public string Name { get; } = name;

        public int Steps { get; private set; }

        public List<bool> Releases { get; } = [];

        public IScene? ChangeOnStep { get; set; }

        public int ChangeStep { get; set; }

        public bool ListWasEmptyEveryStep { get; private set; } = true;

        public void Enter() => log.Add($"Enter:{Name}");

        public void Update(StepContext ctx)
        {
            if (ctx.Draw.Requests.Count != 0)
            {
                ListWasEmptyEveryStep = false;
            }

            Steps++;
            Releases.Add(ctx.Input.LeftReleased);
            log.Add($"Update:{Name}");
            ctx.Draw.Draw(Name, Steps, 0f, 1f, 1f, 0f, 0.5f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
            if (ChangeOnStep is not null && Steps == ChangeStep)
            {
                ctx.Scenes.ChangeTo(ChangeOnStep);
            }
        }

        public void Draw(SceneDrawContext ctx) { }

        public void Exit() => log.Add($"Exit:{Name}");
    }

    /// <summary>Logs "Update" each step.</summary>
    private sealed class LogScene(List<string> log) : IScene
    {
        public string Name => "Log";

        public void Enter() { }

        public void Update(StepContext ctx) => log.Add("Update");

        public void Draw(SceneDrawContext ctx) { }

        public void Exit() { }
    }

    /// <summary>Sets the camera on its second step only and records the camera position at the start of every step.</summary>
    private sealed class PanScene(GameCamera camera) : IScene
    {
        private int _steps;

        public List<Vector2> PositionAtStart { get; } = [];

        public string Name => "Pan";

        public void Enter() { }

        public void Update(StepContext ctx)
        {
            _steps++;
            PositionAtStart.Add(camera.Position);
            if (_steps == 2)
            {
                camera.Position = new Vector2(0f, 150f);
                camera.Zoom = 0.7f;
            }
        }

        public void Draw(SceneDrawContext ctx) { }

        public void Exit() { }
    }

    private static readonly FrameInput NoInput = new(false, false, false, false, false, false, Vector2.Zero);
    private static readonly FrameInput LeftRelease = new(false, true, false, false, false, false, Vector2.Zero);

    private static (GameLoop Loop, SceneManager Scenes, List<int> Ticks) Build(params IScene[] scenes)
    {
        var manager = new SceneManager(scenes);
        manager.Start();
        var ticks = new List<int>();
        var loop = new GameLoop(
            manager, new SoundManager(new FakeSoundBackend()), new GameCamera(), new StepInput([]), ticks.Add);
        return (loop, manager, ticks);
    }

    /// <summary>A loop wired to a capture schedule the way RunnyApp wires FrameCapture (OnTick + hold).</summary>
    private static GameLoop BuildCapturing(CaptureSchedule schedule)
    {
        var manager = new SceneManager([new StepScene("A", [])]);
        manager.Start();
        return new GameLoop(
            manager, new SoundManager(new FakeSoundBackend()), new GameCamera(), new StepInput([]),
            schedule.OnTick, () => schedule.AwaitingRender);
    }

    /// <summary>What FrameCapture.Rendering does: if a listed tick is pending, take it with this frame's draw list.</summary>
    private static void Render(GameLoop loop, CaptureSchedule schedule, List<(int[] Ticks, float[] Draw)> captured)
    {
        if (schedule.AwaitingRender)
        {
            captured.Add((schedule.TakePending(), loop.Requests.Requests.Select(StepTag).ToArray()));
        }
    }

    private static float StepTag(SceneRequest r) => Assert.IsType<SpriteRequest>(r).X;

    [Fact]
    public void ZeroStepFrame_KeepsLastStepsList_TwoStepFrame_KeepsOnlySecond()
    {
        var a = new StepScene("A", []);
        var (loop, _, ticks) = Build(a);

        Assert.Equal(1, loop.Frame(OneStep, NoInput));
        Assert.Equal(new[] { 1f }, loop.Requests.Requests.Select(StepTag));

        Assert.Equal(0, loop.Frame(0.001f, NoInput));
        Assert.Equal(new[] { 1f }, loop.Requests.Requests.Select(StepTag));

        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(new[] { 3f }, loop.Requests.Requests.Select(StepTag));

        Assert.True(a.ListWasEmptyEveryStep);
        Assert.Equal(3, loop.Tick);
        Assert.Equal(new[] { 1, 2, 3 }, ticks);
    }

    [Fact]
    public void ReleaseInZeroStepFrame_SeenOnceByNextStep()
    {
        var a = new StepScene("A", []);
        var (loop, _, _) = Build(a);

        Assert.Equal(0, loop.Frame(0f, LeftRelease));
        Assert.Equal(1, loop.Frame(OneStep, NoInput));
        Assert.Equal(1, loop.Frame(OneStep, NoInput));

        Assert.Equal(new[] { true, false }, a.Releases);
    }

    [Fact]
    public void ReleaseInTwoStepFrame_OnlyFirstStepSeesIt()
    {
        var a = new StepScene("A", []);
        var (loop, _, _) = Build(a);

        Assert.Equal(2, loop.Frame(2f / 60f, LeftRelease));

        Assert.Equal(new[] { true, false }, a.Releases);
    }

    [Fact]
    public void ChangeTo_AppliesAfterTheStep_NewSceneUpdatesNextStep()
    {
        var log = new List<string>();
        var a = new StepScene("A", log);
        var b = new StepScene("B", log);
        a.ChangeOnStep = b;
        a.ChangeStep = 1;
        var (loop, scenes, _) = Build(a, b);
        log.Clear();

        Assert.Equal(1, loop.Frame(OneStep, NoInput));
        Assert.Same(b, scenes.Current);
        Assert.Equal(new[] { "Update:A", "Exit:A", "Enter:B" }, log);
        // The change step's list is A's.
        Assert.Equal("A", Assert.IsType<SpriteRequest>(Assert.Single(loop.Requests.Requests)).Tex);

        Assert.Equal(1, loop.Frame(OneStep, NoInput));
        Assert.Equal(new[] { "Update:A", "Exit:A", "Enter:B", "Update:B" }, log);
        Assert.Equal(1, b.Steps);
        Assert.Equal(2, loop.Tick);
    }

    [Fact]
    public void ChangeTo_AppliesBeforeEffectsHook()
    {
        // trace.jsonl f=3 / f=184: the new screen's initialise has run before that frame's sfx.update.
        var log = new List<string>();
        var a = new StepScene("A", log);
        var b = new StepScene("B", log);
        a.ChangeOnStep = b;
        a.ChangeStep = 1;
        var (loop, _, _) = Build(a, b);
        loop.Effects = () => log.Add("Effects");
        log.Clear();

        Assert.Equal(1, loop.Frame(OneStep, NoInput));

        Assert.Equal(new[] { "Update:A", "Exit:A", "Enter:B", "Effects" }, log);
    }

    [Fact]
    public void ChangeInFirstOfTwoSteps_SecondStepRunsNewScene()
    {
        var log = new List<string>();
        var a = new StepScene("A", log);
        var b = new StepScene("B", log);
        a.ChangeOnStep = b;
        a.ChangeStep = 1;
        var (loop, _, _) = Build(a, b);
        log.Clear();

        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));

        Assert.Equal(new[] { "Update:A", "Exit:A", "Enter:B", "Update:B" }, log);
    }

    [Fact]
    public void Tick_AdvancesByStepCount()
    {
        var (loop, _, ticks) = Build(new StepScene("A", []));

        var total = 0;
        foreach (var dt in new[] { 0f, OneStep, 0.1f, 0.005f, 0.03f })
        {
            total += loop.Frame(dt, NoInput);
            Assert.Equal(total, loop.Tick);
        }

        Assert.Equal(Enumerable.Range(1, total), ticks);
    }

    [Fact]
    public void CaptureOn_HoldsAtListedTickUntilRendered_CapturesThatTicksDrawList()
    {
        var schedule = new CaptureSchedule([3, 5]);
        var loop = BuildCapturing(schedule);
        var captured = new List<(int[] Ticks, float[] Draw)>();

        // Every frame would run 2 steps.
        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(2, loop.Tick);
        Render(loop, schedule, captured);
        Assert.Empty(captured);

        // Step 3 is listed: the second step of this frame is held back.
        Assert.Equal(1, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(3, loop.Tick);
        Assert.True(schedule.AwaitingRender);

        // No render yet (e.g. a slow or hidden window): no step runs.
        Assert.Equal(0, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(3, loop.Tick);

        Render(loop, schedule, captured);
        Assert.False(schedule.AwaitingRender);

        // Steps 4 and 5; 5 is listed and is the frame's last step.
        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(5, loop.Tick);
        Assert.Equal(0, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(5, loop.Tick);
        Render(loop, schedule, captured);

        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(7, loop.Tick);
        Render(loop, schedule, captured);

        Assert.Equal(2, captured.Count);
        Assert.Equal(new[] { 3 }, captured[0].Ticks);
        Assert.Equal(new[] { 3f }, captured[0].Draw);
        Assert.Equal(new[] { 5 }, captured[1].Ticks);
        Assert.Equal(new[] { 5f }, captured[1].Draw);
    }

    [Fact]
    public void FeedbackClock_IsBehind_UntilTheTickIsRendered()
    {
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        fx.Update();

        var clock = new FeedbackClock();
        Assert.False(clock.IsBehind(0));
        Assert.True(clock.IsBehind(1));
        // Pure: asking twice changes nothing.
        Assert.True(clock.IsBehind(1));
        Assert.Equal(0, clock.RenderedTick);

        Assert.Single(clock.PlansForRender(fx.State, 1));
        Assert.False(clock.IsBehind(1));
        Assert.True(clock.IsBehind(2));
    }

    [Fact]
    public void CaptureLockstep_OneStepPerRender_FeedbackAdvancesOncePerStep_ListedTickStillHolds()
    {
        // The main screen (combine on), as RunnyApp renders it.
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        fx.Update();
        var state = fx.State;
        Assert.True(state.CombineOn);

        // Wired as RunnyApp.OnStartup with capture on: hold = AwaitingRender || (Lockstep && IsBehind(Tick)).
        var schedule = new CaptureSchedule([3]);
        var clock = new FeedbackClock();
        var manager = new SceneManager([new StepScene("A", [])]);
        manager.Start();
        GameLoop? loop = null;
        loop = new GameLoop(
            manager, new SoundManager(new FakeSoundBackend()), new GameCamera(), new StepInput([]),
            schedule.OnTick, () => schedule.AwaitingRender || clock.IsBehind(loop!.Tick));

        // A slow frame worth 5 steps runs one; the rest are dropped, not queued.
        Assert.Equal(1, loop.Frame(5f / 60f, NoInput));
        Assert.Equal(1, loop.Tick);

        // Not rendered yet: no step runs.
        Assert.Equal(0, loop.Frame(5f / 60f, NoInput));
        Assert.Equal(1, loop.Tick);

        // The render advances the feedback exactly once and releases the hold.
        Assert.Single(clock.PlansForRender(state, loop.Tick));
        Assert.Equal(loop.Tick, clock.RenderedTick);
        Assert.Equal(1, loop.Frame(5f / 60f, NoInput));
        Assert.Equal(2, loop.Tick);

        Assert.Single(clock.PlansForRender(state, loop.Tick));
        Assert.Equal(1, loop.Frame(5f / 60f, NoInput));
        Assert.Equal(3, loop.Tick);

        // Tick 3 is listed: after the feedback render the hold stays until the capture takes it.
        Assert.True(schedule.AwaitingRender);
        Assert.Single(clock.PlansForRender(state, loop.Tick));
        Assert.False(clock.IsBehind(loop.Tick));
        Assert.Equal(0, loop.Frame(5f / 60f, NoInput));
        Assert.Equal(3, loop.Tick);
        Assert.Equal(new[] { 3 }, schedule.TakePending());

        // Twenty more renders: one plan each, the clock caught up after each, one step per frame.
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(1, loop.Frame(5f / 60f, NoInput));
            Assert.Single(clock.PlansForRender(state, loop.Tick));
            Assert.Equal(loop.Tick, clock.RenderedTick);
        }

        Assert.Equal(23, loop.Tick);
    }

    [Fact]
    public void CaptureLockstep_ReleasedEveryFrameAtOneSixtieth_120FramesGive120Steps()
    {
        // The app's capture-on hold half: Lockstep is the capture switch, false when capture is off.
        Assert.True(new FrameCapture(new CaptureSettings { Enabled = true, Directory = "unused", Ticks = [] }).Lockstep);
        Assert.False(new FrameCapture(CaptureSettings.Disabled).Lockstep);

        // The main screen (combine on), as RunnyApp renders it.
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        fx.Update();
        var state = fx.State;
        Assert.True(state.CombineOn);

        // Capture on with no listed tick: hold = AwaitingRender || (Lockstep && IsBehind(Tick)), as RunnyApp.OnStartup.
        var schedule = new CaptureSchedule([]);
        var clock = new FeedbackClock();
        var manager = new SceneManager([new StepScene("A", [])]);
        manager.Start();
        var ticks = new List<int>();
        GameLoop? loop = null;
        loop = new GameLoop(
            manager, new SoundManager(new FakeSoundBackend()), new GameCamera(), new StepInput([]),
            t => { schedule.OnTick(t); ticks.Add(t); }, () => schedule.AwaitingRender || clock.IsBehind(loop!.Tick));

        // Yak2D's fixed 1/60 s update period: each Update hands Frame 1/60 s, then one render releases the hold.
        for (var i = 0; i < 120; i++)
        {
            Assert.Equal(1, loop.Frame(OneStep, NoInput));
            Assert.Single(clock.PlansForRender(state, loop.Tick));
            Assert.Equal(loop.Tick, clock.RenderedTick);
        }

        Assert.Equal(120, loop.Tick);
        Assert.Equal(Enumerable.Range(1, 120), ticks);
        Assert.False(schedule.AwaitingRender);
    }

    [Fact]
    public void CaptureOff_SameFramesRunExactlyAsWithoutHold()
    {
        var dts = new[] { 2f / 60f, 2f / 60f, 0f, 2f / 60f, 0.1f, 0.005f, 0.03f, 2f / 60f };

        var (plain, _, plainTicks) = Build(new StepScene("A", []));
        var off = new CaptureSchedule([]);
        var offTicks = new List<int>();
        var manager = new SceneManager([new StepScene("A", [])]);
        manager.Start();
        var held = new GameLoop(
            manager, new SoundManager(new FakeSoundBackend()), new GameCamera(), new StepInput([]),
            t => { off.OnTick(t); offTicks.Add(t); }, () => off.AwaitingRender);

        var plainSteps = dts.Select(dt => plain.Frame(dt, NoInput)).ToArray();
        var heldSteps = dts.Select(dt => held.Frame(dt, NoInput)).ToArray();

        Assert.Equal(new[] { 2, 2, 0, 2, 6, 0, 2, 2 }, plainSteps);
        Assert.Equal(plainSteps, heldSteps);
        Assert.Equal(plain.Tick, held.Tick);
        Assert.Equal(plainTicks, offTicks);
        Assert.False(off.AwaitingRender);
    }

    [Fact]
    public void Effects_RunsAfterSceneUpdate_EachStep()
    {
        var log = new List<string>();
        var (loop, _, _) = Build(new LogScene(log));
        loop.Effects = () => log.Add("Effects");

        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));

        Assert.Equal(new[] { "Update", "Effects", "Update", "Effects" }, log);

        // A null hook is a no-op: the loop runs as before.
        log.Clear();
        loop.Effects = null;
        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));
        Assert.Equal(new[] { "Update", "Update" }, log);
        Assert.Equal(4, loop.Tick);
    }

    [Fact]
    public void OnInput_GetsEachStepsConsumedInput_BeforeTheSceneUpdate()
    {
        var log = new List<string>();
        var scenes = new SceneManager([new LogScene(log)]);
        scenes.Start();
        // A scripted press on step 2 and release on step 3: held on step 2 only.
        var input = new StepInput([], [
            new InputScriptEvent(2, InputScriptKind.Press, Vector2.Zero),
            new InputScriptEvent(3, InputScriptKind.Release, Vector2.Zero),
        ]);
        var loop = new GameLoop(scenes, new SoundManager(new FakeSoundBackend()), new GameCamera(), input);
        var seen = new List<StepInputState>();
        loop.OnInput = s =>
        {
            seen.Add(s);
            log.Add("Input");
        };

        Assert.Equal(1, loop.Frame(OneStep, LeftRelease));
        Assert.Equal(2, loop.Frame(2f / 60f, NoInput));

        Assert.Equal(new[] { "Input", "Update", "Input", "Update", "Input", "Update" }, log);
        // The same states Consume gave the steps: the frame's release on step 1 only, the scripted hold on step 2.
        Assert.Equal(new[] { true, false, true }, seen.Select(s => s.LeftReleased));
        Assert.Equal(new[] { false, true, false }, seen.Select(s => s.LeftHeld));
        Assert.Equal(new[] { false, true, false }, seen.Select(s => s.LeftPressed));

        // A null hook is a no-op.
        loop.OnInput = null;
        Assert.Equal(1, loop.Frame(OneStep, NoInput));
        Assert.Equal(4, loop.Tick);
    }

    [Fact]
    public void Camera_KeepsLastStepsPositionAndZoom()
    {
        var camera = new GameCamera();
        var pan = new PanScene(camera);
        var scenes = new SceneManager([pan]);
        scenes.Start();
        var loop = new GameLoop(scenes, new SoundManager(new FakeSoundBackend()), camera, new StepInput([]));

        var positions = new List<Vector2>();
        var zooms = new List<float>();
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(1, loop.Frame(OneStep, NoInput));
            positions.Add(loop.Requests.CameraPosition);
            zooms.Add(loop.Requests.CameraZoom);
        }

        var moved = new Vector2(0f, 150f);
        Assert.Equal(new[] { Vector2.Zero, moved, moved, moved }, positions);
        Assert.Equal(new[] { 1f, 0.7f, 0.7f, 0.7f }, zooms);
        // No per-step reset: steps 3 and 4 start where step 2 left the camera.
        Assert.Equal(new[] { Vector2.Zero, Vector2.Zero, moved, moved }, pan.PositionAtStart);
    }

    /// <summary>Records the step time's seconds on every step.</summary>
    private sealed class TimeScene(StepTime time) : IScene
    {
        public List<double> Seconds { get; } = [];

        public string Name => "Time";

        public void Enter() { }

        public void Update(StepContext ctx) => Seconds.Add(time.Seconds);

        public void Draw(SceneDrawContext ctx) { }

        public void Exit() { }
    }

    [Fact]
    public void GameLoop_Variable_OneStepPerFrame()
    {
        var time = StepTime.Variable();
        var scene = new TimeScene(time);
        var scenes = new SceneManager([scene]);
        scenes.Start();
        var holdAsked = 0;
        var loop = new GameLoop(
            scenes, new SoundManager(new FakeSoundBackend()), new GameCamera(), new StepInput([]), null,
            () =>
            {
                holdAsked++;
                return true;
            },
            time);

        // A dt of 1/60 or less is one step of that dt: 1/144 and 1 ms (no floor in the loop). 0.05 is capped at 1/30
        // and split into two equal steps of exactly 1/60 (the double; halving 1.0/30.0 is exact).
        Assert.Equal(1, loop.Frame(1f / 144f, NoInput));
        Assert.Equal(2, loop.Frame(0.05f, NoInput));
        Assert.Equal(1, loop.Frame(0.001f, NoInput));
        // No step for a zero or non-finite dt.
        Assert.Equal(0, loop.Frame(0f, NoInput));
        Assert.Equal(0, loop.Frame(float.NaN, NoInput));

        Assert.Equal(new[] { (double)(1f / 144f), 1.0 / 60.0, 1.0 / 60.0, (double)0.001f }, scene.Seconds);
        Assert.Equal(4, loop.Tick);
        // holdSteps (frame capture) is never asked under the variable step.
        Assert.Equal(0, holdAsked);
    }
}
