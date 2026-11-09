using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RunnyScrub.Scenes;

namespace RunnyScrub.Score;

/// <summary>
/// The platform builder's state at game_init (survey §3 point 3, A3): what a replay needs, with the run seed and the
/// input log, to rebuild the run's platforms. Taken in the game_init step after the run seed is drawn and the builder
/// is switched to its own stream, before the menu scroll of <c>gamelogic.js:203</c> and before
/// <c>setUpForIntro</c>, so nothing has been drawn from the run stream yet.
/// </summary>
/// <remarks>
/// All 25 slots are kept, inactive ones too: <c>setUpForIntro</c>'s filler (Q17) reads a reused slot's stale top for
/// its y and height. The camera world bounds <c>setUpForIntro</c> reads are the previous step's, and derive from the
/// focus kept here as focus ± (400, 300) / zoom, zoom = 0.7f (the focus does not move between that step's bounds update and this
/// capture). Serialised with <see cref="ScoreJson.Options"/> in <see cref="JsonPropertyOrderAttribute"/> order; it
/// fills <see cref="ScoreSubmission.PlatformSnapshot"/>.
/// </remarks>
public sealed class PlatformSnapshot
{
    [JsonPropertyOrder(0)]
    public List<PlatformSlotSnapshot> Slots { get; set; } = [];

    /// <summary><c>platform_furthest_right</c>.</summary>
    [JsonPropertyOrder(1)]
    public double FurthestRight { get; set; }

    /// <summary><c>platform_furthest_top</c>.</summary>
    [JsonPropertyOrder(2)]
    public double FurthestTop { get; set; }

    /// <summary><c>level_currentplatformtrend</c>.</summary>
    [JsonPropertyOrder(3)]
    public string? Trend { get; set; }

    /// <summary><c>level_lastplatformtype</c>.</summary>
    [JsonPropertyOrder(4)]
    public string? LastType { get; set; }

    /// <summary><c>level_lastplatformdifficulty</c>.</summary>
    [JsonPropertyOrder(5)]
    public double LastDifficulty { get; set; }

    /// <summary><c>director.cameraFocus.x</c>.</summary>
    [JsonPropertyOrder(6)]
    public double CameraFocusX { get; set; }

    /// <summary><c>director.cameraFocus.y</c>.</summary>
    [JsonPropertyOrder(7)]
    public double CameraFocusY { get; set; }

    /// <summary>Copies the builder's 25 slots, its level state and the director's camera focus.</summary>
    public static PlatformSnapshot Capture(PlatformBuilder platforms, Director director)
    {
        var snapshot = new PlatformSnapshot
        {
            FurthestRight = platforms.PlatformFurthestRight,
            FurthestTop = platforms.PlatformFurthestTop,
            Trend = platforms.LevelCurrentplatformtrend,
            LastType = platforms.LevelLastplatformtype,
            LastDifficulty = platforms.LevelLastplatformdifficulty,
            CameraFocusX = director.CameraFocusX,
            CameraFocusY = director.CameraFocusY,
        };
        for (var i = 0; i < MainWorld.PlatformMaxNumber; i++)
        {
            snapshot.Slots.Add(new PlatformSlotSnapshot
            {
                Active = platforms.PlatformActive[i],
                Left = platforms.PlatformLeft[i],
                Right = platforms.PlatformRight[i],
                Top = platforms.PlatformTop[i],
                Visualtype = platforms.PlatformVisualtype[i],
                Jumptype = platforms.PlatformJumptype[i],
            });
        }

        return snapshot;
    }

    /// <summary>The snapshot as JSON (<see cref="ScoreJson.Options"/>), for <see cref="ScoreSubmission.PlatformSnapshot"/>.</summary>
    public JsonNode ToJson() => JsonSerializer.SerializeToNode(this, ScoreJson.Options)!;
}

/// <summary>One platform slot at game_init, in the builder's storage widths (Int8Array / Float32Array).</summary>
public sealed class PlatformSlotSnapshot
{
    /// <summary><c>platform_active</c>: 1 active, −1 free.</summary>
    [JsonPropertyOrder(0)]
    public sbyte Active { get; set; }

    [JsonPropertyOrder(1)]
    public float Left { get; set; }

    [JsonPropertyOrder(2)]
    public float Right { get; set; }

    [JsonPropertyOrder(3)]
    public float Top { get; set; }

    [JsonPropertyOrder(4)]
    public sbyte Visualtype { get; set; }

    [JsonPropertyOrder(5)]
    public sbyte Jumptype { get; set; }
}
