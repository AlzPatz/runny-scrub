using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using RunnyScrub.Score;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>gamelogic.js</c> part 1 (<c>:1-300</c> and <c>:611-632</c>): the start box while the score board looks up the
/// personal best (A7: it stands in for <c>startsession.php</c>), the reply message, the box going out, the border out,
/// <c>game_init</c> (the run seed, the platform builder's own stream, the platform snapshot, the 5 s camera track,
/// <c>setUpForIntro</c>, the character on the starting ledge), <c>game_intro</c>, <c>game</c> (the camera follows the
/// runner) and a stub of <c>game_end</c>. The director calls <see cref="Initialise"/> on entering its <c>game</c>
/// state and <see cref="Update"/> every step in it.
/// </summary>
/// <remarks>
/// Bug fixes: Q11 (a failed start hung on the message box, <c>:126-136</c>): a faulted reply shows the NAK text and
/// then goes through the new state <c>server_transtomenu</c> back to the menu. Kept: Q20 (the target keeps the
/// <c>− c_halfwidth</c> the author doubted, <c>:234</c>), Q9 (difficulty fixed 0.3, the main screen's), Q18 (the
/// intro timer's fixed 0.016666667 per step, <c>:252</c>, exact under the fixed step). Not ported: <c>ticksession</c>
/// every 15 s (<c>:302-324</c>, no server), and the rest of <c>game_end</c> (<c>:332-354</c>) and the end states
/// (the next ticket's): the stub holds in <c>game_end</c>.
/// A3: <c>runSeed</c> is drawn from the global stream first thing in the game_init case, and the platform builder
/// draws from its own <see cref="Mulberry32"/>(runSeed) from then on. A7: the original box texts, and the reply is
/// taken no sooner than the 6th update after the call (the reference's XHR replied 6 frames after the send).
/// </remarks>
public sealed class GameLogic
{
    /// <summary>The ACK text (<c>gamelogic.js:102</c>, A7).</summary>
    public const string AckText = "::ACK:: Fugitive Targetted... ::EOT::";

    /// <summary>The NAK text (<c>gamelogic.js:95</c>, A7).</summary>
    public const string NakText = "::NAK:: ERROR!... Unable to find fugitive... ::EOT::";

    /// <summary>The reply is taken on the update at least this many updates after the call (A7).</summary>
    public const int ReplyMinUpdates = 6;

    private readonly MainWorld _main;
    private readonly Director _director;
    private readonly PlatformBuilder _platforms;
    private readonly Character _character;
    private readonly WebServices _server;
    private readonly IRandomSource _global;
    private readonly IScoreBoard? _scoreBoard;
    private readonly string _installToken;
    private readonly InputRecorder _recorder;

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

    /// <summary><c>update</c> (<c>gamelogic.js:49-326</c>, the part this ticket ports).</summary>
    public void Update(StepInputState input, StepDrawList draw)
    {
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

                _wbtimer += FixedStepClock.StepSeconds;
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
                _wbtimer += FixedStepClock.StepSeconds;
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

                _wbtimer += FixedStepClock.StepSeconds;
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                break;
            case "server_transtogame":
                // :142-167
                if (DrawBoxOut(draw))
                {
                    State = "bg_borderout";
                }

                _wbtimer += FixedStepClock.StepSeconds;
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                break;
            case "server_transtomenu":
            {
                // Q11: the box goes out as in server_transtogame (:142-167), then the menu frame animates back in
                // (bg_frame_in → main_in → main) instead of the border going out.
                var done = DrawBoxOut(draw);
                _wbtimer += FixedStepClock.StepSeconds;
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
                _wbtimer += FixedStepClock.StepSeconds;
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
                _director.CameraFocusX = Math.Floor(_character.PositionX) + CoordinateHelper.HalfWidth;
                _director.CameraFocusY = Math.Floor(_character.PositionY);
                if (_character.IsDead)
                {
                    State = "game_end";
                    _recorder.Stop();
                }

                break;
            case "game_end":
                // :326-330 only (the end states are the next ticket's): the stub holds here.
                _director.ApplyStandardMenuBackgroundScroll(_platforms);
                _character.IsDead = false;
                _character.Active = false;
                break;
        }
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
        // stream, then the platform builder on its own stream.
        RunSeed = (uint)Math.Floor(_global.NextDouble() * 4294967296.0);
        _platforms.Rng = RunStreamFactory(RunSeed);
        // The snapshot, before the scroll below and setUpForIntro: nothing has been drawn from the run stream yet.
        Snapshot = PlatformSnapshot.Capture(_platforms, _director);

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
    }

    /// <summary>The <c>game_intro</c> case (<c>gamelogic.js:251-294</c>).</summary>
    private void GameIntro()
    {
        // :252 Q18: a fixed amount per step (exact under the fixed step)
        Timer += 0.016666667;
        _fraction = Timer / MainWorld.GIntroTime;
        if (_fraction >= 1.0)
        {
            _fraction = 1.0;
            State = "game";
            _character.State = "running";
            // The input log runs from this step: its input already moves the runner (InputRecorder remarks).
            _recorder.Start();
            GameSteps = 1;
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
