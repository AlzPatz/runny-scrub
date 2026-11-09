using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace RunnyScrub.Score;

/// <summary>
/// One finished run, in the shape the future online API takes (schema 1). Serialised with
/// <see cref="ScoreJson.Options"/> (camelCase): <c>schema, gameVersion, installToken, name, score, distance, seconds,
/// platforms, runSeed, startedAtUtc, steps, platformSnapshot, inputLog: { encoding, data }</c>.
/// </summary>
/// <remarks>
/// Types the ticket left open (planner's choice, may be overridden): gameVersion a string, runSeed a uint (the
/// reference runSeed 4058110442 exceeds int), startedAtUtc ISO-8601, and platformSnapshot an opaque JSON value whose
/// shape the run ticket fixes. runSeed + platformSnapshot + inputLog are what a replay needs (A3).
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

    /// <summary>Fixed steps from the first game step to death.</summary>
    [JsonPropertyOrder(10)]
    public int Steps { get; set; }

    /// <summary>The platform builder's state at game_init; opaque here.</summary>
    [JsonPropertyOrder(11)]
    public JsonNode? PlatformSnapshot { get; set; }

    [JsonPropertyOrder(12)]
    public InputLog InputLog { get; set; } = new();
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
