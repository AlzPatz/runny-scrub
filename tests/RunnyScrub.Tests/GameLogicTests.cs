using System.Numerics;
using System.Text.Json.Nodes;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="GameLogic"/> (<c>gamelogic.js</c> part 1) driven through the <see cref="Director"/>'s <c>game</c> state
/// with fake score boards: the A7 reply timing, the ACK and NAK texts, the Q11 way back to the menu, game_init's run
/// seed and snapshot, the intro hand-off to the recorder, and the end states (Q10 submit, the dead message, "Score
/// Uploaded...", "RUNNING IS FUTILE", the end table, Re-Try and Quit).
/// </summary>
public class GameLogicTests
{
    private static readonly StepInputState NoInput = new(false, false, false, false, false, false, Vector2.Zero);

    /// <summary>The main screen's pieces without the scenery: what the game logic touches.</summary>
    private sealed class Harness
    {
        public Harness(IScoreBoard? board)
            : this(board, Tuning.Original)
        {
        }

        public Harness(IScoreBoard? board, Tuning tuning)
        {
            Global = new CountingRandom(new Mulberry32(12345));
            World = new MainWorld
            {
                CharacterSpeedTarget = MainWorld.CharacterSpeedBase, DifficultyCurrentScalar = 0.3, Tuning = tuning,
            };
            Fx = new Effects();
            Director = Directors.Create(Fx, Global);
            Platforms = new PlatformBuilder(World, Director) { Rng = Global };
            Platforms.Initialise();
            Character = new Character(World, Platforms);
            Recorder = new InputRecorder();
            Logic = new GameLogic(World, Director, Platforms, Character, Director.Server, Global, board, "tok", Recorder);
            Director.GameLogic = Logic;
        }

        public CountingRandom Global { get; }
        public Effects Fx { get; }
        public MainWorld World { get; }
        public Director Director { get; }
        public PlatformBuilder Platforms { get; }
        public Character Character { get; }
        public InputRecorder Recorder { get; }
        public GameLogic Logic { get; }
        public GameCamera Camera { get; } = new() { Zoom = 0.7f };
        public StepDrawList Draw { get; } = new();
        public List<string?> LogicStates { get; } = [];
        public List<string?> DirectorStates { get; } = [];

        /// <summary>Play pressed: the director enters "game" (director.js:1541 initialises the game logic).</summary>
        public void Play() => Director.ChangeStateMenu("game");

        /// <summary>
        /// Play pressed after the menu was built (main_in builds the buttons and the title text the end screen uses).
        /// </summary>
        public void PlayFromMenu()
        {
            Director.ChangeStateMenu("main_in");
            Director.ChangeStateMenu("game");
        }

        /// <summary>One step in the main screen's order (mainscreen.js:172-179), the recorder first as on the loop.</summary>
        public void Step(StepInputState? input = null)
        {
            var state = input ?? NoInput;
            Recorder.Record(state);
            Draw.Clear();
            Director.Update(Platforms, state, Draw);
            Platforms.Update();
            Director.UpdateCameraBounds(Camera);
            Note(LogicStates, Logic.State);
            Note(DirectorStates, Director.State);
        }

        public void StepUntil(Func<bool> done, int max)
        {
            for (var i = 0; i < max && !done(); i++)
            {
                Step();
            }

            Assert.True(done(), $"not reached in {max} steps; logic {Logic.State}, director {Director.State}");
        }

        private static void Note(List<string?> list, string? s)
        {
            if (list.Count == 0 || list[^1] != s)
            {
                list.Add(s);
            }
        }
    }

    [Fact]
    public void A7_ACompletedReply_IsNotTakenBeforeTheSixthUpdate()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.Logic.Initialise();
        Assert.Equal("waitingforserver_gamestart", h.Logic.State);

        for (var update = 1; update <= 5; update++)
        {
            h.Logic.Update(NoInput, h.Draw);
            Assert.False(h.Logic.ReplyReady, $"ready at update {update}");
        }

        h.Logic.Update(NoInput, h.Draw);
        Assert.True(h.Logic.ReplyReady);
    }

    [Fact]
    public void A7_ANeverCompletingReply_KeepsTheBoxSpinning()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Never));
        h.Play();
        for (var i = 0; i < 300; i++)
        {
            h.Step();
            Assert.False(h.Logic.ReplyReady);
        }

        Assert.Equal("waitingforserver_gamestart", h.Logic.State);
        Assert.Equal("game", h.Director.State);
        // The wait square: 50 px, still turning.
        var box = h.Draw.Requests.OfType<SpriteRequest>().Last(r => r.Gui && r.Tex == "whitepixel" && r.W == 50f);
        Assert.NotEqual(0f, box.RotDeg);
    }

    [Theory]
    [InlineData(FakeBoardMode.Faulted)]
    [InlineData(FakeBoardMode.Throws)]
    public void Q11_AFailedLookup_ShowsNak_ThenReturnsToTheMainMenu(FakeBoardMode mode)
    {
        var board = new FakeScoreBoard(mode);
        var h = new Harness(board);
        h.Play();
        Assert.Equal(new[] { "tok" }, board.Lookups);

        h.StepUntil(() => h.Logic.State == "server_displaymsg", 200);
        Assert.Equal(GameLogic.NakText, h.Director.Server.Text);
        Assert.False(h.Logic.ReplyOk);
        Assert.Null(h.Logic.PersonalBest);

        h.StepUntil(() => h.Director.State == "main", 600);
        Assert.Equal(
            new[] { "waitingforserver_gamestart", "server_displaystartmsg_intro", "server_displaymsg", "server_transtomenu" },
            h.LogicStates.Where(s => s is not null));
        Assert.Equal(new[] { "game", "bg_frame_in", "main_in", "main" }, h.DirectorStates);
        // No run was set up.
        Assert.False(h.Character.Active);
        Assert.Null(h.Logic.Snapshot);
    }

    [Fact]
    public void Ack_ShowsTheOriginalText_AndRunsToTheIntro()
    {
        var best = new ScoreEntry("ref", 1234, 1.0, 2.0, 3, "tok", DateTimeOffset.UnixEpoch);
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed) { Best = best });
        h.Play();

        h.StepUntil(() => h.Logic.State == "server_displaymsg", 200);
        Assert.Equal(GameLogic.AckText, h.Director.Server.Text);
        Assert.True(h.Logic.ReplyOk);
        Assert.Same(best, h.Logic.PersonalBest);
        // webservices.js:128: two random letters per character.
        Assert.Equal(2 * GameLogic.AckText.Length, h.Director.Server.RndChars.Count);

        h.StepUntil(() => h.Logic.State == "game_intro", 600);
        Assert.Equal(
            new[]
            {
                "waitingforserver_gamestart", "server_displaystartmsg_intro", "server_displaymsg",
                "server_transtogame", "bg_borderout", "game_init", "game_intro",
            },
            h.LogicStates.Where(s => s is not null));
        Assert.Equal(new[] { "game" }, h.DirectorStates);
    }

    [Fact]
    public void NoBoard_IsAnInstantEmptyReply_TakenOnTheSixthUpdate()
    {
        var h = new Harness(null);
        h.Logic.Initialise();
        for (var update = 1; update <= 5; update++)
        {
            h.Logic.Update(NoInput, h.Draw);
        }

        Assert.False(h.Logic.ReplyReady);
        h.Logic.Update(NoInput, h.Draw);
        Assert.True(h.Logic.ReplyReady);
    }

    [Fact]
    public void GameInit_DrawsTheRunSeedFirst_SwitchesTheStream_SnapshotsBeforeTheScrollAndSetUpForIntro()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        CountingRandom? run = null;
        h.Logic.RunStreamFactory = seed => run = new CountingRandom(new Mulberry32(seed));
        h.Play();
        h.StepUntil(() => h.Logic.State == "game_init", 600);

        // The state before the game_init step.
        var globalState = h.Global.State;
        var globalCalls = h.Global.Calls;
        var focusX = h.Director.CameraFocusX;
        var focusY = h.Director.CameraFocusY;
        var active = h.Platforms.PlatformActive.ToArray();
        var left = h.Platforms.PlatformLeft.ToArray();
        var top = h.Platforms.PlatformTop.ToArray();

        h.Step();
        Assert.Equal("game_intro", h.Logic.State);

        // A3: one draw from the global stream, (uint)floor(x·2^32), then the builder on Mulberry32(runSeed).
        var expectedSeed = (uint)Math.Floor(new Mulberry32(globalState).NextDouble() * 4294967296.0);
        Assert.Equal(expectedSeed, h.Logic.RunSeed);
        Assert.Equal(globalCalls + 1, h.Global.Calls);
        Assert.NotNull(run);
        Assert.Same(run, h.Platforms.Rng);
        Assert.True(run!.Calls > 0);

        // The snapshot: before the :203 scroll (the focus has moved 33 px since) and before setUpForIntro.
        var snapshot = Assert.IsType<PlatformSnapshot>(h.Logic.Snapshot);
        Assert.Equal(focusX, snapshot.CameraFocusX);
        Assert.Equal(focusY, snapshot.CameraFocusY);
        Assert.Equal(focusX + 33.0, h.Director.CameraFocusX);
        for (var i = 0; i < MainWorld.PlatformMaxNumber; i++)
        {
            Assert.Equal(active[i], snapshot.Slots[i].Active);
            Assert.Equal(left[i], snapshot.Slots[i].Left);
            Assert.Equal(top[i], snapshot.Slots[i].Top);
        }

        // :234 Q20 kept: target = focus after the scroll + track − 400; the character starts there on the last slot.
        Assert.Equal(focusX + 33.0 + h.Logic.DistanceTotal - 400.0, h.Logic.GTargetX);
        Assert.Equal(h.Logic.GTargetX, h.Character.StartX);
        Assert.Equal(64.0, h.Character.PositionY);
        Assert.True(h.Character.Active);
        Assert.Equal(h.Platforms.NumActivePlatforms - 1, h.Character.PlatformCurrent);
    }

    [Fact]
    public void CalcAccIntegral_IsTheJsFormula_AndTheTrackIs14856Point25()
    {
        // gamelogic.js:214-228 with the main screen's constants: 7500 + 4000 + 3356.25 (the sin terms vanish at t = T).
        var d1 = GameLogic.CalcDistanceOverSmoothAcceleration(2000.0, 4000.0, 2.5);
        var d3 = GameLogic.CalcDistanceOverSmoothAcceleration(4000.0, 475.0, 1.5);
        Assert.Equal(7500.0, d1, 1e-9);
        Assert.Equal(3356.25, d3, 1e-9);
        // The first intro step's camera move (trace f=1119: 30789 → 30838).
        Assert.Equal(49.889, GameLogic.CalcAccIntegral(0.016666667, 2000.0, 4000.0, 2.5), 1e-3);
    }

    [Fact]
    public void Intro_HandsOverToGameOnStep300_StartsTheRecorder_TheDeathStepStopsIt()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.Play();
        h.StepUntil(() => h.Logic.State == "game_intro", 600);

        var introSteps = 0;
        while (h.Logic.State == "game_intro")
        {
            // The last intro step's input is held: the recorder's first bit.
            h.Step(NoInput with { LeftHeld = introSteps == 299 });
            introSteps++;
            Assert.True(introSteps <= 300);
        }

        // :252 timer += 0.016666667: 300 · 0.016666667 ≥ 5 on the 300th step.
        Assert.Equal(300, introSteps);
        Assert.Equal("game", h.Logic.State);
        Assert.Equal("running", h.Character.State);
        Assert.True(h.Recorder.Recording);
        Assert.Equal(new[] { true }, h.Recorder.Bits);
        Assert.Equal(1, h.Logic.GameSteps);
        // The intro's last camera: the target + 400, at the runner's height.
        Assert.Equal(Math.Floor(h.Logic.GTargetX + 400.0), h.Director.CameraFocusX);
        Assert.Equal(64.0, h.Director.CameraFocusY);

        // Two game steps (the character is not stepped here): the camera follows the runner, a bit per step.
        h.Step();
        h.Step(NoInput with { LeftHeld = true });
        Assert.Equal(new[] { true, false, true }, h.Recorder.Bits);
        Assert.Equal(3, h.Logic.GameSteps);
        Assert.Equal(Math.Floor(h.Character.PositionX) + 400.0, h.Director.CameraFocusX);

        // Dead: the first update flips to game_end and stops the recorder.
        h.Character.IsDead = true;
        h.Step();
        Assert.Equal("game_end", h.Logic.State);
        Assert.False(h.Recorder.Recording);
        Assert.Equal(h.Logic.GameSteps, h.Recorder.Bits.Count);
        Assert.Equal(4, h.Recorder.Bits.Count);
    }

    // From Play to the first game step (the intro's 300 steps included).
    private static void RunToGame(Harness h)
    {
        h.StepUntil(() => h.Logic.State == "game", 2000);
    }

    private static StepInputState ReleaseAt(double x, double y) =>
        NoInput with { LeftReleased = true, MousePosition = new Vector2((float)x, (float)y), MouseOverWindow = true };

    [Fact]
    public void A6_NameEnteredOnTheEntryScreen_IsOnTheNextSubmission()
    {
        var board = new FakeScoreBoard(FakeBoardMode.Completed);
        var h = new Harness(board);
        h.Director.InitialiseMenu();
        h.StepUntil(() => h.Director.State == "main", 400);

        // Set Name (197,340), then R, U, N, 1 on the keyboard (MenuKeyboard (70,219)-(730,482): 66 × 65.75 keys).
        h.Step(ReleaseAt(197, 340));
        Assert.Equal("login_in", h.Director.State);
        h.StepUntil(() => h.Director.State == "login", 200);
        h.Step(ReleaseAt(301, 318));
        h.Step(ReleaseAt(499, 318));
        h.Step(ReleaseAt(532, 449));
        h.Step(ReleaseAt(169, 252));
        Assert.Equal("RUN1", h.Director.Textbox.Text);
        // O.K.
        h.Step(ReleaseAt(603, 530));
        Assert.Equal("RUN1", h.Director.PlayerName);
        h.StepUntil(() => h.Director.State == "main", 200);

        // Play
        h.Step(ReleaseAt(401, 373));
        Assert.Equal("main_out", h.Director.State);
        RunToGame(h);
        h.Character.IsDead = true;
        h.Step();
        h.Step();

        Assert.Equal("RUN1", board.Submissions[0].Name);
    }

    // From a game step to game_end_stats_update: the runner dies, then the end states run unattended.
    private static void DieAndRunToStatsUpdate(Harness h)
    {
        h.Character.IsDead = true;
        h.StepUntil(() => h.Logic.State == "game_end_stats_update", 1000);
    }

    [Fact]
    public void GameEnd_Q10_SubmitsAtOnce_ThenDeadMessage120Steps_ScoreUploaded_RunningIsFutile_StatsUpdate()
    {
        var board = new FakeScoreBoard(FakeBoardMode.Completed);
        var h = new Harness(board);
        h.Logic.Clock = () => new DateTimeOffset(2026, 11, 9, 12, 0, 0, TimeSpan.Zero);
        h.PlayFromMenu();
        RunToGame(h);

        // The step that sees the death flips to game_end and stops the recorder; nothing is submitted yet.
        h.Character.IsDead = true;
        h.Step(NoInput with { LeftHeld = true });
        Assert.Equal("game_end", h.Logic.State);
        Assert.False(h.Recorder.Recording);
        Assert.Empty(board.Submissions);

        // Q10: the next (game_end) update submits at once (no havekey wait) and moves on.
        var x = h.Director.CameraFocusX;
        h.Step();
        Assert.Equal("game_end_submitting_score", h.Logic.State);
        Assert.False(h.Character.Active);
        Assert.False(h.Character.IsDead);
        Assert.Equal(x + 33.0, h.Director.CameraFocusX);
        var s = Assert.Single(board.Submissions);
        Assert.Same(s, h.Logic.LastSubmission);
        Assert.Equal("tok", s.InstallToken);
        // A6: no name set → the default.
        Assert.Equal("RUNNER", s.Name);
        Assert.Equal(h.Logic.RunSeed, s.RunSeed);
        Assert.Equal(h.Logic.GameSteps, s.Steps);
        Assert.Equal(h.Character.PositionX - h.Character.StartX, s.Distance);
        Assert.Equal(ScoreFormula.SecondsFromSteps(h.Logic.GameSteps), s.Seconds);
        Assert.Equal(ScoreFormula.Compute(s.Distance, s.Seconds, s.Platforms), s.Score);
        Assert.Equal(new DateTimeOffset(2026, 11, 9, 12, 0, 0, TimeSpan.Zero), s.StartedAtUtc);
        Assert.Equal(h.Recorder.Bits.ToArray(), InputLogCodec.Decode(s.InputLog.Data));
        Assert.Equal("1.0.0", s.GameVersion);
        Assert.NotNull(s.PlatformSnapshot);

        // game_end_submitting_score: dead_wait reaches 2.0 on the 120th update (the trace's f2866..f2985).
        var submittingUpdates = 0;
        while (h.Logic.State == "game_end_submitting_score")
        {
            h.Step();
            submittingUpdates++;
            Assert.True(submittingUpdates <= 120, "still submitting after 120 updates");
            if (submittingUpdates == 1)
            {
                // drawDeadMessage (:589-609) at fraction = one step / 2 s ≤ 0.1: pct = fraction · 10.
                var pct = (float)((FixedStepClock.StepSeconds / MainWorld.EndGameMinWaitScoreSubmit) * 10.0);
                var dead = Assert.Single(h.Draw.Requests.OfType<SpriteRequest>(), r => r.Tex == "deadmsg");
                Assert.Equal(
                    new SpriteRequest(true, "deadmsg", 400f, 300f, 800f, 600f, 0f, 0.6f, pct, pct, pct, pct, 0f, 0f, 1f, 1f),
                    dead);
            }
        }

        Assert.Equal(120, submittingUpdates);
        Assert.Equal("game_end_response_received_bring_in_frame_and_spin", h.Logic.State);
        // The table lookups start once the submit is taken.
        Assert.Equal(new[] { GameLogic.TopCount }, board.TopRequests);
        Assert.Equal(new[] { "tok", "tok" }, board.Lookups);

        h.StepUntil(() => h.Logic.State == "game_end_remove_submitted_msg", 600);
        Assert.Equal(GameLogic.ScoreUploadedText, h.Director.Server.Text);
        Assert.Equal("Score Uploaded...", h.Director.Server.Text);

        h.StepUntil(() => h.Logic.State == "game_end_stats_enter", 600);
        Assert.Equal("RUNNING IS FUTILE", h.Director.TitleText!.Text);

        h.StepUntil(() => h.Logic.State == "game_end_stats_update", 600);
        // A few idle steps: no input, the state holds.
        for (var i = 0; i < 10; i++)
        {
            h.Step();
            Assert.Equal("game_end_stats_update", h.Logic.State);
        }

        Assert.Equal(
            new[]
            {
                "game", "game_end", "game_end_submitting_score", "game_end_response_received_bring_in_frame_and_spin",
                "game_end_remove_submitted_msg", "game_end_stats_enter", "game_end_stats_update",
            },
            h.LogicStates.SkipWhile(state => state != "game"));
        Assert.Equal("game", h.Director.State);
        // The table (A9): this run's score is drawn.
        Assert.Contains(h.Draw.Requests.OfType<TextRequest>(), t => t.Text == "SCORE " + s.Score);
    }

    // The message square: webservices.js:60-63 requestDrawGUI("whitepixel", 400, 300, d, d, angle, web_msg_depth 0.6, ...).
    private static bool IsMsgIntroSquare(SpriteRequest r) =>
        r.Gui && r.Tex == "whitepixel" && r.X == 400f && r.Y == 300f && r.Depth == 0.6f && r.W == r.H
        && r.W >= 5f && r.W < 50f;

    [Fact]
    public void GameEndSubmittingScore_RecordsNoMsgIntroSquare_TheOriginalsIsHiddenByTheDeadmsgDepth()
    {
        // gamelogic.js:367 still calls drawMsgIntro in this state, but at web_msg_depth 0.6 (mainscreen.js:127), the
        // depth of the full-screen deadmsg quad (gamelogic.js:608). The GUI sort (graphics.js:2450-2455) draws "deadmsg"
        // first at equal depth and the depth test (LESS) hides the square. The port records only the deadmsg quad; the
        // other whitepixel GUI quads here are DrawBgGrayBordersFrac's bars at 0.89.
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.PlayFromMenu();
        RunToGame(h);
        h.Character.IsDead = true;
        h.StepUntil(() => h.Logic.State == "game_end_submitting_score", 10);

        var submittingUpdates = 0;
        while (h.Logic.State == "game_end_submitting_score")
        {
            h.Step();
            submittingUpdates++;
            Assert.True(submittingUpdates <= 120, "still submitting after 120 updates");
            var sprites = h.Draw.Requests.OfType<SpriteRequest>().ToList();
            Assert.Single(sprites, r => r.Tex == "deadmsg");
            Assert.DoesNotContain(sprites, r => r.Gui && r.Tex == "whitepixel" && r.Depth == 0.6f);
        }

        Assert.Equal(120, submittingUpdates);
        Assert.Equal("game_end_response_received_bring_in_frame_and_spin", h.Logic.State);
        // The state update still ran (webservices.js:53): 720° / 2.0 s, not the box-out's 720 / (0.333333 · 1.4).
        Assert.Equal(360.0, h.Director.Server.IntroAngularv);

        // drawSpinToAxisAllign (gamelogic.js:400): the 50 px box of shot 47 is back.
        h.Step();
        Assert.Contains(h.Draw.Requests.OfType<SpriteRequest>(),
            r => r.Gui && r.Tex == "whitepixel" && r.X == 400f && r.Y == 300f && r.Depth == 0.6f && r.W == 50f);
    }

    [Fact]
    public void MsgIntroSquare_StillDrawsWhereTheOriginalShowsIt()
    {
        // (a) waitingforserver_gamestart (gamelogic.js:63): the growing, turning intro square (shot 25).
        var start = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        start.Play();
        start.Step();
        start.Step();
        Assert.Equal("waitingforserver_gamestart", start.Logic.State);
        Assert.Contains(start.Draw.Requests.OfType<SpriteRequest>(), r => IsMsgIntroSquare(r) && r.RotDeg > 0f);

        // (b) game_end_remove_submitted_msg (gamelogic.js:442): the shrinking square after "Score Uploaded..." (shot 48).
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.PlayFromMenu();
        RunToGame(h);
        h.Character.IsDead = true;
        h.StepUntil(() => h.Logic.State == "game_end_remove_submitted_msg", 1000);
        var squares = 0;
        for (var i = 0; i < 200 && h.Logic.State == "game_end_remove_submitted_msg"; i++)
        {
            h.Step();
            if (h.Logic.State == "game_end_remove_submitted_msg"
                && h.Draw.Requests.OfType<SpriteRequest>().Any(IsMsgIntroSquare))
            {
                squares++;
            }
        }

        Assert.True(squares > 0, "no message square drawn in game_end_remove_submitted_msg");
    }

    [Fact]
    public void ReTry_FromStatsUpdate_GoesBackThroughGameIn_AndASecondRunSubmitsASecondEntry()
    {
        var board = new FakeScoreBoard(FakeBoardMode.Completed);
        var h = new Harness(board);
        h.PlayFromMenu();
        RunToGame(h);
        DieAndRunToStatsUpdate(h);
        var firstSeed = h.Logic.RunSeed;
        Assert.Single(board.Submissions);

        // input_endgamebuttons (director.js:1419-1431): a release on Re-Try (197, 458).
        h.Step(NoInput with { LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 458f) });
        Assert.Equal("game_end_move_to_retry", h.Logic.State);

        h.StepUntil(() => h.Director.State == "game_in", 200);
        h.Step();
        Assert.Equal("game", h.Director.State);
        Assert.Equal("waitingforserver_gamestart", h.Logic.State);

        // The second run: a new game_init (a new run seed from the global stream), then a death and a second submit.
        RunToGame(h);
        Assert.NotEqual(firstSeed, h.Logic.RunSeed);
        h.Character.IsDead = true;
        h.Step();
        h.Step();
        Assert.Equal(2, board.Submissions.Count);
        Assert.Equal(h.Logic.RunSeed, board.Submissions[1].RunSeed);
        Assert.Equal("game_end_submitting_score", h.Logic.State);
        Assert.Equal(new[] { "game", "game_in", "game" }, h.DirectorStates);
    }

    [Fact]
    public void DefaultRamp_FollowsTheCurveByGameSteps_ResetsAtGameEnd_AndStaysAtTheStartThroughTheNextIntro()
    {
        var tuning = Tuning.Default;
        var ramp = new DifficultyRamp(tuning);
        var board = new FakeScoreBoard(FakeBoardMode.Completed);
        var h = new Harness(board, tuning);
        h.PlayFromMenu();

        // Through game_init and the intro: the start values (ramp time 0), the planner installed from game_init.
        var introSteps = 0;
        while (h.Logic.State != "game")
        {
            h.Step();
            introSteps++;
            Assert.True(introSteps <= 2000, $"not in game after 2000 steps; logic {h.Logic.State}");
            if (h.Logic.State == "game_intro")
            {
                Assert.Equal((475.0, 0.3), (h.World.CharacterSpeedTarget, h.World.DifficultyCurrentScalar));
                Assert.NotNull(h.Platforms.Planner);
            }
        }

        // The hand-off step is game step 1: the curve at 1 step already.
        AssertOnCurve(h, ramp, 1);
        Assert.IsType<RampPlanner>(h.Platforms.Planner);

        // GameSteps 60·30, 60·240, 60·480 (the harness does not step the runner, so it never dies on its own).
        foreach (var target in new[] { 60 * 30, 60 * 240, 60 * 480 })
        {
            for (var i = 0; i < 30_000 && h.Logic.GameSteps < target; i++)
            {
                h.Step();
            }

            Assert.Equal("game", h.Logic.State);
            AssertOnCurve(h, ramp, target);
        }

        Assert.Equal(600.0, h.World.CharacterSpeedTarget, 1e-9);
        Assert.Equal(0.8, h.World.DifficultyCurrentScalar, 1e-9);

        // The death: the game step that sees it moves to game_end; the game_end update resets the ramp and the planner.
        h.Character.IsDead = true;
        h.Step();
        Assert.Equal("game_end", h.Logic.State);
        h.Step();
        Assert.Equal("game_end_submitting_score", h.Logic.State);
        Assert.Equal((475.0, 0.3), (h.World.CharacterSpeedTarget, h.World.DifficultyCurrentScalar));
        Assert.Null(h.Platforms.Planner);
        // A Default run carries its gameplay tuning (all eight knobs).
        var submitted = Assert.Single(board.Submissions);
        Assert.NotNull(submitted.GameplayTuning);
        Assert.Equal(tuning with { GrayscaleAmount = 1.0, LightningMeanSeconds = null }, submitted.GameplayTuning!.ToTuning());

        // The end screens, Re-Try and the next game_init and intro: the start values throughout.
        h.StepUntil(() => h.Logic.State == "game_end_stats_update", 1000);
        Assert.Equal((475.0, 0.3), (h.World.CharacterSpeedTarget, h.World.DifficultyCurrentScalar));
        h.Step(NoInput with { LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 458f) });
        Assert.Equal("game_end_move_to_retry", h.Logic.State);
        var initsBefore = h.LogicStates.Count(s => s == "game_init");
        var seenIntro = false;
        for (var i = 0; i < 3000 && h.Logic.State != "game"; i++)
        {
            h.Step();
            seenIntro |= h.Logic.State == "game_intro";
            if (h.Logic.State != "game")
            {
                Assert.Equal((475.0, 0.3), (h.World.CharacterSpeedTarget, h.World.DifficultyCurrentScalar));
            }
        }

        Assert.True(h.LogicStates.Count(s => s == "game_init") > initsBefore, "the Re-Try did not go through game_init");
        Assert.True(seenIntro, "the Re-Try did not go through game_intro");
        Assert.Equal("game", h.Logic.State);
        Assert.NotNull(h.Platforms.Planner);
        AssertOnCurve(h, ramp, 1);
    }

    [Fact]
    public void OriginalTuning_WritesNoRamp_AndInstallsNoPlanner()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.PlayFromMenu();
        RunToGame(h);
        // A value the ramp would overwrite if it wrote anything.
        h.World.CharacterSpeedTarget = 123.0;
        h.World.DifficultyCurrentScalar = 0.123;
        for (var i = 0; i < 120; i++)
        {
            h.Step();
        }

        Assert.Null(h.Platforms.Planner);
        Assert.Equal((123.0, 0.123), (h.World.CharacterSpeedTarget, h.World.DifficultyCurrentScalar));
        h.Character.IsDead = true;
        h.Step();
        h.Step();
        Assert.Equal("game_end_submitting_score", h.Logic.State);
        Assert.Equal((123.0, 0.123), (h.World.CharacterSpeedTarget, h.World.DifficultyCurrentScalar));
        Assert.Null(h.Logic.LastSubmission!.GameplayTuning);
    }

    private static void AssertOnCurve(Harness h, DifficultyRamp ramp, int gameSteps)
    {
        Assert.Equal(gameSteps, h.Logic.GameSteps);
        var t = gameSteps * (double)FixedStepClock.StepSeconds;
        Assert.Equal(ramp.Speed(t), h.World.CharacterSpeedTarget);
        Assert.Equal(ramp.Difficulty(t), h.World.DifficultyCurrentScalar);
    }

    [Fact]
    public void Quit_FromStatsUpdate_ReachesMainInThenMain_TheLogicStaysInMoveToMainmenu()
    {
        var board = new FakeScoreBoard(FakeBoardMode.Completed);
        var h = new Harness(board);
        h.PlayFromMenu();
        RunToGame(h);
        DieAndRunToStatsUpdate(h);

        h.Step(NoInput with { LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 530f) });
        Assert.Equal("game_end_move_to_mainmenu", h.Logic.State);

        h.StepUntil(() => h.Director.State == "main", 400);
        Assert.Equal(new[] { "game", "main_in", "main" }, h.DirectorStates);
        Assert.Equal("game_end_move_to_mainmenu", h.Logic.State);
        Assert.Single(board.Submissions);
    }

    [Fact]
    public void EndButtons_AReleaseOffTheButtonsOrOffTheWindow_DoesNothing_ReTryIs1_QuitIs2()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.PlayFromMenu();
        RunToGame(h);
        DieAndRunToStatsUpdate(h);

        // Between the two buttons (Re-Try ends at y 486, Quit starts at 502), and off the window.
        h.Step(NoInput with { LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 494f) });
        Assert.Equal("game_end_stats_update", h.Logic.State);
        h.Step(NoInput with { LeftReleased = true, MouseOverWindow = false, MousePosition = new Vector2(197f, 458f) });
        Assert.Equal("game_end_stats_update", h.Logic.State);

        var director = h.Director;
        Assert.Equal(1, director.InputEndgameButtons(
            NoInput with { LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 458f) }));
        Assert.Equal(2, director.InputEndgameButtons(
            NoInput with { LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 530f) }));
        Assert.Equal(0, director.InputEndgameButtons(NoInput));
    }

    [Fact]
    public void EndScreen_Space_PressesReTry_EvenWithThePointerOverQuit()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.PlayFromMenu();
        RunToGame(h);
        DieAndRunToStatsUpdate(h);
        Assert.Equal(InputMode.Menu, h.Director.InputMode);

        // InputEndgameButtons alone: Space with the pointer over Quit (197, 530) is Re-Try, with its wave.
        h.Fx.SetShockWaveActive(true);
        var waves = h.Fx.NumActiveShockWaves;
        var space = NoInput with { TypedKeys = " ", MouseOverWindow = true, MousePosition = new Vector2(197f, 530f) };
        Assert.Equal(1, h.Director.InputEndgameButtons(space));
        Assert.Equal(waves + 1, h.Fx.NumActiveShockWaves);
        Assert.Equal(0, h.Director.InputEndgameButtons(NoInput with { TypedKeys = "A" }));

        // Through the step: the logic goes to Re-Try.
        h.Step(space);
        Assert.Equal("game_end_move_to_retry", h.Logic.State);
    }

    [Fact]
    public void EndScreen_AClickOnQuit_StillWinsOverASpaceInTheSameStep()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        h.PlayFromMenu();
        RunToGame(h);
        DieAndRunToStatsUpdate(h);

        h.Step(NoInput with
        {
            LeftReleased = true, MouseOverWindow = true, MousePosition = new Vector2(197f, 530f), TypedKeys = " ",
        });
        Assert.Equal("game_end_move_to_mainmenu", h.Logic.State);
    }

    [Fact]
    public void InputMode_GameOnlyWhileTheGameRuns_MenuOnTheStartBoxAndTheEndScreens()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        Assert.Equal(InputMode.Menu, h.Director.InputMode);
        h.PlayFromMenu();
        Assert.Equal("game", h.Director.State);
        // The start box (waitingforserver_gamestart and on) is a menu screen.
        Assert.Equal(InputMode.Menu, h.Director.InputMode);

        var seen = new List<(string? Logic, InputMode Mode)>();
        for (var i = 0; i < 2000 && h.Logic.State != "game"; i++)
        {
            h.Step();
            if (seen.Count == 0 || seen[^1].Logic != h.Logic.State)
            {
                seen.Add((h.Logic.State, h.Director.InputMode));
            }
        }

        Assert.Equal("game", h.Logic.State);
        foreach (var (logic, mode) in seen)
        {
            Assert.Equal(logic is "game_init" or "game_intro" or "game" ? InputMode.Game : InputMode.Menu, mode);
        }

        Assert.Contains(seen, s => s.Logic == "game_intro");
        Assert.Equal(InputMode.Game, h.Director.InputMode);

        DieAndRunToStatsUpdate(h);
        Assert.Equal(InputMode.Menu, h.Director.InputMode);
    }

    [Fact]
    public void AFaultedSubmit_IsObserved_AndTheEndScreensStillRun()
    {
        var board = new FakeScoreBoard(FakeBoardMode.Completed) { SubmitMode = FakeBoardMode.Faulted };
        var h = new Harness(board);
        h.PlayFromMenu();
        RunToGame(h);
        DieAndRunToStatsUpdate(h);
        Assert.Single(board.Submissions);
        Assert.Equal("game_end_stats_update", h.Logic.State);
    }

    [Fact]
    public void AThrowingSubmit_CountsAsFaulted_AndTheEndScreensStillRun()
    {
        var board = new FakeScoreBoard(FakeBoardMode.Completed) { SubmitMode = FakeBoardMode.Throws };
        var h = new Harness(board);
        h.PlayFromMenu();
        RunToGame(h);
        DieAndRunToStatsUpdate(h);
        Assert.Single(board.Submissions);
    }

    [Fact]
    public void ANeverCompletingSubmit_HoldsInSubmittingScore()
    {
        var board = new FakeScoreBoard(FakeBoardMode.Completed) { SubmitMode = FakeBoardMode.Never };
        var h = new Harness(board);
        h.PlayFromMenu();
        RunToGame(h);
        h.Character.IsDead = true;
        for (var i = 0; i < 400; i++)
        {
            h.Step();
        }

        Assert.Equal("game_end_submitting_score", h.Logic.State);
        Assert.False(h.Logic.SubmitDone);
    }

    [Fact]
    public void EndTable_ShowsTheBoardsTopEntries_AndThePersonalBestLookedUpAfterTheSubmit()
    {
        var before = new ScoreEntry("ref", 10, 1.0, 2.0, 3, "tok", DateTimeOffset.UnixEpoch);
        var after = new ScoreEntry("ref", 99, 1.0, 2.0, 3, "tok", DateTimeOffset.UnixEpoch);
        var top = new List<ScoreEntry>();
        for (var i = 0; i < 7; i++)
        {
            top.Add(new ScoreEntry("p" + i, 1000 - i, 1.0, 2.0, 3, "t" + i, DateTimeOffset.UnixEpoch));
        }

        var board = new SwitchingBestBoard(before, after, top);
        var h = new Harness(board);
        h.PlayFromMenu();
        RunToGame(h);
        Assert.Same(before, h.Logic.PersonalBest);
        DieAndRunToStatsUpdate(h);

        Assert.Same(after, h.Logic.PersonalBest);
        Assert.Equal(top.Take(5).ToArray(), h.Logic.TopEntries.ToArray());
        var table = h.Logic.EndTable;
        Assert.Equal(h.Logic.RunScore, table.RunScore);
        Assert.Same(after, table.PersonalBest);
        Assert.Equal(5, table.Top.Count);
        h.Step();
        var texts = h.Draw.Requests.OfType<TextRequest>().Select(t => t.Text).ToList();
        Assert.Contains("BEST 99", texts);
        Assert.Contains("1. p0", texts);
        Assert.Contains("5. p4", texts);
        Assert.DoesNotContain("6. p5", texts);
    }

    /// <summary>A board whose personal best changes after the first submit (the end table's second lookup).</summary>
    private sealed class SwitchingBestBoard(ScoreEntry before, ScoreEntry after, List<ScoreEntry> top) : IScoreBoard
    {
        private bool _submitted;

        public Task SubmitAsync(ScoreSubmission submission)
        {
            _submitted = true;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ScoreEntry>> TopAsync(int n) =>
            Task.FromResult<IReadOnlyList<ScoreEntry>>(top.Take(n).ToList());

        public Task<ScoreEntry?> PersonalBestAsync(string installToken) =>
            Task.FromResult<ScoreEntry?>(_submitted ? after : before);
    }

    [Fact]
    public void Snapshot_Capture_CopiesEverySlotAndTheLevelState_ToJsonInPropertyOrder()
    {
        var world = new MainWorld { CharacterSpeedTarget = MainWorld.CharacterSpeedBase, DifficultyCurrentScalar = 0.3 };
        var director = Directors.Create();
        var platforms = new PlatformBuilder(world, director) { Rng = new Mulberry32(7) };
        platforms.Initialise();
        // Build a few platforms ahead, from a moved camera.
        director.CameraFocusX = 1000.0;
        for (var i = 0; i < 10; i++)
        {
            platforms.Update();
        }

        platforms.PlatformTop[24] = 123.5f; // a stale value in a free slot is kept too
        director.CameraFocusX = 4321.0;
        director.CameraFocusY = -77.0;

        var s = PlatformSnapshot.Capture(platforms, director);

        Assert.Equal(25, s.Slots.Count);
        for (var i = 0; i < 25; i++)
        {
            Assert.Equal(platforms.PlatformActive[i], s.Slots[i].Active);
            Assert.Equal(platforms.PlatformLeft[i], s.Slots[i].Left);
            Assert.Equal(platforms.PlatformRight[i], s.Slots[i].Right);
            Assert.Equal(platforms.PlatformTop[i], s.Slots[i].Top);
            Assert.Equal(platforms.PlatformVisualtype[i], s.Slots[i].Visualtype);
            Assert.Equal(platforms.PlatformJumptype[i], s.Slots[i].Jumptype);
        }

        Assert.Equal(123.5f, s.Slots[24].Top);
        Assert.Equal(platforms.PlatformFurthestRight, s.FurthestRight);
        Assert.Equal(platforms.PlatformFurthestTop, s.FurthestTop);
        Assert.Equal(platforms.LevelCurrentplatformtrend, s.Trend);
        Assert.Equal(platforms.LevelLastplatformtype, s.LastType);
        Assert.Equal(platforms.LevelLastplatformdifficulty, s.LastDifficulty);
        Assert.Equal(4321.0, s.CameraFocusX);
        Assert.Equal(-77.0, s.CameraFocusY);

        var json = s.ToJson().ToJsonString();
        AssertInOrder(json, "\"slots\"", "\"furthestRight\"", "\"furthestTop\"", "\"trend\"", "\"lastType\"",
            "\"lastDifficulty\"", "\"cameraFocusX\"", "\"cameraFocusY\"");
        AssertInOrder(json, "\"active\"", "\"left\"", "\"right\"", "\"top\"", "\"visualtype\"", "\"jumptype\"");

        // It fits the submission's opaque field and survives a round trip.
        var submission = new ScoreSubmission { PlatformSnapshot = s.ToJson() };
        var text = System.Text.Json.JsonSerializer.Serialize(submission, ScoreJson.Options);
        Assert.Contains("\"platformSnapshot\":{\"slots\":[{\"active\":", text);
    }

    [Fact]
    public void StartReplay_EntersGameInitWithTheGivenSeed_DrawsNothingFromTheGlobalStream_StaysInTheGameState()
    {
        var h = new Harness(new FakeScoreBoard(FakeBoardMode.Completed));
        CountingRandom? run = null;
        h.Logic.RunStreamFactory = seed => run = new CountingRandom(new Mulberry32(seed));
        h.Play();

        h.Logic.StartReplay(4058110442u);
        Assert.Equal("game_init", h.Logic.State);
        var calls = h.Global.Calls;
        h.Step();

        Assert.Equal("game_intro", h.Logic.State);
        Assert.Equal(4058110442u, h.Logic.RunSeed);
        // No run-seed draw (and nothing else) from the global stream on the game_init step.
        Assert.Equal(calls, h.Global.Calls);
        Assert.NotNull(run);
        Assert.Same(run, h.Platforms.Rng);
        Assert.True(run!.Calls > 0);
        Assert.NotNull(h.Logic.Snapshot);
        Assert.Equal(new[] { "game" }, h.DirectorStates);
    }

    [Fact]
    public void Snapshot_Restore_IsTheInverseOfCapture_ForActiveAndFreedSlots()
    {
        var world = new MainWorld { CharacterSpeedTarget = MainWorld.CharacterSpeedBase, DifficultyCurrentScalar = 0.3 };
        var director = Directors.Create();
        var platforms = new PlatformBuilder(world, director) { Rng = new Mulberry32(7) };
        platforms.Initialise();
        // Build a few platforms ahead, from a moved camera (as Snapshot_Capture_… does).
        director.CameraFocusX = 1000.0;
        for (var i = 0; i < 10; i++)
        {
            platforms.Update();
        }

        Assert.Equal(-1, platforms.PlatformActive[24]);
        platforms.PlatformTop[24] = 123.5f; // a stale value in a freed slot
        director.CameraFocusX = 4321.0;
        director.CameraFocusY = -77.0;

        var first = PlatformSnapshot.Capture(platforms, director);
        var restored = PlatformSnapshot.FromJson(first.ToJson());
        var freshDirector = Directors.Create();
        var fresh = new PlatformBuilder(new MainWorld(), freshDirector);
        restored.Restore(fresh, freshDirector);
        var second = PlatformSnapshot.Capture(fresh, freshDirector);

        Assert.True(JsonNode.DeepEquals(first.ToJson(), second.ToJson()));
        // Freed (-1) entries as well as active ones.
        Assert.Equal(platforms.PlatformActive, fresh.PlatformActive);
        Assert.Contains((sbyte)-1, fresh.PlatformActive);
        Assert.Contains((sbyte)1, fresh.PlatformActive);
        Assert.Equal(123.5f, fresh.PlatformTop[24]);
        Assert.Equal(platforms.PlatformFurthestRight, fresh.PlatformFurthestRight);
        Assert.Equal(platforms.PlatformFurthestTop, fresh.PlatformFurthestTop);
        Assert.Equal(platforms.LevelCurrentplatformtrend, fresh.LevelCurrentplatformtrend);
        Assert.Equal(platforms.LevelLastplatformtype, fresh.LevelLastplatformtype);
        Assert.Equal(platforms.LevelLastplatformdifficulty, fresh.LevelLastplatformdifficulty);
        Assert.Equal(4321.0, freshDirector.CameraFocusX);
        Assert.Equal(-77.0, freshDirector.CameraFocusY);
    }

    [Fact]
    public void Snapshot_Restore_RejectsAWrongSlotCount()
    {
        var director = Directors.Create();
        var platforms = new PlatformBuilder(new MainWorld(), director);
        var snapshot = new PlatformSnapshot { Slots = [new PlatformSlotSnapshot { Active = 1 }] };

        Assert.Throws<FormatException>(() => snapshot.Restore(platforms, director));
    }

    private static void AssertInOrder(string json, params string[] keys)
    {
        var last = -1;
        foreach (var k in keys)
        {
            var at = json.IndexOf(k, StringComparison.Ordinal);
            Assert.True(at > last, $"{k} at {at} in {json}");
            last = at;
        }
    }

    [Fact]
    public void Recorder_StartLogsTheStepInProgress_StopKeepsTheBits()
    {
        var r = new InputRecorder();
        r.Record(NoInput with { LeftHeld = true });
        Assert.Empty(r.Bits);
        r.Start();
        Assert.Equal(new[] { true }, r.Bits);
        r.Record(NoInput);
        r.Record(NoInput with { LeftHeld = true });
        r.Stop();
        r.Record(NoInput with { LeftHeld = true });
        Assert.Equal(new[] { true, false, true }, r.Bits);
        Assert.Equal("0,1,1,1", r.Encode());
    }
}
