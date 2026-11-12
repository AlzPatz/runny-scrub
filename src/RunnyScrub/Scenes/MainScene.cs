using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Score;

namespace RunnyScrub.Scenes;

/// <summary>
/// The "main" screen (<c>mainscreen.js</c>): one screen for every menu and the game, with the scrolling world under
/// all of it: <c>initialise</c> (<c>:153-159</c>) and the update order of <c>:161-188</c> with the world:
/// <see cref="ScenaryBuilder"/>, <see cref="AdditionalScenary"/>, <see cref="PlatformBuilder"/>,
/// <see cref="WorldEnvironment"/> and the <see cref="Director"/>'s camera, menu scroll and menu states (T12: the menus
/// up to Play pressed and the game_in hand-off), the <see cref="Character"/> (T13) and, through the director's
/// <c>game</c> state, the <see cref="GameLogic"/> (T13).
/// </summary>
public sealed class MainScene : IScene
{
    private readonly Effects _fx;
    private readonly GameCamera _camera;
    private readonly StepTime _time;

    // mainscreen.js:62
    private string? _state;

    /// <param name="fx">The screen-effect state (<c>graphics.sfx</c>, <c>game.sfxControl</c>).</param>
    /// <param name="camera">The render camera (<c>graphics.camera_x/y</c> and zoom).</param>
    /// <param name="random">
    /// The global stream (<c>Math.random</c>); the platform builder draws from it until T13 swaps its stream at
    /// game_init (A3). The director's title text draws from it too (<c>menu_titletext.js:30, 46</c>).
    /// </param>
    /// <param name="measure">Measures text for the director's text box (<c>menu_textbox.js</c>) and message box.</param>
    /// <param name="scoreBoard">
    /// The score board the start box asks for the personal best (A7); null gives an instant empty reply.
    /// </param>
    /// <param name="installToken">This install's token (the personal-best key).</param>
    /// <param name="recorder">The input recorder the game logic starts and stops; null makes a private one.</param>
    /// <param name="playerName">The saved player name (A6; null: none, so submissions say RUNNER).</param>
    /// <param name="savePlayerName">Called when the name entry's O.K. saves a new name; null keeps it in memory only.</param>
    /// <param name="tuning">
    /// The tuning profile for the world (long-jump gravity, read by the runner, builder and game logic) and the
    /// environment (lightning timing); null is <see cref="Tuning.Original"/>.
    /// </param>
    /// <param name="time">
    /// The step's time, handed to the director, the world pieces and the game logic; null is
    /// <see cref="StepTime.Fixed"/>. Only a variable time writes <see cref="Character.Seconds"/>.
    /// </param>
    public MainScene(
        Effects fx,
        GameCamera camera,
        IRandomSource random,
        SpriteBatch measure,
        IScoreBoard? scoreBoard = null,
        string installToken = "",
        InputRecorder? recorder = null,
        string? playerName = null,
        Action<string>? savePlayerName = null,
        Tuning? tuning = null,
        StepTime? time = null)
    {
        _fx = fx;
        _camera = camera;
        _time = time ?? StepTime.Fixed;
        // mainscreen.js:63-68, in the JS order
        World = new MainWorld { Tuning = tuning ?? Tuning.Original };
        Director = new Director(fx, random, measure, _time);
        // A6 name entry and View Champions (T15)
        Director.PlayerName = playerName;
        Director.OnPlayerNameSaved = savePlayerName;
        Director.ScoreBoard = scoreBoard;
        Platforms = new PlatformBuilder(World, Director) { Rng = random };
        Scenary = new ScenaryBuilder(Director);
        Additional = new AdditionalScenary(Scenary, Director) { Rng = random, Time = _time };
        Character = new Character(World, Platforms);
        Environment = new WorldEnvironment(Director, Platforms, _fx)
        {
            Rng = random, Tuning = World.Tuning, Time = _time,
        };
        // director.js:4 (built inside the director in the JS; it needs the platform builder and character here)
        Recorder = recorder ?? new InputRecorder();
        GameLogic = new GameLogic(World, Director, Platforms, Character, Director.Server, random, scoreBoard,
            installToken, Recorder)
        {
            Time = _time,
        };
        Director.GameLogic = GameLogic;
        // effectscontroller.js:40: Game_Start sets environment.dropletsGenerateWarp = true; the director triggers
        // Game_Start at game_in (director.js:174) and calls this hook after it.
        Director.OnGameStart = () => Environment.DropletsGenerateWarp = true;
    }

    public string Name => "Main";

    /// <summary>The director's (and its game logic's) state decides the keyboard's meaning (<see cref="Director.InputMode"/>).</summary>
    public InputMode InputMode => Director.InputMode;

    /// <summary>The <c>main</c> object's constants and game variables.</summary>
    public MainWorld World { get; }

    /// <summary><c>this.director</c> (<c>mainscreen.js:63</c>).</summary>
    public Director Director { get; }

    /// <summary><c>this.platformBuilder</c> (<c>mainscreen.js:64</c>).</summary>
    public PlatformBuilder Platforms { get; }

    /// <summary><c>this.scenaryBuilder</c> (<c>mainscreen.js:65</c>).</summary>
    public ScenaryBuilder Scenary { get; }

    /// <summary><c>this.additionalScenary</c> (<c>mainscreen.js:66</c>).</summary>
    public AdditionalScenary Additional { get; }

    /// <summary><c>this.character</c> (<c>mainscreen.js:67</c>).</summary>
    public Character Character { get; }

    /// <summary><c>this.environment</c> (<c>mainscreen.js:68</c>).</summary>
    public WorldEnvironment Environment { get; }

    /// <summary><c>director.gamelogic</c> (<c>director.js:4</c>).</summary>
    public GameLogic GameLogic { get; }

    /// <summary>The run's input recorder (started and stopped by <see cref="GameLogic"/>).</summary>
    public InputRecorder Recorder { get; }

    /// <summary><c>initialise</c> (<c>mainscreen.js:153-159</c>).</summary>
    public void Enter()
    {
        // :155-158
        _state = "first_start";
        World.CharacterSpeedTarget = MainWorld.CharacterSpeedBase;
        _camera.Zoom = 0.7f;
        EffectsController.Trigger(_fx, EffectsPreset.MainScreenStart);
        // effectscontroller.js:35, the MainScreen_Start case (Game_Start sets it true, :40)
        Environment.DropletsGenerateWarp = false;
    }

    /// <summary><c>update</c> (<c>mainscreen.js:161-188</c>): the updates, then the draws, in the JS order.</summary>
    public void Update(StepContext ctx)
    {
        // UPDATE
        switch (_state)
        {
            case "first_start":
                // :166-170
                World.DifficultyCurrentScalar = 0.3;
                Director.InitialiseMenu();
                Platforms.Initialise();
                _state = "run";
                _fx.SetBasePostProcessColour(1.0, 1.0, 1.0, 1.0);
                // No break in the JS: falls through to "run".
                goto case "run";
            case "run":
                // :172-173
                Director.Update(Platforms, ctx.Input, ctx.Draw);
                UpdateCharacter(ctx);
                break;
        }

        // :176-180
        Scenary.Update();
        // :177
        Additional.Update();
        Platforms.Update();
        Director.UpdateCameraBounds(_camera);
        // :180
        Environment.Update();

        // DRAW (:183-187)
        Scenary.Draw(ctx.Draw);
        // :184 (Q15: draws nothing)
        Additional.Draw(ctx.Draw);
        Platforms.Draw(ctx.Draw);
        DrawCharacter(ctx);
        // :187 (the 180 raindrop draws happen here)
        Environment.Draw(ctx.Draw);
    }

    public void Draw(SceneDrawContext ctx) { }

    public void Exit() { }

    /// <summary>
    /// <c>this.character.update()</c> (<c>mainscreen.js:173</c>), with the step's left button held. A variable time
    /// sets the runner's step length first; a fixed one never writes it (its default, or a test's override, holds).
    /// </summary>
    private void UpdateCharacter(StepContext ctx)
    {
        if (!_time.IsFixed)
        {
            Character.Seconds = _time.Seconds;
        }

        Character.Update(ctx.Input.LeftHeld);
    }

    /// <summary><c>this.character.draw()</c> (<c>mainscreen.js:186</c>).</summary>
    private void DrawCharacter(StepContext ctx) => Character.Draw(ctx.Draw);
}
