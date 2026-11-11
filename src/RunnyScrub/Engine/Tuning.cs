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
/// seed, so they are unaffected. Gameplay knobs (<see cref="LongJumpGravFactor"/>) change what a seed and input log
/// produce, so a submission records them when they differ from Original (<see cref="IsGameplayOriginal"/>).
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

    /// <summary>
    /// Today's values. GrayscaleAmount 1.0 is today's full replacement in <c>pp.glsl</c>; LightningMeanSeconds null is
    /// today's per-step roll (<c>StormIntensity * LightningProb</c>, the same code path); the gravity factor is the
    /// existing const, not a retyped literal.
    /// </summary>
    public static Tuning Original { get; } = new()
    {
        GrayscaleAmount = 1.0,
        LightningMeanSeconds = null,
        LongJumpGravFactor = MainWorld.CharacterLongJumpGravFactor,
    };

    /// <summary>The operator's game: in colour, lightning about every 7 s (start to start), gravity as Original.</summary>
    public static Tuning Default { get; } = Original with { GrayscaleAmount = 0.0, LightningMeanSeconds = 6.4 };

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
    /// True when every gameplay field equals <see cref="Original"/>'s. Gameplay fields only: today
    /// <see cref="LongJumpGravFactor"/>; later ramp knobs are added here.
    /// </summary>
    public bool IsGameplayOriginal => LongJumpGravFactor == Original.LongJumpGravFactor;
}
