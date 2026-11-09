using Yak2D;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Tools;

namespace RunnyScrub;

/// <summary>
/// The yak2d application shell: a fixed 800×600 window titled "Runny Scrub" (scaling, resizing and fullscreen come in
/// T17), black clear, a fixed 60 Hz logic step in the original update order (<see cref="GameLoop"/>), the last step's
/// draw list redrawn every frame. World sprites and GUI sprites go to two draw stages; both are drawn into one
/// 800×600 offscreen target (world first, a depth clear, then GUI over it), which frame capture reads and which is
/// copied straight to the window. The app starts on Click To Play (<see cref="RunnyGame"/>: Click To Play → splash →
/// main); with <c>RUNNY_DEBUG=1</c> the <see cref="SmokeScene"/> comes first and Tab cycles the scenes
/// (<see cref="DebugSettings"/>). If the audio device can't start,
/// the game runs silent (<see cref="SoundStartup"/>). The global random stream is a <see cref="Mulberry32"/> seeded
/// from RUNNY_SEED, else from the OS (<see cref="SeedSettings"/>), before any scene exists. The screen-effect state
/// (<see cref="Effects"/>) is updated once per step in the loop's effects hook, after the scene's Update.
/// </summary>
public sealed class RunnyApp : IApplication
{
    private static readonly Colour ClearColour = new(0f, 0f, 0f, 1f);

    private readonly GameCamera _gameCamera = new();

    // The screen-effect state machine (effects.js); its RenderState is what the render passes read.
    private readonly Effects _effects = new();

    private readonly DebugSettings _debug = DebugSettings.FromEnvironment();

    private SoundStartup _audio = null!;
    private SoundManager _sound = null!;
    private SceneManager _scenes = null!;
    private GameLoop _loop = null!;
    private IRandomSource _random = null!;
    // World sprites and GUI sprites: separate stages, because T4 sends them to different targets (effects-fit §1).
    private IDrawStage _worldStage = null!;
    private IDrawStage _guiStage = null!;
    private ICamera2D _camera = null!;
    private IReadOnlyDictionary<string, BitmapFont> _fonts = null!;
    private SpriteBatch _sprites = null!;
    private Yak2DSpriteRenderer _renderer = null!;
    // The scene is drawn here at 800x600 (Point sampler); capture reads it back from here, then it is copied to the
    // window.
    private IRenderTarget _offscreen = null!;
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

        // Seeded before any scene exists, so RUNNY_SEED=12345 matches the reference stream from the first step.
        _random = new Mulberry32(SeedSettings.FromEnvironment().Seed ?? SeedSettings.RandomSeed());
        _scenes = new SceneManager(CreateScenes(_sprites, _effects, _gameCamera, _debug.Enabled));
        var input = new StepInput(AutoclickSettings.FromEnvironment().Ticks, InputScriptSettings.FromEnvironment().Events);
        // While a listed tick awaits its read-back no step runs, so tick_N.png is step N's draw list.
        _loop = new GameLoop(_scenes, _sound, _gameCamera, input, _capture.OnTick, () => _capture.AwaitingRender);
        // graphics.update (sfx.update) after game.update every step (core.js:378-386).
        _loop.Effects = _effects.Update;
    }

    /// <summary>
    /// The scenes in Tab order. Without debug: the game's screens from <see cref="RunnyGame.Create"/>
    /// (<see cref="ClickToPlayScene"/>, <see cref="SplashScene"/>, <see cref="MainScene"/>), so Click To Play is current
    /// at start. With <paramref name="includeDebugScenes"/> (<c>RUNNY_DEBUG=1</c>): the <see cref="SmokeScene"/> first
    /// (current at start), then the game's screens, so Tab cycles into the game.
    /// </summary>
    public static IReadOnlyList<IScene> CreateScenes(
        SpriteBatch sprites, Effects effects, GameCamera camera, bool includeDebugScenes)
    {
        var game = RunnyGame.Create(effects, camera);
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
        // Virtual resolution 800x600, zoom 1: yak2d world/screen then matches the game's world pixels.
        _camera = services.Cameras.CreateCamera2D((uint)CoordinateHelper.Width, (uint)CoordinateHelper.Height, 1f);
        _offscreen = services.Surfaces.CreateRenderTarget(
            (uint)CoordinateHelper.Width, (uint)CoordinateHelper.Height, false, SamplerType.Point, 1);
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
    }

    public void Rendering(IRenderQueue queue, IRenderTarget windowRenderTarget)
    {
        queue.ClearColour(_offscreen, ClearColour);
        queue.ClearDepth(_offscreen);
        queue.Draw(_worldStage, _camera, _offscreen);
        // Both stages still target the one offscreen; T4 (effects-fit §1 row 1) splits the targets. The depth clear
        // between them is the JS GUI pass's gl.clear(DEPTH_BUFFER_BIT) (graphics.js:1601): GUI always over world.
        queue.ClearDepth(_offscreen);
        queue.Draw(_guiStage, _camera, _offscreen);
        // Capture reads the 800x600 _offscreen before the window copy.
        _capture.Rendering(queue, _offscreen);
        // The window is 800x600 too: a straight copy.
        queue.Copy(_offscreen, windowRenderTarget);
    }

    public void Shutdown()
    {
        _audio.Shutdown(MiniAudioBackend.DeinitializeContext);
    }
}
