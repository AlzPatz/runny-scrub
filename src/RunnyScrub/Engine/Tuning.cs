using RunnyScrub.Scenes;

namespace RunnyScrub.Engine;

/// <summary>
/// The operator's tuning profile: the look and gameplay values that used to be consts only. Two instances ship:
/// <see cref="Original"/> (today's behaviour, bit for bit; tests, captures, check runs and replays use it) and
/// <see cref="Default"/> (the operator's game). <c>runny-tuning.json</c> overlays Default field by field
/// (<see cref="TuningFile"/>); see <c>docs/tuning.md</c>.
/// </summary>
/// <remarks>
/// Determinism: the look knob <see cref="GrayscaleAmount"/> touches no stream. <see cref="LightningMeanSeconds"/>
/// changes nothing in a run's own platform stream; it only changes how many global-stream draws happen before
/// game_init (each bolt draws many), and so which run seed <c>GameLogic</c> draws at game_init. Replays carry their
/// seed, so they are unaffected. Gameplay knobs (<see cref="LongJumpGravFactor"/> and the difficulty/speed ramp:
/// <see cref="RampSeconds"/>, <see cref="DifficultyStart"/>, <see cref="DifficultyMax"/>, <see cref="SpeedStart"/>,
/// <see cref="SpeedMax"/>, <see cref="UpJumpCapFraction"/>, <see cref="RampExponent"/>) change what a seed and input
/// log produce, so a submission records them when they differ from Original (<see cref="IsGameplayOriginal"/>).
/// </remarks>
public sealed record Tuning
{
    /// <summary>The json range of <see cref="GrayscaleAmount"/>.</summary>
    public const double GrayscaleAmountMin = 0.0;
    public const double GrayscaleAmountMax = 1.0;

    /// <summary>The json range of <see cref="LightningMeanSeconds"/> (json null is also allowed).</summary>
    public const double LightningMeanSecondsMin = 0.5;
    public const double LightningMeanSecondsMax = 600.0;

    /// <summary>The json range of <see cref="LongJumpGravFactor"/>.</summary>
    public const double LongJumpGravFactorMin = 0.15;
    public const double LongJumpGravFactorMax = 1.0;

    /// <summary>The json range of a non-zero <see cref="RampSeconds"/> (0, no ramp, is also allowed).</summary>
    public const double RampSecondsMin = 30.0;
    public const double RampSecondsMax = 3600.0;

    /// <summary>
    /// The json range of <see cref="DifficultyStart"/> and <see cref="DifficultyMax"/>. The max is 0.8, not 1: at 1.0
    /// the builder's gap stretch (0.1·10^d = 1.0) places flat gaps past the runner's real reach (the reachability
    /// sweep at 700 px/s found 2648 of 3 × 5000 unreachable); 0.8 (stretch 0.63) is the Default's own and passed at
    /// 600 px/s. Provisional at 700 px/s until the corner sweep reports.
    /// </summary>
    public const double DifficultyRangeMin = 0.0;
    public const double DifficultyRangeMax = 0.8;

    /// <summary>The json range of <see cref="SpeedStart"/> and <see cref="SpeedMax"/> (px/s).</summary>
    public const double SpeedRangeMin = 300.0;
    public const double SpeedRangeMax = 700.0;

    /// <summary>The json range of <see cref="UpJumpCapFraction"/>.</summary>
    public const double UpJumpCapFractionMin = 0.5;
    public const double UpJumpCapFractionMax = 1.0;

    /// <summary>The json range of <see cref="RampExponent"/>.</summary>
    public const double RampExponentMin = 0.25;
    public const double RampExponentMax = 2.0;

    /// <summary>
    /// Today's values. GrayscaleAmount 1.0 is today's full replacement in <c>pp.glsl</c>; LightningMeanSeconds null is
    /// today's per-step roll (<c>StormIntensity * LightningProb</c>, the same code path); the gravity factor is the
    /// existing const, not a retyped literal. No ramp (<see cref="RampSeconds"/> 0: difficulty 0.3 and speed
    /// <see cref="MainWorld.CharacterSpeedBase"/> for the whole run, Q9 kept) and K2 at the jump height itself
    /// (<see cref="UpJumpCapFraction"/> 1.0). <see cref="RampExponent"/> is unused while RampSeconds is 0.
    /// </summary>
    public static Tuning Original { get; } = new()
    {
        GrayscaleAmount = 1.0,
        LightningMeanSeconds = null,
        LongJumpGravFactor = MainWorld.CharacterLongJumpGravFactor,
        RampSeconds = 0.0,
        DifficultyStart = 0.3,
        DifficultyMax = 0.3,
        SpeedStart = MainWorld.CharacterSpeedBase,
        SpeedMax = MainWorld.CharacterSpeedBase,
        UpJumpCapFraction = 1.0,
        RampExponent = 0.5,
    };

    /// <summary>
    /// The operator's game: in colour, lightning about every 7 s (start to start), gravity as Original, and a
    /// front-loaded ramp over 480 s (square root of run time) from difficulty 0.3 / 475 px/s to 0.8 / 600 px/s, with K2
    /// lowering a too-high up-step to 90 % of the jump height.
    /// </summary>
    public static Tuning Default { get; } = Original with
    {
        GrayscaleAmount = 0.0,
        LightningMeanSeconds = 6.4,
        RampSeconds = 480.0,
        DifficultyMax = 0.8,
        SpeedMax = 600.0,
        UpJumpCapFraction = 0.9,
    };

    /// <summary>
    /// How much the GRAYSCALE effect replaces the colour with its luma when the effect is on: 1 = full (today), 0 = none.
    /// Look only.
    /// </summary>
    public double GrayscaleAmount { get; init; }

    /// <summary>
    /// null: the original per-step lightning roll. A number: the mean idle gap in seconds between one bolt's end and
    /// the next bolt's start (a memoryless per-step chance of 1 − exp(−step/mean)).
    /// </summary>
    public double? LightningMeanSeconds { get; init; }

    /// <summary>
    /// The gravity scale while a jump is held on the way up; read by both the runner (<c>Character</c>) and the
    /// platform builder's jump-peak estimate. Gameplay.
    /// </summary>
    public double LongJumpGravFactor { get; init; }

    /// <summary>
    /// Run time in seconds (game steps × the fixed step, the intro excluded) at which difficulty and speed reach their
    /// max. 0: no ramp; the game logic then writes nothing and the run keeps the start values. Gameplay.
    /// </summary>
    public double RampSeconds { get; init; }

    /// <summary>Difficulty (0..1, <c>difficulty_currentScalar</c>) at ramp time 0. Gameplay.</summary>
    public double DifficultyStart { get; init; }

    /// <summary>Difficulty at and after <see cref="RampSeconds"/> (not below <see cref="DifficultyStart"/>). Gameplay.</summary>
    public double DifficultyMax { get; init; }

    /// <summary>Run speed target in px/s at ramp time 0 (<see cref="MainWorld.CharacterSpeedBase"/> in Original). Gameplay.</summary>
    public double SpeedStart { get; init; }

    /// <summary>Run speed target in px/s at and after <see cref="RampSeconds"/> (not below <see cref="SpeedStart"/>). Gameplay.</summary>
    public double SpeedMax { get; init; }

    /// <summary>
    /// K2 (<c>platformbuilder.js:733-739</c>): an up-step pushed past the long jump's peak whose rise exceeds 90 % of
    /// the jump height at that distance is lowered to this fraction of that height. 1.0 is the JS (the height itself);
    /// 0.9 matches the JS's own comment and its closer-than-the-peak branch. Gameplay.
    /// </summary>
    public double UpJumpCapFraction { get; init; }

    /// <summary>
    /// The ramp's shape: u = clamp(t / <see cref="RampSeconds"/>, 0, 1)^exponent (0.5: the square root, front-loaded;
    /// 1: linear). Unused while RampSeconds is 0. Gameplay.
    /// </summary>
    public double RampExponent { get; init; }

    /// <summary>
    /// True when every gameplay field equals <see cref="Original"/>'s: <see cref="LongJumpGravFactor"/> and the seven
    /// ramp knobs (<see cref="RampSeconds"/>, <see cref="DifficultyStart"/>, <see cref="DifficultyMax"/>,
    /// <see cref="SpeedStart"/>, <see cref="SpeedMax"/>, <see cref="UpJumpCapFraction"/>, <see cref="RampExponent"/>).
    /// The look fields are not compared.
    /// </summary>
    public bool IsGameplayOriginal =>
        LongJumpGravFactor == Original.LongJumpGravFactor &&
        RampSeconds == Original.RampSeconds &&
        DifficultyStart == Original.DifficultyStart &&
        DifficultyMax == Original.DifficultyMax &&
        SpeedStart == Original.SpeedStart &&
        SpeedMax == Original.SpeedMax &&
        UpJumpCapFraction == Original.UpJumpCapFraction &&
        RampExponent == Original.RampExponent;
}
