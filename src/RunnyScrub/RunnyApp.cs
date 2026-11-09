using Yak2D;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Tools;

namespace RunnyScrub;

/// <summary>
/// The yak2d application shell: a fixed 800×600 window titled "Runny Scrub" (scaling, resizing and fullscreen come in
/// T17), a fixed 60 Hz logic step in the original update order (<see cref="GameLoop"/>), the last step's
/// draw list redrawn every frame. World sprites and GUI sprites go to two draw stages; the live shockwaves'
/// gradient quads (<see cref="ShockwaveQuads"/>) go to a third, alpha-blended stage drawn into the gradient buffer.
/// Every frame the
/// <see cref="PassPlanner"/> lists the effects passes for the step's <see cref="RenderState"/> and the
/// <see cref="RenderPipeline"/> runs them: the world into gameRT (cleared black), then pp, the frame-feedback combine (ping-pong
/// alt[0]/alt[1]), the CRT (crtlit then the curved mesh) when it is on, and the GUI drawn last over the CRT output
/// (only an ALL-mode shockwave pass may follow it). Frame capture reads the pipeline's 800×600 outRT, which is then
/// copied straight to the window. The app starts on Click To Play (<see cref="RunnyGame"/>: Click To Play → splash →
/// main); with <c>RUNNY_DEBUG=1</c> the <see cref="SmokeScene"/> comes first and Tab cycles the scenes
/// (<see cref="DebugSettings"/>), and the CRT is turned on (<see cref="ApplyDebugEffects"/>), so the smoke scene is
/// drawn through the CRT path. If the audio device can't start,
/// the game runs silent (<see cref="SoundStartup"/>). The global random stream is a <see cref="Mulberry32"/> seeded
/// from RUNNY_SEED, else from the OS (<see cref="SeedSettings"/>), before any scene exists. The screen-effect state
/// (<see cref="Effects"/>) is updated once per step in the loop's effects hook, after the scene's Update.
/// </summary>
public sealed class RunnyApp : IApplication
{
    private readonly GameCamera _gameCamera = new();

    // The screen-effect state machine (effects.js); its RenderState is what the render passes read.
    private readonly Effects _effects = new();

    private readonly DebugSettings _debug = DebugSettings.FromEnvironment();

    private SoundStartup _audio = null!;
    private SoundManager _sound = null!;
    private SceneManager _scenes = null!;
    private GameLoop _loop = null!;
    private IRandomSource _random = null!;
    // World sprites and GUI sprites: separate stages, because they go to different targets (effects-fit §1).
    private IDrawStage _worldStage = null!;
    private IDrawStage _guiStage = null!;
    // swDraw: the shockwave gradient quads, drawn into swGradRT (graphics.js:1381-1415).
    private IDrawStage _swStage = null!;
    private ICamera2D _camera = null!;
    private IReadOnlyDictionary<string, BitmapFont> _fonts = null!;
    private SpriteBatch _sprites = null!;
    // A second batch, so the wave quads flush separately from the world/GUI quads.
    private SpriteBatch _waveSprites = null!;
    private Yak2DSpriteRenderer _renderer = null!;
    // The effects pipeline's targets and stages; its OutRT is the 800x600 frame capture reads and the window gets.
    private readonly RenderPipeline _pipeline = new();
    // The combine ping-pong index: write alt[_ping], read alt[1 - _ping]; flipped by the plan only when combine runs.
    private int _ping;
    // GameLoop.Tick counts completed fixed steps; tick N is the state after N steps (tick 60 = one second of logic).
    private readonly FrameCapture _capture = new(CaptureSettings.FromEnvironment());

    // Asset locations, relative to the current directory (Program.cs sets it to AppContext.BaseDirectory).
    // Shared with AssetPathTests, which checks them against the build output.
    public const string TextureFolderRoot = "assets/textures";
    public const string FontFolder = "assets/fonts";
    // The original page title (index.html:3).
    public const string WindowTitle = "Runny Scrub";

    public StartupConfig Configure() => CreateStartupConfig();

    // Static so StartupConfigTests can check it without a window.
    public static StartupConfig CreateStartupConfig() => new()
    {
        // Do not remove the update-period settings below. With UpdatePeriodType and
        // FixedOrSmallestUpdateTimeStepInSeconds left at their C# defaults, yak2d calls Update with
        // timeSinceLastUpdateSeconds = 0 every time. FixedStepClock.Advance(0) then returns 0 steps, so no scene
        // logic runs and the tick counter (and frame capture) never moves. A fixed 1/60 s period gives dt = 1/60 per
        // Update, which is exactly one FixedStepClock step.
        UpdatePeriodType = UpdatePeriod.Fixed,
        FixedOrSmallestUpdateTimeStepInSeconds = 1f / 60f,
        ProcessFractionalUpdatesBeforeDraw = false,
        RequireAtleastOneUpdatePerDraw = false,
        SyncToVerticalBlank = true,
        FpsCalculationUpdatePeriod = 1f,
        WindowTitle = WindowTitle,
        // StartupConfig.WindowWidth/WindowHeight are int.
        WindowWidth = (int)CoordinateHelper.Width,
        WindowHeight = (int)CoordinateHelper.Height,
        // Fixed 800x600 until T17 brings scaling and resizing.
        WindowIsResizable = false,
        // Assets are linked into the output under assets/ by the csproj.
        TextureFolderRootName = TextureFolderRoot,
        FontFolder = FontFolder,
    };

    public void OnStartup()
    {
        // No audio device: one line on stderr and a silent backend for the session.
        _audio = SoundStartup.Create(MiniAudioBackend.InitializeContext, () => new MiniAudioBackend(), Console.Error);

        _sound = new SoundManager(_audio.Backend);
        // The table is empty (game.js:43 loads no sound); kept so later sounds load the same way.
        SoundTable.LoadAll(_sound, AppContext.BaseDirectory, Console.Error);

        _fonts = GameFonts.Load(AppContext.BaseDirectory);
        _sprites = new SpriteBatch(_fonts);
        _waveSprites = new SpriteBatch(_fonts);

        // Seeded before any scene exists, so RUNNY_SEED=12345 matches the reference stream from the first step.
        _random = new Mulberry32(SeedSettings.FromEnvironment().Seed ?? SeedSettings.RandomSeed());
        _scenes = new SceneManager(CreateScenes(_sprites, _effects, _gameCamera, _random, _debug.Enabled));
        var input = new StepInput(AutoclickSettings.FromEnvironment().Ticks, InputScriptSettings.FromEnvironment().Events);
        // While a listed tick awaits its read-back no step runs, so tick_N.png is step N's draw list.
        _loop = new GameLoop(_scenes, _sound, _gameCamera, input, _capture.OnTick, () => _capture.AwaitingRender);
        // graphics.update (sfx.update) after game.update every step (core.js:378-386).
        _loop.Effects = _effects.Update;
        ApplyDebugEffects(_effects, _debug.Enabled);
    }

    /// <summary>
    /// With <c>RUNNY_DEBUG=1</c>: the CRT is on, so the smoke scene's world sprite goes through gameRT → pp → combine →
    /// crtlit → crtMesh → outRT, with its GUI text drawn last over the CRT. The JS default is off
    /// (<c>graphics.js:75</c>); the game scenes turn it on through the <see cref="EffectsController"/> presets later.
    /// Takes effect in the state of the next <see cref="Effects.Update"/>.
    /// </summary>
    public static void ApplyDebugEffects(Effects effects, bool debugEnabled)
    {
        if (debugEnabled)
        {
            effects.SetCrtActive(true);
        }
    }

    /// <summary>
    /// The scenes in Tab order. Without debug: the game's screens from <see cref="RunnyGame.Create"/>
    /// (<see cref="ClickToPlayScene"/>, <see cref="SplashScene"/>, <see cref="MainScene"/>), so Click To Play is current
    /// at start. With <paramref name="includeDebugScenes"/> (<c>RUNNY_DEBUG=1</c>): the <see cref="SmokeScene"/> first
    /// (current at start), then the game's screens, so Tab cycles into the game. <paramref name="random"/> is the
    /// global stream the game's screens draw from.
    /// </summary>
    public static IReadOnlyList<IScene> CreateScenes(
        SpriteBatch sprites, Effects effects, GameCamera camera, IRandomSource random, bool includeDebugScenes)
    {
        var game = RunnyGame.Create(effects, camera, random);
        if (includeDebugScenes)
        {
            return new IScene[] { new SmokeScene(sprites) }.Concat(game).ToArray();
        }

        return game;
    }

    /// <summary>
    /// One update's mouse input: every button field comes from yak2d's per-update flags; <see cref="StepInput"/>
    /// latches the edges between steps. Window pixels are game pixels (the window is fixed 800×600). The game reads
    /// only the left button; touch is not ported (Q7).
    /// </summary>
    public static FrameInput SampleInput(IInput input) => new(
        LeftPressed: input.WasMousePressedThisFrame(MouseButton.Left),
        LeftReleased: input.WasMouseReleasedThisFrame(MouseButton.Left),
        LeftHeld: input.IsMouseCurrentlyPressed(MouseButton.Left),
        RightPressed: input.WasMousePressedThisFrame(MouseButton.Right),
        RightReleased: input.WasMouseReleasedThisFrame(MouseButton.Right),
        RightHeld: input.IsMouseCurrentlyPressed(MouseButton.Right),
        MousePosition: input.MousePosition,
        MouseOverWindow: input.IsMouseOverWindow);

    /// <summary>
    /// Debug keys: a Tab release cycles the scenes, only with <c>RUNNY_DEBUG=1</c>. The skip is a hard audio cut:
    /// every sound and fade is stopped before the next scene's <c>Enter</c> can start its own sounds.
    /// </summary>
    public static void HandleDebugKeys(bool debugEnabled, bool tabReleased, SceneManager scenes, SoundManager sound)
    {
        if (debugEnabled && tabReleased)
        {
            sound.StopAll();
            scenes.Cycle();
        }
    }

    public bool CreateResources(IServices services)
    {
        _renderer = new Yak2DSpriteRenderer();
        _renderer.LoadTextures(services.Surfaces, TextureFolderRoot);
        _worldStage = services.Stages.CreateDrawStage();
        _guiStage = services.Stages.CreateDrawStage();
        // swDraw: the shockwave gradient quads (graphics.js:1381-1415); Alpha = the JS SRC_ALPHA/ONE_MINUS_SRC_ALPHA.
        _swStage = services.Stages.CreateDrawStage(true, BlendState.Alpha);
        // Virtual resolution 800x600, zoom 1: yak2d world/screen then matches the game's world pixels.
        _camera = services.Cameras.CreateCamera2D((uint)CoordinateHelper.Width, (uint)CoordinateHelper.Height, 1f);
        // Targets, shader stages, the CRT mesh and its camera, once; the shadow mask and the white 1×1 (pp's idle wave
        // input) are the texture table's.
        _pipeline.CreateResources(services, _renderer.Texture("shadowmask"), _renderer.Texture("whitepixel"));
        _capture.CreateResources(services);

        if (!_scenes.Started)
        {
            _scenes.Start();
        }

        return true;
    }

    public void ProcessMessage(FrameworkMessage msg, IServices services)
    {
    }

    public bool Update(IServices services, float timeSinceLastUpdateSeconds)
    {
        // MiniAudioEx requires AudioContext.Update() every frame (skipped when the device didn't start).
        _audio.Update(MiniAudioBackend.UpdateContext);

        // Whole fixed steps in the original order (core.js:378-386); see GameLoop.
        _loop.Frame(timeSinceLastUpdateSeconds, SampleInput(services.Input));

        // Debug: cycle scenes (RUNNY_DEBUG=1 only).
        HandleDebugKeys(_debug.Enabled, services.Input.WasKeyReleasedThisFrame(KeyCode.Tab), _scenes, _sound);

        // False ends the yak2d loop: only once the last capture is written and RUNNY_SHOT_EXIT=1.
        return !_capture.ExitRequested;
    }

    public void PreDrawing(IServices services, float timeSinceLastDrawSeconds, float timeSinceLastUpdateSeconds)
    {
        // The render camera as the drawn list's step left it; GUI (screen-space) quads ignore it.
        services.Cameras.SetCamera2DFocusAndZoom(_camera, _loop.Requests.CameraPosition, _loop.Requests.CameraZoom);
        // The crtlit, pp and combine uniform blocks (std140) from the step's effect state.
        _pipeline.PreDrawing(services, _effects.State);
    }

    public void Drawing(
        IDrawing drawing,
        IFps fps,
        IInput input,
        ICoordinateTransforms transforms,
        float timeSinceLastDrawSeconds,
        float timeSinceLastUpdateSeconds)
    {
        // The last step's requests, redrawn every frame (a frame with no step draws the same list again).
        _loop.Requests.ReplayInto(_sprites);
        _scenes.Current.Draw(new SceneDrawContext(drawing, input, _worldStage, _sound));
        // The scene's sprite and text requests, sorted and given unique depths, go out after it has drawn: world
        // quads to the world stage, GUI quads to the GUI stage.
        _renderer.Submit(drawing, _worldStage, _guiStage, _sprites.Flush());

        // The live waves of the drawn step, converted with that step's camera (screen-space waves:
        // graphics.js:2099-2108). Every wave quad is World-space, so all of them go to the swDraw stage.
        _waveSprites.SetCamera(_loop.Requests.CameraPosition, _loop.Requests.CameraZoom);
        ShockwaveQuads.Record(_effects.State, _waveSprites);
        _renderer.Submit(drawing, _swStage, _guiStage, _waveSprites.Flush());
    }

    public void Rendering(IRenderQueue queue, IRenderTarget windowRenderTarget)
    {
        // The passes of graphics.js:1103-1329 for the drawn step's effect state: world → gameRT, pp, combine, CRT, and
        // the GUI last over the effects (renderGUIOverEffects is true in every state).
        var plan = PassPlanner.Plan(_effects.State, _ping);
        _pipeline.Render(queue, plan, _worldStage, _guiStage, _swStage, _camera);
        // graphics.js:1855-1869: the ping-pong index flips per rendered frame, only when combine ran.
        _ping = plan.NextPing;
        // Capture reads the 800x600 outRT before the window copy.
        _capture.Rendering(queue, _pipeline.OutRT);
        // The window is 800x600 too: a straight copy.
        queue.Copy(_pipeline.OutRT, windowRenderTarget);
    }

    public void Shutdown()
    {
        _audio.Shutdown(MiniAudioBackend.DeinitializeContext);
    }
}
