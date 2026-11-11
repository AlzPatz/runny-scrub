using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>character.js</c> (<c>:1-610</c>), line for line: the runner's states standing → running (1200 px/s² to the speed
/// target, 475) → jumping (speed 400; held while rising → gravity ×0.3, <c>:350-358</c>) → falling (after a wall hit,
/// bounce −0.2·vx) → dead (bottom &lt; floor_y + 256), its 64×128 collision box against the platform builder's slots,
/// its sprite animation and its draw.
/// </summary>
/// <remarks>
/// Storage widths are the JS's: the position and speed are a double <c>vec2</c>; the UV tables are
/// <c>Float32Array</c>s (float[], values computed in double and rounded on store). Every <c>frameTimer.seconds</c> is
/// the float step widened to double. A read of a platform slot out of range (the JS's index −1) gives NaN, as the JS's
/// <c>undefined</c> does: every comparison with it is false.
/// Q24: <c>:353</c>'s bitwise <c>&amp;</c> between booleans is <c>&amp;&amp;</c> (same result). Kept, as found: the dead
/// UV loop (<c>:192-204</c>) softens the <i>fall</i> tables a second time for f &lt; 3 (the writes for f ≥ 3 are dropped,
/// as a Float32Array drops them) and never softens the dead tables.
/// S1 tracking (A4): <see cref="StartX"/> and <see cref="PlatformsLanded"/> feed the score's d and p.
/// </remarks>
public sealed class Character
{
    private const string TextureName = "spritesheet_1";

    // character.js:25-26
    private const double HDelta = 1.0 / 16.0;
    private const double VDelta = 1.0 / 8.0;

    // :35-36
    private const bool UseTexCordEdgeSoftening = true;
    private const double TexCoordEdge = 0.002;

    // :38-39, 59-60, 81-82, 102-103, 122-123, 143-144, 164-165, 185-186
    private const int AnimationStandNumFrames = 2;
    private const double AnimationStandFrameTime = 0.5;
    private const int AnimationRunningNumFrames = 14;
    private const double AnimationRunningFrameTime = 0.05;
    private const int AnimationJumpStartNumFrames = 4;
    private const double AnimationJumpStartFrameTime = 0.04;
    private const int AnimationJumpUpNumFrames = 3;
    private const double AnimationJumpUpFrameTime = 0.2;
    private const int AnimationJumpPeakNumFrames = 3;
    private const double AnimationJumpPeakFrameTime = 0.1;
    private const int AnimationJumpDownNumFrames = 3;
    private const double AnimationJumpDownFrameTime = 0.2;
    private const int AnimationFallNumFrames = 3;
    private const double AnimationFallFrameTime = 0.2;
    private const int AnimationDeadNumFrames = 8;
    private const double AnimationDeadFrameTime = 0.1;

    private readonly MainWorld _main;
    private readonly PlatformBuilder _platform;

    private readonly float[] _standX0 = new float[AnimationStandNumFrames];
    private readonly float[] _standX1 = new float[AnimationStandNumFrames];
    private readonly float[] _standY0 = new float[AnimationStandNumFrames];
    private readonly float[] _standY1 = new float[AnimationStandNumFrames];
    private readonly float[] _runningX0 = new float[AnimationRunningNumFrames];
    private readonly float[] _runningY0 = new float[AnimationRunningNumFrames];
    private readonly float[] _runningX1 = new float[AnimationRunningNumFrames];
    private readonly float[] _runningY1 = new float[AnimationRunningNumFrames];
    private readonly float[] _jumpStartX0 = new float[AnimationJumpStartNumFrames];
    private readonly float[] _jumpStartY0 = new float[AnimationJumpStartNumFrames];
    private readonly float[] _jumpStartX1 = new float[AnimationJumpStartNumFrames];
    private readonly float[] _jumpStartY1 = new float[AnimationJumpStartNumFrames];
    private readonly float[] _jumpUpX0 = new float[AnimationJumpUpNumFrames];
    private readonly float[] _jumpUpY0 = new float[AnimationJumpUpNumFrames];
    private readonly float[] _jumpUpX1 = new float[AnimationJumpUpNumFrames];
    private readonly float[] _jumpUpY1 = new float[AnimationJumpUpNumFrames];
    private readonly float[] _jumpPeakX0 = new float[AnimationJumpPeakNumFrames];
    private readonly float[] _jumpPeakY0 = new float[AnimationJumpPeakNumFrames];
    private readonly float[] _jumpPeakX1 = new float[AnimationJumpPeakNumFrames];
    private readonly float[] _jumpPeakY1 = new float[AnimationJumpPeakNumFrames];
    private readonly float[] _jumpDownX0 = new float[AnimationJumpDownNumFrames];
    private readonly float[] _jumpDownY0 = new float[AnimationJumpDownNumFrames];
    private readonly float[] _jumpDownX1 = new float[AnimationJumpDownNumFrames];
    private readonly float[] _jumpDownY1 = new float[AnimationJumpDownNumFrames];
    private readonly float[] _fallX0 = new float[AnimationFallNumFrames];
    private readonly float[] _fallY0 = new float[AnimationFallNumFrames];
    private readonly float[] _fallX1 = new float[AnimationFallNumFrames];
    private readonly float[] _fallY1 = new float[AnimationFallNumFrames];
    private readonly float[] _deadX0 = new float[AnimationDeadNumFrames];
    private readonly float[] _deadY0 = new float[AnimationDeadNumFrames];
    private readonly float[] _deadX1 = new float[AnimationDeadNumFrames];
    private readonly float[] _deadY1 = new float[AnimationDeadNumFrames];

    // S1: the slot of the last landing (the start platform counts as landed on).
    private int _lastLandedPlatform = -1;

    /// <summary><c>characterObject(main)</c> (<c>character.js:1-205</c>): the UV tables.</summary>
    public Character(MainWorld main, PlatformBuilder platform)
    {
        _main = main;
        _platform = platform;

        // :45-57
        for (var f = 0; f < AnimationStandNumFrames; f++)
        {
            _standX0[f] = (float)((f + 14.0) * HDelta);
            _standX1[f] = (float)((f + 15.0) * HDelta);
            _standY0[f] = 0.0f;
            _standY1[f] = (float)VDelta;
            if (UseTexCordEdgeSoftening)
            {
                Soften(_standX0, _standX1, _standY0, _standY1, f);
            }
        }

        // :67-79
        for (var f = 0; f < AnimationRunningNumFrames; f++)
        {
            _runningX0[f] = (float)(f * HDelta);
            _runningX1[f] = (float)((f + 1.0) * HDelta);
            _runningY0[f] = 0.0f;
            _runningY1[f] = (float)VDelta;
            if (UseTexCordEdgeSoftening)
            {
                Soften(_runningX0, _runningX1, _runningY0, _runningY1, f);
            }
        }

        // :88-100
        for (var f = 0; f < AnimationJumpStartNumFrames; f++)
        {
            _jumpStartX0[f] = (float)(f * HDelta);
            _jumpStartX1[f] = (float)((f + 1.0) * HDelta);
            _jumpStartY0[f] = (float)VDelta;
            _jumpStartY1[f] = (float)(2.0 * VDelta);
            if (UseTexCordEdgeSoftening)
            {
                Soften(_jumpStartX0, _jumpStartX1, _jumpStartY0, _jumpStartY1, f);
            }
        }

        // :108-120
        for (var f = 0; f < AnimationJumpUpNumFrames; f++)
        {
            _jumpUpX0[f] = (float)((4.0 + f) * HDelta);
            _jumpUpX1[f] = (float)((5.0 + f) * HDelta);
            _jumpUpY0[f] = (float)VDelta;
            _jumpUpY1[f] = (float)(2.0 * VDelta);
            if (UseTexCordEdgeSoftening)
            {
                Soften(_jumpUpX0, _jumpUpX1, _jumpUpY0, _jumpUpY1, f);
            }
        }

        // :129-141
        for (var f = 0; f < AnimationJumpPeakNumFrames; f++)
        {
            _jumpPeakX0[f] = (float)((7.0 + f) * HDelta);
            _jumpPeakX1[f] = (float)((f + 8.0) * HDelta);
            _jumpPeakY0[f] = (float)VDelta;
            _jumpPeakY1[f] = (float)(2.0 * VDelta);
            if (UseTexCordEdgeSoftening)
            {
                Soften(_jumpPeakX0, _jumpPeakX1, _jumpPeakY0, _jumpPeakY1, f);
            }
        }

        // :150-162
        for (var f = 0; f < AnimationJumpDownNumFrames; f++)
        {
            _jumpDownX0[f] = (float)((f + 10.0) * HDelta);
            _jumpDownX1[f] = (float)((f + 11.0) * HDelta);
            _jumpDownY0[f] = (float)VDelta;
            _jumpDownY1[f] = (float)(2.0 * VDelta);
            if (UseTexCordEdgeSoftening)
            {
                Soften(_jumpDownX0, _jumpDownX1, _jumpDownY0, _jumpDownY1, f);
            }
        }

        // :171-183
        for (var f = 0; f < AnimationFallNumFrames; f++)
        {
            _fallX0[f] = (float)((f + 13.0) * HDelta);
            _fallX1[f] = (float)((f + 14.0) * HDelta);
            _fallY0[f] = (float)VDelta;
            _fallY1[f] = (float)(2.0 * VDelta);
            if (UseTexCordEdgeSoftening)
            {
                Soften(_fallX0, _fallX1, _fallY0, _fallY1, f);
            }
        }

        // :192-204
        for (var f = 0; f < AnimationDeadNumFrames; f++)
        {
            _deadX0[f] = (float)(2.0 * f * HDelta);
            _deadX1[f] = (float)(2.0 * (f + 1.0) * HDelta);
            _deadY0[f] = (float)(2.0 * VDelta);
            _deadY1[f] = (float)(3.0 * VDelta);
            if (UseTexCordEdgeSoftening)
            {
                // :199-202 kept as written: the fall tables (not the dead ones), and only where the Float32Array of
                // length 3 has a slot (an out-of-range typed-array write is dropped).
                if (f < AnimationFallNumFrames)
                {
                    Soften(_fallX0, _fallX1, _fallY0, _fallY1, f);
                }
            }
        }
    }

    /// <summary>
    /// <c>frameTimer.seconds</c> as the runner reads it (<c>character.js:340,346,354,358,361,415</c>); the port's fixed
    /// step by default. The reference capture's clock is not exactly 1/60 s (<c>harness.js:106,142</c> →
    /// 16.666748046875 ms per frame via <c>frametimer.js:24,29</c>); the runner integrates that dt into x on every game
    /// step and never snaps x back, so the trace replay sets this to the reference's step. The game itself keeps the
    /// fixed step.
    /// </summary>
    public double Seconds { get; set; } = FixedStepClock.StepSeconds;

    /// <summary><c>active</c> (<c>:5</c>).</summary>
    public bool Active { get; set; }

    /// <summary><c>position.x</c> (<c>:8</c>).</summary>
    public double PositionX { get; set; }

    /// <summary><c>position.y</c> (<c>:8</c>).</summary>
    public double PositionY { get; set; }

    /// <summary><c>speed.x</c> (<c>:9</c>).</summary>
    public double SpeedX { get; set; }

    /// <summary><c>speed.y</c> (<c>:9</c>).</summary>
    public double SpeedY { get; set; }

    /// <summary><c>jumpHeldInAir</c> (<c>:12</c>).</summary>
    public bool JumpHeldInAir { get; set; }

    /// <summary><c>isDead</c> (<c>:13</c>): set when the dead animation has played through.</summary>
    public bool IsDead { get; set; }

    /// <summary><c>left</c> (<c>:16</c>, undefined until the first collision-box update).</summary>
    public double Left { get; private set; } = double.NaN;

    /// <summary><c>right</c> (<c>:17</c>).</summary>
    public double Right { get; private set; } = double.NaN;

    /// <summary><c>bottom</c> (<c>:18</c>).</summary>
    public double Bottom { get; private set; } = double.NaN;

    /// <summary><c>platform_current</c> (<c>:21</c>); −1 = none.</summary>
    public int PlatformCurrent { get; set; } = -1;

    /// <summary><c>platform_next</c> (<c>:22</c>); −1 = none.</summary>
    public int PlatformNext { get; set; } = -1;

    /// <summary><c>state</c> (<c>:29</c>): standing, running, jumping, falling or dead.</summary>
    public string State { get; set; } = "standing";

    /// <summary><c>state_jump</c> (<c>:30</c>): starting, upwards, peak or downwards.</summary>
    public string StateJump { get; set; } = "starting";

    /// <summary><c>animation_frame</c> (<c>:32</c>).</summary>
    public int AnimationFrame { get; set; }

    /// <summary><c>animation_frametimecount</c> (<c>:33</c>).</summary>
    public double AnimationFrametimecount { get; set; }

    /// <summary>S1 (A4): the x the run started at (<see cref="Initialise"/>), for the distance d.</summary>
    public double StartX { get; private set; }

    /// <summary>
    /// S1 (A4): platforms landed on, for p: a landing (<c>:273-281</c>) on a slot other than the last landed one
    /// (the start platform is the first "last landed" slot).
    /// </summary>
    public int PlatformsLanded { get; private set; }

    /// <summary>The UV tables (for tests): x0, y0, x1, y1 of the named animation.</summary>
    public (float[] X0, float[] Y0, float[] X1, float[] Y1) Uvs(string animation) => animation switch
    {
        "stand" => (_standX0, _standY0, _standX1, _standY1),
        "running" => (_runningX0, _runningY0, _runningX1, _runningY1),
        "jump_start" => (_jumpStartX0, _jumpStartY0, _jumpStartX1, _jumpStartY1),
        "jump_up" => (_jumpUpX0, _jumpUpY0, _jumpUpX1, _jumpUpY1),
        "jump_peak" => (_jumpPeakX0, _jumpPeakY0, _jumpPeakX1, _jumpPeakY1),
        "jump_down" => (_jumpDownX0, _jumpDownY0, _jumpDownX1, _jumpDownY1),
        "fall" => (_fallX0, _fallY0, _fallX1, _fallY1),
        "dead" => (_deadX0, _deadY0, _deadX1, _deadY1),
        _ => throw new ArgumentOutOfRangeException(nameof(animation), animation, null),
    };

    /// <summary><c>initialise</c> (<c>character.js:207-215</c>), plus the S1 start values.</summary>
    public void Initialise(double posX, double posY, int platCurrent)
    {
        SpeedX = 0.0;
        SpeedY = 0.0;
        PositionX = posX;
        PositionY = posY;
        State = "standing";
        PlatformCurrent = platCurrent;
        PlatformNext = -1;

        StartX = posX;
        PlatformsLanded = 0;
        _lastLandedPlatform = platCurrent;
    }

    /// <summary>
    /// <c>update</c> (<c>character.js:217-335</c>). <paramref name="leftHeld"/> is the step's left button held
    /// (<c>checkJumpInput</c>, <c>:410-412</c>: <c>input.inputListOfMouseButtonsDown[0]</c>).
    /// </summary>
    public void Update(bool leftHeld)
    {
        if (!Active)
        {
            return;
        }

        // :222-224 the score TO DO is not ported (the score is S1's, from d/t/p).
        switch (State)
        {
            case "standing":
                break;
            case "running":
                // :230-255
                UpdateX();
                UpdatePlayerCollisionBox();
                if (Left > PlatRight(PlatformCurrent) || Right < PlatLeft(PlatformCurrent))
                {
                    State = "jumping";
                    StateJump = "downwards";
                    AnimationFrametimecount = 0.0;
                    AnimationFrame = 0;
                    PlatformCurrent = -1;
                    PlatformNext = FindNextPlatform();
                }
                else
                {
                    if (leftHeld)
                    {
                        SpeedY = +MainWorld.CharacterJumpSpeed;
                        State = "jumping";
                        StateJump = "starting";
                        AnimationFrametimecount = 0.0;
                        AnimationFrame = 0;
                        PlatformNext = -1;
                        JumpHeldInAir = true;
                    }
                }

                break;
            case "jumping":
                // :258-310
                UpdateX();
                UpdateY(leftHeld);
                UpdatePlayerCollisionBox();
                if (PlatformCurrent != -1)
                {
                    if (Left > PlatRight(PlatformCurrent) || Right < PlatLeft(PlatformCurrent))
                    {
                        // Not over the platform any more
                        PlatformCurrent = -1;
                        PlatformNext = FindNextPlatform();
                    }
                    else
                    {
                        if (Bottom < PlatTop(PlatformCurrent))
                        {
                            // :273-281 landed
                            State = "running";
                            AnimationFrame = 0;
                            AnimationFrametimecount = 0.0;
                            PositionY += PlatTop(PlatformCurrent) - Bottom;
                            SpeedY = 0.0;
                            if (PlatformCurrent != _lastLandedPlatform)
                            {
                                PlatformsLanded++;
                                _lastLandedPlatform = PlatformCurrent;
                            }
                        }
                    }
                }
                else
                {
                    // Between platforms
                    if (!(Left > PlatRight(PlatformNext) || Right < PlatLeft(PlatformNext)))
                    {
                        if (Bottom < PlatTop(PlatformNext))
                        {
                            // :290-301 hit a wall
                            State = "falling";
                            AnimationFrame = 0;
                            AnimationFrametimecount = 0.0;
                            SpeedX = -(SpeedX * MainWorld.CharacterCollisionSidewaysBounce);
                            PositionX -= Right - PlatLeft(PlatformNext);
                            PlatformCurrent = -1;
                            PlatformNext = -1;
                            _main.JustMissedPlatform = true;
                        }
                        else
                        {
                            // :305-306 over a platform (not landed)
                            PlatformCurrent = PlatformNext;
                            PlatformNext = -1;
                        }
                    }
                }

                break;
            case "falling":
                // :313-323
                UpdateX();
                UpdateY(leftHeld);
                UpdatePlayerCollisionBox();
                DetectFallingCollisions();
                if (Bottom < MainWorld.FloorY + 256.0)
                {
                    State = "dead";
                    SpeedX = 0.0;
                    SpeedY = 0.0;
                    PositionY += (MainWorld.FloorY + 256.0) - Bottom;
                }

                break;
            case "dead":
                // :326-331
                UpdatePlayerCollisionBox();
                if (Bottom < MainWorld.FloorY + 256.0)
                {
                    PositionY += (MainWorld.FloorY + 256.0) - Bottom;
                }

                SpeedX = 0.0;
                SpeedY = 0.0;
                break;
        }

        UpdateAnimationState();
    }

    /// <summary><c>updateX</c> (<c>character.js:337-347</c>).</summary>
    private void UpdateX()
    {
        double seconds = Seconds;
        if (State != "falling")
        {
            if (SpeedX < _main.CharacterSpeedTarget)
            {
                SpeedX += MainWorld.CharacterAcc * seconds;
                if (SpeedX > _main.CharacterSpeedTarget)
                {
                    SpeedX = _main.CharacterSpeedTarget;
                }
            }
        }

        PositionX += SpeedX * seconds;
    }

    /// <summary><c>updateY</c> (<c>character.js:349-362</c>); Q24: <c>:353</c>'s <c>&amp;</c> as <c>&amp;&amp;</c>.</summary>
    private void UpdateY(bool leftHeld)
    {
        double seconds = Seconds;
        if (JumpHeldInAir)
        {
            JumpHeldInAir = leftHeld;
        }

        if (State == "jumping" && (StateJump == "starting" || StateJump == "upwards") && JumpHeldInAir)
        {
            // character_longjumpgravfactor, now the tuning's knob (Original: the const, 0.3)
            SpeedY -= _main.Tuning.LongJumpGravFactor * MainWorld.Gravity * seconds;
        }
        else
        {
            SpeedY -= MainWorld.Gravity * seconds;
        }

        PositionY += SpeedY * seconds;
    }

    /// <summary><c>updatePlayerCollisionBox</c> (<c>character.js:364-369</c>).</summary>
    private void UpdatePlayerCollisionBox()
    {
        Left = PositionX - (0.5 * MainWorld.CharacterWidth);
        Right = PositionX + (0.5 * MainWorld.CharacterWidth);
        Bottom = PositionY - (0.5 * MainWorld.CharacterHeight);
    }

    /// <summary>
    /// <c>findNextPlatform</c> (<c>character.js:371-390</c>): the active slot whose left edge is nearest ahead of the
    /// box's right; 0 when there is none (the JS's console error is not ported).
    /// </summary>
    private int FindNextPlatform()
    {
        var closest = -1;
        var distance = 0.0;
        for (var p = 0; p < MainWorld.PlatformMaxNumber; p++)
        {
            if (_platform.PlatformActive[p] == 1)
            {
                var dis = _platform.PlatformLeft[p] - Right;
                if (dis > 0.0)
                {
                    if (dis < distance || closest == -1)
                    {
                        closest = p;
                        distance = dis;
                    }
                }
            }
        }

        if (closest == -1)
        {
            closest = 0;
        }

        return closest;
    }

    /// <summary><c>detectFallingCollisions</c> (<c>character.js:392-408</c>).</summary>
    private void DetectFallingCollisions()
    {
        for (var plat = 0; plat < MainWorld.PlatformMaxNumber; plat++)
        {
            if (_platform.PlatformActive[plat] == 1)
            {
                if (!(Left > _platform.PlatformRight[plat] || Right < _platform.PlatformLeft[plat]))
                {
                    if (SpeedX < 0.0)
                    {
                        PositionX += _platform.PlatformRight[plat] - Left;
                    }
                    else
                    {
                        PositionX -= Right - _platform.PlatformLeft[plat];
                    }

                    SpeedX = -(SpeedX * MainWorld.CharacterCollisionSidewaysBounce);
                }
            }
        }
    }

    /// <summary>
    /// <c>updateAnimationState</c> (<c>character.js:414-507</c>), including the "downwards" case that counts its
    /// frames against <c>animation_fall_numFrames</c> (<c>:480</c>; both are 3).
    /// </summary>
    private void UpdateAnimationState()
    {
        AnimationFrametimecount += Seconds;
        switch (State)
        {
            case "standing":
                if (AnimationFrametimecount > AnimationStandFrameTime)
                {
                    AnimationFrametimecount = 0.0;
                    AnimationFrame++;
                    if (AnimationFrame >= AnimationStandNumFrames)
                    {
                        AnimationFrame = 0;
                    }
                }

                break;
            case "running":
                if (AnimationFrametimecount > AnimationRunningFrameTime)
                {
                    AnimationFrametimecount = 0.0;
                    AnimationFrame++;
                    if (AnimationFrame >= AnimationRunningNumFrames)
                    {
                        AnimationFrame = 0;
                    }
                }

                break;
            case "jumping":
                switch (StateJump)
                {
                    case "starting":
                        if (AnimationFrametimecount > AnimationJumpStartFrameTime)
                        {
                            AnimationFrametimecount = 0.0;
                            AnimationFrame++;
                            if (AnimationFrame >= AnimationJumpStartNumFrames)
                            {
                                StateJump = "upwards";
                                AnimationFrame = 0;
                            }
                        }

                        if (SpeedY < 0.0)
                        {
                            StateJump = "peak";
                            AnimationFrame = 0;
                            AnimationFrametimecount = 0.0;
                        }

                        break;
                    case "upwards":
                        if (AnimationFrametimecount > AnimationJumpUpFrameTime)
                        {
                            AnimationFrametimecount = 0.0;
                            AnimationFrame++;
                            if (AnimationFrame >= AnimationJumpUpNumFrames)
                            {
                                AnimationFrame = 0;
                            }
                        }

                        if (SpeedY < 0.0)
                        {
                            StateJump = "peak";
                            AnimationFrame = 0;
                            AnimationFrametimecount = 0.0;
                        }

                        break;
                    case "peak":
                        if (AnimationFrametimecount > AnimationJumpPeakFrameTime)
                        {
                            AnimationFrametimecount = 0.0;
                            AnimationFrame++;
                            if (AnimationFrame >= AnimationJumpPeakNumFrames)
                            {
                                StateJump = "downwards";
                                AnimationFrame = 0;
                            }
                        }

                        break;
                    case "downwards":
                        if (AnimationFrametimecount > AnimationJumpDownFrameTime)
                        {
                            AnimationFrametimecount = 0.0;
                            AnimationFrame++;
                            // :480 tests the fall count, as written
                            if (AnimationFrame >= AnimationFallNumFrames)
                            {
                                AnimationFrame = 0;
                            }
                        }

                        break;
                }

                break;
            case "falling":
                if (AnimationFrametimecount > AnimationFallFrameTime)
                {
                    AnimationFrametimecount = 0.0;
                    AnimationFrame++;
                    if (AnimationFrame >= AnimationFallNumFrames)
                    {
                        AnimationFrame = 0;
                    }
                }

                break;
            case "dead":
                if (AnimationFrametimecount > AnimationDeadFrameTime)
                {
                    AnimationFrametimecount = 0.0;
                    AnimationFrame++;
                    if (AnimationFrame >= AnimationDeadNumFrames)
                    {
                        IsDead = true;
                        AnimationFrame = AnimationDeadNumFrames - 1;
                    }
                }

                break;
        }
    }

    /// <summary>
    /// <c>draw</c> (<c>character.js:509-610</c>): one world sprite from <c>spritesheet_1</c> at the position, 64×128
    /// (twice as wide when dead), at <c>depth_character</c>, white, with the state's UVs.
    /// </summary>
    public void Draw(StepDrawList list)
    {
        if (!Active)
        {
            return;
        }

        var gWidth = MainWorld.CharacterWidth;
        var gHeight = MainWorld.CharacterHeight;
        float x0 = float.NaN, x1 = float.NaN, y0 = float.NaN, y1 = float.NaN;
        var f = AnimationFrame;

        switch (State)
        {
            case "standing":
                (x0, x1, y0, y1) = (At(_standX0, f), At(_standX1, f), At(_standY0, f), At(_standY1, f));
                break;
            case "running":
                (x0, x1, y0, y1) = (At(_runningX0, f), At(_runningX1, f), At(_runningY0, f), At(_runningY1, f));
                break;
            case "jumping":
                switch (StateJump)
                {
                    case "starting":
                        (x0, x1, y0, y1) = (At(_jumpStartX0, f), At(_jumpStartX1, f), At(_jumpStartY0, f), At(_jumpStartY1, f));
                        break;
                    case "upwards":
                        (x0, x1, y0, y1) = (At(_jumpUpX0, f), At(_jumpUpX1, f), At(_jumpUpY0, f), At(_jumpUpY1, f));
                        break;
                    case "peak":
                        (x0, x1, y0, y1) = (At(_jumpPeakX0, f), At(_jumpPeakX1, f), At(_jumpPeakY0, f), At(_jumpPeakY1, f));
                        break;
                    case "downwards":
                        (x0, x1, y0, y1) = (At(_jumpDownX0, f), At(_jumpDownX1, f), At(_jumpDownY0, f), At(_jumpDownY1, f));
                        break;
                }

                break;
            case "falling":
                (x0, x1, y0, y1) = (At(_fallX0, f), At(_fallX1, f), At(_fallY0, f), At(_fallY1, f));
                break;
            case "dead":
                gWidth = 2.0 * gWidth;
                (x0, x1, y0, y1) = (At(_deadX0, f), At(_deadX1, f), At(_deadY0, f), At(_deadY1, f));
                break;
        }

        // :596-609
        list.Draw(TextureName, (float)PositionX, (float)PositionY, (float)gWidth, (float)gHeight, 0f,
            (float)MainWorld.DepthCharacter, 1f, 1f, 1f, 1f, x0, y0, x1, y1);
    }

    // A typed-array read: out of range is undefined (NaN).
    private static float At(float[] a, int i) => i >= 0 && i < a.Length ? a[i] : float.NaN;

    // platform_left/right/top[i] with the JS's undefined (NaN) for an index out of range (e.g. −1).
    private double PlatLeft(int i) => i >= 0 && i < MainWorld.PlatformMaxNumber ? _platform.PlatformLeft[i] : double.NaN;

    private double PlatRight(int i) => i >= 0 && i < MainWorld.PlatformMaxNumber ? _platform.PlatformRight[i] : double.NaN;

    private double PlatTop(int i) => i >= 0 && i < MainWorld.PlatformMaxNumber ? _platform.PlatformTop[i] : double.NaN;

    // The edge softening of :51-56 (and its copies): each value read from the Float32Array, adjusted in double, stored.
    private static void Soften(float[] x0, float[] x1, float[] y0, float[] y1, int f)
    {
        x0[f] = (float)(x0[f] + TexCoordEdge);
        x1[f] = (float)(x1[f] - TexCoordEdge);
        y0[f] = (float)(y0[f] + TexCoordEdge);
        y1[f] = (float)(y1[f] - TexCoordEdge);
    }
}
