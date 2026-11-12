using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>additionalscenary.js</c> (<c>additionalScenaryObject</c>): the searchlights over the sky and the near buildings.
/// Only the update is live: it spawns, moves and kills the spotlights and draws from the global stream
/// (<c>:101, 118, 129/132, 138</c>). Q15 kept: <see cref="Draw"/> returns at once, as the JS does (<c>:180</c>).
/// </summary>
/// <remarks>
/// <c>sl_active/sl_type</c> are Int8Arrays (sbyte) and <c>sl_x/angle/speed/count</c> Float32Arrays (float), as
/// <c>:22-27</c>; values read from them are widened to double before arithmetic and rounded to float on store.
/// </remarks>
public sealed class AdditionalScenary(ScenaryBuilder scenary, Director director)
{
    // additionalscenary.js:6-19
    public const double SpotlightHeightBg = 1024.0;
    public const double SpotlightWidthBg = 0.25 * SpotlightHeightBg;
    public const double SpotlightFarscale = 0.7;
    public const double SpotlightHeightSky = SpotlightFarscale * SpotlightHeightBg;
    public const double SpotlightWidthSky = SpotlightFarscale * SpotlightWidthBg;
    public const double SpotlightSpeedScalar = 3.0;
    public const double SpotlightBasePeriod = 4.0;
    public const int MaxNumSpotLights = 6;
    public const double MaxAngleFromVertical = 55.0;
    public const double SpotlightProbability = 1.0;

    /// <summary>The stream every <c>Math.random</c> here draws from: the global stream (A3).</summary>
    public IRandomSource Rng { get; set; } = null!;

    /// <summary>The step's time the spotlights advance by (<see cref="StepTime.Fixed"/> unless set).</summary>
    public StepTime Time { get; init; } = StepTime.Fixed;

    /// <summary><c>numSpotLightActive</c> (<c>:17</c>).</summary>
    public int NumSpotLightActive { get; private set; }

    // :22-37 (initialised: active -1, the rest 0)
    public sbyte[] SlActive { get; } = [-1, -1, -1, -1, -1, -1];
    /// <summary>Type 0 sky, type 1 background (<c>:23</c>).</summary>
    public sbyte[] SlType { get; } = new sbyte[MaxNumSpotLights];
    public float[] SlX { get; } = new float[MaxNumSpotLights];
    public float[] SlAngle { get; } = new float[MaxNumSpotLights];
    public float[] SlSpeed { get; } = new float[MaxNumSpotLights];
    public float[] SlCount { get; } = new float[MaxNumSpotLights];

    // Working (:40-52); undefined numbers are NaN.
    private int _activeCount;
    private double _bgFarStartX = double.NaN;
    private double _bgNearStartX = double.NaN;
    private int _indexToUse;
    private double _sWidth = double.NaN;
    private double _frac = double.NaN;

    /// <summary><c>update</c> (<c>additionalscenary.js:55-91</c>).</summary>
    public void Update()
    {
        // :58-60 compares numbers with the string 'NaN', which is always false: no early return, so the main screen's
        // first update runs with the scenery's NaN start x and the director's undefined bounds.

        // :62-63
        _bgFarStartX = scenary.BgFarStartX;
        _bgNearStartX = scenary.BgNearStartX;

        CheckForAnySpotLightsToKill();
        CheckForAnySpotLightsToAdd();

        // :69-89 update the spotlights we have
        double step = Time.Seconds;
        _activeCount = 0;
        for (var s = 0; s < MaxNumSpotLights; s++)
        {
            if (SlActive[s] == 1)
            {
                _activeCount++;

                // :75-78 their motion
                SlCount[s] = (float)(SlCount[s] + (step * SlSpeed[s]));
                if (SlCount[s] > SpotlightBasePeriod)
                {
                    SlCount[s] = (float)(SlCount[s] - SpotlightBasePeriod);
                }

                // :80-83
                _frac = SlCount[s] / SpotlightBasePeriod;
                _frac *= 2.0 * Math.PI;
                SlAngle[s] = (float)(MaxAngleFromVertical * Math.Sin(_frac));

                // :85-87
                if (_activeCount == NumSpotLightActive)
                {
                    break;
                }
            }
        }
    }

    /// <summary><c>checkForAnySpotLightsToAdd</c> (<c>additionalscenary.js:93-143</c>).</summary>
    private void CheckForAnySpotLightsToAdd()
    {
        // :96-98 compares numbers with the string 'undefined', which is always false: no early return.

        if (NumSpotLightActive < MaxNumSpotLights)
        {
            // :101
            if (Rng.NextDouble() < SpotlightProbability)
            {
                // :103-109 find a free slot
                _indexToUse = -1;
                for (var s = 0; s < MaxNumSpotLights; s++)
                {
                    if (SlActive[s] == -1)
                    {
                        _indexToUse = s;
                        break;
                    }
                }

                // :110-112 not reachable while fewer than 6 are active; the JS's writes to index -1 are ignored by
                // its typed arrays, and so are they here (the draws are still made).
                var ok = _indexToUse >= 0;

                NumSpotLightActive += 1;

                if (ok)
                {
                    SlActive[_indexToUse] = 1;
                }

                // :118
                var type = Rng.NextDouble() > 0.5 ? 0 : 1;
                if (ok)
                {
                    SlType[_indexToUse] = (sbyte)type;
                }

                // :125
                _sWidth = director.CameraWorldRight - director.CameraWorldLeft;

                if (ok)
                {
                    switch (SlType[_indexToUse])
                    {
                        case 0:
                            // :129
                            SlX[_indexToUse] = (float)(_bgFarStartX + ((1.0 + Rng.NextDouble()) * _sWidth));
                            break;
                        case 1:
                            // :132
                            SlX[_indexToUse] = (float)(_bgNearStartX + ((1.0 + Rng.NextDouble()) * _sWidth));
                            break;
                    }

                    SlAngle[_indexToUse] = 0.0f;
                }

                // :138
                var speed = 1.0 + (Rng.NextDouble() * SpotlightSpeedScalar);
                if (ok)
                {
                    SlSpeed[_indexToUse] = (float)speed;
                    SlCount[_indexToUse] = 0.0f;
                }
            }
        }
    }

    /// <summary>
    /// <c>checkForAnySpotLightsToKill</c> (<c>additionalscenary.js:145-176</c>): a spotlight left behind its layer's
    /// start x by its height goes (NaN compares false, so it stays), with the JS's early exit on the active count.
    /// </summary>
    private void CheckForAnySpotLightsToKill()
    {
        _activeCount = 0;
        for (var s = 0; s < MaxNumSpotLights; s++)
        {
            if (SlActive[s] == 1)
            {
                switch (SlType[s])
                {
                    case 0:
                        // :152 sky
                        if (SlX[s] < _bgFarStartX - SpotlightHeightSky)
                        {
                            SlActive[s] = -1;
                            NumSpotLightActive -= 1;
                        }
                        else
                        {
                            _activeCount++;
                        }

                        break;
                    case 1:
                        // :162 background
                        if (SlX[s] < _bgNearStartX - SpotlightHeightBg)
                        {
                            SlActive[s] = -1;
                            NumSpotLightActive -= 1;
                        }
                        else
                        {
                            _activeCount++;
                        }

                        break;
                }

                // :171-173
                if (_activeCount == NumSpotLightActive)
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    /// <c>draw</c> (<c>additionalscenary.js:178-223</c>). Q15 kept: it returns at once (<c>:180</c>,
    /// "TO DO FIX"), so no searchlight is ever drawn; the dead code after it (<c>:182-221</c>) is not ported.
    /// </summary>
    public void Draw(StepDrawList list)
    {
    }
}
