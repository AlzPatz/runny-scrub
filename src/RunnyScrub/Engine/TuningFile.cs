using System.Globalization;
using System.Text.Json;

namespace RunnyScrub.Engine;

/// <summary>
/// <c>runny-tuning.json</c>: one flat object with camelCase names, every field optional, overlaid field by field on a
/// baseline (<see cref="Tuning.Default"/> at start-up):
/// <code>
/// { "grayscaleAmount": 0.0, "lightningMeanSeconds": 6.4, "longJumpGravFactor": 0.3,
///   "rampSeconds": 480, "difficultyStart": 0.3, "difficultyMax": 0.8, "speedStart": 475, "speedMax": 600,
///   "upJumpCapFraction": 0.9, "rampExponent": 0.5 }
/// </code>
/// <c>"lightningMeanSeconds": null</c> selects the original per-step roll; <c>"rampSeconds": 0</c> turns the ramp off.
/// The app reads it from <see cref="AppContext.BaseDirectory"/> (next to the executable); nothing ever writes it.
/// Rejections are one line on <c>err</c> each: malformed json (the baseline is returned), an unknown field (ignored), a
/// value of the wrong type or outside its range (that field keeps the baseline), and a max below its start
/// (<c>difficultyMax &lt; difficultyStart</c> or <c>speedMax &lt; speedStart</c> after the overlay: both fields of the
/// pair keep the baseline).
/// </summary>
public static class TuningFile
{
    /// <summary>The file name, looked up next to the executable.</summary>
    public const string FileName = "runny-tuning.json";

    public const string GrayscaleAmountName = "grayscaleAmount";
    public const string LightningMeanSecondsName = "lightningMeanSeconds";
    public const string LongJumpGravFactorName = "longJumpGravFactor";
    public const string RampSecondsName = "rampSeconds";
    public const string DifficultyStartName = "difficultyStart";
    public const string DifficultyMaxName = "difficultyMax";
    public const string SpeedStartName = "speedStart";
    public const string SpeedMaxName = "speedMax";
    public const string UpJumpCapFractionName = "upJumpCapFraction";
    public const string RampExponentName = "rampExponent";

    /// <summary>
    /// <paramref name="baseline"/> overlaid by the fields of <paramref name="json"/>. Pure: reads nothing else and
    /// writes only rejection lines to <paramref name="err"/>.
    /// </summary>
    public static Tuning Load(string json, Tuning baseline, TextWriter err)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException e)
        {
            err.WriteLine($"{FileName}: not valid json, using the defaults ({OneLine(e.Message)})");
            return baseline;
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                err.WriteLine($"{FileName}: the root must be a json object, using the defaults");
                return baseline;
            }

            var result = baseline;
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                switch (p.Name)
                {
                    case GrayscaleAmountName:
                        if (TryRange(p, Tuning.GrayscaleAmountMin, Tuning.GrayscaleAmountMax, err, out var gray))
                        {
                            result = result with { GrayscaleAmount = gray };
                        }

                        break;
                    case LightningMeanSecondsName:
                        if (p.Value.ValueKind == JsonValueKind.Null)
                        {
                            result = result with { LightningMeanSeconds = null };
                        }
                        else if (TryRange(
                                     p, Tuning.LightningMeanSecondsMin, Tuning.LightningMeanSecondsMax, err, out var mean))
                        {
                            result = result with { LightningMeanSeconds = mean };
                        }

                        break;
                    case LongJumpGravFactorName:
                        if (TryRange(p, Tuning.LongJumpGravFactorMin, Tuning.LongJumpGravFactorMax, err, out var grav))
                        {
                            result = result with { LongJumpGravFactor = grav };
                        }

                        break;
                    case RampSecondsName:
                        if (TryRampSeconds(p, err, out var ramp))
                        {
                            result = result with { RampSeconds = ramp };
                        }

                        break;
                    case DifficultyStartName:
                        if (TryRange(p, Tuning.DifficultyRangeMin, Tuning.DifficultyRangeMax, err, out var dStart))
                        {
                            result = result with { DifficultyStart = dStart };
                        }

                        break;
                    case DifficultyMaxName:
                        if (TryRange(p, Tuning.DifficultyRangeMin, Tuning.DifficultyRangeMax, err, out var dMax))
                        {
                            result = result with { DifficultyMax = dMax };
                        }

                        break;
                    case SpeedStartName:
                        if (TryRange(p, Tuning.SpeedRangeMin, Tuning.SpeedRangeMax, err, out var vStart))
                        {
                            result = result with { SpeedStart = vStart };
                        }

                        break;
                    case SpeedMaxName:
                        if (TryRange(p, Tuning.SpeedRangeMin, Tuning.SpeedRangeMax, err, out var vMax))
                        {
                            result = result with { SpeedMax = vMax };
                        }

                        break;
                    case UpJumpCapFractionName:
                        if (TryRange(p, Tuning.UpJumpCapFractionMin, Tuning.UpJumpCapFractionMax, err, out var cap))
                        {
                            result = result with { UpJumpCapFraction = cap };
                        }

                        break;
                    case RampExponentName:
                        if (TryRange(p, Tuning.RampExponentMin, Tuning.RampExponentMax, err, out var exponent))
                        {
                            result = result with { RampExponent = exponent };
                        }

                        break;
                    default:
                        err.WriteLine($"{FileName}: unknown field \"{OneLine(p.Name)}\" ignored");
                        break;
                }
            }

            // A max below its start: one line naming both, and the pair keeps the baseline's values.
            if (result.DifficultyMax < result.DifficultyStart)
            {
                err.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{FileName}: \"{DifficultyMaxName}\" = {result.DifficultyMax} is below \"{DifficultyStartName}\" = {result.DifficultyStart}, keeping the defaults for both"));
                result = result with { DifficultyStart = baseline.DifficultyStart, DifficultyMax = baseline.DifficultyMax };
            }

            if (result.SpeedMax < result.SpeedStart)
            {
                err.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{FileName}: \"{SpeedMaxName}\" = {result.SpeedMax} is below \"{SpeedStartName}\" = {result.SpeedStart}, keeping the defaults for both"));
                result = result with { SpeedStart = baseline.SpeedStart, SpeedMax = baseline.SpeedMax };
            }

            return result;
        }
    }

    // rampSeconds: a json number equal to 0 (no ramp) or inside [RampSecondsMin, RampSecondsMax]; otherwise one line.
    private static bool TryRampSeconds(JsonProperty p, TextWriter err, out double value)
    {
        value = double.NaN;
        if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDouble(out var v) && double.IsFinite(v) &&
            (v == 0.0 || (v >= Tuning.RampSecondsMin && v <= Tuning.RampSecondsMax)))
        {
            value = v;
            return true;
        }

        err.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{FileName}: \"{p.Name}\" = {OneLine(p.Value.GetRawText())} is not a number in 0, or {Tuning.RampSecondsMin}..{Tuning.RampSecondsMax}, keeping the default"));
        return false;
    }

    // A json number inside [min, max]; otherwise one line naming the field, its raw value and the range.
    private static bool TryRange(JsonProperty p, double min, double max, TextWriter err, out double value)
    {
        value = double.NaN;
        if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDouble(out var v) && double.IsFinite(v) &&
            v >= min && v <= max)
        {
            value = v;
            return true;
        }

        err.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{FileName}: \"{p.Name}\" = {OneLine(p.Value.GetRawText())} is not a number in {min}..{max}, keeping the default"));
        return false;
    }

    // Each rejection is exactly one line: a raw value or parser message spanning lines is folded onto one.
    private static string OneLine(string s) => s.Replace("\r", " ").Replace("\n", " ");
}
