using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using RunnyScrub.Score;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>director.js</c>: the camera focus and its world bounds, the menu background scroll (T9), and the menu states of
/// <c>update</c> (<c>:162-1335</c>) with the entry actions of <c>changestate_menu</c> (<c>:1433-1567</c>) up to Play
/// pressed and the <c>game_in</c> hand-off (T12): <c>start → bg_grayborder_in → bg_frame_in → main_in → main</c>,
/// <c>main → main_out → bg_frame_out → game_in → game</c> (the <c>game</c> state runs <see cref="GameLogic"/>, T13), and the View Champions shell
/// <c>highscore_in/highscore/highscore_out</c> with the champions rows (T15), the end screen's draws and Re-Try/Quit
/// input the game logic calls (<c>:1394-1431</c>, T14), and the A6 name entry <c>login_in/login/login_out</c> (T15:
/// the username screen of <c>:390-488, :750-800</c> without the password step or the server call). Not ported:
/// the password states, newuser_* (no logins; Q12 goes with them), info_* (Q14, unreachable), bg_grayborder_out and
/// game_out (empty in the JS). The <c>main</c> values it reads are
/// <see cref="MainWorld"/>'s constants; <c>main.nu_stage</c> is <see cref="NuStage"/> here (only the director reads it).
/// </summary>
/// <remarks>
/// Bug fixes: Q13 (<c>:1559-1565</c> spelt "highscores"/"highscores_out" and never matched; the port matches
/// "highscore"/"highscore_out") and Q25 (<c>checkAndSetButtons</c> also on <c>highscore_out → main</c>, <c>:1316</c>).
/// Buttons per A6: the left button reads "Set Name"/"Change Name", the right-hand slot (<c>buttons_new</c>) is not built,
/// Play is always active. Q14 ("What is this?" inactive), Q21 (FPS readout, A8: reads 60) and Q22 (nothing resets the
/// shockwave mode after Game_Start) are kept.
/// <para>
/// Keyboard (<see cref="InputMode"/>, decided by the app at frame start): Space on each screen. Click To Play:
/// proceeds (Space is merged into the left button there). Splash: nothing. Main menu (<c>main</c>): Play. View
/// Champions (<c>highscore</c>): Back. Set Name (<c>login</c>): types <c>_</c>. End screen
/// (<c>game_end_stats_update</c>): Re-Try. In game (<c>game_init</c>/<c>game_intro</c>/<c>game</c>): the left button
/// (held = jump / long jump). Everywhere else (<c>start</c>, <c>bg_*</c>, <c>main_in</c>, <c>main_out</c>,
/// <c>game_in</c>, <c>highscore_in/out</c>, <c>login_in/out</c>, the start box, the death, "Score Uploaded..." and
/// stats-enter transitions, the Re-Try/Quit hand-offs): nothing, as a mouse click does nothing there. The Set Name
/// screen also takes typed A-Z and 0-9, Backspace (DEL), Enter (O.K.) and Esc (Cancel), each as clicking it, capped at
/// <see cref="MaxNameLength"/>.
/// </para>
/// </remarks>
public sealed class Director
{
    private readonly Effects _fx;
    private readonly IRandomSource _random;

    // director.js:1446 (totalTime), and the update's working values (fraction/truefrac, :183-189, :268).
    private double _totalTime;
    private double _fraction;
    private double _truefrac;
    private double _stageTimerMod;

    /// <param name="fx">
    /// <c>graphics.sfx</c> / <c>game.sfxControl</c>: the button shockwaves (<c>director.js:350-366, 1272</c>) and the
    /// Game_Start trigger (<c>:174</c>).
    /// </param>
    /// <param name="random">The global stream (<c>Math.random</c>) the title text draws from (<c>menu_titletext.js:30, 46</c>).</param>
    /// <param name="measure">Measures text for the text box (<c>menu_textbox.js</c>).</param>
    /// <param name="time">
    /// The step's time, also handed to the text box, keyboard, message box and buttons; null is
    /// <see cref="StepTime.Fixed"/>.
    /// </param>
    public Director(Effects fx, IRandomSource random, SpriteBatch measure, StepTime? time = null)
    {
        _fx = fx;
        _random = random;
        Time = time ?? StepTime.Fixed;
        // director.js:86 (the frame chrome of :1444-1494 is computed once in MenuFrame)
        Frame = new MenuFrame();
        Logo = new MenuLogo();
        // director.js:97 (the "HAPPY" argument is never stored by menu_textbox.js; dropped)
        Textbox = new MenuTextbox(measure, "minstrel_36", 52, CoordinateHelper.HalfWidth, 285.0, 662.0, 36.0,
            new Col4(0.7, 0.7, 0.7, 0.7), new Col4(0.0, 0.8, 0.8, 0.8))
        {
            Time = Time,
        };
        // director.js:99-101: display only (the JS never reads the speaker; there are no sounds)
        ToggleSpeaker = new MenuToggle(true, 650.0, 152.0, 64.0, 64.0, "toggle",
            0.0, 0.125, 0.0, 0.125,
            0.25, 0.375, 0.0, 0.125);
        // director.js:102-110
        ToggleBarebones = MenuToggle.Barebones();
        ToggleHalfSparkly = MenuToggle.HalfSparkly();
        ToggleBellsNWhistles = MenuToggle.BellsNWhistles();
        // director.js:112: the on-screen keyboard of the name entry (A6).
        Keyboard = new MenuKeyboard(new FxShockwaves(fx), 70, 219, 730, 482, "snappy_38", 38,
            new Col4(0.8, 0.8, 0.8, 0.8), 2.0)
        {
            Time = Time,
        };
        // director.js:6: the server message box (minstrel_36 at size 32, as written).
        Server = new WebServices(measure, random, "minstrel_36", 32, new Col4(0.7, 0.6, 0.1, 0.8))
        {
            Time = Time,
        };
    }

    /// <summary>The step's time (<see cref="StepTime.Fixed"/> unless the app passed a variable one).</summary>
    public StepTime Time { get; }

    // The variable-step menu scroll's carried fraction of a pixel (the fixed scroll floors each step instead).
    private double _scrollRemainder;

    /// <summary>
    /// The name-entry screen's title (<c>director.js:1512</c>, the <c>login_in</c> entry that <c>buttons_login</c>
    /// leads to).
    /// </summary>
    public const string NameEntryTitle = "ENTER USERNAME";

    /// <summary>How many entries View Champions asks the board for and shows (<see cref="ChampionsTable.Rows"/>).</summary>
    public const int ChampionsCount = 10;

    /// <summary>
    /// The longest name the entry takes, typed or clicked. The text box (minstrel_36 at 52, 662 px) would take 16 all-W
    /// names (16 × 39.0 + 2 × 18.8 = 661.6 px); the score tables are the limit: <see cref="ChampionsTable"/> and
    /// <see cref="EndGameTable"/> draw "10. " + name and the score in minstrel_36 at 36 between x 334 and 731, which
    /// leaves the name about 269 px, some 14 average characters. A saved name longer than this (an older name file) is
    /// shown as it is, not cut.
    /// </summary>
    public const int MaxNameLength = 12;

    // View Champions' lookup, started at highscore_in; polled, never awaited.
    private Task<IReadOnlyList<ScoreEntry>>? _champions;
    private bool _championsFaultObserved;

    /// <summary><c>server</c> (<c>director.js:6</c>): the start and end message box.</summary>
    public WebServices Server { get; }

    /// <summary><c>keyboard</c> (<c>director.js:112</c>): the name entry's on-screen keyboard.</summary>
    public MenuKeyboard Keyboard { get; }

    /// <summary>
    /// The board View Champions reads (<see cref="IScoreBoard.TopAsync"/>); <see cref="MainScene"/> sets it. Null shows
    /// an empty box.
    /// </summary>
    public IScoreBoard? ScoreBoard { get; set; }

    /// <summary>
    /// View Champions' rows: the completed lookup's entries, or none while it runs, after a fault, or before the first
    /// <c>highscore_in</c>.
    /// </summary>
    public IReadOnlyList<ScoreEntry> Champions =>
        _champions is { IsCompletedSuccessfully: true } t ? t.Result : Array.Empty<ScoreEntry>();

    /// <summary>
    /// Called with the new name when O.K. saves one on the name entry (A6; in place of the JS's server login call).
    /// <see cref="RunnyApp"/> writes it to the name file.
    /// </summary>
    public Action<string>? OnPlayerNameSaved { get; set; }

    /// <summary>
    /// <c>gamelogic</c> (<c>director.js:4</c>). <see cref="MainScene"/> attaches it; null leaves the director's
    /// <c>game</c> state empty (the menu tests run without one).
    /// </summary>
    public GameLogic? GameLogic { get; set; }

    /// <summary><c>cameraFocus.x</c> (<c>director.js:9</c>, vec2(0,0)).</summary>
    public double CameraFocusX { get; set; }

    /// <summary><c>cameraFocus.y</c> (<c>director.js:9</c>).</summary>
    public double CameraFocusY { get; set; }

    // director.js:10-13 declare the bounds without a value, so they are undefined until the first updateCameraBounds
    // (mainscreen.js:179). The scenery update (mainscreen.js:176) reads them before that on the main screen's first
    // update; NaN keeps the JS's result there (every comparison with undefined is false, arithmetic gives NaN).
    public double CameraWorldLeft { get; set; } = double.NaN;
    public double CameraWorldRight { get; set; } = double.NaN;
    public double CameraWorldTop { get; set; } = double.NaN;
    public double CameraWorldBottom { get; set; } = double.NaN;

    /// <summary><c>state</c> (<c>director.js:18</c>); null (undefined) until <see cref="InitialiseMenu"/>.</summary>
    public string? State { get; private set; }

    /// <summary>
    /// What the keyboard means now (the app reads it once per frame, at frame start):
    /// <see cref="Engine.InputMode.TextEntry"/> on the Set Name screen (<c>login</c>), <see cref="Engine.InputMode.Game"/>
    /// while the game logic runs the game (<c>game_init</c>, <c>game_intro</c> (the hand-off step's bit is logged, so
    /// Space must count there like the mouse) and <c>game</c>), else <see cref="Engine.InputMode.Menu"/> (every menu,
    /// the start box, the death and end-screen states).
    /// </summary>
    public InputMode InputMode => State switch
    {
        "login" => InputMode.TextEntry,
        "game" when GameLogic?.State is "game_init" or "game_intro" or "game" => InputMode.Game,
        _ => InputMode.Menu,
    };

    /// <summary><c>stageTimer</c> (<c>director.js:20</c>), seconds.</summary>
    public double StageTimer { get; private set; }

    /// <summary><c>menuFrameWidth</c> (<c>director.js:26</c>).</summary>
    public double MenuFrameWidth { get; private set; }

    /// <summary><c>menuFrameHeight</c> (<c>director.js:27</c>).</summary>
    public double MenuFrameHeight { get; private set; }

    /// <summary><c>manu_targetY</c> (<c>director.js:1353</c>, the JS's spelling).</summary>
    public double ManuTargetY { get; private set; }

    /// <summary><c>deltaY</c> (<c>director.js:1354</c>).</summary>
    public double DeltaY { get; private set; }

    /// <summary><c>main.nu_stage</c> (<c>mainscreen.js:114</c>): the sub-stage of the highscore intro/outro.</summary>
    public int NuStage { get; set; }

    /// <summary>
    /// The player's name (A6; it replaces the JS's <c>user.valid</c>): null or empty = no name set, so the left button
    /// reads "Set Name"; otherwise "Change Name". O.K. on the name entry sets it; <see cref="MainScene"/> sets the saved
    /// one at start.
    /// </summary>
    public string? PlayerName { get; set; }

    /// <summary>
    /// Called at <c>game_in</c> right after the Game_Start effects trigger (<c>director.js:174</c>), for the part of
    /// Game_Start that <see cref="EffectsController"/> leaves to the environment (<c>effectscontroller.js:40</c>,
    /// <c>environment.dropletsGenerateWarp = true</c>); <see cref="MainScene"/> wires it.
    /// </summary>
    public Action? OnGameStart { get; set; }

    /// <summary>The frame chrome (gray borders, frame background and border, <c>drawFrameIn</c>).</summary>
    public MenuFrame Frame { get; }

    /// <summary><c>logo</c> (<c>director.js:86</c>).</summary>
    public MenuLogo Logo { get; }

    /// <summary><c>textbox_main</c> (<c>director.js:97</c>).</summary>
    public MenuTextbox Textbox { get; }

    /// <summary><c>toggle_speaker</c> (<c>director.js:99-101</c>), display only.</summary>
    public MenuToggle ToggleSpeaker { get; }

    /// <summary><c>toggle_barebones</c> (<c>director.js:102-104</c>).</summary>
    public MenuToggle ToggleBarebones { get; }

    /// <summary><c>toggle_halfsparkly</c> (<c>director.js:105-107</c>).</summary>
    public MenuToggle ToggleHalfSparkly { get; }

    /// <summary><c>toggle_bellsnwhistles</c> (<c>director.js:108-110</c>).</summary>
    public MenuToggle ToggleBellsNWhistles { get; }

    /// <summary><c>buttons_play</c> (<c>director.js:2066</c>); null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsPlay { get; private set; }

    /// <summary><c>buttons_login</c> (<c>director.js:2067</c>), the A6 "Set Name"/"Change Name" button; null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsLogin { get; private set; }

    /// <summary><c>buttons_highscore</c> (<c>director.js:2069</c>), "View Champions"; null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsHighscore { get; private set; }

    /// <summary><c>buttons_info</c> (<c>director.js:2070</c>), "What is this?", inactive (Q14); null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsInfo { get; private set; }

    /// <summary><c>buttons_ok</c> (<c>director.js:2071</c>), "O.K." on the name entry; null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsOk { get; private set; }

    /// <summary><c>buttons_cancel</c> (<c>director.js:2072</c>), "Cancel" on the name entry; null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsCancel { get; private set; }

    /// <summary><c>buttons_back</c> (<c>director.js:2073</c>); null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsBack { get; private set; }

    /// <summary><c>buttons_retry</c> (<c>director.js:2075</c>), "Re-Try" on the end screen; null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsRetry { get; private set; }

    /// <summary><c>buttons_quittomain</c> (<c>director.js:2076</c>), "Quit" on the end screen; null until <c>main_in</c>.</summary>
    public MenuButton? ButtonsQuittomain { get; private set; }

    /// <summary><c>titletext</c> (<c>director.js:2080</c>); null until <c>main_in</c>.</summary>
    public MenuTitleText? TitleText { get; private set; }

    /// <summary>
    /// <c>updateCameraBounds</c> (<c>director.js:121-131</c>): the render camera = the focus (<c>graphics.camera_x/y</c>),
    /// then the world bounds from the focus ± the half screen × <c>camera_one_over_zoom</c>. <c>centreScreen</c>
    /// (<c>:131</c>) is the constant screen centre, which <see cref="MenuFrame"/> uses directly.
    /// </summary>
    public void UpdateCameraBounds(GameCamera camera)
    {
        // :123-124
        camera.Position = new Vector2((float)CameraFocusX, (float)CameraFocusY);
        // graphics.camera_one_over_zoom
        var oneOverZoom = 1.0 / camera.Zoom;
        // :127-130 (graphics.c_halfwidth / c_halfheight)
        CameraWorldLeft = CameraFocusX - (CoordinateHelper.HalfWidth * oneOverZoom);
        CameraWorldRight = CameraFocusX + (CoordinateHelper.HalfWidth * oneOverZoom);
        CameraWorldTop = CameraFocusY + (CoordinateHelper.HalfHeight * oneOverZoom);
        CameraWorldBottom = CameraFocusY - (CoordinateHelper.HalfHeight * oneOverZoom);
    }

    /// <summary><c>initialise_menu</c> (<c>director.js:134-136</c>).</summary>
    public void InitialiseMenu()
    {
        State = "start";
    }

    /// <summary>
    /// <c>update</c> (<c>director.js:138-1343</c>): the menu state's update and draws, the menu scroll for every state but
    /// <c>"game"</c> (<c>:1338-1340</c>) and the stage timer (<c>:1342</c>). A state change inside a case does not stop
    /// that case's remaining draws, as in the JS.
    /// </summary>
    public void Update(PlatformBuilder platforms, StepInputState input, StepDrawList draw)
    {
        switch (State)
        {
            case "start":
                // :164-169
                CameraFocusX = 0.0;
                CameraFocusY = 0.0;
                StageTimer = 0.0;
                ChangeStateMenu("bg_grayborder_in");
                MenuFrameWidth = CoordinateHelper.Width - (2.0 * MainWorld.BgFrameBorderoffset);
                MenuFrameHeight = CoordinateHelper.Height - (2.0 * MainWorld.BgFrameBorderoffset);
                break;
            case "game_in":
                // :172-174
                Frame.DrawBgGrayBorders(draw);
                ChangeStateMenu("game");
                EffectsController.Trigger(_fx, EffectsPreset.GameStart);
                OnGameStart?.Invoke();
                break;
            case "game":
                // :177
                GameLogic?.Update(input, draw);
                break;
            case "bg_grayborder_in":
                // :182-208
                if (StageTimer >= MainWorld.BgGrayborderTimebeforeentrance)
                {
                    _truefrac = (StageTimer - MainWorld.BgGrayborderTimebeforeentrance) / MainWorld.BgGrayborderTimetoenter;
                    if (_truefrac > 1.0)
                    {
                        _truefrac = 1.0;
                        ChangeStateMenu("bg_frame_in");
                    }

                    // :189-207 (draw_BgGrayBorders_Frac squares the fraction itself)
                    Frame.DrawBgGrayBordersFrac(draw, _truefrac);
                }

                break;
            case "bg_frame_in":
                // :217-264
                Frame.DrawBgGrayBorders(draw);
                if (StageTimer <= MainWorld.BgFrameStage1time)
                {
                    _fraction = StageTimer / MainWorld.BgFrameStage1time;
                    Frame.DrawFrameIn(draw, _fraction);
                }
                else
                {
                    if (StageTimer > _totalTime)
                    {
                        // :258 `this.stageTime = this.totalTime` writes a misspelt, never-read field: not ported.
                        ChangeStateMenu("main_in");
                    }

                    Frame.DrawBgFrameBackground(draw);
                    _fraction = (StageTimer - MainWorld.BgFrameStage1time) / MainWorld.BgFrameStage2time;
                    Frame.DrawBgFrameBorder(draw, _fraction);
                }

                break;
            case "bg_frame_out":
                // :267-312
                Frame.DrawBgGrayBorders(draw);
                _stageTimerMod = _totalTime - StageTimer;
                if (_stageTimerMod <= MainWorld.BgFrameStage1time)
                {
                    if (_stageTimerMod < 0.0)
                    {
                        // :271 `this.stageTime = 0.0` is the same dead typo: not ported.
                        ChangeStateMenu("game_in");
                    }

                    // :274-306 is drawFrameIn inlined verbatim.
                    _fraction = _stageTimerMod / MainWorld.BgFrameStage1time;
                    Frame.DrawFrameIn(draw, _fraction);
                }
                else
                {
                    Frame.DrawBgFrameBackground(draw);
                    _fraction = (_stageTimerMod - MainWorld.BgFrameStage1time) / MainWorld.BgFrameStage2time;
                    Frame.DrawBgFrameBorder(draw, _fraction);
                }

                break;
            case "main_in":
                // :315-332
                DrawFrameStatic(draw);
                _fraction = StageTimer / MainWorld.BgMainIntroTime;
                if (_fraction > 1.0)
                {
                    _fraction = 1.0;
                    ChangeStateMenu("main");
                }

                _fraction = MenuFrame.FractionModifier(_fraction);
                DrawMainMenu(draw, _fraction);
                CheckAndSetButtons();
                break;
            case "main":
                // :336-345
                DrawFrameStatic(draw);
                DrawMainMenu(draw, 1.0);
                // :347-368. Not ported: buttons_new (A6: the right-hand slot is hidden) and buttons_info (Q14:
                // inactive, info states empty). buttons_login opens the A6 name entry (login_in).
                if (input.LeftReleased && input.MouseOverWindow)
                {
                    var gui = input.MouseGui;
                    // :352-355
                    if (ButtonsLogin!.CheckCollision(gui.X, gui.Y))
                    {
                        ChangeStateMenu("login_in");
                        _fx.TriggerSimpleScreenSpaceShockWave(ButtonsLogin!.X, ButtonsLogin.Y, MainWorld.ButtonWarpSize,
                            MainWorld.ButtonWarpTime);
                    }

                    if (ButtonsPlay!.CheckCollision(gui.X, gui.Y))
                    {
                        ChangeStateMenu("main_out");
                        _fx.TriggerSimpleScreenSpaceShockWave(ButtonsPlay!.X, ButtonsPlay.Y, MainWorld.ButtonWarpSize,
                            MainWorld.ButtonWarpTime);
                    }

                    if (ButtonsHighscore!.CheckCollision(gui.X, gui.Y))
                    {
                        ChangeStateMenu("highscore_in");
                        _fx.TriggerSimpleScreenSpaceShockWave(ButtonsHighscore!.X, ButtonsHighscore.Y,
                            MainWorld.ButtonWarpSize, MainWorld.ButtonWarpTime);
                    }
                }

                // Space presses Play, the screen's default button, wherever the pointer is (never the button under it).
                if (State == "main" && TypedSpace(input))
                {
                    ChangeStateMenu("main_out");
                    _fx.TriggerSimpleScreenSpaceShockWave(ButtonsPlay!.X, ButtonsPlay.Y, MainWorld.ButtonWarpSize,
                        MainWorld.ButtonWarpTime);
                }

                break;
            case "main_out":
                // :371-388
                DrawFrameStatic(draw);
                _fraction = StageTimer / MainWorld.BgMainIntroTime;
                if (_fraction > 1.0)
                {
                    _fraction = 1.0;
                    ChangeStateMenu("bg_frame_out");
                }

                _fraction = 1.0 - MenuFrame.FractionModifier(_fraction);
                DrawMainMenu(draw, _fraction);
                CheckAndSetButtons();
                break;
            case "highscore_in":
                // :1215-1217
                DrawFrameStatic(draw);
                switch (NuStage)
                {
                    case 0:
                        // :1220-1233
                        _fraction = StageTimer / MainWorld.NuS1Time;
                        if (_fraction > 1.0)
                        {
                            _fraction = 1.0;
                            NuStage = 1;
                            StageTimer = 0.0;
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        DrawToggles(draw, 1.0 - _fraction);
                        DrawMenubuttonsIntro(draw, 1.0 - _fraction);
                        Logo.DrawMoveToTopLeft(draw, _fraction);
                        Textbox.MoveToTableDisplay(draw, 0.0);
                        break;
                    case 1:
                        // :1236-1247
                        _fraction = StageTimer / MainWorld.NuS2Time;
                        if (_fraction > 1.0)
                        {
                            _fraction = 1.0;
                            NuStage = 2;
                            StageTimer = 0.0;
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        Textbox.MoveToTableDisplay(draw, _fraction);
                        DrawHighscoreButtons(draw, _fraction);
                        TitleText!.Draw(draw, _fraction);
                        break;
                    case 2:
                        // :1252-1256
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        Textbox.MoveToTableDisplay(draw, 1.0);
                        ChampionsTable.Draw(draw, Textbox, Champions);
                        DrawHighscoreButtons(draw, 1.0);
                        TitleText!.Draw(draw, 1.0);
                        ChangeStateMenu("highscore");
                        break;
                }

                break;
            case "highscore":
                // :1261-1267
                DrawFrameStatic(draw);
                Logo.DrawMoveToTopLeft(draw, 1.0);
                Textbox.MoveToTableDisplay(draw, 1.0);
                // The box's content (empty in the JS): the board's top ten (T15).
                ChampionsTable.Draw(draw, Textbox, Champions);
                DrawHighscoreButtons(draw, 1.0);
                TitleText!.Draw(draw, 1.0);
                // :1270-1275 (the wave before the state change, as in the JS)
                if (input.LeftReleased && input.MouseOverWindow)
                {
                    var gui = input.MouseGui;
                    if (ButtonsBack!.CheckCollision(gui.X, gui.Y))
                    {
                        _fx.TriggerSimpleScreenSpaceShockWave(ButtonsBack!.X, ButtonsBack.Y, MainWorld.ButtonWarpSize,
                            MainWorld.ButtonWarpTime);
                        ChangeStateMenu("highscore_out");
                    }
                }

                // Space presses Back, the screen's only button.
                if (State == "highscore" && TypedSpace(input))
                {
                    _fx.TriggerSimpleScreenSpaceShockWave(ButtonsBack!.X, ButtonsBack.Y, MainWorld.ButtonWarpSize,
                        MainWorld.ButtonWarpTime);
                    ChangeStateMenu("highscore_out");
                }

                break;
            case "highscore_out":
                // :1279-1281
                DrawFrameStatic(draw);
                switch (NuStage)
                {
                    case 2:
                        // :1287-1296 (the JS draws the frame a second time here; kept)
                        DrawFrameStatic(draw);
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        Textbox.MoveToTableDisplay(draw, 1.0);
                        ChampionsTable.Draw(draw, Textbox, Champions);
                        DrawHighscoreButtons(draw, 1.0);
                        TitleText!.Draw(draw, 1.0);
                        NuStage = 1;
                        StageTimer = 0.0;
                        break;
                    case 1:
                        // :1299-1309
                        _fraction = 1.0 - (StageTimer / MainWorld.NuS2Time);
                        if (_fraction < 0.0)
                        {
                            _fraction = 0.0;
                            NuStage = 0;
                            StageTimer = 0.0;
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        DrawHighscoreButtons(draw, _fraction);
                        Textbox.MoveToTableDisplay(draw, _fraction);
                        TitleText!.Draw(draw, _fraction);
                        break;
                    case 0:
                        // :1313-1325
                        _fraction = 1.0 - (StageTimer / MainWorld.NuS1Time);
                        if (_fraction < 0.0)
                        {
                            _fraction = 0.0;
                            ChangeStateMenu("main");
                            // Q25 (decided): the JS skips checkAndSetButtons on this way back to main (:1316), so a
                            // name set on the champions screen would not show until the next main_in.
                            CheckAndSetButtons();
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        DrawToggles(draw, 1.0 - _fraction);
                        DrawMenubuttonsIntro(draw, 1.0 - _fraction);
                        Logo.DrawMoveToTopLeft(draw, _fraction);
                        Textbox.MoveToTableDisplay(draw, 0.0);
                        break;
                }

                break;
            case "login_in":
                // :390-393
                DrawFrameStatic(draw);
                switch (NuStage)
                {
                    case 0:
                        // :395-410
                        _fraction = StageTimer / MainWorld.NuS1Time;
                        if (_fraction > 1.0)
                        {
                            _fraction = 1.0;
                            NuStage = 1;
                            StageTimer = 0.0;
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        DrawToggles(draw, 1.0 - _fraction);
                        DrawMenubuttonsIntro(draw, 1.0 - _fraction);
                        Logo.DrawMoveToTopLeft(draw, _fraction);
                        Textbox.MoveToTextInput(draw, _fraction);
                        break;
                    case 1:
                        // :411-424
                        _fraction = StageTimer / MainWorld.NuS2Time;
                        if (_fraction > 1.0)
                        {
                            _fraction = 1.0;
                            NuStage = 2;
                            StageTimer = 0.0;
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        Textbox.MoveToTextInput(draw, 1.0);
                        DrawTextentryButtons(draw, _fraction);
                        TitleText!.Draw(draw, _fraction);
                        Keyboard.DrawIntro(draw, _fraction);
                        break;
                    case 2:
                        // :425-437 (the JS draws the frame a second time here; kept)
                        DrawFrameStatic(draw);
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        Textbox.MoveToTextInput(draw, 1.0);
                        Keyboard.DrawIntro(draw, 1.0);
                        DrawTextentryButtons(draw, 1.0);
                        TitleText!.Draw(draw, 1.0);
                        ChangeStateMenu("login");
                        break;
                }

                break;
            case "login":
                // :440-453, the username_entry sub-state (A6: the only one; there is no password step).
                DrawFrameStatic(draw);
                Logo.DrawMoveToTopLeft(draw, 1.0);
                Textbox.MoveToTextInput(draw, 1.0);
                Keyboard.DrawIntro(draw, 1.0);
                TitleText!.Draw(draw, 1.0);
                Textbox.DrawTextInput(draw);
                DrawTextentryButtons(draw, 1.0);
                // :455-487: the buttons, then the keyboard, on the same release.
                if (input.LeftReleased && input.MouseOverWindow)
                {
                    var gui = input.MouseGui;
                    switch (InputTextentryButtons(input))
                    {
                        case 1:
                            CancelNameEntry();
                            break;
                        case 2:
                            ConfirmNameEntry();
                            break;
                    }

                    // :476-486
                    var key = Keyboard.CheckTouch(gui.X, gui.Y);
                    if (key is not null)
                    {
                        TypeNameKey(key);
                    }
                }

                // Typed keys, in order, each as clicking its key or button. Once O.K. or Cancel changes the state, the
                // rest of this step's keys are ignored.
                foreach (var c in input.TypedKeys ?? "")
                {
                    if (State != "login")
                    {
                        break;
                    }

                    TypeNameChar(c);
                }

                break;
            case "login_out":
                // :750-753
                DrawFrameStatic(draw);
                switch (NuStage)
                {
                    case 2:
                        // :757-769 (the JS draws the frame a second time here; kept)
                        DrawFrameStatic(draw);
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        Textbox.MoveToTextInput(draw, 1.0);
                        Keyboard.DrawIntro(draw, 1.0);
                        DrawTextentryButtons(draw, 1.0);
                        TitleText!.Draw(draw, 1.0);
                        NuStage = 1;
                        StageTimer = 0.0;
                        break;
                    case 1:
                        // :770-783
                        _fraction = 1.0 - (StageTimer / MainWorld.NuS2Time);
                        if (_fraction < 0.0)
                        {
                            _fraction = 0.0;
                            NuStage = 0;
                            StageTimer = 0.0;
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        Logo.DrawMoveToTopLeft(draw, 1.0);
                        Textbox.MoveToTextInput(draw, 1.0);
                        DrawTextentryButtons(draw, _fraction);
                        TitleText!.Draw(draw, _fraction);
                        Keyboard.DrawIntro(draw, _fraction);
                        break;
                    case 0:
                        // :784-798
                        _fraction = 1.0 - (StageTimer / MainWorld.NuS1Time);
                        if (_fraction < 0.0)
                        {
                            _fraction = 0.0;
                            ChangeStateMenu("main");
                            // As Q25 on highscore_out: the JS skips checkAndSetButtons here (:788), so the new name's
                            // "Change Name" label would wait for the next main_in.
                            CheckAndSetButtons();
                        }

                        _fraction = MenuFrame.FractionModifier(_fraction);
                        DrawToggles(draw, 1.0 - _fraction);
                        DrawMenubuttonsIntro(draw, 1.0 - _fraction);
                        Logo.DrawMoveToTopLeft(draw, _fraction);
                        Textbox.MoveToTextInput(draw, _fraction);
                        break;
                }

                break;
            default:
                // Not ported: bg_grayborder_out and game_out (empty in the JS), newuser_*, info_*.
                break;
        }

        ObserveChampionsFault();

        // :1338-1340
        if (State != "game")
        {
            ApplyStandardMenuBackgroundScroll(platforms);
        }

        // :1342, frameTimer.seconds: the step's time (fixed: the float step widened to double).
        StageTimer += Time.Seconds;
    }

    /// <summary>
    /// <c>applyStandardMenuBackgroundScroll</c> (<c>director.js:1345-1357</c>): x moves a fixed
    /// floor(0.016666667 · 2000) = 33 px per step (Q18: a per-frame amount, exact under the fixed 1/60 step), and y
    /// eases 10 % of the way toward the nearest platform's top, then is floored. Under a variable step x moves
    /// <c>Time.Seconds · 2000</c> px with the fraction carried to the next step (2000 px/s at any rate), and the ease
    /// factor is <c>1 − (1 − 0.1)^(Time.Seconds · 60)</c>.
    /// </summary>
    public void ApplyStandardMenuBackgroundScroll(PlatformBuilder platforms)
    {
        // :1350
        CameraFocusX += Time.IsFixed ? Math.Floor(0.016666667 * MainWorld.WorldMenuScrollSpeed) : VariableScrollStep();

        // :1353-1356
        ManuTargetY = platforms.FindNearestPlatformHeight(CameraFocusX);
        var k = Time.IsFixed
            ? MainWorld.WorldMenuTargetYAttractionScalar
            : 1.0 - Math.Pow(1.0 - MainWorld.WorldMenuTargetYAttractionScalar, Time.Seconds * 60.0);
        DeltaY = k * (ManuTargetY - CameraFocusY);
        CameraFocusY += DeltaY;
        CameraFocusY = Math.Floor(CameraFocusY);
    }

    // The variable step's menu scroll: this step's Time.Seconds × WorldMenuScrollSpeed added to the carried fraction,
    // its whole pixels returned and the fraction kept, so the scroll is 2000 px/s at any rate.
    private double VariableScrollStep()
    {
        _scrollRemainder += Time.Seconds * MainWorld.WorldMenuScrollSpeed;
        var move = Math.Floor(_scrollRemainder);
        _scrollRemainder -= move;
        return move;
    }

    /// <summary>
    /// <c>draw_EndGame_HighScoreTableAndButtonIntro</c> (<c>director.js:1394-1409</c>): the table box grown from
    /// nothing, the title, the logo appearing top left, Re-Try and Quit, and the 662 px bar under the title.
    /// </summary>
    public void DrawEndGameHighScoreTableAndButtonIntro(StepDrawList draw, double fraction)
    {
        Textbox.DrawEndGameHighscoreBoxFromNothing(draw, fraction);
        TitleText!.Draw(draw, fraction);
        Logo.DrawAppearInTopLeft(draw, fraction);
        ButtonsRetry!.DrawIntro(draw, fraction);
        ButtonsQuittomain!.DrawIntro(draw, fraction);
        // :1402-1407 white bar under title
        Underline(draw, 400, 150, fraction * 662.0);
    }

    /// <summary><c>draw_EndGame_HighScoreContentIntro</c> (<c>director.js:1411-1413</c>): the full box (the fraction is unused).</summary>
    public void DrawEndGameHighScoreContentIntro(StepDrawList draw, double fraction)
    {
        Textbox.DrawEndGameHighscoreBoxFromNothing(draw, 1.0);
    }

    /// <summary>
    /// <c>draw_EndGame_HighScoreTableContent</c> (<c>director.js:1415-1417</c>, empty in the JS: "Nothing for now"). A9:
    /// the run score, the personal best and the top entries inside the table box (<see cref="EndGameTable.Draw"/>).
    /// </summary>
    public void DrawEndGameHighScoreTableContent(StepDrawList draw, double fraction, EndGameTable table)
    {
        EndGameTable.Draw(draw, fraction, Textbox, table);
    }

    /// <summary>
    /// <c>input_endgamebuttons</c> (<c>director.js:1419-1431</c>): on a left release over the window, 1 for Re-Try, 2
    /// for Quit (each with the button's shockwave), else 0. Then Space (a <c>' '</c> in the typed keys) presses
    /// Re-Try, the default button, wherever the pointer is: 1 with the Re-Try wave. The mouse is checked first.
    /// </summary>
    public int InputEndgameButtons(StepInputState input)
    {
        if (input.LeftReleased && input.MouseOverWindow)
        {
            var gui = input.MouseGui;
            if (ButtonsRetry!.CheckCollision(gui.X, gui.Y))
            {
                _fx.TriggerSimpleScreenSpaceShockWave(ButtonsRetry.X, ButtonsRetry.Y, MainWorld.ButtonWarpSize,
                    MainWorld.ButtonWarpTime);
                return 1;
            }

            if (ButtonsQuittomain!.CheckCollision(gui.X, gui.Y))
            {
                _fx.TriggerSimpleScreenSpaceShockWave(ButtonsQuittomain.X, ButtonsQuittomain.Y,
                    MainWorld.ButtonWarpSize, MainWorld.ButtonWarpTime);
                return 2;
            }
        }

        if (TypedSpace(input))
        {
            _fx.TriggerSimpleScreenSpaceShockWave(ButtonsRetry!.X, ButtonsRetry.Y, MainWorld.ButtonWarpSize,
                MainWorld.ButtonWarpTime);
            return 1;
        }

        return 0;
    }

    // A menu step's Space: a ' ' among the typed keys (only Menu mode samples Space as ' ').
    private static bool TypedSpace(StepInputState input) => (input.TypedKeys ?? "").Contains(' ');

    /// <summary>The name entry's Cancel (<c>director.js:461-464</c>): leaves for <c>login_out</c>, the name unchanged.</summary>
    private void CancelNameEntry()
    {
        ChangeStateMenu("login_out");
    }

    /// <summary>
    /// The name entry's O.K. (<c>director.js:465-472</c>). A6: the name is kept and saved here, in place of the password
    /// step and the server login. An empty text does nothing.
    /// </summary>
    private void ConfirmNameEntry()
    {
        if (Textbox.Text.Length > 0)
        {
            PlayerName = Textbox.Text;
            OnPlayerNameSaved?.Invoke(PlayerName);
            Textbox.Text = "";
            ChangeStateMenu("login_out");
        }
    }

    /// <summary>
    /// An on-screen key's action (<c>director.js:476-486</c>): "DEL" removes the last character if any; any other key is
    /// appended unless the text already has <see cref="MaxNameLength"/> characters.
    /// </summary>
    private void TypeNameKey(string key)
    {
        if (key == "DEL")
        {
            if (Textbox.Text.Length > 0)
            {
                Textbox.Text = Textbox.Text[..^1];
            }
        }
        else if (Textbox.Text.Length < MaxNameLength)
        {
            Textbox.Text += key;
        }
    }

    /// <summary>
    /// One typed key on the name entry, with the same feedback as clicking it: <c>'\x1b'</c> is Cancel and
    /// <c>'\n'</c> O.K. (each with its button's wave, as <see cref="InputTextentryButtons"/>; O.K.'s wave fires even
    /// on an empty text, as a click does), <c>'\b'</c> is DEL, and A-Z, 0-9 and <c>'_'</c> are their keys (the key's
    /// flash and wave, <see cref="MenuKeyboard.Press"/>; past the cap the wave fires and the text stays, as a click).
    /// Anything else is ignored.
    /// </summary>
    private void TypeNameChar(char c)
    {
        switch (c)
        {
            case '\x1b':
                _fx.TriggerSimpleScreenSpaceShockWave(ButtonsCancel!.X, ButtonsCancel.Y, MainWorld.ButtonWarpSize,
                    MainWorld.ButtonWarpTime);
                CancelNameEntry();
                break;
            case '\n':
                _fx.TriggerSimpleScreenSpaceShockWave(ButtonsOk!.X, ButtonsOk.Y, MainWorld.ButtonWarpSize,
                    MainWorld.ButtonWarpTime);
                ConfirmNameEntry();
                break;
            case '\b':
                Keyboard.Press("DEL");
                TypeNameKey("DEL");
                break;
            case (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_':
                var key = c.ToString();
                Keyboard.Press(key);
                TypeNameKey(key);
                break;
        }
    }

    /// <summary>
    /// <c>changestate_menu</c> (<c>director.js:1433-1567</c>): sets the state, then its entry action. The corner and
    /// border geometry of the <c>bg_frame_in</c> entry (<c>:1447-1494</c>) is computed once in <see cref="MenuFrame"/>.
    /// </summary>
    public void ChangeStateMenu(string state)
    {
        // :1435
        State = state;
        switch (state)
        {
            case "bg_frame_in":
                // :1445-1446
                StageTimer = 0.0;
                _totalTime = MainWorld.BgFrameStage1time + MainWorld.BgFrameStage2time;
                break;
            case "bg_frame_out":
                // :1497
                StageTimer = 0.0;
                break;
            case "main_in":
                // :1500-1501
                StageTimer = 0.0;
                CreateMenuButtons();
                break;
            case "main":
            case "main_out":
            case "game_in":
                // :1504, :1507, :1538
                StageTimer = 0.0;
                break;
            case "game":
                // :1541
                GameLogic?.Initialise();
                // :1542
                StageTimer = 0.0;
                break;
            case "highscore_in":
                // :1554-1557
                StageTimer = 0.0;
                NuStage = 0;
                TitleText!.SetText("HIGHSCORE TABLE");
                Textbox.Text = "";
                // T15: View Champions' lookup, started as GameLogic.StartLookups does; polled, never awaited.
                StartChampionsLookup();
                break;
            case "login_in":
                // :1509-1514
                StageTimer = 0.0;
                NuStage = 0;
                TitleText!.SetText(NameEntryTitle);
                Textbox.Text = "";
                break;
            case "login":
                // :1515-1518 (A6: username entry is the only sub-state)
                StageTimer = 0.0;
                break;
            case "login_out":
                // :1519-1522
                StageTimer = 0.0;
                NuStage = 2;
                break;
            case "highscore":
                // Q13: the JS's "highscores" (:1559-1561) never matched.
                StageTimer = 0.0;
                break;
            case "highscore_out":
                // Q13: the JS's "highscores_out" (:1562-1565) never matched.
                StageTimer = 0.0;
                NuStage = 2;
                break;
        }
    }

    /// <summary>
    /// <c>create_menu_buttons</c> (<c>director.js:2063-2083</c>), with the end screen's Re-Try and Quit
    /// (<c>:2075-2076</c>). Not built: buttons_new (A6: the right-hand slot is hidden). The title text's constructor
    /// draws from the global stream (<c>menu_titletext.js:46, 30</c>).
    /// </summary>
    private void CreateMenuButtons()
    {
        // :2064-2065
        var edge = new Col4(0.7, 0.7, 0.7, 0.7);
        var txt = new Col4(0.8, 0.8, 0.8, 0.8);
        // :2066-2073
        ButtonsPlay = new MenuButton("snappy_38", 38, "Play", 401, 373, 92, 56, 5, edge, txt, false) { Time = Time };
        ButtonsLogin = new MenuButton("snappy_38", 38, "Punch In", 197, 340, 256, 56, 5, edge, txt, true) { Time = Time };
        ButtonsHighscore = new MenuButton("snappy_38", 38, "View Champions", 197, 412, 256, 56, 5, edge, txt, true)
        {
            Time = Time,
        };
        // Q14: kept inactive.
        ButtonsInfo = new MenuButton("snappy_38", 38, "What is this?", 603, 412, 256, 56, 5, edge, txt, false)
        {
            Time = Time,
        };
        // :2071-2072
        ButtonsOk = new MenuButton("snappy_38", 38, "O.K.", 603, 530, 256, 56, 5, edge, txt, true) { Time = Time };
        ButtonsCancel = new MenuButton("snappy_38", 38, "Cancel", 197, 530, 256, 56, 5, edge, txt, true) { Time = Time };
        ButtonsBack = new MenuButton("snappy_38", 38, "Back", 197, 530, 256, 56, 5, edge, txt, true) { Time = Time };
        // :2075-2076
        ButtonsRetry = new MenuButton("snappy_38", 38, "Re-Try", 197, 458, 256, 56, 5, edge, txt, true) { Time = Time };
        ButtonsQuittomain = new MenuButton("snappy_38", 38, "Quit", 197, 530, 256, 56, 5, edge, txt, true)
        {
            Time = Time,
        };
        // :2079-2080
        TitleText = new MenuTitleText(_random, "snappy_64", 64.0, "TITLE", 250, 60, new Col4(0.9, 0.9, 0.9, 0.9));
    }

    /// <summary>
    /// <c>draw_menubuttons_intro</c> (<c>director.js:2085-2102</c>) per A6 (no buttons_new): the four buttons, the two
    /// white underlines, and the FPS readout (Q21 kept; A8: <see cref="FixedStepClock.Fps"/>, so "60 FPS").
    /// </summary>
    private void DrawMenubuttonsIntro(StepDrawList draw, double fraction)
    {
        // :2086-2090
        ButtonsPlay!.DrawIntro(draw, fraction);
        ButtonsLogin!.DrawIntro(draw, fraction);
        ButtonsHighscore!.DrawIntro(draw, fraction);
        ButtonsInfo!.DrawIntro(draw, fraction);
        // :2092-2099
        var llen = fraction * 256.0;
        Underline(draw, 197, 451, llen);
        Underline(draw, 603, 451, llen);
        // :2100
        draw.DrawGuiString(FixedStepClock.Fps + " FPS", "minstrel_36", 36f, 400f, 432f, 0.5f, Justify.Centre,
            0f, (float)fraction, 0f, (float)fraction);
    }

    /// <summary>
    /// <c>draw_textentrybuttons</c> (<c>director.js:2104-2124</c>): O.K. and Cancel, their underlines, the bar under the
    /// title, and the FPS readout moving from y 432 down to 505 (Q21 kept; A8: "60 FPS").
    /// </summary>
    private void DrawTextentryButtons(StepDrawList draw, double fraction)
    {
        // :2105-2106
        ButtonsOk!.DrawIntro(draw, fraction);
        ButtonsCancel!.DrawIntro(draw, fraction);
        // :2108-2119
        var llen = fraction * 256.0;
        var blen = fraction * 662.0;
        Underline(draw, 197, 493, llen);
        Underline(draw, 603, 493, llen);
        Underline(draw, 400, 150, blen);
        // :2122-2123
        var y = 432.0 - (fraction * (432.0 - 505.0));
        draw.DrawGuiString(FixedStepClock.Fps + " FPS", "minstrel_36", 36f, 400f, (float)y, 0.5f, Justify.Centre,
            0f, (float)fraction, 0f, (float)fraction);
    }

    /// <summary>
    /// <c>input_textentrybuttons</c> (<c>director.js:2143-2153</c>): on a left release over the window, 2 for O.K., 1
    /// for Cancel (each with the button's shockwave), else 0.
    /// </summary>
    public int InputTextentryButtons(StepInputState input)
    {
        if (input.LeftReleased && input.MouseOverWindow)
        {
            var gui = input.MouseGui;
            if (ButtonsOk!.CheckCollision(gui.X, gui.Y))
            {
                _fx.TriggerSimpleScreenSpaceShockWave(ButtonsOk.X, ButtonsOk.Y, MainWorld.ButtonWarpSize,
                    MainWorld.ButtonWarpTime);
                return 2;
            }

            if (ButtonsCancel!.CheckCollision(gui.X, gui.Y))
            {
                _fx.TriggerSimpleScreenSpaceShockWave(ButtonsCancel.X, ButtonsCancel.Y, MainWorld.ButtonWarpSize,
                    MainWorld.ButtonWarpTime);
                return 1;
            }
        }

        return 0;
    }

    // View Champions' TopAsync(10), started as GameLogic.StartLookups starts the end table's: no board is an instant
    // empty reply, a board that throws at once is a faulted lookup.
    private void StartChampionsLookup()
    {
        _championsFaultObserved = false;
        if (ScoreBoard is null)
        {
            _champions = Task.FromResult<IReadOnlyList<ScoreEntry>>(Array.Empty<ScoreEntry>());
            return;
        }

        try
        {
            _champions = ScoreBoard.TopAsync(ChampionsCount);
        }
        catch (Exception e)
        {
            _champions = Task.FromException<IReadOnlyList<ScoreEntry>>(e);
        }
    }

    // A faulted lookup draws no rows; its exception is observed once so it is not reported as unobserved.
    private void ObserveChampionsFault()
    {
        if (!_championsFaultObserved && _champions is { IsFaulted: true } t)
        {
            _championsFaultObserved = true;
            _ = t.Exception;
        }
    }

    /// <summary><c>draw_highscorebuttons</c> (<c>director.js:2126-2139</c>): Back, its underline and the bar under the title.</summary>
    private void DrawHighscoreButtons(StepDrawList draw, double fraction)
    {
        // :2127
        ButtonsBack!.DrawIntro(draw, fraction);
        // :2129-2138
        var llen = fraction * 256.0;
        var blen = fraction * 662.0;
        Underline(draw, 197, 493, llen);
        Underline(draw, 400, 150, blen);
    }

    /// <summary>
    /// <c>checkAndSetButtons</c> (<c>director.js:2161-2172</c>) per A6: Play is always active, and the left button reads
    /// "Set Name" without a <see cref="PlayerName"/>, "Change Name" with one. No right-hand button to relabel. Q22: the
    /// shockwave mode is not reset here.
    /// </summary>
    private void CheckAndSetButtons()
    {
        ButtonsPlay!.Active = true;
        ButtonsLogin!.Text = string.IsNullOrEmpty(PlayerName) ? "Set Name" : "Change Name";
    }

    // The gray borders, frame background and full border every menu state draws first (e.g. :315-317, :1215-1217).
    private void DrawFrameStatic(StepDrawList draw)
    {
        Frame.DrawBgGrayBorders(draw);
        Frame.DrawBgFrameBackground(draw);
        Frame.DrawBgFrameBorder(draw, 1.0);
    }

    // :324-331 / :339-345 / :380-387: logo, buttons, text box, then the four toggles.
    private void DrawMainMenu(StepDrawList draw, double fraction)
    {
        Logo.DrawIntro(draw, fraction);
        DrawMenubuttonsIntro(draw, fraction);
        Textbox.DrawIntro(draw, fraction);
        DrawToggles(draw, fraction);
    }

    private void DrawToggles(StepDrawList draw, double fraction)
    {
        ToggleSpeaker.DrawIntro(draw, fraction);
        ToggleBarebones.DrawIntro(draw, fraction);
        ToggleHalfSparkly.DrawIntro(draw, fraction);
        ToggleBellsNWhistles.DrawIntro(draw, fraction);
    }

    // The 0.9-grey whitepixel bars of :2094-2099 / :2132-2138 (bg_whitebar_thickness high, bg_buttondepth).
    private static void Underline(StepDrawList draw, double x, double y, double len)
    {
        const float c = 0.9f;
        draw.DrawGui("whitepixel", (float)x, (float)y, (float)len, (float)MainWorld.BgWhitebarThickness, 0f,
            (float)MainWorld.BgButtondepth, c, c, c, c, 0f, 0f, 1f, 1f);
    }

    // graphics.sfx for the keyboard keys (menu_keyboard.js:40): forwards to the effects' screen-space shockwave.
    private sealed class FxShockwaves(Effects fx) : IScreenShockwaves
    {
        public void TriggerSimpleScreenSpaceShockWave(double x, double y, double size, double seconds) =>
            fx.TriggerSimpleScreenSpaceShockWave(x, y, size, seconds);
    }
}
