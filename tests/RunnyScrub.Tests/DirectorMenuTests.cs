using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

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
