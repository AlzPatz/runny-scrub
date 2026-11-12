using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>environment.js</c> (<c>environmentObject</c>), line for line: rain (60 drops per step and the platform splashes),
/// the storm's lightning bolts and the over-exposure flicker they trigger in <see cref="Effects"/>. Named
/// WorldEnvironment so that bare <c>Environment</c> stays <c>System.Environment</c> in files with ImplicitUsings.
/// </summary>
/// <remarks>
/// Storage widths are the JS's (<c>:33-38, 64-82</c>): the Int8Arrays are <c>sbyte[]</c> and the Float32Arrays are
/// <c>float[]</c>. Values read out of them are widened to double before any arithmetic and rounded to float only on
/// store. Out-of-range typed-array writes are ignored and out-of-range reads give NaN, as a typed array does
/// (undefined). Every other number is a double; JS fields declared without a value start as NaN.
/// Randomness: every <c>Math.random</c> (<c>:158, 162, 194, 199, 201, 202, 215, 329, 349, 426, 495, 496, 503, 504,
/// 548, 565, 587, 608, 623, 682-684</c>) is one <see cref="Rng"/>.<see cref="IRandomSource.NextDouble"/> in the same
/// control flow. Q16 kept: the bolt type is drawn (<c>:194</c>) and overwritten to 1.0 (<c>:196</c>), so only close
/// lightning exists; the far branch (<c>:204-214</c>) is unreachable and not ported.
/// </remarks>
public sealed class WorldEnvironment
{
    // environment.js:5-7
    public bool IsRaining { get; set; } = true;

    /// <summary>
    /// <c>dropletsGenerateWarp</c> (<c>:6</c>, false): each new splash triggers a rain-drop shockwave when set.
    /// <c>EffectsController</c>'s MainScreen_Start sets it false (<c>effectscontroller.js:35</c>) and Game_Start true
    /// (<c>:40</c>).
    /// </summary>
    public bool DropletsGenerateWarp { get; set; }

    public bool IsStorming { get; set; } = true;

    // :10-15
    public const double RainIntensity = 0.5;
    public const double StormIntensity = 0.5;
    public const double LightningProb = 0.04;
    public const double LightningDuration = 1.5;

    // Rain (:18-28)
    public const bool DropsPersist = false;
    public const int NumDrops = 60;
    public const double DropMinLength = 100.0;
    public const double DropMaxLength = 200.0;
    public const double DropWidth = 1.0;
    public const double DropAngle = -40.0;

    public const double RainSwSizeMin = 20;
    public const double RainSwSizeMax = 60;
    public const double RainSwTime = 0.4;

    // :30-44
    public const int MaxSplashes = 400;
    public const int NumFramesSplash = 4;
    public const double SplashProbability = 0.9;
    public const double SplashFrametime = 0.1;
    public const double SplashDimension = 10;
    public const double SplashHalfSide = 0.5 * SplashDimension;

    // Lightning (:47-62)
    public const int MaxNumForks = 10;
    public const int MinSegmentsPerFork = 5;
    public const int MaxSegmentsPerFork = 20;
    public const double PathDimensionRatio = 0.5;
    public const double ChanceOfFork = 0.3;
    public const double MaxAngleForNextFork = Math.PI / 2.0;
    public const double CloseVerticalStartDelta = 100.0;
    public const double MaxHorizontalBoltDistance = 300.0;
    public const double CloseVerticalEndDeltaAroundFloor = 150.0;
    public const double ShortestSegmentY = 10.0;
    public const double LightningWidthClose = 10.0;

    private static readonly double[] LightningWidthScalars =
        [1.0, 0.8, 0.6, 0.3, 0.2, 0.1, 0.09, 0.08, 0.05, 0.02, 0.02, 0.02, 0.02, 0.02];

    // :85-90
    public const double FracAtMax = 0.3;
    public const double BackgroundFlickerPercOfBolt = 0.75;
    public const double BackgroundFlickerOscillations = 4;
    public const double BackgroundFlickerIntensity = 15.0;

    private const int ArraySize = MaxNumForks * MaxSegmentsPerFork;
    private const int PointsSize = MaxNumForks * (MaxSegmentsPerFork + 1);

    // graphics.js:330-331
    private const double Rad2Degs = 1.0 / ((2.0 * Math.PI) / 360.0);

    private readonly Director _director;
    private readonly PlatformBuilder _platforms;
    private readonly Effects _fx;

    // Points - path creation (:64-70)
    private readonly sbyte[] _forkStartIndices = new sbyte[MaxNumForks];
    private readonly sbyte[] _forkNumIndices = new sbyte[MaxNumForks];
    private readonly sbyte[] _forkGeneration = new sbyte[MaxNumForks];
    private readonly float[] _forkPointsX = new float[PointsSize];
    private readonly float[] _forkPointsY = new float[PointsSize];
    private readonly float[] _forkPointsW = new float[PointsSize];
    private readonly float[] _forkPointsD = new float[PointsSize];

    // Segments - display (:73-80)
    private readonly float[] _lightSegX = new float[ArraySize];
    private readonly float[] _lightSegY = new float[ArraySize];
    private readonly float[] _lightSegL = new float[ArraySize];
    private readonly float[] _lightSegW = new float[ArraySize];
    private readonly float[] _lightSegR = new float[ArraySize];
    private readonly float[] _lightSegD = new float[ArraySize];

    // :82
    private readonly float[] _segFracs = new float[MaxSegmentsPerFork];

    // :38
    private readonly float[] _splashFrameTimer = new float[MaxSplashes];

    // Working (:93-132 and the fields the methods add). The vec2s s, e, unit, norm, apoint, dpoint, ltest and delta
    // (:109-116) are fields, as in the JS: the recursion shares (and clobbers) them.
    private double _closestSegDelta = double.NaN;
    private double _sX, _sY, _eX, _eY;
    private double _unitX, _unitY;
    private double _normX, _normY;
    private double _apointX, _apointY;
    private double _dpointX, _dpointY;
    private double _ltestX, _ltestY;
    private double _deltaX, _deltaY;
    private double _boltSX = double.NaN, _boltSY = double.NaN, _boltEX = double.NaN, _boltEY = double.NaN;
    private double _num = double.NaN;
    private double _l = double.NaN;
    private double _dis = double.NaN;
    private double _dfracdis = double.NaN;
    private double _dfrac = double.NaN;
    private double _nEx = double.NaN, _nEy = double.NaN, _nSx = double.NaN, _nSy = double.NaN;
    private double _nL = double.NaN, _nN = double.NaN;
    private int _istart, _iend;
    private double _angle = double.NaN;
    private int _scount;
    private double _dotcalc = double.NaN;
    private double _maxWidth = double.NaN;
    private double _currMaxWidth = double.NaN;
    private bool _bpass;
    private double _lastWidthScalar = double.NaN;
    private double _nxtWidthScalar = double.NaN;
    private double _lastUnitX = double.NaN, _lastUnitY = double.NaN;
    private double _unitXw = double.NaN, _unitYw = double.NaN, _unitLength = double.NaN;
    private double _dotprod = double.NaN, _dotangle = double.NaN;
    private int _tempCountStopCrash;
    private bool _sortPass;
    private double _numDepths = double.NaN, _depthBase = double.NaN, _depthDelta = double.NaN;
    private double _boltRealFrac = double.NaN;

    public WorldEnvironment(Director director, PlatformBuilder platforms, Effects fx)
    {
        _director = director;
        _platforms = platforms;
        _fx = fx;
        // environment.js:134
        Initialise();
    }

    /// <summary>The stream every <c>Math.random</c> here draws from: the global stream (A3).</summary>
    public IRandomSource Rng { get; set; } = null!;

    private Tuning _tuning = Tuning.Original;

    // The per-step chance of a bolt when LightningMeanSeconds is set; NaN (unused) when it is null.
    private double _lightningChance = double.NaN;

    /// <summary>
    /// The tuning profile; only <see cref="Tuning.LightningMeanSeconds"/> is read here. null (Original) keeps the
    /// original roll, <c>RndLightning &lt; StormIntensity * LightningProb</c>, on the same code path. A number makes the
    /// per-step chance 1 − exp(−step/mean), computed once here, so the idle gap (one bolt's end to the next start) is
    /// memoryless with that mean. Bolts last 0.375–0.75 s (LightningDuration · StormIntensity · (0.5..1)) and one bolt
    /// runs at a time, so with mean 6.4 s bolts start about every 7 s on average.
    /// </summary>
    public Tuning Tuning
    {
        get => _tuning;
        init
        {
            _tuning = value;
            _lightningChance = value.LightningMeanSeconds is { } mean
                ? 1.0 - Math.Exp(-StepTime.Fixed.Seconds / mean)
                : double.NaN;
        }
    }

    /// <summary>
    /// The step's time: the rain, the bolt and the per-step chances advance by it (<see cref="StepTime.Fixed"/> unless
    /// set).
    /// </summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    /// <summary>
    /// This step's chance that an idle storm starts a bolt. Fixed: exactly the original <c>StormIntensity ·
    /// LightningProb</c>, or the precomputed <see cref="Tuning"/> chance. Variable: <see cref="ChancePerSeconds"/> of
    /// the original per-1/60 chance, or <see cref="ExpChance"/> of the tuning's mean, for <see cref="Time"/>.
    /// </summary>
    public double LightningChance => _tuning.LightningMeanSeconds is { } mean
        ? (Time.IsFixed ? _lightningChance : ExpChance(Time.Seconds, mean))
        : (Time.IsFixed ? StormIntensity * LightningProb : ChancePerSeconds(StormIntensity * LightningProb, Time.Seconds));

    /// <summary>
    /// This step's chance of adding a splash: fixed exactly <see cref="SplashProbability"/>, variable
    /// <see cref="ChancePerSeconds"/> of it for <see cref="Time"/>.
    /// </summary>
    public double SplashChance =>
        Time.IsFixed ? SplashProbability : ChancePerSeconds(SplashProbability, Time.Seconds);

    /// <summary>
    /// A per-1/60-step chance <paramref name="perStep"/> scaled to a step of <paramref name="seconds"/>:
    /// 1 − (1 − p)^(seconds · 60), so the expected rate per second is the same at any frame rate.
    /// </summary>
    public static double ChancePerSeconds(double perStep, double seconds) =>
        1.0 - Math.Pow(1.0 - perStep, seconds * 60.0);

    /// <summary>The chance of a memoryless event with mean gap <paramref name="mean"/> in <paramref name="seconds"/>: 1 − exp(−seconds/mean).</summary>
    public static double ExpChance(double seconds, double mean) => 1.0 - Math.Exp(-seconds / mean);

    /// <summary><c>lightningActive</c> (<c>:13</c>).</summary>
    public bool LightningActive { get; private set; }

    /// <summary><c>boltType</c> (<c>:53</c>): 1.0 (close) once a bolt was made (Q16).</summary>
    public double BoltType { get; private set; } = double.NaN;

    public double RndLightning { get; private set; } = double.NaN;
    public double BoltTime { get; private set; } = double.NaN;
    public double BoltCount { get; private set; } = double.NaN;
    public double BoltFrac { get; private set; } = double.NaN;

    /// <summary>
    /// <c>bolt_opacity</c> (<c>:84</c>). Kept literally: not reset when a bolt starts, so a bolt's first step draws with
    /// the last opacity of the bolt before (NaN for the very first bolt; the sprite batch drops a NaN alpha).
    /// </summary>
    public double BoltOpacity { get; private set; } = double.NaN;

    public int NumActiveSplashes { get; private set; }
    public sbyte[] SplashActive { get; } = new sbyte[MaxSplashes];
    public sbyte[] SplashType { get; } = new sbyte[MaxSplashes];
    public float[] SplashX { get; } = new float[MaxSplashes];
    public float[] SplashY { get; } = new float[MaxSplashes];
    public sbyte[] SplashFrame { get; } = new sbyte[MaxSplashes];

    /// <summary><c>numSegmentsToDraw</c> (<c>:73</c>).</summary>
    public int NumSegmentsToDraw { get; private set; }

    /// <summary><c>pcount</c> (<c>:94</c>): the number of bolt points.</summary>
    public int Pcount { get; private set; }

    /// <summary><c>fcount</c> (<c>:93</c>): the number of forks.</summary>
    public int Fcount { get; private set; }

    /// <summary><c>initialise</c> (<c>environment.js:139-145</c>).</summary>
    public void Initialise()
    {
        for (var c = 0; c < MaxSplashes; c++)
        {
            SplashActive[c] = -1;
            SplashFrame[c] = 0;
            _splashFrameTimer[c] = 0.0f;
        }
    }

    /// <summary><c>update</c> (<c>environment.js:147-154</c>).</summary>
    public void Update()
    {
        if (IsRaining)
        {
            UpdateRain();
        }

        if (IsStorming)
        {
            UpdateStorm();
        }
    }

    /// <summary>
    /// <c>update_storm</c> (<c>environment.js:156-185</c>), with the JS's clamp-then-compare. Exactly one draw per idle
    /// step; the trigger compares it against the original chance or the tuning's time-based one (<see cref="Tuning"/>).
    /// </summary>
    private void UpdateStorm()
    {
        if (!LightningActive)
        {
            // :158
            RndLightning = Rng.NextDouble();
            // The original or the tuning's chance, scaled to the step's time when it is variable (LightningChance).
            var triggered = RndLightning < LightningChance;
            if (triggered)
            {
                // :160-165 trigger the lightning effect
                LightningActive = true;
                // :162
                BoltTime = LightningDuration * StormIntensity * (0.5 + (0.5 * Rng.NextDouble()));
                BoltCount = 0.0;
                CreateLightningBolts();
                _fx.TriggerOverExposureFlicker(
                    BackgroundFlickerPercOfBolt * BoltTime, BackgroundFlickerOscillations, BackgroundFlickerIntensity);
            }
        }
        else
        {
            // :169-172
            if (BoltCount > BoltTime)
            {
                BoltCount = BoltTime;
                LightningActive = false;
            }

            BoltFrac = BoltCount / BoltTime;

            // :175-181
            if (BoltFrac <= FracAtMax)
            {
                BoltOpacity = 1.0;
            }
            else
            {
                _boltRealFrac = (BoltFrac - FracAtMax) / (1.0 - FracAtMax);
                BoltOpacity = 0.7 * (1.0 - _boltRealFrac);
            }

            // :183 frameTimer.seconds: the step's time (fixed: the float step widened to double)
            BoltCount += Time.Seconds;
        }
    }

    /// <summary><c>createLightningBolts</c> (<c>environment.js:187-307</c>), close lightning only (Q16).</summary>
    private void CreateLightningBolts()
    {
        // :189-190
        Fcount = 0;
        Pcount = 0;

        // :194-196 Q16 kept: the type is drawn, then forced to close.
        BoltType = Rng.NextDouble();
        BoltType = 1.0;
        if (BoltType > 0.5)
        {
            // :198-202 close lightning (graphics.c_width = 800)
            BoltType = 1.0;
            _boltSX = _director.CameraWorldLeft + (Rng.NextDouble() * CoordinateHelper.Width);
            _boltSY = _director.CameraWorldTop + CloseVerticalStartDelta;
            _boltEX = _boltSX + (MaxHorizontalBoltDistance * Math.Cos(2.0 * Math.PI * Rng.NextDouble()));
            _boltEY = _director.CameraWorldBottom -
                      (CloseVerticalEndDeltaAroundFloor * Math.Cos(2.0 * Math.PI * Rng.NextDouble()));
        }

        // :204-214, the far branch, is unreachable after :196 and not ported (Q16).

        // :215-218
        _num = Math.Floor(Rng.NextDouble() * MaxSegmentsPerFork);
        if (_num < MinSegmentsPerFork)
        {
            _num = MinSegmentsPerFork;
        }

        // :219
        GenerateForkPointsRecursive(_boltSX, _boltSY, _boltEX, _boltEY, (int)_num, Pcount, 0);

        // :235-287 now create the lightning bolt from the points
        _scount = 0;
        for (var f = 0; f < Fcount; f++)
        {
            _istart = GetI(_forkStartIndices, f);
            _iend = _istart + GetI(_forkNumIndices, f) - 1;
            for (var p = _istart; p < _iend; p++)
            {
                _sX = Get(_forkPointsX, p);
                _sY = Get(_forkPointsY, p);
                _eX = Get(_forkPointsX, p + 1);
                _eY = Get(_forkPointsY, p + 1);
                // :245-246 the position is half way between the two points
                _apointX = 0.5 * (_sX + _eX);
                _apointY = 0.5 * (_sY + _eY);
                // :248-254 an upward-facing vector
                _deltaX = _eX - _sX;
                _deltaY = _eY - _sY;
                if (_deltaY < 0.0)
                {
                    _deltaX = -_deltaX;
                    _deltaY = -_deltaY;
                }

                // :259-264 the rotation from (0, 1)
                _dotcalc = _deltaY;
                _l = Length(_deltaX, _deltaY);
                _angle = Rad2Degs * Math.Acos(_dotcalc / _l);
                if (_eX < _sX)
                {
                    _angle = -_angle;
                }

                Set(_lightSegR, _scount, _angle);
                Set(_lightSegX, _scount, _apointX);
                Set(_lightSegY, _scount, _apointY);
                Set(_lightSegL, _scount, _l);
                if (BoltType == 1.0)
                {
                    // :279-280 close
                    Set(_lightSegW, _scount, LightningWidthClose * WidthScalar(GetI(_forkGeneration, f)));
                }

                _scount++;
            }
        }

        NumSegmentsToDraw = _scount;

        // :290-306 the draw depths
        _numDepths = NumSegmentsToDraw + Pcount;
        if (BoltType == 1.0)
        {
            _depthBase = MainWorld.DepthLightningCloseMin;
            _depthDelta = MainWorld.DepthLightningCloseMax - MainWorld.DepthLightningCloseMin;
        }

        _depthDelta /= _numDepths;
        for (var s = 0; s < NumSegmentsToDraw; s++)
        {
            Set(_lightSegD, s, _depthBase + (s * _depthDelta));
        }

        for (var p = 0; p < Pcount; p++)
        {
            Set(_forkPointsD, p, _depthBase + ((p + NumSegmentsToDraw) * _depthDelta));
        }
    }

    /// <summary>
    /// <c>sortFracs</c> (<c>environment.js:309-323</c>): called with num − 1 (<c>:357</c>), so it sorts
    /// indices 1 … num − 2. Deliberate fix Q29: the JS swaps on <c>&gt;=</c> (<c>:315</c>), so two equal adjacent
    /// fractions (Float32 storage rounds close draws together; the 0/1 → 0.5 replacement makes duplicates) swap
    /// forever and the bolt hangs. The port swaps on <c>&gt;</c>: swapping equal values leaves the array unchanged,
    /// so every case that ended before gives the same result; <see cref="CheckAndReTryFracs"/> then redraws the
    /// equal neighbour (gap 0 &lt; delta).
    /// </summary>
    private void SortFracs(int num)
    {
        do
        {
            _sortPass = true;
            for (var s = 1; s < num - 1; s++)
            {
                if (Get(_segFracs, s) > Get(_segFracs, s + 1))
                {
                    _sortPass = false;
                    var sortTemp = _segFracs[s + 1];
                    _segFracs[s + 1] = _segFracs[s];
                    _segFracs[s] = sortTemp;
                }
            }
        }
        while (!_sortPass);
    }

    /// <summary>
    /// <c>checkAndReTryFracs</c> (<c>environment.js:325-334</c>), literally: called with num − 1 (<c>:358</c>); each
    /// gap under <c>closestSegDelta</c> redraws its lower fraction (<c>:329</c>, one draw, no 0/1 check).
    /// </summary>
    private bool CheckAndReTryFracs(int num)
    {
        _sortPass = true;
        for (var s = 1; s < num; s++)
        {
            if (Math.Abs(Get(_segFracs, s + 1) - Get(_segFracs, s)) < _closestSegDelta)
            {
                Set(_segFracs, s, Rng.NextDouble());
                _sortPass = false;
            }
        }

        return _sortPass;
    }

    /// <summary>
    /// <c>generateForkPoints_Recursive</c> (<c>environment.js:336-526</c>), literally. JS facts kept on purpose: the
    /// segment count can drop to 0…4 (<c>:338-339</c>), and the write <c>segFracs[num − 1]</c> (<c>:347</c>) then
    /// misses the array and is ignored; <c>e.subtract(s, unit)</c> (<c>:379</c>) is <c>unit += e − s</c>
    /// (<c>useful.js:26-29</c>), so the previous call's unit vector is carried in; the widths index
    /// <c>lightning_width_scalars[forkGeneration[generation]]</c>; <c>last_width_scalar</c> stays 0 (<c>:401</c>);
    /// the fork length cap (<c>:508-515</c>) divides by the undefined <c>shortestSegment</c> and so changes nothing.
    /// </summary>
    private void GenerateForkPointsRecursive(
        double startx, double starty, double endx, double endy, int num, int startIndex, int generation)
    {
        // :338-340 a too-short average vertical length reduces the number of segments
        if (Math.Abs((endy - starty) / num) < ShortestSegmentY)
        {
            num = (int)Math.Floor(Math.Abs((endy - starty) / ShortestSegmentY));
        }

        // :344
        _closestSegDelta = 0.2 * (1.0 / num);

        // :346-353 random segment fractions (stored as Float32, tested as stored)
        Set(_segFracs, 0, 0.0);
        Set(_segFracs, num - 1, 1.0);
        for (var s = 1; s < num - 1; s++)
        {
            // :349
            Set(_segFracs, s, Rng.NextDouble());
            if (Get(_segFracs, s) == 0.0 || Get(_segFracs, s) == 1.0)
            {
                Set(_segFracs, s, 0.5);
            }
        }

        // :354-361
        var pass = false;
        while (!pass)
        {
            SortFracs(num - 1);
            pass = CheckAndReTryFracs(num - 1);
        }

        // :370-374
        SetI(_forkStartIndices, Fcount, Pcount);
        SetI(_forkNumIndices, Fcount, num);
        SetI(_forkGeneration, Fcount, generation);
        Fcount++;
        Pcount = startIndex + num;

        // :375-384
        _sX = startx;
        _sY = starty;
        _eX = endx;
        _eY = endy;
        // :379 this.e.subtract(this.s, this.unit) is out.x += this.x - v.x (useful.js:26-29)
        _unitX += _eX - _sX;
        _unitY += _eY - _sY;
        _l = Length(_unitX, _unitY);
        _maxWidth = 0.5 * PathDimensionRatio * _l;
        // useful.js:56-59 normalize
        var iLen = 1 / Length(_unitX, _unitY);
        _unitX *= iLen;
        _unitY *= iLen;
        _normX = -_unitY;
        _normY = _unitX;
        _dis = 0.0;

        // :386-400
        Set(_forkPointsX, startIndex, _sX);
        Set(_forkPointsY, startIndex, _sY);
        if (BoltType == 1.0)
        {
            Set(_forkPointsW, startIndex, LightningWidthClose * WidthScalar(GetI(_forkGeneration, generation)));
        }

        // :401-404
        _lastWidthScalar = 0.0;
        _lastUnitX = 0.0;
        _lastUnitY = -1.0;

        for (var p = 1; p < num - 1; p++)
        {
            // :407-413
            _dfrac = Get(_segFracs, p);
            _dfracdis = _dfrac * _l;

            _apointX = _unitX;
            _apointY = _unitY;
            _apointX *= _dfracdis;
            _apointY *= _dfracdis;
            _apointX += _sX;
            _apointY += _sY;

            // :415-421
            _currMaxWidth = 0.0;
            if (_dfrac <= 0.5)
            {
                _currMaxWidth = _maxWidth * (2.0 * _dfrac);
            }
            else
            {
                _currMaxWidth = _maxWidth * (2.0 * (_dfrac - 0.5));
            }

            // :422-456 the width jitter, retried while the turn is too sharp (apoint accumulates every retry)
            _bpass = false;
            _tempCountStopCrash = 0;
            while (!_bpass)
            {
                _tempCountStopCrash++;
                // :426
                _nxtWidthScalar = _lastWidthScalar + ((2.0 * (Rng.NextDouble() - 0.5)) * (0.5 * _currMaxWidth));
                if (Math.Abs(_nxtWidthScalar) < _currMaxWidth)
                {
                    _bpass = true;
                }

                _dpointX = _normX;
                _dpointY = _normY;
                _dpointX *= _nxtWidthScalar;
                _dpointY *= _nxtWidthScalar;
                _apointX += _dpointX;
                _apointY += _dpointY;
                Set(_forkPointsX, startIndex + p, _apointX);
                Set(_forkPointsY, startIndex + p, _apointY);

                // :437-441 the direction from the stored (Float32) points
                _unitXw = Get(_forkPointsX, startIndex + p) - Get(_forkPointsX, startIndex + p - 1);
                _unitYw = Get(_forkPointsY, startIndex + p) - Get(_forkPointsY, startIndex + p - 1);
                _unitLength = Math.Sqrt((_unitXw * _unitXw) + (_unitYw * _unitYw));
                _unitXw /= _unitLength;
                _unitYw /= _unitLength;

                // :448-455 (a NaN angle passes)
                _dotprod = (_unitXw * _lastUnitX) + (_unitYw * _lastUnitY);
                _dotangle = Math.Abs(Math.Acos(_dotprod));
                if (_tempCountStopCrash < 200 && _dotangle > MaxAngleForNextFork)
                {
                    _bpass = false;
                }
            }

            _lastUnitX = _unitXw;
            _lastUnitY = _unitYw;

            // :460-472
            if (BoltType == 1.0)
            {
                Set(_forkPointsW, startIndex + p, LightningWidthClose * WidthScalar(GetI(_forkGeneration, generation)));
            }

            _dis = _dfracdis;
        }

        // :476-490
        Set(_forkPointsX, startIndex + num - 1, _eX);
        Set(_forkPointsY, startIndex + num - 1, _eY);
        if (BoltType == 1.0)
        {
            Set(_forkPointsW, startIndex + num - 1, LightningWidthClose * WidthScalar(GetI(_forkGeneration, generation)));
        }

        // :493-525 run through the points and potentially fork
        for (var p = 1; p < num - 1; p++)
        {
            if (Fcount < MaxNumForks)
            {
                // :495
                if (Rng.NextDouble() < ChanceOfFork)
                {
                    // :496-499
                    _num = Math.Floor(Rng.NextDouble() * MaxSegmentsPerFork);
                    if (_num < MinSegmentsPerFork)
                    {
                        _num = MinSegmentsPerFork;
                    }

                    if (Fcount + _num <= MaxNumForks)
                    {
                        // :501-504 (max_width is whatever the last, possibly nested, call left in the field)
                        _nSx = Get(_forkPointsX, startIndex + p);
                        _nSy = Get(_forkPointsY, startIndex + p);
                        _nEx = _nSx + (((Rng.NextDouble() - 0.5) * 2.0) * _maxWidth);
                        _nEy = _nSy - (2.0 * Rng.NextDouble() * Math.Abs(endy - _nSy));

                        // :506-515 kept as a no-op: this.shortestSegment is undefined in the JS (only
                        // shortestSegmentY exists), so n_n is NaN, both comparisons are false and num is unchanged.
                        _ltestX = _nEx - _nSx;
                        _ltestY = _nEy - _nSy;
                        _nL = Length(_ltestX, _ltestY);
                        _nN = Math.Floor(_nL / double.NaN);
                        if (_nN < 1)
                        {
                            _nN = 1;
                        }

                        if (_num > _nN)
                        {
                            _num = _nN;
                        }

                        // :517-518
                        GenerateForkPointsRecursive(_nSx, _nSy, _nEx, _nEy, (int)_num, Pcount, generation + 1);
                    }
                }
            }
            else
            {
                // :523
                p = num;
            }
        }
    }

    /// <summary><c>update_rain</c> (<c>environment.js:528-630</c>).</summary>
    private void UpdateRain()
    {
        double step = Time.Seconds;

        // :530-544 update the current splashes, remove the finished ones
        if (NumActiveSplashes > 0)
        {
            for (var s = 0; s < MaxSplashes; s++)
            {
                if (SplashActive[s] == 1)
                {
                    _splashFrameTimer[s] = (float)(_splashFrameTimer[s] + step);
                    if (_splashFrameTimer[s] >= SplashFrametime)
                    {
                        SplashFrame[s]++;
                        _splashFrameTimer[s] = (float)(_splashFrameTimer[s] - SplashFrametime);
                        if (SplashFrame[s] >= NumFramesSplash)
                        {
                            SplashActive[s] = -1;
                            NumActiveSplashes--;
                        }
                    }
                }
            }
        }

        // :547 check whether to add more splashes
        if (NumActiveSplashes < Math.Floor(RainIntensity * MaxSplashes) && _platforms.NumActivePlatforms > 0)
        {
            // :548
            var rnd = Rng.NextDouble();
            if (rnd <= SplashChance)
            {
                // :551-559 find a spare slot
                var slot = 0;
                while (SplashActive[slot] == 1)
                {
                    slot++;
                    if (slot == MaxSplashes)
                    {
                        // :556 "Error making droplets!! shouldn't hit this"
                        return;
                    }
                }

                // :563-566 the active platform to add the splash to
                var r = 1.0;
                while (r == 1.0)
                {
                    r = Rng.NextDouble();
                }

                var plat = Math.Floor(r * _platforms.NumActivePlatforms) + 1;

                // :570-580 the slot of that active platform (undefined, here −1, if none)
                var platslot = -1;
                var count = 0;
                for (var c = 0; c < MainWorld.PlatformMaxNumber; c++)
                {
                    if (_platforms.PlatformActive[c] == 1)
                    {
                        count++;
                    }

                    if (count == plat)
                    {
                        platslot = c;
                        break;
                    }
                }

                // :584-592 the type (0 on top, 1 on the right)
                NumActiveSplashes++;
                r = 1.0;
                while (r == 1.0)
                {
                    // :587
                    r = Rng.NextDouble();
                }

                SplashActive[slot] = 1;
                SplashType[slot] = (sbyte)Math.Floor(r * 2.0);
                SplashFrame[slot] = 0;
                _splashFrameTimer[slot] = 0.0f;

                switch (SplashType[slot])
                {
                    case 0:
                    {
                        // :597-609 top splash. max is computed but the range uses platform_right (kept).
                        var min = Get(_platforms.PlatformLeft, platslot);
                        var max = Get(_platforms.PlatformRight, platslot);
                        if (min < _director.CameraWorldLeft)
                        {
                            min = _director.CameraWorldLeft;
                        }

                        if (max > _director.CameraWorldRight)
                        {
                            max = _director.CameraWorldRight;
                        }

                        // :608
                        SplashX[slot] = (float)(min + (Rng.NextDouble() * (Get(_platforms.PlatformRight, platslot) - min)));
                        SplashY[slot] = (float)(Get(_platforms.PlatformTop, platslot) + SplashHalfSide);
                        break;
                    }
                    case 1:
                    {
                        // :614-623 right splash
                        SplashX[slot] = (float)(Get(_platforms.PlatformRight, platslot) + SplashHalfSide);
                        var max = Get(_platforms.PlatformTop, platslot);
                        if (max > _director.CameraWorldTop)
                        {
                            max = _director.CameraWorldTop;
                        }

                        var min = _director.CameraWorldBottom;
                        if (max < MainWorld.FloorY + 256.0)
                        {
                            max = MainWorld.FloorY + 256.0;
                        }

                        // :623
                        SplashY[slot] = (float)(max - (Rng.NextDouble() * (max - min)));
                        break;
                    }
                }

                // :627
                if (DropletsGenerateWarp)
                {
                    _fx.TriggerRainDropShockWave(SplashX[slot], SplashY[slot], RainSwSizeMin, RainSwSizeMax, RainSwTime);
                }
            }
        }
    }

    /// <summary>
    /// <c>draw</c> (<c>environment.js:632-727</c>): the splashes, the 60 raindrops (180 draws; convert-to-world,
    /// <c>:686</c>) and, while lightning is active, the bolt's segments and points.
    /// </summary>
    public void Draw(StepDrawList list)
    {
        var depthRain = (float)MainWorld.DepthRain;
        if (IsRaining)
        {
            // :651-672 splashes
            var xfrac = 1.0 / (1.0 * NumFramesSplash);
            if (NumActiveSplashes > 0)
            {
                for (var s = 0; s < MaxSplashes; s++)
                {
                    if (SplashActive[s] == 1)
                    {
                        switch (SplashType[s])
                        {
                            case 0:
                                // :662 up
                                list.Draw(
                                    "rainsplash", SplashX[s], SplashY[s], (float)SplashDimension, (float)SplashDimension,
                                    180f, depthRain, 1f, 1f, 1f, 1f,
                                    (float)(SplashFrame[s] * xfrac), 0f, (float)((SplashFrame[s] + 1) * xfrac), 1f);
                                break;
                            case 1:
                                // :666 right
                                list.Draw(
                                    "rainsplash", SplashX[s], SplashY[s], (float)SplashDimension, (float)SplashDimension,
                                    -90f, depthRain, 1f, 1f, 1f, 1f,
                                    (float)(SplashFrame[s] * xfrac), 0f, (float)((SplashFrame[s] + 1) * xfrac), 1f);
                                break;
                        }
                    }
                }
            }

            // :675-688 drops, each lasting one step
            if (!DropsPersist)
            {
                var ldelta = DropMaxLength - DropMinLength;
                for (var c = 0; c < NumDrops; c++)
                {
                    // :682-684 (graphics.c_width / c_height)
                    var randx = Rng.NextDouble() * CoordinateHelper.Width;
                    var randy = Rng.NextDouble() * CoordinateHelper.Height;
                    var randl = DropMinLength + (Rng.NextDouble() * ldelta);

                    // :686 requestDraw(false, true, ...): convert_to_screen_space
                    list.DrawScreenToWorld(
                        "raindrop", (float)randx, (float)randy, (float)DropWidth, (float)randl, (float)DropAngle,
                        depthRain, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
                }
            }
        }

        // :695-723 lightning
        if (LightningActive)
        {
            // :699-701 the far case only logged "fail" (Q16); boltType is always 1.0 here.
            if (BoltType == 1.0)
            {
                var op = (float)BoltOpacity;
                for (var s = 0; s < NumSegmentsToDraw; s++)
                {
                    list.Draw(
                        "lightning_seg", _lightSegX[s], _lightSegY[s], _lightSegW[s], _lightSegL[s], _lightSegR[s],
                        _lightSegD[s], op, op, op, op, 0f, 0f, 1f, 1f);
                }

                for (var p = 0; p < Pcount; p++)
                {
                    list.Draw(
                        "lightning_point", _forkPointsX[p], _forkPointsY[p], _forkPointsW[p], _forkPointsW[p], 0f,
                        _forkPointsD[p], op, op, op, op, 0f, 0f, 1f, 1f);
                }
            }
        }
    }

    // useful.js:52-54
    private static double Length(double x, double y) => Math.Sqrt((x * x) + (y * y));

    // lightning_width_scalars[i]; an out-of-range index is undefined → NaN.
    private static double WidthScalar(int i) =>
        (uint)i < (uint)LightningWidthScalars.Length ? LightningWidthScalars[i] : double.NaN;

    // Typed-array semantics: reads outside the array are undefined (NaN in arithmetic), writes are ignored.
    private static double Get(float[] a, int i) => (uint)i < (uint)a.Length ? a[i] : double.NaN;

    private static void Set(float[] a, int i, double v)
    {
        if ((uint)i < (uint)a.Length)
        {
            a[i] = (float)v;
        }
    }

    // Int8Array: an out-of-range read is undefined; −1 stands in for it (only ever an index into the width
    // scalars, where it gives NaN as undefined does).
    private static int GetI(sbyte[] a, int i) => (uint)i < (uint)a.Length ? a[i] : -1;

    private static void SetI(sbyte[] a, int i, int v)
    {
        if ((uint)i < (uint)a.Length)
        {
            // Int8Array stores wrap modulo 256, as an unchecked cast does.
            a[i] = unchecked((sbyte)v);
        }
    }
}
