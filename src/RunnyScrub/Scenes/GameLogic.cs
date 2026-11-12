using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using RunnyScrub.Score;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>gamelogic.js</c> (<c>:1-609</c> and <c>:611-632</c>): the start box while the score board looks up the
/// personal best (A7: it stands in for <c>startsession.php</c>), the reply message, the box going out, the border out,
/// <c>game_init</c> (the run seed, the platform builder's own stream, the platform snapshot, the 5 s camera track,
/// <c>setUpForIntro</c>, the character on the starting ledge), <c>game_intro</c>, <c>game</c> (the camera follows the
/// runner), and the end states: <c>game_end</c> (the run is submitted to the score board, in place of
/// <c>endsession.php</c>), <c>game_end_submitting_score</c> (the dead message for at least 2 s),
/// <c>game_end_response_received_bring_in_frame_and_spin</c> ("Score Uploaded..."), <c>game_end_remove_submitted_msg</c>,
/// <c>game_end_stats_enter</c> ("RUNNING IS FUTILE"), <c>game_end_stats_update</c> (the end table, Re-Try / Quit) and
/// <c>game_end_move_to_retry</c> / <c>game_end_move_to_mainmenu</c>. The director calls <see cref="Initialise"/> on
/// entering its <c>game</c> state and <see cref="Update"/> every step in it.
/// </summary>
/// <remarks>
/// Bug fixes: Q11 (a failed start hung on the message box, <c>:126-136</c>): a faulted reply shows the NAK text and
/// then goes through the new state <c>server_transtomenu</c> back to the menu. Q10 (<c>game_end</c> waited on
/// <c>havekey</c>, <c>:332</c>): the run is submitted on the first game_end update, with no key. Q8 (<c>score=999</c>,
/// <c>:348</c>): the submission carries <see cref="ScoreFormula"/> of d, t, p (A4). Kept: Q20 (the target keeps the
/// <c>− c_halfwidth</c> the author doubted, <c>:234</c>), Q9 (difficulty fixed 0.3, the main screen's), Q18 (the
/// intro timer's fixed 0.016666667 per step, <c>:252</c>, exact under the fixed step). Kept as written (Q-candidate):
/// <c>drawDeadMessage</c> (<c>:601</c>) feeds <c>dead_msg_actual_percentage</c> (1.0) into the flash's sine rather
/// than the fraction, so the "flash" is the constant 1 + 0.1·sin(4) ≈ 0.924 between the fade in and the fade out.
/// Rendering: in <c>game_end_submitting_score</c> the message square (<c>drawMsgIntro</c>, <c>:367</c>) only updates
/// its state and records no quad, because in the original the deadmsg quad at the same depth 0.6 (<c>:608</c>) is
/// drawn first and the depth test hides the square (the port's sprite batch has no depth-buffer occlusion).
/// Not ported: <c>ticksession</c> every 15 s (<c>:302-324</c>, no server).
/// A3: <c>runSeed</c> is drawn from the global stream first thing in the game_init case, and the platform builder
/// draws from its own <see cref="Mulberry32"/>(runSeed) from then on. A7: the original box texts ("Score Uploaded..."
/// kept), and a reply (the start lookup, the submit) is taken no sooner than the 6th update after the call (the
/// reference's XHR replied 6 frames after the send). A faulted submit is observed and the sequence goes on (the JS
/// only logs the reply either way, <c>:377-387</c>). After the submit the board is asked for its top 5 and the personal
/// best again, so the end table (A9, <see cref="EndGameTable"/>) includes this run.
/// Ramp (<see cref="DifficultyRamp"/>, only when <see cref="Tuning.RampSeconds"/> &gt; 0; Original writes nothing and
/// keeps the fixed difficulty above): the world's difficulty and speed target are set from the ramp at
/// t = <see cref="GameSteps"/> × <see cref="FixedStepClock.StepSeconds"/> (variable step: <see cref="GameSeconds"/>)
/// on every game step (the hand-off step is
/// step 1), before the runner and the builder update; they go back to the start values at game_init and on the
/// game_end update. The builder's <see cref="PlatformBuilder.Planner"/> is set at game_init and cleared at game_end.
/// </remarks>
public sealed class GameLogic
{
    /// <summary>The ACK text (<c>gamelogic.js:102</c>, A7).</summary>
    public const string AckText = "::ACK:: Fugitive Targetted... ::EOT::";

    /// <summary>The NAK text (<c>gamelogic.js:95</c>, A7).</summary>
    public const string NakText = "::NAK:: ERROR!... Unable to find fugitive... ::EOT::";

    /// <summary>The reply is taken on the update at least this many updates after the call (A7).</summary>
    public const int ReplyMinUpdates = 6;

    /// <summary>The end message once the run is submitted (<c>gamelogic.js:402</c>, A7: kept).</summary>
    public const string ScoreUploadedText = "Score Uploaded...";

    /// <summary>The end screen's title (<c>gamelogic.js:459</c>).</summary>
    public const string RunningIsFutileText = "RUNNING IS FUTILE";

    /// <summary>How many entries the end table asks the board for (<c>TopAsync(5)</c>, A9).</summary>
    public const int TopCount = 5;

    private readonly MainWorld _main;
    private readonly Director _director;
    private readonly PlatformBuilder _platforms;
    private readonly Character _character;
    private readonly WebServices _server;
    private readonly IRandomSource _global;
    private readonly IScoreBoard? _scoreBoard;
    private readonly string _installToken;
    private readonly InputRecorder _recorder;

    // The difficulty and speed ramp of the world's tuning (no ramp, and nothing written, when RampSeconds is 0).
    private readonly DifficultyRamp _ramp;

    // Control for the web services pause (gamelogic.js:7-9) and the working values (:11-13).
    private bool _wbtoggle;
    private bool _wbtoggle2;
    private double _wbtimer;
    private double _fraction;
    private double _frac;

    // The reply (A7) and how many updates have run since the call.
    private Task<ScoreEntry?>? _reply;
    private int _updatesSinceCall;
    private bool _replyOk;

    // game_init's track (:214-236).
    private double _durationStage1;
    private double _durationStage2;
    private double _durationStage3;
    private double _vInit;
    private double _vMax;
    private double _vMin;
    private double _distanceStage1;
    private double _distanceStage2;
    private double _distanceStage3;
    private double _gCurrentX;
    private double _gCurrentY;
    private double _gDeltaY;
    private double _posX;

    // The end states' working values (gamelogic.js:352-353, :366, :392, :426, :507).
    private double _deadWait;
    private bool _deadWaitPass;
    private double _deadWaitPercentage;
    private bool _doneSomethingToggle;
    private bool _bend;
    private int _res;

    // The run's start time (sampled at game_init), the submit (Q10) and the table lookups after it.
    private DateTimeOffset _startedAt;
    private Task? _submit;
    private int _updatesSinceSubmit;
    private Task<IReadOnlyList<ScoreEntry>>? _top;
    private Task<ScoreEntry?>? _best;
    private bool _lookupsTaken;

    // T16 replay: the run seed the next game_init takes instead of drawing one (null: draw from the global stream).
    private uint? _replaySeed;

    public GameLogic(
        MainWorld main,
        Director director,
        PlatformBuilder platforms,
        Character character,
        WebServices server,
        IRandomSource global,
        IScoreBoard? scoreBoard,
        string installToken,
        InputRecorder recorder)
    {
        _main = main;
        _director = director;
        _platforms = platforms;
        _character = character;
        _server = server;
        _global = global;
        _scoreBoard = scoreBoard;
        _installToken = installToken;
        _recorder = recorder;
        _ramp = new DifficultyRamp(main.Tuning);
    }

    /// <summary><c>state</c> (<c>gamelogic.js:4</c>); null (undefined) until <see cref="Initialise"/>.</summary>
    public string? State { get; private set; }

    /// <summary>The run seed drawn at game_init (A3).</summary>
    public uint RunSeed { get; private set; }

    /// <summary>The platform builder's state at game_init (taken before anything is drawn from the run stream).</summary>
    public PlatformSnapshot? Snapshot { get; private set; }

    /// <summary>The personal best the board replied with (null: none, or a failed lookup).</summary>
    public ScoreEntry? PersonalBest { get; private set; }

    /// <summary>
    /// The JS's <c>director.bGoodToGo</c> (A7): the board's task has completed and at least
    /// <see cref="ReplyMinUpdates"/> updates have run since the call.
    /// </summary>
    public bool ReplyReady => _reply is { IsCompleted: true } && _updatesSinceCall >= ReplyMinUpdates;

    /// <summary>True when the reply taken was a successful lookup (the JS's 5-char key, <c>:99-103</c>).</summary>
    public bool ReplyOk => _replyOk;

    /// <summary>Steps in the <c>game</c> state, counting the game_intro → game step (S1's steps).</summary>
    public int GameSteps { get; private set; }

    /// <summary>
    /// The summed step time over the same steps as <see cref="GameSteps"/> (the hand-off step's time, then each game
    /// step's). The variable-step run's ramp clock and submitted seconds; kept but not read under the fixed step.
    /// </summary>
    public double GameSeconds { get; private set; }

    /// <summary>The step's time the timers advance by (<see cref="StepTime.Fixed"/> unless set).</summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    /// <summary><c>timer</c> (<c>:11</c>), the intro's clock.</summary>
    public double Timer { get; private set; }

    /// <summary><c>distance_total</c> (<c>:226</c>), the camera track's length.</summary>
    public double DistanceTotal { get; private set; }

    /// <summary><c>g_targetx</c> (<c>:234</c>): where the runner starts.</summary>
    public double GTargetX { get; private set; }

    /// <summary><c>g_targety</c> (<c>:235</c>).</summary>
    public double GTargetY { get; private set; }

    /// <summary>
    /// Builds the run's own platform stream from the run seed (A3). Tests swap in a counting wrapper.
    /// </summary>
    public Func<uint, IRandomSource> RunStreamFactory { get; set; } = seed => new Mulberry32(seed);

    /// <summary>The wall clock the run's <see cref="ScoreSubmission.StartedAtUtc"/> is read from, at game_init.</summary>
    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

    /// <summary>The submission's game version: the assembly version (the csproj's <c>Version</c>), three parts.</summary>
    public string GameVersion { get; set; } = typeof(GameLogic).Assembly.GetName().Version?.ToString(3) ?? "";

    /// <summary>The last run submitted (built on the game_end update); null before the first death.</summary>
    public ScoreSubmission? LastSubmission { get; private set; }

    /// <summary>The last run's score (<see cref="LastSubmission"/>'s), 0 before the first death.</summary>
    public int RunScore => LastSubmission?.Score ?? 0;

    /// <summary>
    /// The JS's <c>director.bGoodToGo</c> for the end session (A7): the submit has completed (faulted counts) and at
    /// least <see cref="ReplyMinUpdates"/> updates have run since the call.
    /// </summary>
    public bool SubmitDone => _submit is { IsCompleted: true } && _updatesSinceSubmit >= ReplyMinUpdates;

    /// <summary>The board's top entries asked for after the submit; empty until that lookup succeeds.</summary>
    public IReadOnlyList<ScoreEntry> TopEntries =>
        _top is { IsCompletedSuccessfully: true } top ? top.Result : Array.Empty<ScoreEntry>();

    /// <summary>What the end table shows (A9): this run's score, the personal best and the top entries.</summary>
    public EndGameTable EndTable => new(RunScore, PersonalBest, TopEntries);

    /// <summary>
    /// <c>initialise</c> = <c>resetGameLogicAndSendSessionStartRequest</c> (<c>gamelogic.js:22-47</c>): the start box
    /// state, and the personal-best lookup started in place of <c>startsession.php</c>. No board gives an
    /// already-completed empty reply; a board that throws at once counts as a failed (faulted) lookup. The task is
    /// never awaited: <see cref="Update"/> polls it.
    /// </summary>
    public void Initialise()
    {
        State = "waitingforserver_gamestart";
        _wbtoggle = false;
        _wbtimer = 0.0;
        _updatesSinceCall = 0;
        _replyOk = false;
        PersonalBest = null;
        // The previous run's submit and table lookups (a Re-Try); LastSubmission stays until the next death.
        _submit = null;
        _top = null;
        _best = null;
        _lookupsTaken = false;
        if (_scoreBoard is null)
        {
            _reply = Task.FromResult<ScoreEntry?>(null);
        }
        else
        {
            try
            {
                _reply = _scoreBoard.PersonalBestAsync(_installToken);
            }
            catch (Exception e)
            {
                _reply = Task.FromException<ScoreEntry?>(e);
            }
        }
    }

    /// <summary>
    /// T16 replay: enters game_init with a known run seed. The next <see cref="Update"/> runs the game_init case
    /// exactly as the real game does (the builder on <see cref="Mulberry32"/>(runSeed), the <c>:203</c> scroll, the
    /// track, <c>setUpForIntro</c>, the runner) but takes the seed from here and draws nothing from the global stream.
    /// The caller restores the platform snapshot and the camera focus first (<see cref="ReplayDriver"/>).
    /// </summary>
    public void StartReplay(uint runSeed)
    {
        _replaySeed = runSeed;
        State = "game_init";
    }

    /// <summary><c>update</c> (<c>gamelogic.js:49-587</c>).</summary>
    public void Update(StepInputState input, StepDrawList draw)
    {
        TakeLookups();
        switch (State)
        {
            case "waitingforserver_gamestart":
                // :51-84
                _updatesSinceCall++;
                _director.Frame.DrawBgGrayBorders(draw);
                if (!_wbtoggle)
                {
                    // Setting up
                    _fraction = _wbtimer / MainWorld.TransTWebconnect;
                    if (_fraction > 1.0)
                    {
                        _wbtoggle = true;
                        _wbtoggle2 = false;
                        _fraction = 1.0;
                        _server.IntroAngle = 0.0;
                    }

                    _server.DrawMsgIntro(draw, _fraction, MainWorld.TransTWebconnect);
                }
                else
                {
                    // Displaying results
                    if (!_wbtoggle2)
                    {
                        _server.DrawMsgWait(draw);
                        if (ReplyReady)
                        {
                            _wbtoggle2 = true;
                            TakeReply();
                            _server.SetUpSpinToAxisAllign();
                        }
                    }
                    else
                    {
                        if (_server.DrawSpinToAxisAllign(draw))
                        {
                            State = "server_displaystartmsg_intro";
                            _wbtimer = 0.0;
                        }
                    }
                }

                _wbtimer += Time.Seconds;
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                break;
            case "server_displaystartmsg_intro":
                // :85-110
                _director.Frame.DrawBgGrayBorders(draw);
                _fraction = _wbtimer / MainWorld.TransTWebdisplayresults;
                if (_fraction > 1.0)
                {
                    _fraction = 1.0;
                    State = "server_displaymsg";
                    _wbtimer = 0.0;
                    // :93-104 (the JS's 5-char key test is the successful lookup here; A7 keeps the texts)
                    _server.SetupMsgResultText(_replyOk ? AckText : NakText);
                    _wbtoggle = false;
                }

                _server.DrawMsgResultIntro(draw, _fraction);
                _wbtimer += Time.Seconds;
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                break;
            case "server_displaymsg":
                // :111-141
                _director.Frame.DrawBgGrayBorders(draw);
                if (!_wbtoggle)
                {
                    _fraction = _wbtimer / MainWorld.TransTWebdisplayresults2;
                    if (_fraction > 1.0)
                    {
                        _fraction = 1.0;
                        _wbtoggle = true;
                        _wbtimer = 0.0;
                    }

                    _server.DrawMsgResult(draw, _fraction);
                }
                else
                {
                    // Wait some time, then exit
                    _server.DrawMsgResult(draw, 1.0);
                    if (_wbtimer > MainWorld.WebMsgPersistTime)
                    {
                        // Q11 fixed: the JS only logged "TO DO" on a failed start (:132-135) and hung here.
                        State = _replyOk ? "server_transtogame" : "server_transtomenu";
                        _wbtimer = 0.0;
                    }
                }

                _wbtimer += Time.Seconds;
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                break;
            case "server_transtogame":
                // :142-167
                if (DrawBoxOut(draw))
                {
                    State = "bg_borderout";
                }

                _wbtimer += Time.Seconds;
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                break;
            case "server_transtomenu":
            {
                // Q11: the box goes out as in server_transtogame (:142-167), then the menu frame animates back in
                // (bg_frame_in → main_in → main) instead of the border going out.
                var done = DrawBoxOut(draw);
                _wbtimer += Time.Seconds;
                if (done)
                {
                    // The director scrolls for its new (non-game) state after this update (director.js:1338-1340), so
                    // this step's scroll is left to it.
                    _director.ChangeStateMenu("bg_frame_in");
                }
                else
                {
                    _director.ApplyStandardMenuBackgroundScroll(_platforms);
                }

                break;
            }
            case "bg_borderout":
                // :168-201
                _fraction = _wbtimer / MainWorld.BgGrayborderTimetoenter;
                if (_fraction > 1.0)
                {
                    _fraction = 1.0;
                    State = "game_init";
                }

                _fraction = 1.0 - _fraction;
                _director.Frame.DrawBgGrayBordersFrac(draw, _fraction);
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                _wbtimer += Time.Seconds;
                break;
            case "game_init":
                GameInit();
                break;
            case "game_intro":
                GameIntro();
                break;
            case "game":
                // :295-300 (ticksession, :302-324, is not ported: there is no server)
                GameSteps++;
                GameSeconds += Time.Seconds;
                // The ramp at this step's time, before the runner and the builder update in this step.
                ApplyRamp();
                _director.CameraFocusX = Math.Floor(_character.PositionX) + CoordinateHelper.HalfWidth;
                _director.CameraFocusY = Math.Floor(_character.PositionY);
                if (_character.IsDead)
                {
                    State = "game_end";
                    _recorder.Stop();
                }

                break;
            case "game_end":
                // The ramp's start values and no planner for the end screens, the menus and a Re-Try.
                ResetRamp();
                _platforms.Planner = null;
                // :326-330
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                _character.IsDead = false;
                _character.Active = false;
                // :332-354, Q10 fixed: no havekey wait. Q8: the decided score in place of score=999 (:348).
                Submit(BuildSubmission());
                State = "game_end_submitting_score";
                _deadWait = 0.0;
                _deadWaitPass = false;
                break;
            case "game_end_submitting_score":
                // :356-395
                _updatesSinceSubmit++;
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                _deadWait += Time.Seconds;
                if (_deadWait >= MainWorld.EndGameMinWaitScoreSubmit)
                {
                    _deadWait = MainWorld.EndGameMinWaitScoreSubmit;
                    _deadWaitPass = true;
                }

                _deadWaitPercentage = _deadWait / MainWorld.EndGameMinWaitScoreSubmit;
                // gamelogic.js:367 calls drawMsgIntro (webservices.js:51-64) at web_msg_depth 0.6 (mainscreen.js:127),
                // the same depth as the full-screen deadmsg quad (gamelogic.js:608). The GUI sort (graphics.js:2450-2455:
                // texture name, then a stable depth sort) puts "deadmsg" before "whitepixel" at equal depth, and the GUI
                // pass draws with DEPTH_TEST on (graphics.js:361, :1601) and the default LESS (no depthFunc;
                // fx/spriteGUI.frag has no discard), so the deadmsg quad writes depth 0.6 under the whole square and the
                // square never shows in this state. Only its state is kept (intro_angularv, intro_angle →
                // setUpSpinToAxisAllign, :393); no quad is recorded.
                _server.UpdateMsgIntro(_deadWaitPercentage, MainWorld.EndGameMinWaitScoreSubmit);
                DrawDeadMessage(draw, _deadWaitPercentage);

                _deadWaitPercentage *= 4.0;
                if (_deadWaitPercentage > 1.0)
                {
                    _deadWaitPercentage = 1.0;
                }

                _director.Frame.DrawBgGrayBordersFrac(draw, _deadWaitPercentage);

                if (SubmitDone && _deadWaitPass)
                {
                    // :377-387 only log the reply, success or not: a faulted submit is observed and the run goes on.
                    if (_submit!.IsFaulted)
                    {
                        _ = _submit.Exception;
                    }

                    StartLookups();
                    State = "game_end_response_received_bring_in_frame_and_spin";
                    Timer = 0.0;
                    _fraction = 0.0;
                    _doneSomethingToggle = false;
                    _server.SetUpSpinToAxisAllign();
                }

                break;
            case "game_end_response_received_bring_in_frame_and_spin":
                // :396-420
                _director.Frame.DrawBgGrayBorders(draw);
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                if (!_doneSomethingToggle)
                {
                    _doneSomethingToggle = _server.DrawSpinToAxisAllign(draw);
                    if (_doneSomethingToggle)
                    {
                        _server.SetupMsgResultText(ScoreUploadedText);
                    }
                }
                else
                {
                    _fraction = Timer / MainWorld.DeadMsgResultsSubmittedDisplayTime;
                    if (_fraction > 1.0)
                    {
                        State = "game_end_remove_submitted_msg";
                        Timer = 0.0;
                        _fraction = 1.0;
                    }

                    if (_fraction <= 0.5)
                    {
                        _server.DrawMsgResultIntro(draw, _fraction * 2.0);
                    }
                    else
                    {
                        _server.DrawMsgResult(draw, 2.0 * (_fraction - 0.5));
                    }

                    Timer += Time.Seconds;
                }

                break;
            case "game_end_remove_submitted_msg":
                // :421-462: text out, background out, shape out
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                _director.Frame.DrawBgGrayBorders(draw);
                _fraction = Timer / MainWorld.DeadMsgServerMsgOut;
                _bend = false;
                if (_fraction >= 1.0)
                {
                    _fraction = 1.0;
                    _bend = true;
                }

                if (_fraction <= 0.2)
                {
                    _fraction = 1.0 - (_fraction * 5.0);
                    _server.DrawMsgResult(draw, _fraction);
                }
                else if (_fraction <= 0.4)
                {
                    _fraction = 1.0 - ((_fraction - 0.2) * 5.0);
                    _server.DrawMsgResultIntro(draw, _fraction);
                }
                else if (_fraction <= 0.6)
                {
                    _fraction = 1.0 - ((_fraction - 0.4) * 5.0);
                    _server.DrawMsgIntro(draw, _fraction, 0.333333 * MainWorld.WebMsgBacktotextentryTime);
                }
                else if (_fraction < 0.8)
                {
                    _fraction = (_fraction - 0.6) * 5.0;
                    _director.Frame.DrawFrameIn(draw, _fraction);
                }
                else
                {
                    _fraction = (_fraction - 0.8) * 5.0;
                    _director.Frame.DrawBgFrameBackground(draw);
                    _director.Frame.DrawBgFrameBorder(draw, _fraction);
                }

                Timer += Time.Seconds;
                if (_bend)
                {
                    State = "game_end_stats_enter";
                    Timer = 0.0;
                    _fraction = 0.0;
                    _director.TitleText!.SetText(RunningIsFutileText);
                }

                break;
            case "game_end_stats_enter":
                // :463-490
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                DrawFrameStatic(draw);
                _fraction = Timer / MainWorld.EndGameHstableButtonIntroTime;
                if (_fraction > 1.0)
                {
                    _fraction = 1.0;
                }

                if (_fraction == 1.0)
                {
                    State = "game_end_stats_update";
                    Timer = 0.0;
                    _fraction = 0.0;
                }

                if (_fraction < 0.5)
                {
                    _director.DrawEndGameHighScoreTableAndButtonIntro(draw, 2.0 * _fraction);
                }
                else
                {
                    _director.DrawEndGameHighScoreTableAndButtonIntro(draw, 1.0);
                    _director.DrawEndGameHighScoreContentIntro(draw, _fraction);
                }

                Timer += Time.Seconds;
                break;
            case "game_end_stats_update":
                // :491-525
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                DrawFrameStatic(draw);
                _fraction = Timer / MainWorld.EndGameHstableOscillationTime;
                if (_fraction > 1.0)
                {
                    // "Doesn't end it, just repeats"
                    _fraction = 1.0;
                }

                Timer += Time.Seconds;
                _director.DrawEndGameHighScoreTableAndButtonIntro(draw, 1.0);
                // A9: the JS's content draw was empty (director.js:1415-1417).
                _director.DrawEndGameHighScoreTableContent(draw, _fraction, EndTable);

                _res = _director.InputEndgameButtons(input);
                switch (_res)
                {
                    case 1:
                        // Retry
                        State = "game_end_move_to_retry";
                        Timer = 0.0;
                        _fraction = 0.0;
                        break;
                    case 2:
                        // Quit to main menu
                        State = "game_end_move_to_mainmenu";
                        Timer = 0.0;
                        _fraction = 0.0;
                        break;
                }

                break;
            case "game_end_move_to_retry":
                // :526-565. The director scrolls again after the step that switches it to game_in
                // (director.js:1338-1340), as in the JS.
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                _fraction = Timer / MainWorld.EndGameSetupForRestartTime;
                if (_fraction > 1.0)
                {
                    _fraction = 1.0;
                    _director.ChangeStateMenu("game_in");
                }

                Timer += Time.Seconds;
                _director.Frame.DrawBgGrayBorders(draw);
                if (_fraction <= 0.5)
                {
                    // Stage one
                    _fraction *= 2.0;
                    _director.Frame.DrawBgFrameBackground(draw);
                    _director.Frame.DrawBgFrameBorder(draw, 1.0);
                    if (_fraction <= 0.5)
                    {
                        _fraction = 1.0 - (2.0 * _fraction);
                        _director.DrawEndGameHighScoreTableAndButtonIntro(draw, 1.0);
                        _director.DrawEndGameHighScoreContentIntro(draw, _fraction);
                    }
                    else
                    {
                        _director.DrawEndGameHighScoreTableAndButtonIntro(draw, 1.0 - (2.0 * (_fraction - 0.5)));
                    }
                }
                else
                {
                    // Stage two
                    _fraction = 2.0 * (_fraction - 0.5);
                    if (_fraction <= 0.5)
                    {
                        _director.Frame.DrawBgFrameBackground(draw);
                        _director.Frame.DrawBgFrameBorder(draw, 1.0 - (2.0 * _fraction));
                    }
                    else
                    {
                        _director.Frame.DrawFrameIn(draw, 1.0 - (2.0 * (_fraction - 0.5)));
                    }
                }

                break;
            case "game_end_move_to_mainmenu":
                // :566-585. As above, the director's own scroll follows on the step it switches to main_in. The
                // game logic's state is left here (the JS never resets it; Initialise does on the next Play).
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                _fraction = Timer / MainWorld.EndGameSetupForMainmenuintroTime;
                if (_fraction > 1.0)
                {
                    _fraction = 1.0;
                    _director.ChangeStateMenu("main_in");
                }

                Timer += Time.Seconds;
                _director.Frame.DrawBgFrameBackground(draw);
                _director.Frame.DrawBgFrameBorder(draw, 1.0);
                if (_fraction <= 0.5)
                {
                    _fraction = 1.0 - (2.0 * _fraction);
                    _director.DrawEndGameHighScoreTableAndButtonIntro(draw, 1.0);
                    _director.DrawEndGameHighScoreContentIntro(draw, _fraction);
                }
                else
                {
                    _director.DrawEndGameHighScoreTableAndButtonIntro(draw, 1.0 - (2.0 * (_fraction - 0.5)));
                }

                break;
        }
    }

    /// <summary>
    /// <c>drawDeadMessage</c> (<c>gamelogic.js:589-609</c>), as written: in over the first tenth, out over the last, and
    /// in between 1 + flash_amp·sin(4·((pct − 0.2)/0.8)) with pct = 1.0 (not the fraction; Q-candidate, see the
    /// remarks), clamped to 1; the full-screen "deadmsg" GUI quad at depth 0.6, colour pct on all four channels.
    /// </summary>
    public static void DrawDeadMessage(StepDrawList draw, double fraction)
    {
        var pct = 1.0;
        if (fraction <= 0.1)
        {
            pct = fraction * 10.0;
        }
        else if (fraction > 0.9)
        {
            pct = (1.0 - fraction) * 10.0;
        }
        else
        {
            pct += MainWorld.DeadMsgFlashAmp * Math.Sin(4.0 * ((pct - 0.2) / 0.8));
            if (pct > 1.0)
            {
                pct = 1.0;
            }
        }

        var f = (float)pct;
        draw.DrawGui("deadmsg", (float)(0.5 * CoordinateHelper.Width), (float)(0.5 * CoordinateHelper.Height),
            (float)CoordinateHelper.Width, (float)CoordinateHelper.Height, 0f, 0.6f, f, f, f, f, 0f, 0f, 1f, 1f);
    }

    /// <summary>
    /// <c>calcDistanceOverSmoothAcceleration</c> (<c>gamelogic.js:611-618</c>).
    /// </summary>
    public static double CalcDistanceOverSmoothAcceleration(double vStart, double vEnd, double duration) =>
        CalcAccIntegral(duration, vStart, vEnd, duration) - CalcAccIntegral(0.0, vStart, vEnd, duration);

    /// <summary><c>calcAccIntegral</c> (<c>gamelogic.js:620-632</c>), as written.</summary>
    public static double CalcAccIntegral(double t, double vStart, double vEnd, double duration)
    {
        var sinPiTT = Math.Sin((Math.PI * t) / duration);
        var twoPi = 2.0 * Math.PI;
        var halfS = vStart * t * 0.5;
        var halfE = vEnd * t * 0.5;
        var tS = t * vStart;
        var tE = t * vEnd;

        return ((-tE * sinPiTT) / twoPi) +
               ((tS * sinPiTT) / twoPi) +
               halfS +
               halfE;
    }

    /// <summary>
    /// The run's submission (S1, built on the game_end update). A4: d = the runner's x − its start x (the dead
    /// runner's x no longer moves), t = <see cref="ScoreFormula.SecondsFromSteps"/> of the game steps (variable step:
    /// <see cref="GameSeconds"/>, and <see cref="ScoreSubmission.TimeStep"/> is "variable"), p = the platforms landed
    /// on. Steps is <see cref="GameSteps"/> either way (frames from the hand-off to the death). Name per A6: the
    /// director's player name, or <see cref="PlayerNameFile.DefaultName"/> (RUNNER).
    /// </summary>
    private ScoreSubmission BuildSubmission()
    {
        var d = _character.PositionX - _character.StartX;
        var t = Time.IsFixed ? ScoreFormula.SecondsFromSteps(GameSteps) : GameSeconds;
        var p = _character.PlatformsLanded;
        return new ScoreSubmission
        {
            GameVersion = GameVersion,
            InstallToken = _installToken,
            Name = PlayerNameFile.OrDefault(_director.PlayerName),
            Distance = d,
            Seconds = t,
            Platforms = p,
            Score = ScoreFormula.Compute(d, t, p),
            RunSeed = RunSeed,
            StartedAtUtc = _startedAt,
            Steps = GameSteps,
            PlatformSnapshot = Snapshot?.ToJson(),
            InputLog = new InputLog { Data = _recorder.Encode() },
            // Only when the gameplay differs from Original (then all eight gameplay knobs), so an Original run's
            // submission is byte-identical.
            GameplayTuning = _main.Tuning.IsGameplayOriginal ? null : GameplayTuning.From(_main.Tuning),
            // Null (omitted) under the fixed step, so a fixed-step submission is byte-identical.
            TimeStep = Time.IsFixed ? null : "variable",
        };
    }

    // The ramp time of the current game step (the score's clock), 0 before the hand-off: t = GameSteps × the fixed
    // step, or the summed step times (GameSeconds) under a variable step.
    private double RampTime => Time.IsFixed ? GameSteps * (double)FixedStepClock.StepSeconds : GameSeconds;

    // Writes the ramp's difficulty and speed at the current game step's time. Nothing at all without a ramp, so an
    // Original run never sees a write.
    private void ApplyRamp()
    {
        if (!(_main.Tuning.RampSeconds > 0.0))
        {
            return;
        }

        var t = RampTime;
        _main.DifficultyCurrentScalar = _ramp.Difficulty(t);
        _main.CharacterSpeedTarget = _ramp.Speed(t);
    }

    // Puts the ramp's start values back (game_init, game_end). Nothing at all without a ramp.
    private void ResetRamp()
    {
        if (!(_main.Tuning.RampSeconds > 0.0))
        {
            return;
        }

        _main.DifficultyCurrentScalar = _main.Tuning.DifficultyStart;
        _main.CharacterSpeedTarget = _main.Tuning.SpeedStart;
    }

    // Starts the submit (in place of endsession.php, :333-350). No board: an already-completed submit; a board that
    // throws at once counts as a faulted submit. Polled, never awaited.
    private void Submit(ScoreSubmission submission)
    {
        LastSubmission = submission;
        _updatesSinceSubmit = 0;
        if (_scoreBoard is null)
        {
            _submit = Task.CompletedTask;
            return;
        }

        try
        {
            _submit = _scoreBoard.SubmitAsync(submission);
        }
        catch (Exception e)
        {
            _submit = Task.FromException(e);
        }
    }

    // The end table's lookups, started once the submit has been taken so this run can be in them.
    private void StartLookups()
    {
        _lookupsTaken = false;
        if (_scoreBoard is null)
        {
            _top = Task.FromResult<IReadOnlyList<ScoreEntry>>(Array.Empty<ScoreEntry>());
            _best = Task.FromResult<ScoreEntry?>(null);
            return;
        }

        try
        {
            _top = _scoreBoard.TopAsync(TopCount);
        }
        catch (Exception e)
        {
            _top = Task.FromException<IReadOnlyList<ScoreEntry>>(e);
        }

        try
        {
            _best = _scoreBoard.PersonalBestAsync(_installToken);
        }
        catch (Exception e)
        {
            _best = Task.FromException<ScoreEntry?>(e);
        }
    }

    // Once both table lookups have completed: a successful personal best replaces the start lookup's; faults are
    // observed (the table then shows the earlier best, or "---", and no champions).
    private void TakeLookups()
    {
        var top = _top;
        var best = _best;
        if (_lookupsTaken || top is null || best is null || !top.IsCompleted || !best.IsCompleted)
        {
            return;
        }

        _lookupsTaken = true;
        if (top.IsFaulted)
        {
            _ = top.Exception;
        }

        if (best.IsCompletedSuccessfully)
        {
            PersonalBest = best.Result;
        }
        else if (best.IsFaulted)
        {
            _ = best.Exception;
        }
    }

    // The gray borders, frame background and full border (e.g. :465-467, :493-495).
    private void DrawFrameStatic(StepDrawList draw)
    {
        _director.Frame.DrawBgGrayBorders(draw);
        _director.Frame.DrawBgFrameBackground(draw);
        _director.Frame.DrawBgFrameBorder(draw, 1.0);
    }

    // Takes the board's reply (A7). A faulted task (or a cancelled one) is a failed lookup: the NAK path (Q11).
    private void TakeReply()
    {
        var reply = _reply!;
        _replyOk = reply.IsCompletedSuccessfully;
        if (_replyOk)
        {
            PersonalBest = reply.Result;
        }
        else
        {
            // Observe the exception so it is not reported as unobserved.
            _ = reply.Exception;
            PersonalBest = null;
        }
    }

    // server_transtogame's draws (:143-164); true on the step its fraction reaches 1 (the state changes there).
    private bool DrawBoxOut(StepDrawList draw)
    {
        var done = false;
        _director.Frame.DrawBgGrayBorders(draw);
        _fraction = _wbtimer / MainWorld.WebMsgBacktomainmenuTime;
        if (_fraction >= 1.0)
        {
            _fraction = 1.0;
            done = true;
            _wbtimer = 0.0;
        }

        if (_fraction <= 0.333333)
        {
            _fraction = 1.0 - MenuFrame.FractionModifier(3.0 * _fraction);
            _server.DrawMsgResult(draw, _fraction);
        }
        else
        {
            if (_fraction <= 0.666666)
            {
                _fraction = 1.0 - MenuFrame.FractionModifier(3.0 * (_fraction - 0.333333));
                _server.DrawMsgResultIntro(draw, _fraction);
            }
            else
            {
                _fraction = 1.0 - MenuFrame.FractionModifier(3.0 * (_fraction - 0.666666));
                _server.DrawMsgIntro(draw, _fraction, 0.333333 * MainWorld.WebMsgBacktotextentryTime);
            }
        }

        return done;
    }

    /// <summary>The <c>game_init</c> case (<c>gamelogic.js:202-250</c>), one step.</summary>
    private void GameInit()
    {
        // A3, first thing in the case (manifest rngSplit.rule): runSeed = floor(global() * 2^32) from the global
        // stream, then the platform builder on its own stream. A replay (StartReplay) brings its seed instead.
        if (_replaySeed is { } seed)
        {
            RunSeed = seed;
            _replaySeed = null;
        }
        else
        {
            RunSeed = (uint)Math.Floor(_global.NextDouble() * 4294967296.0);
        }

        _startedAt = Clock();
        _platforms.Rng = RunStreamFactory(RunSeed);
        // The snapshot, before the scroll below and setUpForIntro: nothing has been drawn from the run stream yet.
        Snapshot = PlatformSnapshot.Capture(_platforms, _director);

        // Ramp time 0 through game_init and the intro: the start values (nothing is written without a ramp).
        ResetRamp();

        // :203
        _director.ApplyStandardMenuBackgroundScroll(_platforms);

        // :214-216 split the total time into the three stages
        _durationStage1 = MainWorld.GIntroTime * MainWorld.GIntrofracStage1;
        _durationStage2 = MainWorld.GIntroTime * MainWorld.GIntrofracStage2;
        _durationStage3 = MainWorld.GIntroTime - _durationStage1 - _durationStage2;

        // :218-220 (v_min is character_speedBase, as written; g_intro_speed_end is commented out)
        _vInit = MainWorld.WorldMenuScrollSpeed;
        _vMax = _vInit * MainWorld.GIntroMaxSpeedScalar;
        _vMin = MainWorld.CharacterSpeedBase;

        // :222-228
        _distanceStage1 = CalcDistanceOverSmoothAcceleration(_vInit, _vMax, _durationStage1);
        _distanceStage2 = _vMax * _durationStage2;
        _distanceStage3 = CalcDistanceOverSmoothAcceleration(_vMax, _vMin, _durationStage3);
        DistanceTotal = _distanceStage1 + _distanceStage2 + _distanceStage3;

        // :232-236 (Q20 kept: "This should not be minus!!")
        _gCurrentX = _director.CameraFocusX;
        _gCurrentY = _director.CameraFocusY;
        GTargetX = _gCurrentX + DistanceTotal - CoordinateHelper.HalfWidth;
        GTargetY = +0.5 * MainWorld.CharacterHeight;
        _gDeltaY = GTargetY - _gCurrentY;

        // :238
        _platforms.SetUpForIntro(GTargetX);

        // :242-249
        Timer = 0.0;
        _character.Initialise(GTargetX, GTargetY, _platforms.NumActivePlatforms - 1);
        _character.Active = true;
        State = "game_intro";

        // With a ramp, the builder plans each platform for the runner's arrival: from the ramp time (0 through the
        // intro, where GameSteps still holds the last run's count and the runner stands at its start) and the
        // runner's x. No ramp: no planner, the builder reads the world as the JS does.
        _platforms.Planner = _main.Tuning.RampSeconds > 0.0
            ? new RampPlanner(_ramp, () => State == "game_intro" ? 0.0 : RampTime, () => _character.PositionX)
            : null;
    }

    /// <summary>The <c>game_intro</c> case (<c>gamelogic.js:251-294</c>).</summary>
    private void GameIntro()
    {
        // :252 Q18: a fixed amount per step (exact under the fixed step); the step's time under a variable step, so the
        // intro lasts GIntroTime of real time at any rate.
        Timer += Time.IsFixed ? 0.016666667 : Time.Seconds;
        _fraction = Timer / MainWorld.GIntroTime;
        if (_fraction >= 1.0)
        {
            _fraction = 1.0;
            State = "game";
            _character.State = "running";
            // The input log runs from this step: its input already moves the runner (InputRecorder remarks).
            _recorder.Start();
            GameSteps = 1;
            GameSeconds = Time.Seconds;
            // The hand-off step is game step 1: the ramp at its time, as the "game" case does from step 2 on.
            ApplyRamp();
        }

        if (_fraction <= MainWorld.GIntrofracStage1)
        {
            _frac = _fraction / MainWorld.GIntrofracStage1;
            _posX = _gCurrentX + CalcAccIntegral(_frac * _durationStage1, _vInit, _vMax, _durationStage1);
        }
        else
        {
            if (_fraction <= MainWorld.GIntrofracStage2 + MainWorld.GIntrofracStage1)
            {
                _posX = _gCurrentX +
                        _distanceStage1 +
                        (_vMax * (((_fraction - MainWorld.GIntrofracStage1) / MainWorld.GIntrofracStage2) * _durationStage2));
            }
            else
            {
                _frac = _fraction - MainWorld.GIntrofracStage1 - MainWorld.GIntrofracStage2;
                _frac = _frac / (1.0 - MainWorld.GIntrofracStage1 - MainWorld.GIntrofracStage2);
                _posX = _gCurrentX +
                        _distanceStage1 +
                        _distanceStage2 +
                        CalcAccIntegral(_frac * _durationStage3, _vMax, _vMin, _durationStage3);
            }
        }

        // :291-292
        _director.CameraFocusX = Math.Floor(_posX);
        _director.CameraFocusY = Math.Floor(_gCurrentY + (_gDeltaY * _fraction));
    }
}
