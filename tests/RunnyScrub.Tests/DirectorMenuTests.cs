using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Scenes.Menu;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>
/// The director's menu states (<c>director.js:162-1335</c>, entry actions <c>:1433-1567</c>) stepped on their own, with
/// the global stream for the title text and a fresh <see cref="Effects"/>. Tick numbers follow the reference
/// (asset a-f1b0c32f32aa0209 v3, <c>trace/trace.jsonl</c>): the main screen's first update, and so the director's, is
/// tick 185, so update k is tick 184 + k.
/// </summary>
public class DirectorMenuTests
{
    private const int FirstUpdateTick = 185;

    private static readonly StepInputState NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    private sealed class Menu
    {
        public Menu()
        {
            Fx = new Effects();
            // As MainScreen_Start leaves it (effectscontroller.js:31-32): shockwaves on, mode ALL.
            Fx.SetShockWaveActive(true);
            Director = Directors.Create(Fx, new CountingRandom(new Mulberry32(12345)));
            var main = new MainWorld { DifficultyCurrentScalar = 0.3, CharacterSpeedTarget = MainWorld.CharacterSpeedBase };
            Platforms = new PlatformBuilder(main, Director) { Rng = new ScriptedRandomSource() };
            Platforms.Initialise();
            Director.InitialiseMenu();
        }

        public Effects Fx { get; }

        public Director Director { get; }

        public PlatformBuilder Platforms { get; }

        /// <summary>The tick the last update completed (the first update is tick 185).</summary>
        public int Tick { get; private set; } = FirstUpdateTick - 1;

        public StepDrawList Step(StepInputState? input = null)
        {
            var draw = new StepDrawList();
            Director.Update(Platforms, input ?? NoInput, draw);
            Tick++;
            return draw;
        }

        public StepDrawList StepTo(int tick)
        {
            var draw = new StepDrawList();
            while (Tick < tick)
            {
                draw = Step();
            }

            return draw;
        }

        public StepDrawList Release(double x, double y) =>
            Step(new StepInputState(false, true, false, false, false, false, new Vector2((float)x, (float)y), true));
    }

    // Steps of s = the float 1/60 widened to double until the accumulated stage time passes limit (the JS's
    // `fraction > 1.0` checks, done with the same arithmetic as the port).
    private static int StepsPast(double limit)
    {
        var s = (double)FixedStepClock.StepSeconds;
        var n = 0;
        var t = 0.0;
        while (!(t > limit))
        {
            t += s;
            n++;
        }

        return n;
    }

    private static Menu AtMain()
    {
        var menu = new Menu();
        menu.StepTo(419);
        Assert.Equal("main", menu.Director.State);
        return menu;
    }

    [Fact]
    public void Timeline_GrayBorder185_Frame335_MainIn389_Main419()
    {
        var s = (double)FixedStepClock.StepSeconds;
        // 150·s = 2.50000004 > 2.5 (gray borders: 2 s wait + 0.5 s), 54·s > 0.9 (frame), 30·s > 0.5 (main intro).
        Assert.True(150 * s > 2.5);
        Assert.Equal(150, StepsPast(MainWorld.BgGrayborderTimebeforeentrance + MainWorld.BgGrayborderTimetoenter));
        Assert.Equal(54, StepsPast(MainWorld.BgFrameStage1time + MainWorld.BgFrameStage2time));
        Assert.Equal(30, StepsPast(MainWorld.BgMainIntroTime));

        var menu = new Menu();
        menu.Step();
        // trace f185: the first update leaves "start" at once.
        Assert.Equal(185, menu.Tick);
        Assert.Equal("bg_grayborder_in", menu.Director.State);

        menu.StepTo(334);
        Assert.Equal("bg_grayborder_in", menu.Director.State);
        menu.StepTo(335);
        Assert.Equal("bg_frame_in", menu.Director.State);

        menu.StepTo(388);
        Assert.Equal("bg_frame_in", menu.Director.State);
        menu.StepTo(389);
        Assert.Equal("main_in", menu.Director.State);
        Assert.NotNull(menu.Director.ButtonsPlay);
        Assert.NotNull(menu.Director.TitleText);

        menu.StepTo(418);
        Assert.Equal("main_in", menu.Director.State);
        menu.StepTo(419);
        // main by tick 424 (shot 16).
        Assert.Equal("main", menu.Director.State);
    }

    [Fact]
    public void BgFrameIn_Stage1_DrawsTheFrameInAnimation()
    {
        var menu = new Menu();
        menu.StepTo(335);
        Assert.Equal("bg_frame_in", menu.Director.State);
        // Tick 336: stage time s <= 0.2 → gray borders (4 quads) then drawFrameIn (background + 4 turning squares).
        var draw = menu.Step();
        var sprites = draw.Requests.Cast<SpriteRequest>().ToArray();
        Assert.Equal(9, sprites.Length);
        Assert.Equal("blackpixel", sprites[4].Tex);
        Assert.All(sprites.Skip(5), r => Assert.True(r.RotDeg > 0f));
    }

    [Fact]
    public void Main_DrawList_A6Labels_Q14Inactive_Q21Fps()
    {
        var menu = AtMain();
        var texts = menu.Step().Requests.OfType<TextRequest>().ToArray();
        var labels = texts.Select(t => t.Text).ToArray();

        Assert.Contains("Play", labels);
        Assert.Contains("Set Name", labels);
        Assert.Contains("View Champions", labels);
        Assert.Contains("What is this?", labels);
        Assert.DoesNotContain("Punch In", labels);
        Assert.DoesNotContain("New Recruit", labels);
        Assert.DoesNotContain("Create User", labels);
        Assert.DoesNotContain("Login User", labels);

        // Q14: created inactive, drawn in menu_button.js's inactive colour.
        var info = texts.Single(t => t.Text == "What is this?");
        Assert.Equal((0.3f, 0.3f, 0.3f, 0.8f), (info.R, info.G, info.B, info.A));
        Assert.False(menu.Director.ButtonsInfo!.Active);
        // A6: Play always active.
        Assert.True(menu.Director.ButtonsPlay!.Active);

        // Q21/A8: director.js:2100 at fraction 1.
        var fps = texts.Single(t => t.Text == "60 FPS");
        Assert.Equal(
            new TextRequest(true, "60 FPS", "minstrel_36", 36f, 400f, 432f, 0.5f, Justify.Centre, 0f, 1f, 0f, 1f),
            fps);
        Assert.Equal(FixedStepClock.Fps + " FPS", fps.Text);
    }

    [Fact]
    public void Q25_ViewChampions_SetName_Back_ReturnsToMainWithButtonsRefreshed()
    {
        var menu = AtMain();
        Assert.Equal("Set Name", menu.Director.ButtonsLogin!.Text);

        menu.Release(197, 412);
        Assert.Equal("highscore_in", menu.Director.State);
        // director.js:362: the View Champions wave, 400 px / 0.5 s at the button.
        Assert.Equal(1, menu.Fx.NumActiveShockWaves);
        Assert.Equal(0, menu.Director.NuStage);

        // 45 steps of stage 0 (45·s > 0.75), 45 of stage 1, 1 of stage 2.
        Assert.Equal(45, StepsPast(MainWorld.NuS1Time));
        for (var i = 0; i < 90; i++)
        {
            menu.Step();
            Assert.Equal("highscore_in", menu.Director.State);
        }

        menu.Step();
        Assert.Equal("highscore", menu.Director.State);

        menu.Director.PlayerName = "ref";
        // No effects update runs in this test, so the first wave still counts; Back adds one (director.js:1272).
        var wavesBefore = menu.Fx.NumActiveShockWaves;
        menu.Release(197, 530);
        Assert.Equal("highscore_out", menu.Director.State);
        Assert.Equal(2, menu.Director.NuStage);
        Assert.Equal(wavesBefore + 1, menu.Fx.NumActiveShockWaves);

        // 1 step of stage 2, 45 of stage 1, 45 of stage 0 (the last one changes to main).
        for (var i = 0; i < 90; i++)
        {
            menu.Step();
            Assert.Equal("highscore_out", menu.Director.State);
        }

        menu.Step();
        Assert.Equal("main", menu.Director.State);
        // Q25 (director.js:1316): checkAndSetButtons ran on the way back.
        Assert.Equal("Change Name", menu.Director.ButtonsLogin!.Text);
        Assert.True(menu.Director.ButtonsPlay!.Active);
    }

    [Fact]
    public void Q13_HighscoreEntryActions_ResetTheStage()
    {
        var menu = AtMain();
        menu.Step();
        Assert.True(menu.Director.StageTimer > 0.0);

        menu.Director.ChangeStateMenu("highscore");
        Assert.Equal(0.0, menu.Director.StageTimer);

        menu.Step();
        Assert.True(menu.Director.StageTimer > 0.0);
        menu.Director.NuStage = 0;
        menu.Director.ChangeStateMenu("highscore_out");
        Assert.Equal(2, menu.Director.NuStage);
        Assert.Equal(0.0, menu.Director.StageTimer);
    }

    [Fact]
    public void Play_HandsOffToGame_GameStartApplied_NoScrollInGame()
    {
        var menu = AtMain();
        var started = 0;
        menu.Director.OnGameStart = () => started++;
        Assert.Equal(ShockwaveMode.All, menu.Fx.Mode);

        menu.Release(401, 373);
        var t = menu.Tick;
        Assert.Equal("main_out", menu.Director.State);
        Assert.Equal(1, menu.Fx.NumActiveShockWaves);

        menu.StepTo(t + 29);
        Assert.Equal("main_out", menu.Director.State);
        menu.StepTo(t + 30);
        Assert.Equal("bg_frame_out", menu.Director.State);
        menu.StepTo(t + 83);
        Assert.Equal("bg_frame_out", menu.Director.State);
        menu.StepTo(t + 84);
        Assert.Equal("game_in", menu.Director.State);
        Assert.Equal(0, started);
        Assert.Equal(ShockwaveMode.All, menu.Fx.Mode);

        menu.StepTo(t + 85);
        Assert.Equal("game", menu.Director.State);
        Assert.Equal(ShockwaveMode.GameOnly, menu.Fx.Mode);
        Assert.Equal(1, started);

        // "game": gamelogic is T13's; no menu scroll (director.js:1338-1340).
        var x = menu.Director.CameraFocusX;
        var y = menu.Director.CameraFocusY;
        menu.Step();
        Assert.Equal("game", menu.Director.State);
        Assert.Equal(x, menu.Director.CameraFocusX);
        Assert.Equal(y, menu.Director.CameraFocusY);
        Assert.Equal(1, started);
    }

    // Key centres of MenuKeyboard(70, 219, 730, 482): KeyWidth 66, key height 65.75 (menu_keyboard.js:141-190).
    private static readonly (double X, double Y) KeyR = (301, 318);
    private static readonly (double X, double Y) KeyU = (499, 318);
    private static readonly (double X, double Y) KeyN = (532, 449);
    private static readonly (double X, double Y) Key1 = (169, 252);
    private static readonly (double X, double Y) KeyDel = (680, 449);
    private static readonly (double X, double Y) KeyX = (268, 449);

    // From main: Set Name, then the 91 steps of login_in (45 + 45 + 1) to "login".
    private static Menu AtLogin()
    {
        var menu = AtMain();
        menu.Release(197, 340);
        for (var i = 0; i < 91; i++)
        {
            menu.Step();
        }

        Assert.Equal("login", menu.Director.State);
        return menu;
    }

    private static void Press(Menu menu, (double X, double Y) key) => menu.Release(key.X, key.Y);

    [Fact]
    public void A6_SetName_OpensTheEntryScreen_LoginIn45Plus45Plus1()
    {
        var menu = AtMain();
        menu.Director.Textbox.Text = "stale";
        var waves = menu.Fx.NumActiveShockWaves;

        menu.Release(197, 340);
        Assert.Equal("login_in", menu.Director.State);
        Assert.Equal(0, menu.Director.NuStage);
        Assert.Equal(Director.NameEntryTitle, menu.Director.TitleText!.Text);
        Assert.Equal("", menu.Director.Textbox.Text);
        // director.js:354: the button's wave.
        Assert.Equal(waves + 1, menu.Fx.NumActiveShockWaves);

        Assert.Equal(45, StepsPast(MainWorld.NuS1Time));
        Assert.Equal(45, StepsPast(MainWorld.NuS2Time));
        for (var i = 0; i < 90; i++)
        {
            menu.Step();
            Assert.Equal("login_in", menu.Director.State);
        }

        menu.Step();
        Assert.Equal("login", menu.Director.State);
    }

    [Fact]
    public void A6_Keyboard_TypesRun1_Del_OkSaves_LoginOut1Plus45Plus45_ChangeName()
    {
        var menu = AtLogin();
        var saved = new List<string>();
        menu.Director.OnPlayerNameSaved = saved.Add;

        foreach (var (key, expected) in new[] { (KeyR, "R"), (KeyU, "RU"), (KeyN, "RUN"), (Key1, "RUN1"),
                     (KeyDel, "RUN"), (Key1, "RUN1") })
        {
            var waves = menu.Fx.NumActiveShockWaves;
            Press(menu, key);
            Assert.Equal(expected, menu.Director.Textbox.Text);
            // menu_keyboard.js:40: one wave per key hit.
            Assert.Equal(waves + 1, menu.Fx.NumActiveShockWaves);
            Assert.Equal("login", menu.Director.State);
        }

        Assert.Empty(saved);
        menu.Release(603, 530);
        Assert.Equal("RUN1", menu.Director.PlayerName);
        Assert.Equal(new[] { "RUN1" }, saved);
        Assert.Equal("", menu.Director.Textbox.Text);
        Assert.Equal("login_out", menu.Director.State);
        Assert.Equal(2, menu.Director.NuStage);

        for (var i = 0; i < 90; i++)
        {
            menu.Step();
            Assert.Equal("login_out", menu.Director.State);
        }

        menu.Step();
        Assert.Equal("main", menu.Director.State);
        // checkAndSetButtons on the way back (as Q25): the label shows the name at once.
        Assert.Equal("Change Name", menu.Director.ButtonsLogin!.Text);
        Assert.Equal(new[] { "RUN1" }, saved);
    }

    [Fact]
    public void A6_Cancel_KeepsTheOldName_AndSavesNothing()
    {
        var menu = AtMain();
        menu.Director.PlayerName = "OLD";
        menu.Release(197, 340);
        for (var i = 0; i < 91; i++)
        {
            menu.Step();
        }

        Assert.Equal("login", menu.Director.State);
        var calls = 0;
        menu.Director.OnPlayerNameSaved = _ => calls++;
        Press(menu, KeyX);
        Assert.Equal("X", menu.Director.Textbox.Text);

        var waves = menu.Fx.NumActiveShockWaves;
        menu.Release(197, 530);
        Assert.Equal("login_out", menu.Director.State);
        Assert.Equal(waves + 1, menu.Fx.NumActiveShockWaves);
        Assert.Equal("OLD", menu.Director.PlayerName);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void A6_OkWithEmptyText_ChangesNothing()
    {
        var menu = AtLogin();
        var calls = 0;
        menu.Director.OnPlayerNameSaved = _ => calls++;
        Assert.Equal("", menu.Director.Textbox.Text);

        menu.Release(603, 530);
        Assert.Equal("login", menu.Director.State);
        Assert.Null(menu.Director.PlayerName);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void A6_LoginDrawList_HasTextEntryButtons_Underlines_Fps_Keyboard()
    {
        var menu = AtLogin();
        var draw = menu.Step();
        var texts = draw.Requests.OfType<TextRequest>().ToArray();
        var labels = texts.Select(t => t.Text).ToArray();

        Assert.Contains("O.K.", labels);
        Assert.Contains("Cancel", labels);
        Assert.Contains("Q", labels);
        Assert.Equal(Director.NameEntryTitle, menu.Director.TitleText!.Text);
        // director.js:2122-2123 at fraction 1: y 505.
        Assert.Contains(new TextRequest(true, "60 FPS", "minstrel_36", 36f, 400f, 505f, 0.5f, Justify.Centre,
            0f, 1f, 0f, 1f), texts);

        var bars = draw.Requests.OfType<SpriteRequest>()
            .Where(r => r.Gui && r.Tex == "whitepixel" && r.H == 5f)
            .Select(r => (r.X, r.Y, r.W))
            .ToArray();
        Assert.Contains((197f, 493f, 256f), bars);
        Assert.Contains((603f, 493f, 256f), bars);
        Assert.Contains((400f, 150f, 662f), bars);

        // director.js:2071-2072
        var ok = menu.Director.ButtonsOk!;
        var cancel = menu.Director.ButtonsCancel!;
        Assert.Equal(("O.K.", 603.0, 530.0), (ok.Text, ok.X, ok.Y));
        Assert.Equal(("Cancel", 197.0, 530.0), (cancel.Text, cancel.X, cancel.Y));
    }

    // One step whose typed keys are keys (as StepInput delivers a frame's queue), the pointer at (0, 0) off the window.
    private static StepDrawList TypeKeys(Menu menu, string keys) => menu.Step(NoInput with { TypedKeys = keys });

    [Fact]
    public void Typed_Run_Ok_SavesAsClickingDoes()
    {
        var clicked = AtLogin();
        var clickedSaved = new List<string>();
        clicked.Director.OnPlayerNameSaved = clickedSaved.Add;
        Press(clicked, KeyR);
        Press(clicked, KeyU);
        Press(clicked, KeyN);
        clicked.Release(603, 530);

        var typed = AtLogin();
        var typedSaved = new List<string>();
        typed.Director.OnPlayerNameSaved = typedSaved.Add;
        foreach (var (key, expected) in new[] { ("R", "R"), ("U", "RU"), ("N", "RUN") })
        {
            var waves = typed.Fx.NumActiveShockWaves;
            TypeKeys(typed, key);
            Assert.Equal(expected, typed.Director.Textbox.Text);
            // The on-screen key's wave, as a click (menu_keyboard.js:40).
            Assert.Equal(waves + 1, typed.Fx.NumActiveShockWaves);
            Assert.Equal("login", typed.Director.State);
        }

        var before = typed.Fx.NumActiveShockWaves;
        TypeKeys(typed, "\n");
        // The O.K. button's wave, as a click.
        Assert.Equal(before + 1, typed.Fx.NumActiveShockWaves);

        Assert.Equal("RUN", typed.Director.PlayerName);
        Assert.Equal(clicked.Director.PlayerName, typed.Director.PlayerName);
        Assert.Equal(new[] { "RUN" }, typedSaved);
        Assert.Equal(clickedSaved, typedSaved);
        Assert.Equal("", typed.Director.Textbox.Text);
        Assert.Equal(clicked.Director.Textbox.Text, typed.Director.Textbox.Text);
        Assert.Equal("login_out", typed.Director.State);
        Assert.Equal(clicked.Director.State, typed.Director.State);
        Assert.Equal(2, typed.Director.NuStage);
        Assert.Equal(clicked.Director.NuStage, typed.Director.NuStage);
        Assert.Equal(clicked.Fx.NumActiveShockWaves, typed.Fx.NumActiveShockWaves);
    }

    [Fact]
    public void Typed_Backspace_RemovesOne_AndOnAnEmptyNameDoesNothing()
    {
        var menu = AtLogin();
        TypeKeys(menu, "A");
        TypeKeys(menu, "7");
        TypeKeys(menu, "_");
        Assert.Equal("A7_", menu.Director.Textbox.Text);

        var waves = menu.Fx.NumActiveShockWaves;
        TypeKeys(menu, "\b");
        Assert.Equal("A7", menu.Director.Textbox.Text);
        // The DEL key's wave.
        Assert.Equal(waves + 1, menu.Fx.NumActiveShockWaves);

        TypeKeys(menu, "\b");
        TypeKeys(menu, "\b");
        Assert.Equal("", menu.Director.Textbox.Text);
        TypeKeys(menu, "\b");
        Assert.Equal("", menu.Director.Textbox.Text);
        Assert.Equal("login", menu.Director.State);
    }

    [Fact]
    public void Typed_OkOnAnEmptyName_LeavesNameTextAndStateUnchanged()
    {
        var menu = AtLogin();
        var calls = 0;
        menu.Director.OnPlayerNameSaved = _ => calls++;

        TypeKeys(menu, "\n");
        Assert.Equal("login", menu.Director.State);
        Assert.Equal("", menu.Director.Textbox.Text);
        Assert.Null(menu.Director.PlayerName);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Typed_Esc_Cancels_KeepingTheOldName()
    {
        var menu = AtMain();
        menu.Director.PlayerName = "OLD";
        menu.Release(197, 340);
        for (var i = 0; i < 91; i++)
        {
            menu.Step();
        }

        Assert.Equal("login", menu.Director.State);
        var calls = 0;
        menu.Director.OnPlayerNameSaved = _ => calls++;
        TypeKeys(menu, "X");
        Assert.Equal("X", menu.Director.Textbox.Text);

        var waves = menu.Fx.NumActiveShockWaves;
        TypeKeys(menu, "\x1b");
        Assert.Equal("login_out", menu.Director.State);
        // The Cancel button's wave, as a click.
        Assert.Equal(waves + 1, menu.Fx.NumActiveShockWaves);
        Assert.Equal("OLD", menu.Director.PlayerName);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Typed_AfterOkChangesTheState_TheRestOfTheStepIsIgnored()
    {
        var menu = AtLogin();
        TypeKeys(menu, "R");
        var waves = menu.Fx.NumActiveShockWaves;

        // One step with "U", O.K., then "X", "Y" and Esc: only U and O.K. act.
        TypeKeys(menu, "U\nXY\u001b");
        Assert.Equal("RU", menu.Director.PlayerName);
        Assert.Equal("", menu.Director.Textbox.Text);
        Assert.Equal("login_out", menu.Director.State);
        Assert.Equal(waves + 2, menu.Fx.NumActiveShockWaves);
    }

    [Fact]
    public void Typed_SeveralKeysInOneStep_ActInOrder_OthersIgnored()
    {
        var menu = AtLogin();
        var waves = menu.Fx.NumActiveShockWaves;
        TypeKeys(menu, "AB\bC a!");
        // A, B, DEL, C each act (four waves); ' ', 'a' and '!' are not name-entry keys.
        Assert.Equal("AC", menu.Director.Textbox.Text);
        Assert.Equal(waves + 4, menu.Fx.NumActiveShockWaves);
        Assert.Equal("login", menu.Director.State);
    }

    [Fact]
    public void MaxNameLength_Is12_TypedAndClickedLettersStopThere()
    {
        Assert.Equal(12, Director.MaxNameLength);
        var menu = AtLogin();
        for (var i = 0; i < 12; i++)
        {
            TypeKeys(menu, "W");
        }

        Assert.Equal(new string('W', 12), menu.Director.Textbox.Text);

        // A 13th typed letter: the key's wave fires (as a click would), the text stays.
        var waves = menu.Fx.NumActiveShockWaves;
        TypeKeys(menu, "R");
        Assert.Equal(new string('W', 12), menu.Director.Textbox.Text);
        Assert.Equal(waves + 1, menu.Fx.NumActiveShockWaves);

        // A 13th clicked letter: the same.
        Press(menu, KeyX);
        Assert.Equal(new string('W', 12), menu.Director.Textbox.Text);

        // DEL still works at the cap, and a letter fits again after it.
        Press(menu, KeyDel);
        TypeKeys(menu, "N");
        Assert.Equal(new string('W', 11) + "N", menu.Director.Textbox.Text);
    }

    [Fact]
    public void MaxNameLength_ALongerSavedName_IsNotCut()
    {
        var menu = AtMain();
        var longName = new string('Q', 20);
        menu.Director.PlayerName = longName;
        menu.Step();
        Assert.Equal(longName, menu.Director.PlayerName);
    }

    [Fact]
    public void MaxNameLength_TwelveWsAndTheCursorFitTheTextBox_OnTheShippedFont()
    {
        // The name is drawn in minstrel_36 at 52 in the 662 px box (Director.cs: the MenuTextbox), centred with a
        // blinking '_' after it. The ticket's measure: W 39.0 px, '_' 18.8 px, so 12 W + 2 '_' ≈ 505.6 px.
        var measure = Directors.Measure();
        var name = measure.MeasureString(new string('W', Director.MaxNameLength), "minstrel_36", 52f);
        var underscore = measure.MeasureString("_", "minstrel_36", 52f);
        Assert.True(name > 0f && underscore > 0f);
        Assert.True(name + (2f * underscore) <= 662f, $"12 W + 2 _ = {name + (2f * underscore)} px");
    }

    [Fact]
    public void Main_Space_PressesPlay_WhereverThePointerIs()
    {
        // Over Set Name (197, 340), over the window; and off the window. Space is no click: no LeftReleased.
        foreach (var over in new[] { true, false })
        {
            var menu = AtMain();
            menu.Step(NoInput with { TypedKeys = " ", MousePosition = new Vector2(197f, 340f), MouseOverWindow = over });
            Assert.Equal("main_out", menu.Director.State);
            Assert.Equal(1, menu.Fx.NumActiveShockWaves);
        }
    }

    [Fact]
    public void Main_ClickWithSpaceInTheSameStep_TheClickActsFirst()
    {
        // A release over View Champions and a Space in one step: the click is handled first (mouse unchanged) and the
        // Space is not applied once the state has left main.
        var menu = AtMain();
        menu.Step(NoInput with
        {
            LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 412f), TypedKeys = " ",
        });
        Assert.Equal("highscore_in", menu.Director.State);
        Assert.Equal(1, menu.Fx.NumActiveShockWaves);
    }

    [Fact]
    public void Highscore_Space_PressesBack()
    {
        var menu = AtMain();
        StepToHighscore(menu);
        Assert.Equal("highscore", menu.Director.State);

        var waves = menu.Fx.NumActiveShockWaves;
        menu.Step(NoInput with { TypedKeys = " ", MousePosition = new Vector2(603f, 530f), MouseOverWindow = true });
        Assert.Equal("highscore_out", menu.Director.State);
        Assert.Equal(2, menu.Director.NuStage);
        Assert.Equal(waves + 1, menu.Fx.NumActiveShockWaves);
    }

    [Fact]
    public void TypedKeys_InTransitions_DoNothing()
    {
        var menu = AtMain();
        menu.Release(197, 340);
        Assert.Equal("login_in", menu.Director.State);
        var waves = menu.Fx.NumActiveShockWaves;
        TypeKeys(menu, "AB ");
        Assert.Equal("", menu.Director.Textbox.Text);
        Assert.Equal("login_in", menu.Director.State);
        Assert.Equal(waves, menu.Fx.NumActiveShockWaves);
    }

    [Fact]
    public void InputMode_IsTextEntryInLogin_MenuOnMenus()
    {
        var menu = new Menu();
        Assert.Equal(InputMode.Menu, menu.Director.InputMode);
        menu.StepTo(419);
        Assert.Equal(InputMode.Menu, menu.Director.InputMode);

        var login = AtLogin();
        Assert.Equal(InputMode.TextEntry, login.Director.InputMode);
        TypeKeys(login, "\x1b");
        Assert.Equal(InputMode.Menu, login.Director.InputMode);

        // The director's "game" state without a game logic is not in game.
        var game = AtMain();
        game.Director.ChangeStateMenu("game");
        Assert.Equal(InputMode.Menu, game.Director.InputMode);
    }

    private static FakeScoreBoard TwelveEntryBoard() => new(FakeBoardMode.Completed)
    {
        Top = Enumerable.Range(1, 12)
            .Select(i => new ScoreEntry("NAME" + i, 1300 - (100 * i), 0, 0, 0, "t" + i, DateTimeOffset.UnixEpoch))
            .ToList(),
    };

    private static StepDrawList StepToHighscore(Menu menu)
    {
        menu.Release(197, 412);
        // 45 + 45 + 1 steps of highscore_in, then one "highscore" step.
        for (var i = 0; i < 91; i++)
        {
            menu.Step();
        }

        Assert.Equal("highscore", menu.Director.State);
        return menu.Step();
    }

    // The champions rows are the only texts at the text box's text depth (buttons and title draw at ButtonDepth).
    private static TextRequest[] RowTexts(StepDrawList draw) =>
        draw.Requests.OfType<TextRequest>().Where(t => t.Depth == (float)MenuStyle.TextboxTxtDepth).ToArray();

    [Fact]
    public void ViewChampions_ShowsTheTopTen_InBoardOrder_InsideTheBox()
    {
        var menu = AtMain();
        var board = TwelveEntryBoard();
        menu.Director.ScoreBoard = board;

        var draw = StepToHighscore(menu);
        Assert.Equal("highscore", menu.Director.State);
        Assert.Equal(new[] { Director.ChampionsCount }, board.TopRequests);
        Assert.Equal(10, Director.ChampionsCount);

        var texts = RowTexts(draw);
        // 10 rows of two texts each: "rank. name" and the score.
        Assert.Equal(20, texts.Length);
        var rows = texts.Where(t => t.Justify == Justify.Left).ToArray();
        Assert.Equal(Enumerable.Range(1, 10).Select(i => $"{i}. NAME{i}"), rows.Select(r => r.Text));
        var all = draw.Requests.OfType<TextRequest>().ToArray();
        Assert.DoesNotContain(all, t => t.Text.Contains("NAME11", StringComparison.Ordinal));
        Assert.DoesNotContain(all, t => t.Text.Contains("NAME12", StringComparison.Ordinal));

        var box = menu.Director.Textbox;
        var top = box.TableDisplayY - (0.5 * box.TableDisplayH);
        var bottom = box.TableDisplayY + (0.5 * box.TableDisplayH);
        var left = box.TableDisplayX - (0.5 * box.TableDisplayW);
        var right = box.TableDisplayX + (0.5 * box.TableDisplayW);
        for (var i = 0; i < 10; i++)
        {
            var row = rows[i];
            var expectedScore = (1200 - (100 * i)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var score = texts.Single(t => t.Text == expectedScore && t.Y == row.Y && t.Justify == Justify.Right);
            Assert.Equal(Justify.Left, row.Justify);
            Assert.Equal((float)MenuStyle.TextboxTxtDepth, row.Depth);
            Assert.Equal((float)MenuStyle.TextboxTxtDepth, score.Depth);
            Assert.Equal(((float)box.ColTxt.R, (float)box.ColTxt.G, (float)box.ColTxt.B, (float)box.ColTxt.A),
                (row.R, row.G, row.B, row.A));
            Assert.True(row.Y >= top && row.Y + ChampionsTable.Size <= bottom, $"row {i} outside the box");
            Assert.True(row.X > left && score.X < right, $"row {i} outside the box");
            Assert.Equal((float)(top + ChampionsTable.FirstRowTop + (ChampionsTable.RowStep * i)), row.Y);
        }

        // The title is unchanged.
        Assert.Equal("HIGHSCORE TABLE", menu.Director.TitleText!.Text);
        // Still one lookup per visit.
        menu.Step();
        Assert.Equal(new[] { 10 }, board.TopRequests);
    }

    [Theory]
    [InlineData(FakeBoardMode.Faulted)]
    [InlineData(FakeBoardMode.Throws)]
    public void ViewChampions_AFailedLookup_DrawsNoRows(FakeBoardMode mode)
    {
        var menu = AtMain();
        var board = new FakeScoreBoard(mode) { Top = TwelveEntryBoard().Top };
        menu.Director.ScoreBoard = board;

        var draw = StepToHighscore(menu);
        Assert.Equal(new[] { 10 }, board.TopRequests);
        Assert.Empty(menu.Director.Champions);
        Assert.Empty(RowTexts(draw));
        Assert.DoesNotContain(draw.Requests.OfType<TextRequest>(), t => t.Text.Contains("NAME", StringComparison.Ordinal));
    }

    [Fact]
    public void ViewChampions_NoBoard_DrawsNoRows()
    {
        var menu = AtMain();
        Assert.Null(menu.Director.ScoreBoard);

        var draw = StepToHighscore(menu);
        Assert.Empty(menu.Director.Champions);
        Assert.Empty(RowTexts(draw));
    }

    [Fact]
    public void MainScene_WiresGameStartToRainWarp()
    {
        var scene = new MainScene(new Effects(), new GameCamera(), new Mulberry32(12345), Directors.Measure());
        scene.Enter();
        Assert.False(scene.Environment.DropletsGenerateWarp);
        Assert.NotNull(scene.Director.OnGameStart);

        scene.Director.OnGameStart!();

        Assert.True(scene.Environment.DropletsGenerateWarp);
    }
}
