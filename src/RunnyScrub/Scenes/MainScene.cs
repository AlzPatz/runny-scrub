using RunnyScrub.Engine;

namespace RunnyScrub.Scenes;

/// <summary>
/// The "main" screen (<c>mainscreen.js</c>): one screen for every menu and the game, with the scrolling world under
/// all of it. T9 ports <c>initialise</c> (<c>:153-159</c>) and the update order of <c>:161-188</c> with the world:
/// <see cref="ScenaryBuilder"/>, <see cref="PlatformBuilder"/> and the <see cref="Director"/>'s camera and menu
/// scroll. The director's menus (T10), the environment and additional scenery (T11/T12) and the character (T13) are
/// named empty stubs in their places in that order.
/// </summary>
public sealed class MainScene : IScene
{
    private readonly Effects _fx;
    private readonly GameCamera _camera;

    // mainscreen.js:62
    private string? _state;

    /// <param name="fx">The screen-effect state (<c>graphics.sfx</c>, <c>game.sfxControl</c>).</param>
    /// <param name="camera">The render camera (<c>graphics.camera_x/y</c> and zoom).</param>
    /// <param name="random">
    /// The global stream (<c>Math.random</c>); the platform builder draws from it until T13 swaps its stream at
    /// game_init (A3).
    /// </param>
    public MainScene(Effects fx, GameCamera camera, IRandomSource random)
    {
        _fx = fx;
        _camera = camera;
        // mainscreen.js:63-65 (the other objects of :66-68 are T11-T13's)
        World = new MainWorld();
        Director = new Director();
        Platforms = new PlatformBuilder(World, Director) { Rng = random };
        Scenary = new ScenaryBuilder(Director);
    }

    public string Name => "Main";

    /// <summary>The <c>main</c> object's constants and game variables.</summary>
    public MainWorld World { get; }

    /// <summary><c>this.director</c> (<c>mainscreen.js:63</c>).</summary>
    public Director Director { get; }

    /// <summary><c>this.platformBuilder</c> (<c>mainscreen.js:64</c>).</summary>
    public PlatformBuilder Platforms { get; }

    /// <summary><c>this.scenaryBuilder</c> (<c>mainscreen.js:65</c>).</summary>
    public ScenaryBuilder Scenary { get; }

    /// <summary><c>initialise</c> (<c>mainscreen.js:153-159</c>).</summary>
    public void Enter()
    {
        // :155-158
        _state = "first_start";
        World.CharacterSpeedTarget = MainWorld.CharacterSpeedBase;
        _camera.Zoom = 0.7f;
        EffectsController.Trigger(_fx, EffectsPreset.MainScreenStart);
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
                Director.Update(Platforms);
                UpdateCharacter();
                break;
        }

        // :176-180
        Scenary.Update();
        UpdateAdditionalScenary();
        Platforms.Update();
        Director.UpdateCameraBounds(_camera);
        UpdateEnvironment();

        // DRAW (:183-187)
        Scenary.Draw(ctx.Draw);
        DrawAdditionalScenary();
        Platforms.Draw(ctx.Draw);
        DrawCharacter();
        DrawEnvironment();
    }

    public void Draw(SceneDrawContext ctx) { }

    public void Exit() { }

    /// <summary><c>this.character.update()</c> (<c>mainscreen.js:173</c>): T13.</summary>
    private void UpdateCharacter() { }

    /// <summary><c>this.additionalScenary.update()</c> (<c>mainscreen.js:177</c>): T11.</summary>
    private void UpdateAdditionalScenary() { }

    /// <summary><c>this.environment.update()</c> (<c>mainscreen.js:180</c>): T11.</summary>
    private void UpdateEnvironment() { }

    /// <summary><c>this.additionalScenary.draw()</c> (<c>mainscreen.js:184</c>): T11.</summary>
    private void DrawAdditionalScenary() { }

    /// <summary><c>this.character.draw()</c> (<c>mainscreen.js:186</c>): T13.</summary>
    private void DrawCharacter() { }

    /// <summary><c>this.environment.draw()</c> (<c>mainscreen.js:187</c>): T11.</summary>
    private void DrawEnvironment() { }
}
