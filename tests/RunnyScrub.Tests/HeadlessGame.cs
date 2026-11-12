using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>
/// The game built headless exactly as <see cref="ReplayDriver.Replay"/> builds it (the main screen's pieces, one
/// throwaway cosmetic stream, the director in its game state, <see cref="GameLogic.StartReplay"/> with the run seed),
/// minus the snapshot restore (a fresh builder is the state a snapshot of it would restore), stepped in the replay's
/// update order with one left-held bit per step.
/// With a <see cref="StepTime"/> every component that advances by the step is given it (as <see cref="MainScene"/>
/// wires them); without one they are built exactly as before, so they run the fixed step.
/// With <c>withMenu</c> the menu is built first (<c>Director.ChangeStateMenu("main_in")</c>, as the app's main_in
/// does) so the end-stats screen's title text and buttons exist and the game can step past
/// <c>game_end_remove_submitted_msg</c>. Off by default, so the replay-shaped build (BotRunTests and the other
/// callers) is unchanged.
/// </summary>
internal sealed class HeadlessGame
{
    private readonly GameCamera _camera = new() { Zoom = 0.7f };
    private readonly StepDrawList _draw = new();

    public HeadlessGame(Tuning tuning, uint runSeed, StepTime? time = null, bool withMenu = false)
    {
        Time = time;
        var cosmetic = new Mulberry32(0);
        var fx = time is null ? new Effects() : new Effects { Time = time };
        Fx = fx;
        World = new MainWorld
        {
            CharacterSpeedTarget = MainWorld.CharacterSpeedBase, DifficultyCurrentScalar = 0.3, Tuning = tuning,
        };
        Director = time is null
            ? new Director(fx, cosmetic, Directors.Measure())
            : new Director(fx, cosmetic, Directors.Measure(), time);
        Platforms = new PlatformBuilder(World, Director) { Rng = cosmetic };
        Platforms.Initialise();
        Scenary = new ScenaryBuilder(Director);
        Additional = time is null
            ? new AdditionalScenary(Scenary, Director) { Rng = cosmetic }
            : new AdditionalScenary(Scenary, Director) { Rng = cosmetic, Time = time };
        Character = new Character(World, Platforms);
        Environment = time is null
            ? new WorldEnvironment(Director, Platforms, fx) { Rng = cosmetic }
            : new WorldEnvironment(Director, Platforms, fx) { Rng = cosmetic, Time = time };
        Recorder = new InputRecorder();
        Logic = time is null
            ? new GameLogic(World, Director, Platforms, Character, Director.Server, cosmetic, null, "", Recorder)
            : new GameLogic(World, Director, Platforms, Character, Director.Server, cosmetic, null, "", Recorder)
            {
                Time = time,
            };
        Director.GameLogic = Logic;

        if (withMenu)
        {
            Director.ChangeStateMenu("main_in");
        }

        Director.ChangeStateMenu("game");
        Director.UpdateCameraBounds(_camera);
        Logic.StartReplay(runSeed);
    }

    /// <summary>The time given at construction (null: built as before, fixed).</summary>
    public StepTime? Time { get; }

    /// <summary>
    /// When true, each step ends with the effects update, as the loop's effects hook runs after the scene's Update.
    /// Off by default (the replay order has no effects update).
    /// </summary>
    public bool RunEffects { get; init; }

    public Effects Fx { get; }
    public MainWorld World { get; }
    public Director Director { get; }
    public PlatformBuilder Platforms { get; }
    public ScenaryBuilder Scenary { get; }
    public AdditionalScenary Additional { get; }
    public Character Character { get; }
    public WorldEnvironment Environment { get; }
    public InputRecorder Recorder { get; }
    public GameLogic Logic { get; }

    /// <summary>The last step's draw list.</summary>
    public StepDrawList Draw => _draw;

    /// <summary>The render camera as the last step left it.</summary>
    public GameCamera Camera => _camera;

    /// <summary>One step in <see cref="ReplayDriver"/>'s order, with the left button held or not.</summary>
    public void Step(bool held)
    {
        var input = new StepInputState(false, false, held, false, false, false, Vector2.Zero);
        Recorder.Record(input);
        _draw.Clear();
        Director.Update(Platforms, input, _draw);
        Character.Update(held);
        Scenary.Update();
        Additional.Update();
        Platforms.Update();
        Director.UpdateCameraBounds(_camera);
        Environment.Update();
        if (RunEffects)
        {
            Fx.Update();
        }
    }

    /// <summary>
    /// One variable-step frame of <paramref name="dt"/>, as <see cref="GameLoop"/> runs it: the time is set (false, and
    /// no step, for a non-finite or non-positive dt), the runner's step length follows it as <see cref="MainScene"/>
    /// sets it, then one <see cref="Step(bool)"/>. Needs a variable <see cref="Time"/>.
    /// </summary>
    public bool Step(bool held, float dt)
    {
        var time = Time ?? throw new InvalidOperationException("built without a StepTime");
        if (!time.Set(dt))
        {
            return false;
        }

        Character.Seconds = time.Seconds;
        Step(held);
        return true;
    }

    /// <summary>One variable-step frame as <see cref="GameLoop"/> runs it: the frame's steps from <see cref="StepTime.SetFrame"/>, the runner's step length set, then that many <see cref="Step(bool)"/>. Returns the step count (0 for a refused dt).</summary>
    public int Frame(bool held, float dt)
    {
        var time = Time ?? throw new InvalidOperationException("built without a StepTime");
        var n = time.SetFrame(dt);
        Character.Seconds = time.Seconds;
        for (var i = 0; i < n; i++)
        {
            Step(held);
        }

        return n;
    }
}
