using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace RunnyScrub.Score;

/// <summary>
/// One finished run, in the shape the future online API takes (schema 1). Serialised with
/// <see cref="ScoreJson.Options"/> (camelCase): <c>schema, gameVersion, installToken, name, score, distance, seconds,
/// platforms, runSeed, startedAtUtc, steps, platformSnapshot, inputLog: { encoding, data }</c>, then the optional
/// <c>gameplayTuning</c> and <c>timeStep</c>.
/// </summary>
/// <remarks>
/// Types the ticket left open (planner's choice, may be overridden): gameVersion a string, runSeed a uint (the
/// reference runSeed 4058110442 exceeds int), startedAtUtc ISO-8601, and platformSnapshot an opaque JSON value whose
/// shape the run ticket fixes. runSeed + platformSnapshot + inputLog are what a replay needs (A3), plus
/// gameplayTuning when present.
/// The optional <c>gameplayTuning</c> key (last) is written only when a run's gameplay tuning differs from
/// <see cref="Engine.Tuning.Original"/>, so an Original run's submission is byte-identical to before. The schema stays 1:
/// the key is optional and absent for every Original run, so a reader of schema 1 that ignores unknown keys reads every
/// submission it read before (docs/tuning.md).
/// </remarks>
public sealed class ScoreSubmission
{
    /// <summary>The current schema number.</summary>
    public const int CurrentSchema = 1;

    [JsonPropertyOrder(0)]
    public int Schema { get; set; } = CurrentSchema;

    [JsonPropertyOrder(1)]
    public string GameVersion { get; set; } = "";

    [JsonPropertyOrder(2)]
    public string InstallToken { get; set; } = "";

    [JsonPropertyOrder(3)]
    public string Name { get; set; } = "";

    [JsonPropertyOrder(4)]
    public int Score { get; set; }

    /// <summary>World px from the run's start x to the death point.</summary>
    [JsonPropertyOrder(5)]
    public double Distance { get; set; }

    /// <summary>Seconds from the first game step to death.</summary>
    [JsonPropertyOrder(6)]
    public double Seconds { get; set; }

    /// <summary>Distinct platforms landed on.</summary>
    [JsonPropertyOrder(7)]
    public int Platforms { get; set; }

    [JsonPropertyOrder(8)]
    public uint RunSeed { get; set; }

    [JsonPropertyOrder(9)]
    public DateTimeOffset StartedAtUtc { get; set; }

    /// <summary>Steps from the first game step to death (frames, for a <see cref="TimeStep"/> "variable" run).</summary>
    [JsonPropertyOrder(10)]
    public int Steps { get; set; }

    /// <summary>The platform builder's state at game_init; opaque here.</summary>
    [JsonPropertyOrder(11)]
    public JsonNode? PlatformSnapshot { get; set; }

    [JsonPropertyOrder(12)]
    public InputLog InputLog { get; set; } = new();

    /// <summary>
    /// The run's gameplay tuning when it differs from <see cref="Engine.Tuning.Original"/>; null (and left out of the
    /// json) otherwise. A replay needs it to reproduce the run (<see cref="ReplayDriver"/>).
    /// </summary>
    [JsonPropertyOrder(13)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GameplayTuning? GameplayTuning { get; set; }

    /// <summary>
    /// "variable" for a run played at the variable step (normal play: one step per displayed frame, so
    /// <see cref="Steps"/> counts frames and <see cref="Seconds"/> is their summed time); null (and left out of the
    /// json) for a fixed-step run, so every fixed-step submission is byte-identical. Variable runs are checked with
    /// <see cref="SubmissionCheck"/> and not replayed (<see cref="ReplayDriver.Replay"/> returns null).
    /// </summary>
    [JsonPropertyOrder(14)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TimeStep { get; set; }
}

/// <summary>
/// The gameplay fields of a <see cref="Engine.Tuning"/> a submission carries: the long-jump gravity and the seven ramp
/// knobs. A ramp knob that is null (absent from the json, as in every submission made before the ramp) is
/// <see cref="Engine.Tuning.Original"/>'s value, so such a run replays exactly as it did then.
/// </summary>
public sealed class GameplayTuning
{
    [JsonPropertyOrder(0)]
    public double LongJumpGravFactor { get; set; }

    [JsonPropertyOrder(1)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? RampSeconds { get; set; }

    [JsonPropertyOrder(2)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? DifficultyStart { get; set; }

    [JsonPropertyOrder(3)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? DifficultyMax { get; set; }

    [JsonPropertyOrder(4)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? SpeedStart { get; set; }

    [JsonPropertyOrder(5)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? SpeedMax { get; set; }

    [JsonPropertyOrder(6)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? UpJumpCapFraction { get; set; }

    [JsonPropertyOrder(7)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? RampExponent { get; set; }

    /// <summary>All eight gameplay fields of <paramref name="t"/>.</summary>
    public static GameplayTuning From(Engine.Tuning t) => new()
    {
        LongJumpGravFactor = t.LongJumpGravFactor,
        RampSeconds = t.RampSeconds,
        DifficultyStart = t.DifficultyStart,
        DifficultyMax = t.DifficultyMax,
        SpeedStart = t.SpeedStart,
        SpeedMax = t.SpeedMax,
        UpJumpCapFraction = t.UpJumpCapFraction,
        RampExponent = t.RampExponent,
    };

    /// <summary>
    /// <see cref="Engine.Tuning.Original"/> with these gameplay fields; a null ramp knob keeps Original's value. The
    /// look fields stay Original's (a replay draws nothing).
    /// </summary>
    public Engine.Tuning ToTuning()
    {
        var o = Engine.Tuning.Original;
        return o with
        {
            LongJumpGravFactor = LongJumpGravFactor,
            RampSeconds = RampSeconds ?? o.RampSeconds,
            DifficultyStart = DifficultyStart ?? o.DifficultyStart,
            DifficultyMax = DifficultyMax ?? o.DifficultyMax,
            SpeedStart = SpeedStart ?? o.SpeedStart,
            SpeedMax = SpeedMax ?? o.SpeedMax,
            UpJumpCapFraction = UpJumpCapFraction ?? o.UpJumpCapFraction,
            RampExponent = RampExponent ?? o.RampExponent,
        };
    }
}

/// <summary>The per-step left-held log, encoded by <see cref="InputLogCodec"/>.</summary>
public sealed class InputLog
{
    [JsonPropertyOrder(0)]
    public string Encoding { get; set; } = InputLogCodec.Encoding;

    [JsonPropertyOrder(1)]
    public string Data { get; set; } = "";
}

/// <summary>A row of a high-score list: the display subset of a <see cref="ScoreSubmission"/> (assumption).</summary>
public sealed record ScoreEntry(
    string Name,
    int Score,
    double Distance,
    double Seconds,
    int Platforms,
    string InstallToken,
    DateTimeOffset StartedAtUtc)
{
    public static ScoreEntry From(ScoreSubmission s) =>
        new(s.Name, s.Score, s.Distance, s.Seconds, s.Platforms, s.InstallToken, s.StartedAtUtc);
}

/// <summary>The one set of JSON options every score file and request uses.</summary>
public static class ScoreJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
}
