namespace RunnyScrub.Engine;

/// <summary>
/// The screen-effect state machine, a line-cited port of <c>js/engine/effects.js</c> plus the effect flags it writes
/// on <c>graphics</c> (<c>graphics.js:71-79</c>): colour-state transitions and the one-slot queue, the blur and
/// pixellate lerp, the post-process base colour, the lightning over-exposure flicker, the shockwave slots, combine,
/// CRT and the shockwave mode. Pure C#, no GPU: <see cref="Update"/> runs once per fixed step in the
/// <see cref="GameLoop.Effects"/> hook (after the scene's Update, as <c>graphics.update</c> follows
/// <c>game.update</c>) and publishes <see cref="State"/> for the render passes.
/// </summary>
/// <remarks>
/// Quality is fixed at "Max" (<c>effects.js:81</c>); <c>changeGfxQuality</c> (<c>:157-184</c>), ppMed/ppMin and the
/// Min-quality duration override (<c>:308-310</c>) are not ported. <c>allowCombineEffects</c>, <c>allowCRT</c> and
/// <c>allowShockWave</c> are all true (<c>core.js:23-28</c>), so they are not ported as flags. Nothing here draws a
/// random number: the only draws were in the old-movie block (<c>:535-572</c>), which is not ported. JS numbers stay
/// double; the shockwave slots keep the JS's Float32Array/Int8Array widths.
/// </remarks>
public sealed class Effects
{
    /// <summary><c>swav_max_number</c> (<c>effects.js:133</c>).</summary>
    public const int SwavMaxNumber = 100;

    // effects.js:50-52
    private readonly EffectsState _init = new();
    private readonly EffectsState _target = new();
    private readonly EffectsState _queued = new();

    // effects.js:54-59
    private bool _isEffectQueued;
    private double _queuedDuration;
    private double _timecount;
    private double _duration;

    // effects.js:61-70
    private double[] _initBasePPColour = [1.0, 1.0, 1.0, 1.0];
    private double _flickerTime;
    private double _flickerCount;
    private double _flickerIntensity;
    private double _flickerTotalAngle;

    // effects.js:133-147 (Int8Array / Float32Array)
    private int _swavNumActive;
    private readonly sbyte[] _swavActive = new sbyte[SwavMaxNumber];
    private readonly sbyte[] _swavIsScreenSpace = new sbyte[SwavMaxNumber];
    private readonly float[] _swavX = new float[SwavMaxNumber];
    private readonly float[] _swavY = new float[SwavMaxNumber];
    private readonly float[] _swavS = new float[SwavMaxNumber];
    private readonly float[] _swavI = new float[SwavMaxNumber];
    private readonly float[] _swavCount = new float[SwavMaxNumber];
    private readonly float[] _swavMin = new float[SwavMaxNumber];
    private readonly float[] _swavMax = new float[SwavMaxNumber];
    private readonly float[] _swavDuration = new float[SwavMaxNumber];
    private readonly float[] _swavIntensity = new float[SwavMaxNumber];

    // graphics.js:71 waslastframealternating: written once per step here (graphics.js:1860 does it per rendered frame).
    private bool _wasLastStepCombining;

    /// <summary>
    /// <c>setSfxDefaults</c> + <c>initEffects</c> (<c>effects.js:73-84, 237-262</c>) with the graphics flags as
    /// <c>graphics.js:71-77</c> starts them.
    /// </summary>
    public Effects()
    {
        // effects.js:79
        BasePPColour = [1.0, 1.0, 1.0, 1.0];

        // initEffects, effects.js:238-261
        _init.Set([0.0, 0.0, 0.0, 0.0], [1.0, 1.0, 1.0, 1.0], 100, 75, 0.6, false);
        _target.Set([0.0, 0.0, 0.0, 0.0], [1.0, 1.0, 1.0, 1.0], 100, 75, 0.6, false);
        ShaderEffectsBlend = 0.0;
        CmbActive = _init.Blur > 0.0;
        BlurAmount = _init.Blur;
        // The graphics defaults for the live divisions are the init state's (setCurrentEffectsState writes them the
        // same way, effects.js:272-273).
        PixellateDivX = _init.PixDivX;
        PixellateDivY = _init.PixDivY;

        // effects.js:149
        ResetShockWave();

        State = BuildState();
    }

    /// <summary>The snapshot after the last <see cref="Update"/> (or the defaults before the first).</summary>
    public RenderState State { get; private set; }

    /// <summary><c>gfx.basePPColour</c>; the flicker writes it unclamped.</summary>
    public double[] BasePPColour { get; private set; }

    /// <summary><c>gfx.shaderEffectsBlend</c>.</summary>
    public double ShaderEffectsBlend { get; private set; }

    /// <summary><c>gfx.cmbActive</c>.</summary>
    public bool CmbActive { get; private set; }

    /// <summary><c>gfx.bluramount</c>.</summary>
    public double BlurAmount { get; private set; }

    /// <summary><c>gfx.pixellate_Divions_X</c>.</summary>
    public double PixellateDivX { get; private set; }

    /// <summary><c>gfx.pixellate_Divions_Y</c>.</summary>
    public double PixellateDivY { get; private set; }

    /// <summary><c>graphics.crtActive</c> (<c>graphics.js:75</c>).</summary>
    public bool CrtActive { get; private set; }

    /// <summary><c>graphics.swavActive</c> (<c>graphics.js:76</c>).</summary>
    public bool SwavActive { get; private set; }

    /// <summary><c>graphics.swavType</c> (<c>graphics.js:77</c>, "ALL").</summary>
    public ShockwaveMode Mode { get; private set; } = ShockwaveMode.All;

    /// <summary><c>renderGUIOverEffects</c> (<c>effects.js:48</c>).</summary>
    public bool RenderGuiOverEffects { get; private set; } = true;

    /// <summary><c>isEffectTransistioning</c> (<c>effects.js:56</c>).</summary>
    public bool IsEffectTransitioning { get; private set; }

    /// <summary><c>isOverExposureFlickering</c> (<c>effects.js:61</c>).</summary>
    public bool IsOverExposureFlickering { get; private set; }

    /// <summary><c>swav_num_active</c>.</summary>
    public int NumActiveShockWaves => _swavNumActive;

    /// <summary>
    /// How much the GRAYSCALE effect replaces the colour with its luma (<see cref="Tuning.GrayscaleAmount"/>): 1 =
    /// full, today's look; set once at start-up. Copied into <see cref="RenderState.GrayscaleAmount"/> each step. The
    /// toggle and its fade-in are unchanged.
    /// </summary>
    public double GrayscaleAmount { get; set; } = 1.0;

    /// <summary>The step's time <see cref="Update"/> advances by (<see cref="StepTime.Fixed"/> unless set).</summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    /// <summary>
    /// <c>setBlur</c> (<c>effects.js:187-201</c>): clamps to [0, 1] and sets the current state with that blur, which
    /// also ends any transition. Q4 fixed: the JS passed <c>effectState_Init.movie</c> (undefined, <c>:196</c>); the
    /// port passes the init state's <c>oldmovie</c>.
    /// </summary>
    public void SetBlur(double blur)
    {
        if (blur < 0.0) { blur = 0.0; }
        if (blur > 1.0) { blur = 1.0; }
        SetCurrentEffectsState(_init.Effects, _init.MixColour, _init.PixDivX, _init.PixDivY, blur, _init.OldMovie);
    }

    /// <summary>
    /// <c>setBasePostProcessColour</c> (<c>effects.js:204-218</c>): each component clamped to [0, 1].
    /// <c>setBaseGUIColour</c> (<c>:221-235</c>) is not ported: no game code calls it.
    /// </summary>
    public void SetBasePostProcessColour(double r, double g, double b, double a)
    {
        BasePPColour = [Clamp01(r), Clamp01(g), Clamp01(b), Clamp01(a)];
    }

    /// <summary><c>setCurrentEffectsState</c> (<c>effects.js:264-284</c>): no blend, no transition.</summary>
    public void SetCurrentEffectsState(
        double[] effects, double[] mixColour, double pixDivX, double pixDivY, double blur, bool oldMovie)
    {
        _init.Set(effects, mixColour, pixDivX, pixDivY, blur, oldMovie);
        ShaderEffectsBlend = 0.0;
        PixellateDivX = _init.PixDivX;
        PixellateDivY = _init.PixDivY;
        CmbActive = _init.Blur > 0.0;
        BlurAmount = _init.Blur;
        IsEffectTransitioning = false;
    }

    /// <summary>
    /// <c>setAndTriggerEffectsTarget</c> (<c>effects.js:286-322</c>). With <paramref name="interrupt"/> or no running
    /// transition it starts a transition to the target; otherwise the target is queued (one slot, a new call
    /// overwrites it). Kept literally: the queued transition reuses the running one's duration (<c>:319</c>), not
    /// <paramref name="duration"/>. The Min-quality override (<c>:308-310</c>) is not ported (quality fixed Max).
    /// </summary>
    public void SetAndTriggerEffectsTarget(
        bool interrupt, double duration, double[] effects, double[] mixColour, double pixDivX, double pixDivY,
        double blur, bool oldMovie)
    {
        if (interrupt || !IsEffectTransitioning)
        {
            _target.Set(effects, mixColour, pixDivX, pixDivY, blur, oldMovie);
            ShaderEffectsBlend = 0.0;
            CmbActive = _init.Blur > 0.0 || _target.Blur > 0.0;
            BlurAmount = _init.Blur;
            _timecount = 0.0;
            _duration = duration;
            IsEffectTransitioning = true;
        }
        else
        {
            _queued.Set(effects, mixColour, pixDivX, pixDivY, blur, oldMovie);
            _queuedDuration = _duration;
            _isEffectQueued = true;
        }
    }

    // setExplicitEffectsMix (effects.js:324-337) is not ported: nothing calls it, and it carries Q6 (it overwrites the
    // blended bluramount with the init state's at :336).

    /// <summary>
    /// <c>triggerOverExposureFlicker</c> (<c>effects.js:339-349</c>): the base colour to restore is captured only when
    /// no flicker is running.
    /// </summary>
    public void TriggerOverExposureFlicker(double time, double oscillations, double intensity)
    {
        if (!IsOverExposureFlickering)
        {
            _initBasePPColour = [BasePPColour[0], BasePPColour[1], BasePPColour[2], BasePPColour[3]];
        }

        _flickerTime = time;
        _flickerIntensity = intensity;
        _flickerCount = 0.0;
        IsOverExposureFlickering = true;
        _flickerTotalAngle = 2.0 * Math.PI * oscillations;
    }

    /// <summary><c>setRenderGuiOverEffects</c> (<c>effects.js:351-353</c>).</summary>
    public void SetRenderGuiOverEffects(bool toggle) => RenderGuiOverEffects = toggle;

    /// <summary>
    /// <c>resetShockWave</c> (<c>effects.js:355-369</c>): frees every slot. Kept literally: like the JS it leaves the
    /// live count (<c>swav_num_active</c>) alone, so waves live at a reset still count toward the 100-slot limit.
    /// </summary>
    public void ResetShockWave()
    {
        for (var s = 0; s < SwavMaxNumber; s++)
        {
            _swavActive[s] = -1;
            _swavIsScreenSpace[s] = -1;
            _swavX[s] = 0.0f;
            _swavY[s] = 0.0f;
            _swavS[s] = 0.0f;
            _swavI[s] = 0.0f;
            _swavCount[s] = 0.0f;
            _swavMin[s] = 0.0f;
            _swavMax[s] = 0.0f;
            _swavIntensity[s] = 0.0f;
            _swavDuration[s] = 0.0f;
        }
    }

    /// <summary><c>setShockWaveActive</c> (<c>effects.js:371-379</c>): turning on also resets every slot.</summary>
    public void SetShockWaveActive(bool active)
    {
        if (active)
        {
            SwavActive = true;
            ResetShockWave();
        }
        else
        {
            SwavActive = false;
        }
    }

    /// <summary><c>setShockWaveTargetGameOnly</c> (<c>effects.js:381-388</c>).</summary>
    public void SetShockWaveTargetGameOnly(bool targetGameOnly) =>
        Mode = targetGameOnly ? ShockwaveMode.GameOnly : ShockwaveMode.All;

    /// <summary><c>setCrtActive</c> (<c>effects.js:390-397</c>).</summary>
    public void SetCrtActive(bool active) => CrtActive = active;

    /// <summary>
    /// <c>triggerShockWave</c> (<c>effects.js:399-429</c>): ignored while shockwaves are off; refused (no exception)
    /// when all <see cref="SwavMaxNumber"/> slots are live; otherwise the first free slot.
    /// </summary>
    public void TriggerShockWave(
        bool isScreenSpace, double x, double y, double min, double max, double duration, double intensity)
    {
        if (!SwavActive)
        {
            return;
        }

        if (_swavNumActive == SwavMaxNumber)
        {
            // effects.js:405 logged "Max Number of ShockWaves reached" and returned.
            return;
        }

        var indexToUse = -1;
        for (var s = 0; s < SwavMaxNumber; s++)
        {
            if (_swavActive[s] == -1)
            {
                indexToUse = s;
                break;
            }
        }

        // Not reachable while the live count is at least the number of live slots (ResetShockWave only ever leaves it
        // higher); the JS would have written to index -1, which a typed array ignores. The port ignores it the same way.
        if (indexToUse < 0)
        {
            return;
        }

        _swavActive[indexToUse] = 1;
        _swavIsScreenSpace[indexToUse] = (sbyte)(isScreenSpace ? 1 : -1);
        _swavX[indexToUse] = (float)x;
        _swavY[indexToUse] = (float)y;
        _swavMin[indexToUse] = (float)min;
        _swavMax[indexToUse] = (float)max;
        _swavIntensity[indexToUse] = (float)intensity;
        _swavDuration[indexToUse] = (float)duration;
        _swavCount[indexToUse] = 0.0f;
        _swavNumActive++;
    }

    /// <summary><c>triggerSimpleScreenSpaceShockWave</c> (<c>effects.js:431-433</c>).</summary>
    public void TriggerSimpleScreenSpaceShockWave(double x, double y, double size, double duration) =>
        TriggerShockWave(true, x, y, 100.0, size, duration, 1.0);

    /// <summary><c>triggerRainDropShockWave</c> (<c>effects.js:435-437</c>).</summary>
    public void TriggerRainDropShockWave(double x, double y, double min, double max, double duration) =>
        TriggerShockWave(false, x, y, min, max, duration, 1.0);

    /// <summary>
    /// <c>effects.update</c> (<c>effects.js:469-533</c>) for one step of <see cref="Time"/> (<c>frameTimer.seconds</c>;
    /// fixed: <see cref="FixedStepClock.StepSeconds"/> widened to double), then the <see cref="State"/> snapshot.
    /// </summary>
    public void Update()
    {
        double step = Time.Seconds;

        // effects.js:470-472
        if (SwavActive)
        {
            UpdateShockWave(step);
        }

        // effects.js:474-494
        if (IsOverExposureFlickering)
        {
            if (_flickerCount > _flickerTime)
            {
                _flickerCount = _flickerTime;
                IsOverExposureFlickering = false;
                BasePPColour = [_initBasePPColour[0], _initBasePPColour[1], _initBasePPColour[2], _initBasePPColour[3]];
            }

            if (IsOverExposureFlickering)
            {
                var frac = _flickerCount / _flickerTime;
                var angle = _flickerTotalAngle * frac;
                var opacity = (1.0 - frac) * (_flickerIntensity * (0.5 * (Math.Sin(angle) + 1.0)));

                // effects.js:485-490: written straight to basePPColour, bypassing setBasePostProcessColour's 0-1 clamp.
                // Kept unclamped (decided): the flicker drives the base colour up to ~14.
                BasePPColour =
                [
                    _initBasePPColour[0] * opacity,
                    _initBasePPColour[1] * opacity,
                    _initBasePPColour[2] * opacity,
                    _initBasePPColour[3] * opacity,
                ];

                _flickerCount += step;
            }
        }

        // effects.js:496-533
        if (IsEffectTransitioning)
        {
            _timecount += step;
            if (_timecount >= _duration)
            {
                _timecount = 0.0;
                IsEffectTransitioning = false;
                ShaderEffectsBlend = 0.0;
                // Kept literally (effects.js:498-507): the live bluramount and pixellate divisions are not rewritten to
                // the target here; they keep the last step's lerp.
                _init.CopyFrom(_target);
                if (_isEffectQueued)
                {
                    _isEffectQueued = false;
                    SetAndTriggerEffectsTarget(
                        true, _queuedDuration, _queued.Effects, _queued.MixColour, _queued.PixDivX, _queued.PixDivY,
                        _queued.Blur, _queued.OldMovie);
                }
            }
            else
            {
                var percentage = _timecount / _duration;
                BlurAmount = _init.Blur + (percentage * (_target.Blur - _init.Blur));
                PixellateDivX = _init.PixDivX + (percentage * (_target.PixDivX - _init.PixDivX));
                PixellateDivY = _init.PixDivY + (percentage * (_target.PixDivY - _init.PixDivY));
                CmbActive = BlurAmount > 0.0;
                ShaderEffectsBlend = percentage;
            }
        }

        // effects.js:535-572, the old-movie block, is not ported: oldmovie is never set (quality fixed Max, no preset
        // turns it on), and it carries Q5 (rollacc = rollaccMIN = ..., :568). It was the only random draw here.

        State = BuildState();
        // graphics.js:1860
        _wasLastStepCombining = CmbActive;
    }

    // update_shockWave, effects.js:439-467.
    private void UpdateShockWave(double step)
    {
        if (_swavNumActive == 0)
        {
            return;
        }

        var seen = 0;
        for (var s = 0; s < SwavMaxNumber; s++)
        {
            if (_swavActive[s] != 1)
            {
                continue;
            }

            seen++;
            // Float32Array slot: the double sum is stored back as a float.
            _swavCount[s] = (float)(_swavCount[s] + step);

            if (_swavCount[s] > _swavDuration[s])
            {
                _swavActive[s] = -1;
                _swavNumActive--;
                seen--;
            }
            else
            {
                double frac = _swavCount[s] / (double)_swavDuration[s];
                _swavS[s] = (float)(_swavMin[s] + (frac * (_swavMax[s] - (double)_swavMin[s])));
                frac = 1.0 - frac;
                _swavI[s] = (float)(frac * _swavIntensity[s]);
            }

            if (seen == _swavNumActive)
            {
                break;
            }
        }
    }

    private RenderState BuildState()
    {
        var waves = new List<LiveWave>();
        for (var s = 0; s < SwavMaxNumber; s++)
        {
            if (_swavActive[s] == 1)
            {
                waves.Add(new LiveWave(s, _swavX[s], _swavY[s], _swavS[s], _swavI[s], _swavIsScreenSpace[s] == 1));
            }
        }

        return new RenderState
        {
            BaseColour = (double[])BasePPColour.Clone(),
            Current = _init.Clone(),
            Target = _target.Clone(),
            Blend = ShaderEffectsBlend,
            Transitioning = IsEffectTransitioning,
            TransitionPct = IsEffectTransitioning ? _timecount / _duration : null,
            PixellateDivX = PixellateDivX,
            PixellateDivY = PixellateDivY,
            BlurAmount = BlurAmount,
            CombineOn = CmbActive,
            CombineBlur = CmbActive ? CombineBlurValue() : 0.0,
            CrtOn = CrtActive,
            ShockwaveOn = SwavActive,
            Mode = Mode,
            Waves = waves,
            RenderGuiOverEffects = RenderGuiOverEffects,
            Flickering = IsOverExposureFlickering,
            GrayscaleAmount = GrayscaleAmount,
        };
    }

    // graphics.js:1641-1649
    private double CombineBlurValue()
    {
        var blur = BlurAmount;
        if (blur < 0.0) { blur = 0.0; }
        if (blur >= 1.0) { blur = 0.99999; }
        if (!_wasLastStepCombining) { blur = 0.0; }
        return blur;
    }

    private static double Clamp01(double v)
    {
        if (v < 0.0) { v = 0.0; }
        if (v > 1.0) { v = 1.0; }
        return v;
    }
}
