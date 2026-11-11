using System.Text.Json;
using System.Text.Json.Nodes;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>The schema-1 submission JSON: exact camelCase names in order, and a full round trip.</summary>
public class ScoreSubmissionJsonTests
{
    private static ScoreSubmission Sample() => new()
    {
        GameVersion = "1.0.0",
        InstallToken = "0123456789abcdef0123456789abcdef",
        Name = "REF",
        Score = 2093,
        Distance = 16237.861975911452,
        Seconds = 34.36666666666667,
        Platforms = 20,
        RunSeed = 4058110442,
        StartedAtUtc = new DateTimeOffset(2026, 11, 9, 12, 34, 56, 789, TimeSpan.Zero),
        Steps = 2062,
        PlatformSnapshot = JsonNode.Parse("{\"slots\":[[0,1.5,2.25,-3]],\"trend\":\"flat\"}"),
        InputLog = new InputLog { Data = "30,12,100" },
    };

    [Fact]
    public void PropertyNames_MatchTheListExactly_InOrder()
    {
        var json = JsonSerializer.Serialize(Sample(), ScoreJson.Options);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string[] expected =
        [
            "schema", "gameVersion", "installToken", "name", "score", "distance", "seconds", "platforms", "runSeed",
            "startedAtUtc", "steps", "platformSnapshot", "inputLog",
        ];
        Assert.Equal(expected, root.EnumerateObject().Select(p => p.Name).ToArray());

        var log = root.GetProperty("inputLog");
        Assert.Equal(new[] { "encoding", "data" }, log.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(1, root.GetProperty("schema").GetInt32());
        Assert.Equal("rle-left-held", log.GetProperty("encoding").GetString());
        Assert.Equal(4058110442u, root.GetProperty("runSeed").GetUInt32());
    }

    [Fact]
    public void Submission_RoundTrips()
    {
        var a = Sample();
        var json = JsonSerializer.Serialize(a, ScoreJson.Options);
        var b = JsonSerializer.Deserialize<ScoreSubmission>(json, ScoreJson.Options);

        Assert.NotNull(b);
        Assert.Equal(a.Schema, b.Schema);
        Assert.Equal(a.GameVersion, b.GameVersion);
        Assert.Equal(a.InstallToken, b.InstallToken);
        Assert.Equal(a.Name, b.Name);
        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.Distance, b.Distance);
        Assert.Equal(a.Seconds, b.Seconds);
        Assert.Equal(a.Platforms, b.Platforms);
        Assert.Equal(a.RunSeed, b.RunSeed);
        Assert.Equal(a.StartedAtUtc, b.StartedAtUtc);
        Assert.Equal(a.Steps, b.Steps);
        Assert.True(JsonNode.DeepEquals(a.PlatformSnapshot, b.PlatformSnapshot));
        Assert.Equal(a.InputLog.Encoding, b.InputLog.Encoding);
        Assert.Equal(a.InputLog.Data, b.InputLog.Data);

        // Serialising the copy gives the same text again.
        Assert.Equal(json, JsonSerializer.Serialize(b, ScoreJson.Options));
    }

    [Fact]
    public void OriginalGameplay_HasNoGameplayTuningKey()
    {
        var s = Sample();
        Assert.Null(s.GameplayTuning);
        var json = JsonSerializer.Serialize(s, ScoreJson.Options);
        Assert.DoesNotContain("gameplayTuning", json);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(13, doc.RootElement.EnumerateObject().Count());
        Assert.Equal("inputLog", doc.RootElement.EnumerateObject().Last().Name);
    }

    [Fact]
    public void TunedGameplay_AddsGameplayTuningLast_AndRoundTrips_SchemaStaysOne()
    {
        var a = Sample();
        a.GameplayTuning = new GameplayTuning { LongJumpGravFactor = 0.5 };
        var json = JsonSerializer.Serialize(a, ScoreJson.Options);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string[] expected =
        [
            "schema", "gameVersion", "installToken", "name", "score", "distance", "seconds", "platforms", "runSeed",
            "startedAtUtc", "steps", "platformSnapshot", "inputLog", "gameplayTuning",
        ];
        Assert.Equal(expected, root.EnumerateObject().Select(p => p.Name).ToArray());
        var tuning = root.GetProperty("gameplayTuning");
        Assert.Equal(new[] { "longJumpGravFactor" }, tuning.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(0.5, tuning.GetProperty("longJumpGravFactor").GetDouble());
        Assert.Equal(1, root.GetProperty("schema").GetInt32());
        Assert.Equal(1, ScoreSubmission.CurrentSchema);

        var b = JsonSerializer.Deserialize<ScoreSubmission>(json, ScoreJson.Options);
        Assert.NotNull(b);
        Assert.NotNull(b.GameplayTuning);
        Assert.Equal(0.5, b.GameplayTuning.LongJumpGravFactor);
        Assert.Equal(json, JsonSerializer.Serialize(b, ScoreJson.Options));
    }

    [Fact]
    public void NewSubmission_DefaultsToSchemaOneAndTheRleEncoding()
    {
        var s = new ScoreSubmission();
        Assert.Equal(1, s.Schema);
        Assert.Equal("rle-left-held", s.InputLog.Encoding);
    }
}
