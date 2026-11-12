using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>platformbuilder.js</c>, line for line: the 25 platform slots, their random generation ahead of the camera,
/// their destruction behind it, the intro set-up and the draw.
/// </summary>
/// <remarks>
/// Storage widths are the JS's: <c>platform_active/visualtype/jumptype</c> are <c>Int8Array</c>s (sbyte; active is
/// −1 or 1, 0 = never initialised) and the other per-slot arrays are <c>Float32Array</c>s (float), <c>:13-26</c>.
/// Arithmetic is done in double, as the JS does on numbers read out of the typed arrays, and rounded to float only on
/// store. Every other field is a double, int or string as in the JS.
/// Randomness: every <c>Math.random</c> (<c>:249, 264, 280, 460, 465, 514, 533, 552, 566, 642, 646, 689, 692, 718,
/// 771</c>) is one <see cref="Rng"/>.<see cref="IRandomSource.NextDouble"/> in the same control flow.
/// Q26 fixed: the "random" trend's direction is one field, <see cref="WorkingRandDirection"/>, written at the ports
/// of <c>:516, :520, :561, :571</c> (the JS's <c>woringranddirection</c> / <c>workingranddirection</c>) and read at
/// <c>:585</c> (the JS's never-set <c>working_randdrection</c>), so a rolled "random" trend uses the extremities of
/// the direction it rolled. Q17 kept: <see cref="SetUpForIntro"/> writes its filler platforms at slot
/// <see cref="NumActivePlatforms"/> (<c>:256</c>).
/// Speed and difficulty: each build reads the run speed and the difficulty once, at its start
/// (<see cref="BuildNextPlatform"/>): from <see cref="Planner"/> when one is set (the values at the moment the runner
/// reaches the take-off edge, so the jump is built for the speed the runner will have), otherwise the world's
/// <c>CharacterSpeedTarget</c> and <c>DifficultyCurrentScalar</c> as the JS reads them. A skip pair is one build, so
/// it shares the one plan.
/// </remarks>
public sealed class PlatformBuilder(MainWorld main, Director director)
{
    private const int Max = MainWorld.PlatformMaxNumber;

    // The speed and difficulty this build plans for, read once at the start of BuildNextPlatform.
    private double _planSpeed = double.NaN;
    private double _planDifficulty = double.NaN;

    /// <summary>
    /// The stream every <c>Math.random</c> of the builder draws from. The main screen sets it to the global stream;
    /// T13 swaps it to the run's own stream at game_init (A3).
    /// </summary>
    public IRandomSource Rng { get; set; } = null!;

    /// <summary>
    /// The ramp planner the game logic sets at game_init and clears at game_end when the tuning has a ramp. Null: each
    /// build reads <c>main.CharacterSpeedTarget</c> and <c>main.DifficultyCurrentScalar</c> exactly as the JS does.
    /// </summary>
    public IRampPlanner? Planner { get; set; }

    // Platform variables (platformbuilder.js:12-32)
    public int NumActivePlatforms { get; private set; }
    public sbyte[] PlatformActive { get; } = new sbyte[Max];
    /// <summary>0..3, the texture (<c>:14</c>).</summary>
    public sbyte[] PlatformVisualtype { get; } = new sbyte[Max];
    /// <summary>0 end jump possible, 1 short jump, 2 part of a skip sequence (<c>:15</c>).</summary>
    public sbyte[] PlatformJumptype { get; } = new sbyte[Max];
    public float[] PlatformLeft { get; } = new float[Max];
    public float[] PlatformRight { get; } = new float[Max];
    public float[] PlatformTop { get; } = new float[Max];
    public float[] PlatformX { get; } = new float[Max];
    public float[] PlatformY { get; } = new float[Max];
    public float[] PlatformW { get; } = new float[Max];
    public float[] PlatformH { get; } = new float[Max];
    public float[] PlatformX0 { get; } = new float[Max];
    public float[] PlatformX1 { get; } = new float[Max];
    public float[] PlatformY0 { get; } = new float[Max];
    public float[] PlatformY1 { get; } = new float[Max];
    public double PlatformFurthestRight { get; private set; } = double.NaN;
    public double PlatformFurthestTop { get; private set; } = double.NaN;
    public int LevelLastPlatformIndex { get; private set; }
    public double LevelLastplatformdifficulty { get; private set; } = double.NaN;
    public string? LevelCurrentplatformtrend { get; private set; }
    public string? LevelLastplatformtype { get; private set; }

    // Working variables (:37-79 and the ones the methods add). Undefined numbers in the JS are NaN here.
    public double WorkingTrendChange { get; private set; } = double.NaN;
    public bool WorkingPass { get; private set; }
    public string? WorkingLastTrend { get; private set; }
    public double WorkingHeightchange { get; private set; } = double.NaN;
    public double MinjumpPeakX { get; private set; } = double.NaN;
    public double MinjumpPeakY { get; private set; } = double.NaN;
    public double MinjumpMaxXAtHeightchange { get; private set; } = double.NaN;
    public double MaxjumpPeakX { get; private set; } = double.NaN;
    public double MaxjumpPeakY { get; private set; } = double.NaN;
    public double MaxjumpMaxXAtHeightchange { get; private set; } = double.NaN;
    public double WorkingTime2peakMax { get; private set; } = double.NaN;
    public double WorkingTime2peakMin { get; private set; } = double.NaN;
    public double WorkingJumpscaledgrav { get; private set; } = double.NaN;
    public double WorkingDifficultyboost { get; private set; } = double.NaN;
    public double WorkingRandomjumpheightrange { get; private set; } = double.NaN;
    public double WorkingJumpheightresult { get; private set; } = double.NaN;

    /// <summary><c>working_randdirection</c>: the roll at <c>:514</c> (a value in [0, 1)).</summary>
    public double WorkingRandRoll { get; private set; } = double.NaN;

    /// <summary>
    /// Q26: the single direction field (+1 up, −1 down) for the "random" trend, set at <c>:516, :520, :561, :571</c>
    /// and read at <c>:585</c>. 0 stands for the JS's initial undefined (not 1, so the else branch).
    /// </summary>
    public int WorkingRandDirection { get; private set; }

    /// <summary><c>minjumppossible</c> (<c>:602-604</c>); undefined (falsy) until the first <c>calcExtUp</c>.</summary>
    public bool Minjumppossible { get; private set; }

    /// <summary><c>workingfalltime</c> (<c>:606-619</c>).</summary>
    public double Workingfalltime { get; private set; } = double.NaN;

    public string? WorkingNextPlatformJumpType { get; private set; }
    public double WorkingRand { get; private set; } = double.NaN;
    public double WorkingTop0 { get; private set; } = double.NaN;
    public double WorkingTop1 { get; private set; } = double.NaN;
    public double WorkingLeft0 { get; private set; } = double.NaN;
    public double WorkingLeft1 { get; private set; } = double.NaN;
    public double WorkingRight0 { get; private set; } = double.NaN;
    public double WorkingRight1 { get; private set; } = double.NaN;
    public double WorkingShortjumpstart { get; private set; } = double.NaN;
    public bool WorkingPlatfound { get; private set; }
    public double WorkingClosestdistance { get; private set; } = double.NaN;
    public double WorkingClosestheight { get; private set; } = double.NaN;
    public double WorkingLeftdis { get; private set; } = double.NaN;
    public double WorkingRightdis { get; private set; } = double.NaN;
    public double WorkingDis { get; private set; } = double.NaN;
    public int CountValid { get; private set; }

    /// <summary>
    /// <c>sort_pass</c> as the JS uses it: false (0), true (1) or −1, where −1 is truthy (<c>:104, 108, 112</c>).
    /// </summary>
    public int SortPass { get; private set; }

    public double WFurthestRight { get; private set; } = double.NaN;
    public double WFurthestTop { get; private set; } = double.NaN;
    public double WIntroXDis { get; private set; } = double.NaN;
    public double WIntroYDis { get; private set; } = double.NaN;
    public double WNumPossToFill { get; private set; } = double.NaN;
    public double WTargetNumToFill { get; private set; } = double.NaN;
    public double WYdelta { get; private set; } = double.NaN;
    public double WCurrRight { get; private set; } = double.NaN;
    public double WNumFilled { get; private set; } = double.NaN;
    public double CurrTop { get; private set; } = double.NaN;
    public double WSl { get; private set; } = double.NaN;
    public double WW { get; private set; } = double.NaN;
    public double Platwidth { get; private set; } = double.NaN;

    // ---- EXTERNAL HELPER METHODS ------------------------------------------------------------

    /// <summary>
    /// <c>setUpForIntro</c> (<c>platformbuilder.js:85-338</c>): drops the platforms off screen, compacts the rest to
    /// the front, fills the run up to <paramref name="startx"/> with random platforms and puts the 256 px starting
    /// ledge centred on <paramref name="startx"/>. Its callers (game_init) are T13's.
    /// </summary>
    public void SetUpForIntro(double startx)
    {
        // :87-98 remove all platforms that are off the screen
        CountValid = 0;
        for (var p = 0; p < Max; p++)
        {
            if (PlatformActive[p] == 1)
            {
                if (PlatformLeft[p] > director.CameraWorldRight ||
                    PlatformRight[p] < director.CameraWorldLeft)
                {
                    PlatformActive[p] = -1;
                }
                else
                {
                    CountValid++;
                }
            }
        }

        // :101-102
        WFurthestRight = director.CameraFocusX;
        NumActivePlatforms = CountValid;
        if (CountValid > 0)
        {
            // :104
            SortPass = 0;

            // :106-161 sort the actives to the start. A swap sets sort_pass = -1, which is truthy, so this loop
            // always runs exactly one pass (one pass of this i/j scan does compact every active slot to the front).
            while (SortPass == 0)
            {
                SortPass = 1;
                for (var i = 0; i < Max - 1; i++)
                {
                    for (var j = i + 1; j < Max; j++)
                    {
                        if (PlatformActive[j] == 1 && PlatformActive[i] == -1)
                        {
                            SortPass = -1;
                            SwapSlots(i, j);
                        }
                    }
                }
            }

            // :163-218 "sort by position". sort_pass is already truthy (1 or -1) here, so in the JS this loop never
            // runs; ported as written, so it never runs here either. (Q-candidate for the operator, not fixed here:
            // w_furthest_right below is then the last compacted slot's right, not the furthest one.)
            while (SortPass == 0)
            {
                SortPass = 1;
                for (var i = 0; i < Max - 1; i++)
                {
                    for (var j = i + 1; j < Max; j++)
                    {
                        if (PlatformLeft[j] < PlatformLeft[i] && (PlatformActive[j] == 1 && PlatformActive[i] == 1))
                        {
                            SortPass = -1;
                            SwapSlots(i, j);
                        }
                    }
                }
            }

            // :221-222
            WFurthestRight = PlatformRight[CountValid - 1];
            WFurthestTop = PlatformTop[CountValid - 1];
        }

        // :225-226 (0.0: the default starting y)
        WIntroXDis = startx - WFurthestRight;
        WIntroYDis = 0.0 - WFurthestTop;

        // :228, -1 for the default starting platform
        WNumPossToFill = Max - 1;

        // :230-235
        if (WIntroXDis / (2.0 * MainWorld.GIntroAvDisBetweenPlats) > WNumPossToFill)
        {
            WTargetNumToFill = WNumPossToFill;
        }
        else
        {
            WTargetNumToFill = Math.Floor(WIntroXDis / (2.0 * MainWorld.GIntroAvDisBetweenPlats));
        }

        // :240 linear height normalisation
        WYdelta = WIntroYDis / WTargetNumToFill;

        // :242-245
        WCurrRight = WFurthestRight + (0.5 * MainWorld.GIntroAvDisBetweenPlats);
        WNumFilled = 0;
        CurrTop = WFurthestTop;
        while (WCurrRight < startx - 256.0 - (0.5 * MainWorld.GIntroAvDisBetweenPlats) &&
               WNumFilled < WTargetNumToFill)
        {
            // :249
            WSl = WCurrRight + MainWorld.GIntroAvDisBetweenPlats +
                  ((-0.5 + Rng.NextDouble()) * MainWorld.GIntroAvDisBetweenPlats);
            if (startx - 128.0 - WSl < 0.5 * MainWorld.GIntroAvDisBetweenPlats)
            {
                // :252 ignore this one: force the loop to end
                WCurrRight = startx;
            }
            else
            {
                // :256 Q17 kept: the slot is numActivePlatforms, though active slots can be sparse.
                var n = NumActivePlatforms;
                PlatformLeft[n] = (float)WSl;

                // :260-266 check if a limit on the edge
                if (startx - 128.0 - PlatformLeft[n] < 256.0)
                {
                    PlatformRight[n] = (float)(PlatformLeft[n] + (0.5 * (startx - 128.0 - PlatformLeft[n])));
                }
                else
                {
                    // :264
                    WW = (0.1 * MainWorld.GIntroAvDisBetweenPlats) +
                         (Rng.NextDouble() * 2.0 * MainWorld.GIntroAvDisBetweenPlats);
                    PlatformRight[n] = (float)(PlatformLeft[n] + WW);
                }

                // :267-269 (jumptype doesn't matter here)
                WCurrRight = PlatformRight[n];
                PlatformJumptype[n] = 0;

                // :271
                Platwidth = (double)PlatformRight[n] - PlatformLeft[n];

                // :274-281
                if (Platwidth < 256.0 / 2.0)
                {
                    PlatformVisualtype[n] = 3; // checkered only
                }
                else
                {
                    // :280 all apart from 3 (checkered)
                    PlatformVisualtype[n] = (sbyte)Math.Floor(2.9999 * Rng.NextDouble());
                }

                // :283-293. platform_y/h/y1 use the slot's previous top: :296 sets the new top after them (kept).
                PlatformX[n] = (float)(PlatformLeft[n] + (0.5 * ((double)PlatformRight[n] - PlatformLeft[n])));
                PlatformY[n] = (float)(PlatformTop[n] - (0.5 * (PlatformTop[n] - MainWorld.FloorY)));

                PlatformW[n] = (float)((double)PlatformRight[n] - PlatformLeft[n]);
                PlatformH[n] = (float)(PlatformTop[n] - MainWorld.FloorY);

                PlatformX0[n] = 0.0f;
                PlatformX1[n] = (float)(Math.Floor(Platwidth / MainWorld.PlatformTextureSize) + 1);

                PlatformY0[n] = 0.0f;
                PlatformY1[n] = (float)((PlatformTop[n] - MainWorld.FloorY) / MainWorld.PlatformTextureSize);

                // :295-300
                CurrTop += WYdelta;
                PlatformTop[n] = (float)CurrTop;

                PlatformActive[NumActivePlatforms] = 1;
                WNumFilled++;
                NumActivePlatforms++;
            }
        }

        // :308-321 fill the final starting ledge
        var k = NumActivePlatforms;
        PlatformActive[k] = 1;
        PlatformVisualtype[k] = 2;
        PlatformJumptype[k] = 0;
        PlatformLeft[k] = (float)(startx - 128.0);
        PlatformRight[k] = (float)(PlatformLeft[k] + 256.0);
        PlatformTop[k] = 0.0f;
        PlatformX[k] = (float)startx;
        PlatformY[k] = (float)(0.5 * (MainWorld.FloorY - PlatformTop[k]));
        PlatformW[k] = 256.0f;
        PlatformH[k] = (float)(PlatformTop[k] - MainWorld.FloorY);
        PlatformX0[k] = (float)(PlatformW[k] / MainWorld.PlatformTextureSize);
        PlatformX1[k] = 1.0f;
        PlatformY0[k] = 0.0f;
        PlatformY1[k] = (float)(PlatformH[k] / MainWorld.PlatformTextureSize);

        // :324-329 set up the variables used to help create the next platforms
        PlatformFurthestRight = PlatformRight[k];
        PlatformFurthestTop = PlatformTop[k];
        LevelLastPlatformIndex = k;
        LevelLastplatformdifficulty = 1.0; // base difficulty: allows max random upside to start
        LevelCurrentplatformtrend = "flat";
        LevelLastplatformtype = "endpossible";

        // :337
        NumActivePlatforms++;
    }

    /// <summary>
    /// <c>findNearestPlatformHeight</c> (<c>platformbuilder.js:341-371</c>): the top of the active platform whose
    /// nearer edge is closest to <paramref name="x"/>; with none active, 0.5·(ceiling + floor). The JS's "shit23"
    /// console log (<c>:366-368</c>) is not ported.
    /// </summary>
    public double FindNearestPlatformHeight(double x)
    {
        WorkingPlatfound = false;
        WorkingClosestdistance = -1;

        for (var f = 0; f < Max; f++)
        {
            if (PlatformActive[f] == 1)
            {
                WorkingLeftdis = Math.Abs(x - PlatformLeft[f]);
                WorkingRightdis = Math.Abs(x - PlatformRight[f]);
                WorkingDis = WorkingLeftdis;
                if (WorkingRightdis < WorkingLeftdis)
                {
                    WorkingDis = WorkingRightdis;
                }

                if (!WorkingPlatfound || WorkingDis < WorkingClosestdistance)
                {
                    WorkingPlatfound = true;
                    WorkingClosestdistance = WorkingDis;
                    WorkingClosestheight = PlatformTop[f];
                }
            }
        }

        if (!WorkingPlatfound)
        {
            WorkingClosestheight = 0.5 * (MainWorld.CeilingY + MainWorld.FloorY);
        }

        return WorkingClosestheight;
    }

    /// <summary>
    /// T16: the level state of the replay's snapshot restore, the inverse of
    /// <c>PlatformSnapshot.Capture</c>. <see cref="NumActivePlatforms"/> and
    /// <see cref="LevelLastPlatformIndex"/> are not snapshotted because <see cref="SetUpForIntro"/> recomputes both
    /// before anything reads them.
    /// </summary>
    public void RestoreLevelState(double furthestRight, double furthestTop, string? trend, string? lastType, double lastDifficulty)
    {
        PlatformFurthestRight = furthestRight;
        PlatformFurthestTop = furthestTop;
        LevelCurrentplatformtrend = trend;
        LevelLastplatformtype = lastType;
        LevelLastplatformdifficulty = lastDifficulty;
    }

    /// <summary><c>initialise</c> (<c>platformbuilder.js:373-414</c>).</summary>
    public void Initialise()
    {
        // :375-390 reset
        for (var f = 0; f < Max; f++)
        {
            PlatformActive[f] = -1;
            PlatformVisualtype[f] = 0;
            PlatformJumptype[f] = 0;
            PlatformLeft[f] = 0.0f;
            PlatformRight[f] = 0.0f;
            PlatformTop[f] = 0.0f;
            PlatformX[f] = 0.0f;
            PlatformY[f] = 0.0f;
            PlatformW[f] = 0.0f;
            PlatformH[f] = 0.0f;
            PlatformX0[f] = 0.0f;
            PlatformX1[f] = 0.0f;
            PlatformY0[f] = 0.0f;
            PlatformY1[f] = 0.0f;
        }

        // :391-406 a first platform in slot 0
        PlatformActive[0] = 1;
        PlatformVisualtype[0] = 0;
        PlatformJumptype[0] = 0;
        PlatformLeft[0] = 0.0f;
        PlatformRight[0] = 256.0f;
        PlatformTop[0] = 0.0f;
        PlatformX[0] = 128.0f;
        PlatformY[0] = (float)(0.5 * (MainWorld.FloorY - PlatformTop[0]));
        PlatformW[0] = 256.0f;
        PlatformH[0] = (float)(PlatformTop[0] - MainWorld.FloorY);
        PlatformX0[0] = (float)(PlatformW[0] / MainWorld.PlatformTextureSize);
        PlatformX1[0] = 1.0f;
        PlatformY0[0] = 0.0f;
        PlatformY1[0] = (float)(PlatformH[0] / MainWorld.PlatformTextureSize);
        NumActivePlatforms = 1;

        // :408-413
        PlatformFurthestRight = PlatformRight[0];
        PlatformFurthestTop = PlatformTop[0];
        LevelLastPlatformIndex = 0;
        LevelLastplatformdifficulty = 1.0;
        LevelCurrentplatformtrend = "flat";
        LevelLastplatformtype = "endpossible";
    }

    // ---- UPDATE METHODS ---------------------------------------------------------------------

    /// <summary><c>update</c> (<c>platformbuilder.js:418-421</c>).</summary>
    public void Update()
    {
        DestroyDistantPlatforms();
        CheckAndCreateNewPlatform();
    }

    /// <summary><c>destroyDistantPlatforms</c> (<c>platformbuilder.js:423-440</c>), with its early break.</summary>
    private void DestroyDistantPlatforms()
    {
        var activeCount = 0;
        for (var p = 0; p < Max; p++)
        {
            if (PlatformActive[p] == 1)
            {
                activeCount++;
                if (PlatformRight[p] < director.CameraFocusX - MainWorld.PlatformCreateDestroyDistance)
                {
                    PlatformActive[p] = -1;
                    NumActivePlatforms--;
                }
            }

            // :435-438 enough active platforms seen: stop searching
            if (activeCount >= NumActivePlatforms)
            {
                break;
            }
        }
    }

    /// <summary><c>checkAndCreateNewPlatform</c> (<c>platformbuilder.js:442-447</c>).</summary>
    private void CheckAndCreateNewPlatform()
    {
        if (PlatformFurthestRight < director.CameraFocusX + MainWorld.PlatformCreateDestroyDistance &&
            NumActivePlatforms < Max - 1)
        {
            BuildNextPlatform();
        }
    }

    // ---- PLATFORM BUILDER METHODS -----------------------------------------------------------

    /// <summary>
    /// <c>buildNextPlatform</c> (<c>platformbuilder.js:451-457</c>), after reading the speed and difficulty it plans for
    /// once: the planner's at the take-off edge <see cref="PlatformFurthestRight"/>, or the world's (no planner).
    /// </summary>
    private void BuildNextPlatform()
    {
        (_planSpeed, _planDifficulty) = Planner is null
            ? (main.CharacterSpeedTarget, main.DifficultyCurrentScalar)
            : Planner.PlanAt(PlatformFurthestRight);
        CheckForTrendChange();
        CalculateInitJumpPeaks();
        ChooseGapCharacteristics();
        CalculateJumpExtremities();
        CreateRandomPlatform();
    }

    /// <summary>
    /// <c>checkForTrendChange</c> (<c>platformbuilder.js:459-488</c>). The JS's bitwise <c>&amp;</c> on two booleans
    /// (<c>:466-481</c>) is <c>&amp;&amp;</c> here (same result, no side effects on the right).
    /// </summary>
    private void CheckForTrendChange()
    {
        // :460
        WorkingTrendChange = Rng.NextDouble();
        if (WorkingTrendChange < (_planDifficulty * MainWorld.PlatformTrendChangeScalar))
        {
            WorkingLastTrend = LevelCurrentplatformtrend;
            WorkingPass = false;
            while (!WorkingPass)
            {
                // :465
                WorkingTrendChange = Rng.NextDouble();
                if (WorkingTrendChange < 0.25 && WorkingLastTrend != "increasing")
                {
                    LevelCurrentplatformtrend = "increasing";
                    WorkingPass = true;
                    continue;
                }

                if (WorkingTrendChange < 0.5 && WorkingLastTrend != "decreasing")
                {
                    LevelCurrentplatformtrend = "decreasing";
                    WorkingPass = true;
                    continue;
                }

                if (WorkingTrendChange < 0.75 && WorkingLastTrend != "random")
                {
                    LevelCurrentplatformtrend = "random";
                    WorkingPass = true;
                    continue;
                }

                if (WorkingTrendChange <= 1.00 && WorkingLastTrend != "flat")
                {
                    LevelCurrentplatformtrend = "flat";
                    WorkingPass = true;
                    continue;
                }
            }
        }
    }

    /// <summary>
    /// <c>calculateInitJumpPeaks</c> (<c>platformbuilder.js:490-498</c>). The long-jump gravity factor is the
    /// tuning's (<see cref="Tuning.LongJumpGravFactor"/>, the same knob the runner reads).
    /// </summary>
    private void CalculateInitJumpPeaks()
    {
        WorkingJumpscaledgrav = MainWorld.Gravity * main.Tuning.LongJumpGravFactor;
        WorkingTime2peakMin = MainWorld.CharacterJumpSpeed / MainWorld.Gravity;
        WorkingTime2peakMax = MainWorld.CharacterJumpSpeed / WorkingJumpscaledgrav;
        MinjumpPeakX = WorkingTime2peakMin * _planSpeed;
        MaxjumpPeakX = WorkingTime2peakMax * _planSpeed;
        MinjumpPeakY = (MainWorld.CharacterJumpSpeed * WorkingTime2peakMin) -
                       (0.5 * MainWorld.Gravity * WorkingTime2peakMin * WorkingTime2peakMin);
        MaxjumpPeakY = (MainWorld.CharacterJumpSpeed * WorkingTime2peakMax) -
                       (0.5 * WorkingJumpscaledgrav * WorkingTime2peakMax * WorkingTime2peakMax);
    }

    /// <summary><c>chooseGapCharacteristics</c> (<c>platformbuilder.js:500-547</c>).</summary>
    private void ChooseGapCharacteristics()
    {
        // :502-504 an exponential curve on the difficulty used to make the gaps
        var exponent = MainWorld.DifficultyExponentialMin +
                       (_planDifficulty * (MainWorld.DifficultyExponentialMax - MainWorld.DifficultyExponentialMin));
        WorkingDifficultyboost = Math.Exp(exponent);

        switch (LevelCurrentplatformtrend)
        {
            case "increasing":
                CalculateRandomHeightChangeUp();
                break;
            case "decreasing":
                CalculateRandomHeightChangeDown();
                break;
            case "random":
                // :514
                WorkingRandRoll = Rng.NextDouble();
                if (WorkingRandRoll > 0.5)
                {
                    // :516 (Q26: the JS wrote woringranddirection)
                    WorkingRandDirection = 1;
                    CalculateRandomHeightChangeUp();
                }
                else
                {
                    // :520
                    WorkingRandDirection = -1;
                    CalculateRandomHeightChangeDown();
                }

                break;
            case "flat":
                WorkingHeightchange = 0.0;
                break;
        }

        // :528-546 the gap type. After a short-jump landing or a skip sequence, the next is a normal end point.
        if (PlatformJumptype[LevelLastPlatformIndex] > 0)
        {
            WorkingNextPlatformJumpType = "endpossible";
        }
        else
        {
            // :533
            WorkingRand = Rng.NextDouble();
            if (WorkingRand < MainWorld.ProbabilityScalarForSkipJumpGap * _planDifficulty)
            {
                WorkingNextPlatformJumpType = "skip";
            }
            else
            {
                if (WorkingRand < (MainWorld.ProbabilityScalarForSkipJumpGap * _planDifficulty) +
                                  (MainWorld.ProbabilityScalarForShortJumpGap * _planDifficulty))
                {
                    WorkingNextPlatformJumpType = "short";
                }
                else
                {
                    WorkingNextPlatformJumpType = "endpossible";
                }
            }
        }
    }

    /// <summary><c>calculateRandomHeightChange_Up</c> (<c>platformbuilder.js:549-563</c>).</summary>
    private void CalculateRandomHeightChangeUp()
    {
        WorkingRandomjumpheightrange = MainWorld.DifficultyMaxJumpHeightPercentage -
                                       MainWorld.DifficultyBaseJumpHeightPercentage -
                                       MainWorld.DifficultyAdditionalJumpHeightPercentage +
                                       (MainWorld.DifficultyAdditionalJumpHeightPercentage * WorkingDifficultyboost);
        // :552
        WorkingJumpheightresult = Rng.NextDouble() *
                                  (MainWorld.DifficultyBaseJumpHeightPercentage + WorkingRandomjumpheightrange);
        WorkingJumpheightresult = WorkingJumpheightresult * Math.PI * 0.5;
        WorkingJumpheightresult = Math.Sin(WorkingJumpheightresult);
        WorkingHeightchange = WorkingJumpheightresult * MaxjumpPeakY;

        // :557-562 at the high limit, switch to a downward trend
        if (PlatformTop[LevelLastPlatformIndex] - WorkingHeightchange > MainWorld.CeilingY)
        {
            LevelCurrentplatformtrend = "decreasing";
            CalculateRandomHeightChangeDown();
            // :561
            WorkingRandDirection = -1;
        }
    }

    /// <summary><c>calculateRandomHeightChange_Down</c> (<c>platformbuilder.js:565-573</c>).</summary>
    private void CalculateRandomHeightChangeDown()
    {
        // :566
        WorkingHeightchange = MainWorld.PlatformDecreasingJumpHeightMin +
                              (Rng.NextDouble() * (MainWorld.PlatformDecreasingJumpHeightMax - MainWorld.PlatformDecreasingJumpHeightMin));
        // :567-572 at the low limit, switch to an upward trend
        if (PlatformTop[LevelLastPlatformIndex] + WorkingHeightchange < MainWorld.FloorY + MainWorld.PlatformLowestHeight)
        {
            LevelCurrentplatformtrend = "increasing";
            CalculateRandomHeightChangeUp();
            // :571
            WorkingRandDirection = +1;
        }
    }

    /// <summary><c>calculateJumpExtremities</c> (<c>platformbuilder.js:575-598</c>).</summary>
    private void CalculateJumpExtremities()
    {
        switch (LevelCurrentplatformtrend)
        {
            case "increasing":
                CalcExtUp();
                break;
            case "decreasing":
                CalcExtDown();
                WorkingHeightchange = -WorkingHeightchange;
                break;
            case "random":
                // :585 Q26 fixed: the field :516/:520 set (the JS read the never-set working_randdrection).
                if (WorkingRandDirection == 1)
                {
                    CalcExtUp();
                }
                else
                {
                    CalcExtDown();
                    WorkingHeightchange = -WorkingHeightchange;
                }

                break;
            case "flat":
                MaxjumpMaxXAtHeightchange = 2.0 * MaxjumpPeakX;
                MinjumpMaxXAtHeightchange = 2.0 * MinjumpPeakX;
                break;
        }
    }

    /// <summary><c>calcExtUp</c> (<c>platformbuilder.js:600-614</c>).</summary>
    private void CalcExtUp()
    {
        Minjumppossible = !(WorkingHeightchange > MinjumpPeakY);

        Workingfalltime = Math.Sqrt((2.0 * (MaxjumpPeakY - WorkingHeightchange)) / MainWorld.Gravity);
        MaxjumpMaxXAtHeightchange = MaxjumpPeakX + (Workingfalltime * _planSpeed);

        if (Minjumppossible)
        {
            Workingfalltime = Math.Sqrt((2.0 * (MinjumpPeakY - WorkingHeightchange)) / MainWorld.Gravity);
            MinjumpMaxXAtHeightchange = MinjumpPeakX + (Workingfalltime * _planSpeed);
        }
        else
        {
            // :613 this jump is not min, it is part held
            MinjumpMaxXAtHeightchange = MinjumpPeakX;
        }
    }

    /// <summary><c>calcExtDown</c> (<c>platformbuilder.js:616-621</c>).</summary>
    private void CalcExtDown()
    {
        Workingfalltime = Math.Sqrt((2.0 * (MaxjumpPeakY + WorkingHeightchange)) / MainWorld.Gravity);
        MaxjumpMaxXAtHeightchange = MaxjumpPeakX + (Workingfalltime * _planSpeed);
        Workingfalltime = Math.Sqrt((2.0 * (MinjumpPeakY + WorkingHeightchange)) / MainWorld.Gravity);
        MinjumpMaxXAtHeightchange = MinjumpPeakX + (Workingfalltime * _planSpeed);
    }

    /// <summary><c>createRandomPlatform</c> (<c>platformbuilder.js:623-699</c>).</summary>
    private void CreateRandomPlatform()
    {
        switch (WorkingNextPlatformJumpType)
        {
            case "endpossible":
            {
                CalcEndPossible();
                // :629-634 make sure the gap is enough for the player to cross. The JS adds delta (not the
                // "additional" it computes); kept.
                var delta = WorkingLeft0 - PlatformFurthestRight;
                if (delta < 1.1 * MainWorld.CharacterWidth)
                {
                    WorkingLeft0 += delta;
                    WorkingRight0 += delta;
                }

                CreatePlatform(WorkingLeft0, WorkingRight0, WorkingTop0);
                break;
            }
            case "short":
            {
                // :638
                WorkingShortjumpstart = (MainWorld.DifficultyShortJumpMaxPercentage * WorkingDifficultyboost) *
                                        ((double)PlatformRight[LevelLastPlatformIndex] - PlatformLeft[LevelLastPlatformIndex]);
                WorkingTop0 = PlatformFurthestTop + WorkingHeightchange;
                if (WorkingHeightchange > 0.0)
                {
                    WorkingLeft0 = PlatformFurthestRight - WorkingShortjumpstart + MaxjumpPeakX;
                    // :642
                    WorkingRight0 = WorkingLeft0 + (MainWorld.DifficultyPlatformMinSize +
                                                    (Rng.NextDouble() * (MainWorld.DifficultyPlatformMaxSize - MainWorld.DifficultyPlatformMinSize)));
                }
                else
                {
                    WorkingRight0 = PlatformFurthestRight - WorkingShortjumpstart + MinjumpMaxXAtHeightchange;
                    // :646
                    WorkingLeft0 = WorkingRight0 - (MainWorld.DifficultyPlatformMinSize +
                                                    (Rng.NextDouble() * (MainWorld.DifficultyPlatformMaxSize - MainWorld.DifficultyPlatformMinSize)));
                    if (WorkingLeft0 <= PlatformFurthestRight)
                    {
                        WorkingLeft0 = PlatformFurthestRight + (0.25 * (WorkingRight0 - PlatformFurthestRight));
                    }
                }

                // :652-657 (adds delta, as above)
                var delta = WorkingLeft0 - PlatformFurthestRight;
                if (delta < 1.1 * MainWorld.CharacterWidth)
                {
                    WorkingLeft0 += delta;
                    WorkingRight0 += delta;
                }

                CreatePlatform(WorkingLeft0, WorkingRight0, WorkingTop0);
                break;
            }
            case "skip":
            {
                CalcEndPossible();
                // :663 add a random platform in between
                var delta = WorkingLeft0 - PlatformFurthestRight;

                // :666 if too skinny, just forget it
                if (delta < 3 * MainWorld.CharacterWidth)
                {
                    if (delta < 1.1 * MainWorld.CharacterWidth)
                    {
                        var add = (1.1 * MainWorld.CharacterWidth) - delta;
                        WorkingLeft0 += add;
                        WorkingRight0 += add;
                        CreatePlatform(WorkingLeft0, WorkingRight0, WorkingTop0);
                    }
                    else
                    {
                        CreatePlatform(WorkingLeft0, WorkingRight0, WorkingTop0);
                    }
                }
                else
                {
                    // :678-686 an island as a percentage of the gap, or if too big a player's width (× delta, as
                    // the JS has it)
                    var propWidth = MainWorld.PlatformSkipIslandGapPercentage * delta;
                    if (delta - propWidth > 2 * MainWorld.CharacterWidth)
                    {
                        WorkingLeft1 = PlatformFurthestRight + (0.5 * delta) - (0.5 * MainWorld.PlatformSkipIslandGapPercentage * delta);
                        WorkingRight1 = PlatformFurthestRight + (0.5 * delta) + (0.5 * MainWorld.PlatformSkipIslandGapPercentage * delta);
                    }
                    else
                    {
                        WorkingLeft1 = PlatformFurthestRight + (0.5 * delta) - (0.5 * MainWorld.CharacterWidth * delta);
                        WorkingRight1 = PlatformFurthestRight + (0.5 * delta) + (0.5 * MainWorld.CharacterWidth * delta);
                    }

                    if (WorkingHeightchange >= 0.0)
                    {
                        // :689
                        WorkingTop1 = WorkingTop0 - ((2.0 * (Rng.NextDouble() - 0.5)) * MinjumpPeakY);
                    }
                    else
                    {
                        // :692
                        WorkingTop1 = WorkingTop0 + (Rng.NextDouble() * MinjumpPeakY);
                    }

                    CreatePlatform(WorkingLeft1, WorkingRight1, WorkingTop1);
                    CreatePlatform(WorkingLeft0, WorkingRight0, WorkingTop0);
                }

                break;
            }
        }
    }

    /// <summary><c>calcEndPossible</c> (<c>platformbuilder.js:701-719</c>).</summary>
    private void CalcEndPossible()
    {
        WorkingTop0 = PlatformFurthestTop + WorkingHeightchange;
        if (WorkingHeightchange > 0.0)
        {
            if (Minjumppossible)
            {
                WorkingLeft0 = (PlatformFurthestRight - MainWorld.DifficultyEndJumpBuffer) +
                               (MinjumpPeakX + (WorkingDifficultyboost * (MaxjumpMaxXAtHeightchange - MinjumpPeakX)));
            }
            else
            {
                WorkingLeft0 = (PlatformFurthestRight - MainWorld.DifficultyEndJumpBuffer) +
                               (MaxjumpPeakX + (WorkingDifficultyboost * (MaxjumpMaxXAtHeightchange - MaxjumpPeakX)));
            }
        }
        else
        {
            WorkingLeft0 = (PlatformFurthestRight - MainWorld.DifficultyEndJumpBuffer) +
                           (MinjumpMaxXAtHeightchange + (WorkingDifficultyboost * (MaxjumpMaxXAtHeightchange - MinjumpMaxXAtHeightchange)));
        }

        // :717-718
        WorkingRight0 = WorkingLeft0 + (MainWorld.DifficultyPlatformMinSize +
                                        (Rng.NextDouble() * (MainWorld.DifficultyPlatformMaxSize - MainWorld.DifficultyPlatformMinSize)));
    }

    /// <summary><c>createPlatform</c> (<c>platformbuilder.js:721-806</c>).</summary>
    private void CreatePlatform(double left, double right, double top)
    {
        // :722-727 a last check that the gap is there
        if (left - PlatformFurthestRight < MainWorld.CharacterWidth * 1.2)
        {
            var fixc = (MainWorld.CharacterWidth * 1.2) - (left - PlatformFurthestRight);
            left += fixc;
            right += fixc;
        }

        // :728-747 the jump may have been pushed back: if it is an upward one (y is positive up), check it is
        // still possible
        if (top > PlatformFurthestTop)
        {
            if (left - PlatformFurthestRight > MaxjumpPeakX)
            {
                // :733-739 further than the peak. K2: a rise above 90 % of the jump height at this distance is lowered
                // to Tuning.UpJumpCapFraction of it (Original 1.0: the JS's own value, the height itself, exact since
                // x * 1.0 == x; Default 0.9: the JS comment's 90 %, as the closer-than-the-peak branch below does).
                var extraDistance = (left - PlatformFurthestRight) - MaxjumpPeakX;
                var timeForDistance = extraDistance / _planSpeed;
                var jumpheightatdistance = MaxjumpPeakY - (0.5 * timeForDistance * timeForDistance * MainWorld.Gravity);
                if (top - PlatformFurthestTop > 0.9 * jumpheightatdistance)
                {
                    top -= (top - PlatformFurthestTop) - (main.Tuning.UpJumpCapFraction * jumpheightatdistance);
                }
            }
            else
            {
                // :742-745 closer than the peak
                if (top - PlatformFurthestTop > 0.9 * MaxjumpPeakY)
                {
                    top -= (top - PlatformFurthestTop) - (0.9 * MaxjumpPeakY);
                }
            }
        }

        // :749-755 the first free slot. A build only starts with numActivePlatforms < 24 and a skip adds two, so one
        // is always free; the JS would write to an undefined slot if not, so fail loudly instead.
        var slot = -1;
        for (var s = 0; s < Max; s++)
        {
            if (PlatformActive[s] == -1)
            {
                slot = s;
                break;
            }
        }

        if (slot < 0)
        {
            throw new InvalidOperationException("platformbuilder: no free platform slot (platformbuilder.js:750-755)");
        }

        // :756-757
        NumActivePlatforms++;
        PlatformActive[slot] = 1;

        // :762-772 the texture at random by width
        var platwidth = right - left;
        if (platwidth < 256.0 / 2.0)
        {
            PlatformVisualtype[slot] = 3; // checkered only
        }
        else
        {
            // :771 all apart from 3 (checkered)
            PlatformVisualtype[slot] = (sbyte)Math.Floor(2.9999 * Rng.NextDouble());
        }

        // :774-784
        switch (WorkingNextPlatformJumpType)
        {
            case "endpossible":
                PlatformJumptype[slot] = 0;
                break;
            case "short":
                PlatformJumptype[slot] = 1;
                break;
            case "skip":
                PlatformJumptype[slot] = 2;
                break;
        }

        // :785-799
        PlatformLeft[slot] = (float)left;
        PlatformRight[slot] = (float)right;
        PlatformTop[slot] = (float)top;

        PlatformX[slot] = (float)(PlatformLeft[slot] + (0.5 * ((double)PlatformRight[slot] - PlatformLeft[slot])));
        PlatformY[slot] = (float)(PlatformTop[slot] - (0.5 * (PlatformTop[slot] - MainWorld.FloorY)));

        PlatformW[slot] = (float)((double)PlatformRight[slot] - PlatformLeft[slot]);
        PlatformH[slot] = (float)(PlatformTop[slot] - MainWorld.FloorY);

        PlatformX0[slot] = 0.0f;
        PlatformX1[slot] = (float)(Math.Floor(platwidth / MainWorld.PlatformTextureSize) + 1);

        PlatformY0[slot] = 0.0f;
        PlatformY1[slot] = (float)((PlatformTop[slot] - MainWorld.FloorY) / MainWorld.PlatformTextureSize);

        // :801-805 (the unrounded doubles, as the JS keeps them)
        if (right > PlatformFurthestRight)
        {
            PlatformFurthestRight = right;
            PlatformFurthestTop = top;
            LevelLastPlatformIndex = slot;
        }
    }

    // ---- RENDERING --------------------------------------------------------------------------

    /// <summary>
    /// <c>draw</c> (<c>platformbuilder.js:810-868</c>): every active, visible platform as a world sprite
    /// <c>platform_1..4</c> by visual type, with its tiled UVs. The visibility test is the JS's, including
    /// <c>floor_y &gt; cameraWorldTop</c> (<c>:814-817</c>).
    /// </summary>
    public void Draw(StepDrawList list)
    {
        for (var plat = 0; plat < Max; plat++)
        {
            if (PlatformActive[plat] == 1)
            {
                if (!(PlatformLeft[plat] > director.CameraWorldRight ||
                      PlatformRight[plat] < director.CameraWorldLeft ||
                      PlatformTop[plat] < director.CameraWorldBottom ||
                      MainWorld.FloorY > director.CameraWorldTop))
                {
                    string? tex = PlatformVisualtype[plat] switch
                    {
                        0 => "platform_1",
                        1 => "platform_2",
                        2 => "platform_3",
                        3 => "platform_4",
                        _ => null,
                    };

                    if (tex is null)
                    {
                        // The JS would request an undefined texture; visual types are only ever 0..3.
                        continue;
                    }

                    list.Draw(
                        tex, PlatformX[plat], PlatformY[plat], PlatformW[plat], PlatformH[plat], 0f,
                        (float)MainWorld.DepthPlatform, 1f, 1f, 1f, 1f,
                        PlatformX0[plat], PlatformY0[plat], PlatformX1[plat], PlatformY1[plat]);
                }
            }
        }
    }

    // The swap of :114-157 / :171-214 (the temp_* fields as locals).
    private void SwapSlots(int i, int j)
    {
        (PlatformActive[i], PlatformActive[j]) = (PlatformActive[j], PlatformActive[i]);
        (PlatformVisualtype[i], PlatformVisualtype[j]) = (PlatformVisualtype[j], PlatformVisualtype[i]);
        (PlatformJumptype[i], PlatformJumptype[j]) = (PlatformJumptype[j], PlatformJumptype[i]);
        (PlatformLeft[i], PlatformLeft[j]) = (PlatformLeft[j], PlatformLeft[i]);
        (PlatformRight[i], PlatformRight[j]) = (PlatformRight[j], PlatformRight[i]);
        (PlatformTop[i], PlatformTop[j]) = (PlatformTop[j], PlatformTop[i]);
        (PlatformX[i], PlatformX[j]) = (PlatformX[j], PlatformX[i]);
        (PlatformY[i], PlatformY[j]) = (PlatformY[j], PlatformY[i]);
        (PlatformW[i], PlatformW[j]) = (PlatformW[j], PlatformW[i]);
        (PlatformH[i], PlatformH[j]) = (PlatformH[j], PlatformH[i]);
        (PlatformX0[i], PlatformX0[j]) = (PlatformX0[j], PlatformX0[i]);
        (PlatformX1[i], PlatformX1[j]) = (PlatformX1[j], PlatformX1[i]);
        (PlatformY0[i], PlatformY0[j]) = (PlatformY0[j], PlatformY0[i]);
        (PlatformY1[i], PlatformY1[j]) = (PlatformY1[j], PlatformY1[i]);
    }
}
