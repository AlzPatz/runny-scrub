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
/// </summary>
internal sealed class HeadlessGame
{
    private readonly GameCamera _camera = new() { Zoom = 0.7f };
    private readonly StepDrawList _draw = new();

    public HeadlessGame(Tuning tuning, uint runSeed)
    {
        var cosmetic = new Mulberry32(0);
        var fx = new Effects();
        World = new MainWorld
        {
            CharacterSpeedTarget = MainWorld.CharacterSpeedBase, DifficultyCurrentScalar = 0.3, Tuning = tuning,
        };
        Director = new Director(fx, cosmetic, Directors.Measure());
        Platforms = new PlatformBuilder(World, Director) { Rng = cosmetic };
        Platforms.Initialise();
        Scenary = new ScenaryBuilder(Director);
        Additional = new AdditionalScenary(Scenary, Director) { Rng = cosmetic };
        Character = new Character(World, Platforms);
        Environment = new WorldEnvironment(Director, Platforms, fx) { Rng = cosmetic };
        Recorder = new InputRecorder();
        Logic = new GameLogic(World, Director, Platforms, Character, Director.Server, cosmetic, null, "", Recorder);
        Director.GameLogic = Logic;

        Director.ChangeStateMenu("game");
        Director.UpdateCameraBounds(_camera);
        Logic.StartReplay(runSeed);
    }

    public MainWorld World { get; }
    public Director Director { get; }
    public PlatformBuilder Platforms { get; }
    public ScenaryBuilder Scenary { get; }
    public AdditionalScenary Additional { get; }
    public Character Character { get; }
    public WorldEnvironment Environment { get; }
    public InputRecorder Recorder { get; }
    public GameLogic Logic { get; }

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
    }
}
