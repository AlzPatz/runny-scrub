using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// The "main" screen (<c>mainscreen.js</c>): one screen for every menu and the game, with the scrolling world under
/// all of it: <c>initialise</c> (<c>:153-159</c>) and the update order of <c>:161-188</c> with the world:
/// <see cref="ScenaryBuilder"/>, <see cref="AdditionalScenary"/>, <see cref="PlatformBuilder"/>,
/// <see cref="WorldEnvironment"/> and the <see cref="Director"/>'s camera, menu scroll and menu states (T12: the menus
/// up to Play pressed and the game_in hand-off). The character is a named empty stub in its place in that order.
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
    /// game_init (A3). The director's title text draws from it too (<c>menu_titletext.js:30, 46</c>).
    /// </param>
    /// <param name="measure">Measures text for the director's text box (<c>menu_textbox.js</c>).</param>
    public MainScene(Effects fx, GameCamera camera, IRandomSource random, SpriteBatch measure)
    {
        _fx = fx;
        _camera = camera;
        // mainscreen.js:63-68 (the character of :67 is a later ticket's)
        World = new MainWorld();
        Director = new Director(fx, random, measure);
        Platforms = new PlatformBuilder(World, Director) { Rng = random };
        Scenary = new ScenaryBuilder(Director);
        Additional = new AdditionalScenary(Scenary, Director) { Rng = random };
        Environment = new WorldEnvironment(Director, Platforms, _fx) { Rng = random };
        // effectscontroller.js:40: Game_Start sets environment.dropletsGenerateWarp = true; the director triggers
        // Game_Start at game_in (director.js:174) and calls this hook after it.
        Director.OnGameStart = () => Environment.DropletsGenerateWarp = true;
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

    /// <summary><c>this.additionalScenary</c> (<c>mainscreen.js:66</c>).</summary>
    public AdditionalScenary Additional { get; }

    /// <summary><c>this.environment</c> (<c>mainscreen.js:68</c>).</summary>
    public WorldEnvironment Environment { get; }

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
                UpdateCharacter();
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
        DrawCharacter();
        // :187 (the 180 raindrop draws happen here)
        Environment.Draw(ctx.Draw);
    }

    public void Draw(SceneDrawContext ctx) { }

    public void Exit() { }

    /// <summary><c>this.character.update()</c> (<c>mainscreen.js:173</c>): T13.</summary>
    private void UpdateCharacter() { }

    /// <summary><c>this.character.draw()</c> (<c>mainscreen.js:186</c>): T13.</summary>
    private void DrawCharacter() { }
}
