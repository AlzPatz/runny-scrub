using Yak2D;
using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Score;
using RunnyScrub.Tools;
// The game's input mode, named explicitly so a same-named yak2d type could never make it ambiguous.
using InputMode = RunnyScrub.Engine.InputMode;

namespace RunnyScrub;

/// <summary>
/// The yak2d application shell: a window titled "Runny Scrub", the logic step in the original update order
/// (<see cref="GameLoop"/>; in normal play once per displayed frame with that frame's dt, in check runs and captures a
/// fixed 60 Hz step, see <see cref="UseVariableStep"/>), the last step's
/// draw list redrawn every frame. World sprites and GUI sprites go to two draw stages; the live shockwaves'
/// gradient quads (<see cref="ShockwaveQuads"/>) go to a third, alpha-blended stage drawn into the gradient buffer.
/// Every frame the
/// <see cref="PassPlanner"/> lists the effects passes for the step's <see cref="RenderState"/> and the
/// <see cref="RenderPipeline"/> runs them: the world into gameRT (cleared black), then pp, the frame-feedback combine (ping-pong
/// alt[0]/alt[1], advanced once per completed fixed step by the <see cref="FeedbackClock"/>, not per rendered frame), the CRT (crtlit then the curved mesh) when it is on, and the GUI drawn last over the CRT output
/// (only an ALL-mode shockwave pass may follow it). Frame capture reads the pipeline's 800×600 outRT before any
/// window copy (<see cref="Present"/>). The window is resizable and the 800×600 picture is scaled into it "sharp
/// bilinear", keeping 4:3 with black bars (<see cref="WindowLayout"/>). F11 or Alt+Enter toggles borderless fullscreen
/// and Esc leaves it (<see cref="NextDisplayState"/>), except during name entry. Input is the mouse plus the keyboard:
/// Space is the left button in game and on Click To Play, presses the default button on menus, and the Set Name
/// screen takes typed keys (<see cref="SampleInput(IInput, WindowLayout, InputMode)"/>, <see cref="KeyToChar"/>), all
/// by the frame-start <see cref="InputMode"/> of the current scene. At start the window grows to the largest whole multiple of
/// 800×600 that fits the monitor's usable area. In a check run (<see cref="WindowSettings.CheckMode"/>) the window
/// stays 800×600 and the fullscreen keys are off. With frame capture on (RUNNY_SHOT_DIR) the step loop runs at most one
/// fixed step per rendered frame (<see cref="FrameCapture.Lockstep"/>, <see cref="FeedbackClock.IsBehind"/>). Nothing is remembered between runs. The app starts on Click To Play (<see cref="RunnyGame"/>: Click To Play → splash →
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
    private readonly Effects _effects;

    // The step's time: variable in normal play, fixed in check runs and captures (UseVariableStep). One instance is
    // shared by the loop (which sets it each frame) and every component that advances by the step.
    private readonly StepTime _time;

    private readonly DebugSettings _debug = DebugSettings.FromEnvironment();
    private readonly WindowSettings _window = WindowSettings.FromEnvironment();

    // The window isn't auto-cleared: it is cleared to black so the letterbox bars are black.
    private static readonly Colour Black = new(0f, 0f, 0f, 1f);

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
    // The frame feedback's clock: the combine pass and the ping-pong index advance once per completed fixed step
    // (graphics.js:1855-1869 swaps once per rAF, and the reference steps one rAF per 1/60 s), not per rendered frame.
    private readonly FeedbackClock _feedback = new();
    // GameLoop.Tick counts completed fixed steps; tick N is the state after N steps (tick 60 = one second of logic).
    // Read once: FrameCapture uses it, and Configure uses it to turn vsync off while capturing.
    private readonly CaptureSettings _captureSettings = CaptureSettings.FromEnvironment();
    private readonly FrameCapture _capture;
    // RUNNY_GRAPHICS_API, read once: the API Configure asks yak2d for (only for checking the OpenGL path; not check mode).
    private readonly GraphicsApi _graphicsApi = GraphicsApiSettings.FromEnvironment();
    // OutRT (800x600, Point sampler) is copied nearest-pixel into _prescaled (800N x 600N, Linear sampler), and
    // _prescaled is copied bilinear into the centred 4:3 _letterbox viewport of the window: "sharp bilinear". The
    // sampler used by a Copy is the source's.
    private IRenderTarget _prescaled = null!;
    private IViewport _letterbox = null!;
    private WindowLayout _layout = WindowLayout.Fit((int)CoordinateHelper.Width, (int)CoordinateHelper.Height);
    // Set when the swapchain is re-created (or resources are made), so PreDrawing rebuilds the viewport.
    private bool _layoutStale;
    // The default size is applied once; a repeated CreateResources must not undo a size the user has chosen since.
    private bool _defaultSizeApplied;
    // Swallows the release of an Esc pressed during name entry (the press was the entry's Cancel).
    private readonly EscapeGuard _escapeGuard = new();

    // Asset locations, relative to the current directory (Program.cs sets it to AppContext.BaseDirectory).
    // Shared with AssetPathTests, which checks them against the build output.
    public const string TextureFolderRoot = "assets/textures";
    public const string FontFolder = "assets/fonts";
    // The original page title (index.html:3).
    public const string WindowTitle = "Runny Scrub";

    public RunnyApp()
    {
        _capture = new FrameCapture(_captureSettings);
        _time = UseVariableStep(_window, _captureSettings) ? StepTime.Variable() : StepTime.Fixed;
        _effects = new Effects { Time = _time };
    }

    public StartupConfig Configure() =>
        CreateStartupConfig(_captureSettings, UseVariableStep(_window, _captureSettings), _graphicsApi);

    /// <summary>
    /// Normal play runs the sim once per displayed frame with that frame's dt (<see cref="StepTime.Variable"/>); a
    /// check run or a capture keeps the fixed 1/60 step (<see cref="StepTime.Fixed"/>).
    /// </summary>
    public static bool UseVariableStep(WindowSettings window, CaptureSettings capture) =>
        !window.CheckMode && !capture.Enabled;

    // The normal-play config (capture off, variable step).
    public static StartupConfig CreateStartupConfig() => CreateStartupConfig(CaptureSettings.Disabled, variableStep: true);

    // Static so StartupConfigTests can check it without a window. graphicsApi is RUNNY_GRAPHICS_API
    // (GraphicsApiSettings); the default leaves the choice to yak2d.
    public static StartupConfig CreateStartupConfig(
        CaptureSettings capture, bool variableStep, GraphicsApi graphicsApi = GraphicsApi.SystemDefault) => new()
    {
        // Do not remove the update-period settings below. With UpdatePeriodType and
        // FixedOrSmallestUpdateTimeStepInSeconds left at their C# defaults, yak2d calls Update with
        // timeSinceLastUpdateSeconds = 0 every time. FixedStepClock.Advance(0) then returns 0 steps, so no scene
        // logic runs and the tick counter (and frame capture) never moves. A fixed 1/60 s period gives dt = 1/60 per
        // Update, which is exactly one FixedStepClock step. Variable (normal play): one Update per displayed frame
        // with its real dt, one step each; 1/500 s is the floor (yak2d skips an update shorter than 2 ms and carries
        // the time over to the next one).
        UpdatePeriodType = variableStep ? UpdatePeriod.Variable : UpdatePeriod.Fixed,
        FixedOrSmallestUpdateTimeStepInSeconds = variableStep ? 1f / 500f : 1f / 60f,
        ProcessFractionalUpdatesBeforeDraw = false,
        RequireAtleastOneUpdatePerDraw = false,
        // Vsync off while capturing: lockstep ties each step to a presented frame, and GNOME throttles the present of
        // a hidden or occluded window to 1 Hz, so a vsynced capture crawls at 1 step/s. Normal play keeps vsync.
        SyncToVerticalBlank = variableStep || !capture.Enabled,
        FpsCalculationUpdatePeriod = 1f,
        WindowTitle = WindowTitle,
        // StartupConfig.WindowWidth/WindowHeight are int.
        WindowWidth = (int)CoordinateHelper.Width,
        WindowHeight = (int)CoordinateHelper.Height,
        // The start size stays 800x600; CreateResources grows it to the default size outside check runs.
        WindowIsResizable = true,
        // Assets are linked into the output under assets/ by the csproj.
        TextureFolderRootName = TextureFolderRoot,
        FontFolder = FontFolder,
        PreferredGraphicsApi = graphicsApi,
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
        // The local score board and this install's token (the start box asks the board for the personal best). If
        // the data folder can't be used, one stderr line and the game runs without a board (an instant empty reply).
        // The player name (A6) lives in the file "name" next to the token; a failed save is one stderr line.
        IScoreBoard? board = null;
        var token = "";
        string? playerName = null;
        Action<string>? savePlayerName = null;
        try
        {
            var folder = LocalFileScoreBoard.DefaultFolder();
            token = InstallToken.LoadOrCreate(folder);
            board = new LocalFileScoreBoard(folder);
            playerName = PlayerNameFile.Load(folder);
            savePlayerName = name =>
            {
                try
                {
                    PlayerNameFile.Save(folder, name);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"Name not saved: {e.Message}");
                }
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Score board unavailable, playing without it: {e.Message}");
        }

        // The tuning profile (docs/tuning.md): Original in check runs and with RUNNY_TUNING=original, else Default
        // overlaid by runny-tuning.json next to the executable. The grey amount is set once, here.
        var tuning = ChooseTuning(_window, Environment.GetEnvironmentVariables(), ReadTuningFile, Console.Error);
        _effects.GrayscaleAmount = tuning.GrayscaleAmount;

        var recorder = new InputRecorder();
        _scenes = new SceneManager(CreateScenes(_sprites, _effects, _gameCamera, _random, _debug.Enabled, board, token,
            recorder, playerName, savePlayerName, tuning, _time));
        var input = new StepInput(AutoclickSettings.FromEnvironment().Ticks, InputScriptSettings.FromEnvironment().Events);
        // While a listed tick awaits its read-back no step runs, so tick_N.png is step N's draw list. In capture runs
        // (lockstep) no step runs either while the last completed step has not been rendered, so the feedback advances
        // once per step with that step's own state (k ≤ 1 in FeedbackClock), as the reference's one render per step.
        _loop = new GameLoop(
            _scenes, _sound, _gameCamera, input, _capture.OnTick,
            () => _capture.AwaitingRender || (_capture.Lockstep && _feedback.IsBehind(_loop.Tick)),
            time: _time);
        // The input recorder sits right after each step's input is consumed (survey §7).
        _loop.OnInput = recorder.Record;
        // graphics.update (sfx.update) after game.update every step (core.js:378-386).
        _loop.Effects = _effects.Update;
        ApplyDebugEffects(_effects, _debug.Enabled);
    }

    /// <summary>
    /// Which tuning profile a run uses (docs/tuning.md), in order: a check run (<see cref="WindowSettings.CheckMode"/>)
    /// gets <see cref="Tuning.Original"/> without calling <paramref name="readFile"/>; else RUNNY_TUNING=original
    /// (<see cref="TuningSettings"/>) gets Original without calling it either; else <see cref="Tuning.Default"/>,
    /// overlaid by the text <paramref name="readFile"/> returns (null: no file, silent) through
    /// <see cref="TuningFile.Load"/>, whose rejections go to <paramref name="err"/>. Static and pure so it is tested
    /// without a window.
    /// </summary>
    public static Tuning ChooseTuning(
        WindowSettings window, System.Collections.IDictionary env, Func<string?> readFile, TextWriter err)
    {
        if (window.CheckMode)
        {
            return Tuning.Original;
        }

        if (TuningSettings.Parse(env).ForceOriginal)
        {
            return Tuning.Original;
        }

        var text = readFile();
        return text is null ? Tuning.Default : TuningFile.Load(text, Tuning.Default, err);
    }

    /// <summary>
    /// <c>runny-tuning.json</c> from <see cref="AppContext.BaseDirectory"/>: null when it doesn't exist (silent), its
    /// text otherwise; a file that exists but can't be read is one stderr line and null. Never writes.
    /// </summary>
    private static string? ReadTuningFile()
    {
        var path = Path.Combine(AppContext.BaseDirectory, TuningFile.FileName);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"{TuningFile.FileName} not read, using the defaults: {e.Message}");
            return null;
        }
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
    /// global stream the game's screens draw from. <paramref name="scoreBoard"/>, <paramref name="installToken"/> and
    /// <paramref name="recorder"/> go to the game logic (<see cref="RunnyGame.Create"/>), <paramref name="playerName"/>
    /// and <paramref name="savePlayerName"/> to the director's name entry. <paramref name="tuning"/> goes to the main
    /// screen's world (null: <see cref="Tuning.Original"/>).
    /// </summary>
    public static IReadOnlyList<IScene> CreateScenes(
        SpriteBatch sprites,
        Effects effects,
        GameCamera camera,
        IRandomSource random,
        bool includeDebugScenes,
        IScoreBoard? scoreBoard = null,
        string installToken = "",
        InputRecorder? recorder = null,
        string? playerName = null,
        Action<string>? savePlayerName = null,
        Tuning? tuning = null,
        StepTime? time = null)
    {
        var game = RunnyGame.Create(effects, camera, random, sprites, scoreBoard, installToken, recorder, playerName,
            savePlayerName, tuning, time);
        if (includeDebugScenes)
        {
            return new IScene[] { new SmokeScene(sprites) }.Concat(game).ToArray();
        }

        return game;
    }

    /// <summary>
    /// One update's mouse input in <see cref="InputMode.Menu"/> (no Space merge); see
    /// <see cref="SampleInput(IInput, WindowLayout, InputMode)"/>.
    /// </summary>
    public static FrameInput SampleInput(IInput input, WindowLayout layout) =>
        SampleInput(input, layout, InputMode.Menu);

    /// <summary>
    /// One update's input: every mouse button field comes from yak2d's per-update flags; <see cref="StepInput"/>
    /// latches the edges between steps. The real mouse is mapped from window pixels to game pixels through the
    /// letterbox (<see cref="WindowLayout.WindowToGame"/>); a pointer in a black bar is "not over the window" (not
    /// clamped), so a click there is ignored like a click outside the window. The game reads only the left button;
    /// touch is not ported (Q7). In <see cref="InputMode.Game"/> (in game and on Click To Play) Space is ORed into the
    /// three left fields, before the input recorder sees them, so a held Space is a held button (long jump) and the
    /// replay log can't tell them apart. The mouse and Space edges are ORed: a Space release while the mouse button is
    /// still down gives <c>LeftReleased</c> with <c>LeftHeld</c> still true. That is harmless (every site acts on the
    /// release alone, the jump on the held) and is not suppressed. On menus and on the Set Name screen Space is not
    /// merged; the keys pressed this frame go to <see cref="FrameInput.TypedKeys"/> instead
    /// (<see cref="TypedKeysThisFrame"/>).
    /// </summary>
    public static FrameInput SampleInput(IInput input, WindowLayout layout, InputMode mode)
    {
        var (game, inside) = layout.WindowToGame(input.MousePosition);
        var leftPressed = input.WasMousePressedThisFrame(MouseButton.Left);
        var leftReleased = input.WasMouseReleasedThisFrame(MouseButton.Left);
        var leftHeld = input.IsMouseCurrentlyPressed(MouseButton.Left);
        if (mode == InputMode.Game)
        {
            leftPressed |= input.WasKeyPressedThisFrame(KeyCode.Space);
            leftReleased |= input.WasKeyReleasedThisFrame(KeyCode.Space);
            leftHeld |= input.IsKeyCurrentlyPressed(KeyCode.Space);
        }

        return new FrameInput(
            LeftPressed: leftPressed,
            LeftReleased: leftReleased,
            LeftHeld: leftHeld,
            RightPressed: input.WasMousePressedThisFrame(MouseButton.Right),
            RightReleased: input.WasMouseReleasedThisFrame(MouseButton.Right),
            RightHeld: input.IsMouseCurrentlyPressed(MouseButton.Right),
            MousePosition: game,
            MouseOverWindow: input.IsMouseOverWindow && inside,
            TypedKeys: TypedKeysThisFrame(input, mode));
    }

    // Every key that can map to a character (KeyToChar), in the order a frame's presses are queued.
    private static readonly KeyCode[] TypedKeyCodes =
    [
        KeyCode.A, KeyCode.B, KeyCode.C, KeyCode.D, KeyCode.E, KeyCode.F, KeyCode.G, KeyCode.H, KeyCode.I,
        KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.M, KeyCode.N, KeyCode.O, KeyCode.P, KeyCode.Q, KeyCode.R,
        KeyCode.S, KeyCode.T, KeyCode.U, KeyCode.V, KeyCode.W, KeyCode.X, KeyCode.Y, KeyCode.Z,
        KeyCode.Number0, KeyCode.Number1, KeyCode.Number2, KeyCode.Number3, KeyCode.Number4,
        KeyCode.Number5, KeyCode.Number6, KeyCode.Number7, KeyCode.Number8, KeyCode.Number9,
        KeyCode.Keypad0, KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4,
        KeyCode.Keypad5, KeyCode.Keypad6, KeyCode.Keypad7, KeyCode.Keypad8, KeyCode.Keypad9,
        KeyCode.Space, KeyCode.BackSpace, KeyCode.Enter, KeyCode.KeypadEnter, KeyCode.Escape,
    ];

    /// <summary>The keys <see cref="TypedKeysThisFrame"/> asks about, in queue order.</summary>
    public static IReadOnlyList<KeyCode> TypedKeyTable => TypedKeyCodes;

    /// <summary>
    /// A key as a typed character, by key position (no Shift, Caps Lock or layout awareness; no repeat). In
    /// <see cref="InputMode.Game"/> nothing maps. In <see cref="InputMode.Menu"/> only Space maps, to <c>' '</c> (the
    /// screen's default button). In <see cref="InputMode.TextEntry"/>: A-Z → <c>'A'</c>-<c>'Z'</c>, the number row and
    /// the keypad digits → <c>'0'</c>-<c>'9'</c>, Space → <c>'_'</c>, Backspace → <c>'\b'</c> (DEL), Enter (only
    /// with neither Alt held: Alt+Enter is the fullscreen toggle) and keypad Enter → <c>'\n'</c> (O.K.), Esc →
    /// <c>'\x1b'</c> (Cancel). Anything else is null.
    /// </summary>
    public static char? KeyToChar(KeyCode key, bool altHeld, InputMode mode)
    {
        switch (mode)
        {
            case InputMode.Menu:
                return key == KeyCode.Space ? ' ' : null;
            case InputMode.TextEntry:
                break;
            default:
                return null;
        }

        switch (key)
        {
            case KeyCode.A: return 'A';
            case KeyCode.B: return 'B';
            case KeyCode.C: return 'C';
            case KeyCode.D: return 'D';
            case KeyCode.E: return 'E';
            case KeyCode.F: return 'F';
            case KeyCode.G: return 'G';
            case KeyCode.H: return 'H';
            case KeyCode.I: return 'I';
            case KeyCode.J: return 'J';
            case KeyCode.K: return 'K';
            case KeyCode.L: return 'L';
            case KeyCode.M: return 'M';
            case KeyCode.N: return 'N';
            case KeyCode.O: return 'O';
            case KeyCode.P: return 'P';
            case KeyCode.Q: return 'Q';
            case KeyCode.R: return 'R';
            case KeyCode.S: return 'S';
            case KeyCode.T: return 'T';
            case KeyCode.U: return 'U';
            case KeyCode.V: return 'V';
            case KeyCode.W: return 'W';
            case KeyCode.X: return 'X';
            case KeyCode.Y: return 'Y';
            case KeyCode.Z: return 'Z';
            case KeyCode.Number0:
            case KeyCode.Keypad0: return '0';
            case KeyCode.Number1:
            case KeyCode.Keypad1: return '1';
            case KeyCode.Number2:
            case KeyCode.Keypad2: return '2';
            case KeyCode.Number3:
            case KeyCode.Keypad3: return '3';
            case KeyCode.Number4:
            case KeyCode.Keypad4: return '4';
            case KeyCode.Number5:
            case KeyCode.Keypad5: return '5';
            case KeyCode.Number6:
            case KeyCode.Keypad6: return '6';
            case KeyCode.Number7:
            case KeyCode.Keypad7: return '7';
            case KeyCode.Number8:
            case KeyCode.Keypad8: return '8';
            case KeyCode.Number9:
            case KeyCode.Keypad9: return '9';
            case KeyCode.Space: return '_';
            case KeyCode.BackSpace: return '\b';
            case KeyCode.Enter: return altHeld ? null : '\n';
            case KeyCode.KeypadEnter: return '\n';
            case KeyCode.Escape: return '\x1b';
            default: return null;
        }
    }

    /// <summary>
    /// The keys pressed this frame (press, not release) as characters (<see cref="KeyToChar"/>), in
    /// <see cref="TypedKeyTable"/> order; across frames <see cref="StepInput"/> keeps the order.
    /// </summary>
    public static string TypedKeysThisFrame(IInput input, InputMode mode)
    {
        if (mode == InputMode.Game)
        {
            return "";
        }

        var altHeld = input.IsKeyCurrentlyPressed(KeyCode.AltLeft) || input.IsKeyCurrentlyPressed(KeyCode.AltRight);
        var typed = new System.Text.StringBuilder();
        foreach (var code in TypedKeyCodes)
        {
            if (input.WasKeyPressedThisFrame(code) && KeyToChar(code, altHeld, mode) is { } c)
            {
                typed.Append(c);
            }
        }

        return typed.ToString();
    }

    /// <summary>
    /// The fullscreen keys: F11 released, or Enter released while either Alt is held, toggles between borderless
    /// fullscreen and <see cref="DisplayState.Normal"/>; Esc released in borderless fullscreen goes back to Normal,
    /// except while <paramref name="textEntryActive"/> (Esc is the name entry's Cancel there; F11 and Alt+Enter still
    /// toggle). Anything else, or a check run, gives null (no change). Exclusive fullscreen is never chosen.
    /// </summary>
    public static DisplayState? NextDisplayState(
        DisplayState current, bool f11Released, bool enterReleased, bool altHeld, bool escReleased, bool checkMode,
        bool textEntryActive = false)
    {
        if (checkMode)
        {
            return null;
        }

        if (f11Released || (enterReleased && altHeld))
        {
            return current == DisplayState.BorderlessFullScreen ? DisplayState.Normal : DisplayState.BorderlessFullScreen;
        }

        if (escReleased && !textEntryActive && current == DisplayState.BorderlessFullScreen)
        {
            return DisplayState.Normal;
        }

        return null;
    }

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
        _prescaled = services.Surfaces.CreateRenderTarget(
            (uint)_layout.IntermediateWidth, (uint)_layout.IntermediateHeight, false, SamplerType.Linear, 1);
        _letterbox = services.Stages.CreateViewport((uint)_layout.X, (uint)_layout.Y, (uint)_layout.W, (uint)_layout.H);
        _layoutStale = true;

        // Default size: the largest whole multiple of 800x600 that fits the monitor's usable area, once, never in a
        // check run. If the monitor can't be queried the window stays 800x600. Nothing is written to disk.
        if (!_window.CheckMode && !_defaultSizeApplied)
        {
            _defaultSizeApplied = true;
            SetMinimumWindowSize();
            var display = services.Display;
            var bounds = UsableBoundsForWindow(
                display.WindowPositionX,
                display.WindowPositionY,
                (int)display.WindowResolutionWidth,
                (int)display.WindowResolutionHeight);
            if (bounds is { } b)
            {
                var n = WindowLayout.DefaultScale(b.W, b.H);
                var w = (int)CoordinateHelper.Width * n;
                var h = (int)CoordinateHelper.Height * n;
                display.SetWindowResolution((uint)w, (uint)h);
                // Under Wayland the compositor may ignore the position.
                display.WindowPositionX = b.X + ((b.W - w) / 2);
                display.WindowPositionY = b.Y + ((b.H - h) / 2);
            }
        }

        if (!_scenes.Started)
        {
            _scenes.Start();
        }

        return true;
    }

    /// <summary>
    /// Sets the SDL window's minimum size to <see cref="WindowLayout.MinWindowWidth"/>×<see cref="WindowLayout.MinWindowHeight"/>
    /// in SDL window units (yak2d has no window-size API), so a corner drag can't shrink the window to nothing.
    /// SDL numbers windows from 1 and this app has one, so the first non-null window for ids 1..8 is used. Called only
    /// from <see cref="CreateResources"/>, after the window exists. Any failure (no window, exception) is silent: the
    /// game then runs without a minimum. The default size is never below the minimum (DefaultScale is at least 1, so
    /// at least 800×600), so it needs no clamp.
    /// </summary>
    private static unsafe void SetMinimumWindowSize()
    {
        try
        {
            var sdl = global::Silk.NET.SDL.SdlProvider.SDL.Value;
            for (uint id = 1; id <= 8; id++)
            {
                var window = sdl.GetWindowFromID(id);
                if (window != null)
                {
                    sdl.SetWindowMinimumSize(window, WindowLayout.MinWindowWidth, WindowLayout.MinWindowHeight);
                    return;
                }
            }
        }
        catch
        {
            // Silent by design: no minimum size.
        }
    }

    /// <summary>
    /// The usable area of the monitor holding the window's centre, else display 0, from SDL (yak2d has no
    /// monitor API), in the SDL/X11 window's own pixel units (under Wayland via Xwayland that is Xwayland's scaled
    /// space, not the panel's pixels), clamped to that monitor's bounds by <see cref="WindowLayout.ClampToDisplay"/>.
    /// Called only from <see cref="CreateResources"/>, after the window exists. Any failure or exception gives null.
    /// </summary>
    private static (int X, int Y, int W, int H)? UsableBoundsForWindow(int windowX, int windowY, int windowW, int windowH)
    {
        try
        {
            var sdl = global::Silk.NET.SDL.SdlProvider.SDL.Value;
            var count = sdl.GetNumVideoDisplays();
            if (count < 1)
            {
                return null;
            }

            var cx = windowX + (windowW / 2);
            var cy = windowY + (windowH / 2);
            var chosen = 0;
            for (var i = 0; i < count; i++)
            {
                var rect = default(global::Silk.NET.Maths.Rectangle<int>);
                if (sdl.GetDisplayBounds(i, ref rect) == 0
                    && cx >= rect.Origin.X && cx < rect.Origin.X + rect.Size.X
                    && cy >= rect.Origin.Y && cy < rect.Origin.Y + rect.Size.Y)
                {
                    chosen = i;
                    break;
                }
            }

            var usable = default(global::Silk.NET.Maths.Rectangle<int>);
            if (sdl.GetDisplayUsableBounds(chosen, ref usable) != 0)
            {
                return null;
            }

            var bounds = default(global::Silk.NET.Maths.Rectangle<int>);
            if (sdl.GetDisplayBounds(chosen, ref bounds) != 0)
            {
                return null;
            }

            // Under X11 the usable area can span every monitor; keep only the chosen display's part of it.
            return WindowLayout.ClampToDisplay(
                (usable.Origin.X, usable.Origin.Y, usable.Size.X, usable.Size.Y),
                (bounds.Origin.X, bounds.Origin.Y, bounds.Size.X, bounds.Size.Y));
        }
        catch
        {
            return null;
        }
    }

    public void ProcessMessage(FrameworkMessage msg, IServices services)
    {
        // yak2d resizes the swapchain itself after a resize or display-state change; rebuild the letterbox for it.
        if (msg == FrameworkMessage.SwapChainFramebufferReCreated)
        {
            _layoutStale = true;
        }
    }

    public bool Update(IServices services, float timeSinceLastUpdateSeconds)
    {
        // MiniAudioEx requires AudioContext.Update() every frame (skipped when the device didn't start).
        _audio.Update(MiniAudioBackend.UpdateContext);

        // The keyboard's meaning (menu / in game / name entry) is decided once per frame, here at frame start, from the
        // current scene's state before any step runs. A frame that runs zero or two steps uses this frame-start mode:
        // its keys are sampled under it, the first step consumes them and a second step sees none.
        var mode = _scenes.Current.InputMode;
        var textEntry = mode == InputMode.TextEntry;

        // Whole fixed steps in the original order (core.js:378-386); see GameLoop.
        _loop.Frame(timeSinceLastUpdateSeconds, SampleInput(services.Input, _layout, mode));

        // Debug: cycle scenes (RUNNY_DEBUG=1 only).
        HandleDebugKeys(_debug.Enabled, services.Input.WasKeyReleasedThisFrame(KeyCode.Tab), _scenes, _sound);

        // F11 / Alt+Enter / Esc: borderless fullscreen (off in check runs). Esc during name entry is Cancel: it never
        // leaves fullscreen, and the release of an Esc pressed during name entry is swallowed (EscapeGuard).
        var input = services.Input;
        var escReleased = _escapeGuard.FilterRelease(
            input.WasKeyPressedThisFrame(KeyCode.Escape), input.WasKeyReleasedThisFrame(KeyCode.Escape), textEntry);
        var next = NextDisplayState(
            services.Display.DisplayState,
            input.WasKeyReleasedThisFrame(KeyCode.F11),
            input.WasKeyReleasedThisFrame(KeyCode.Enter),
            input.IsKeyCurrentlyPressed(KeyCode.AltLeft) || input.IsKeyCurrentlyPressed(KeyCode.AltRight),
            escReleased,
            _window.CheckMode,
            textEntryActive: textEntry);
        if (next is { } state)
        {
            services.Display.SetDisplayState(state);
        }

        // False ends the yak2d loop: only once the last capture is written and RUNNY_SHOT_EXIT=1.
        return !_capture.ExitRequested;
    }

    public void PreDrawing(IServices services, float timeSinceLastDrawSeconds, float timeSinceLastUpdateSeconds)
    {
        // Refit the letterbox when the window size changed or the swapchain was re-created; the prescale target is
        // rebuilt only when its whole-number multiple N changes. The camera and the pipeline's targets stay 800x600.
        var w = (int)services.Display.WindowResolutionWidth;
        var h = (int)services.Display.WindowResolutionHeight;
        if (_layoutStale || w != _layout.WindowWidth || h != _layout.WindowHeight)
        {
            var next = WindowLayout.Fit(w, h);
            services.Stages.DestroyViewport(_letterbox);
            _letterbox = services.Stages.CreateViewport((uint)next.X, (uint)next.Y, (uint)next.W, (uint)next.H);
            if (next.N != _layout.N)
            {
                services.Surfaces.DestroySurface(_prescaled);
                _prescaled = services.Surfaces.CreateRenderTarget(
                    (uint)next.IntermediateWidth, (uint)next.IntermediateHeight, false, SamplerType.Linear, 1);
            }

            _layout = next;
            _layoutStale = false;
        }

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
        // The feedback advances once per completed fixed step (graphics.js:1855-1869, one swap per rAF; yak2d draws on
        // a loop decoupled from the update): a render with no new step re-runs the same plan at the same index, a render
        // after k steps runs k plans (capped), see FeedbackClock. Splash, main and game all go through this path.
        foreach (var plan in _feedback.PlansForRender(_effects.State, _loop.Tick))
        {
            _pipeline.Render(queue, plan, _worldStage, _guiStage, _swStage, _camera);
        }

        Present(queue, _capture, _pipeline.OutRT, _prescaled, _letterbox, windowRenderTarget);
    }

    /// <summary>
    /// The end of every frame: capture reads the 800×600 <paramref name="outRT"/> first, before any window copy, so
    /// shots are 800×600 whatever the window size; then the window is cleared black (the bars), outRT is copied
    /// nearest-pixel into <paramref name="prescaled"/> (outRT's Point sampler: 800N×600N), and prescaled is copied
    /// bilinear (its Linear sampler) into the centred 4:3 <paramref name="letterbox"/> viewport of the window. Static so
    /// the capture wiring can be tested with fakes (CaptureWiringTests).
    /// </summary>
    public static void Present(
        IRenderQueue queue,
        FrameCapture capture,
        IRenderTarget outRT,
        IRenderTarget prescaled,
        IViewport letterbox,
        IRenderTarget window)
    {
        capture.Rendering(queue, outRT);
        queue.ClearColour(window, Black);
        queue.Copy(outRT, prescaled);
        queue.SetViewport(letterbox);
        queue.Copy(prescaled, window);
        queue.RemoveViewport();
    }

    public void Shutdown()
    {
        _audio.Shutdown(MiniAudioBackend.DeinitializeContext);
    }
}
