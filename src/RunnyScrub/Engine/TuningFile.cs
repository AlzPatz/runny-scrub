using System.Globalization;
using System.Text.Json;

namespace RunnyScrub.Engine;

/// <summary>
/// <c>runny-tuning.json</c>: one flat object with camelCase names, every field optional, overlaid field by field on a
/// baseline (<see cref="Tuning.Default"/> at start-up):
/// <code>{ "grayscaleAmount": 0.0, "lightningMeanSeconds": 6.4, "longJumpGravFactor": 0.3 }</code>
/// <c>"lightningMeanSeconds": null</c> selects the original per-step roll. The app reads it from
/// <see cref="AppContext.BaseDirectory"/> (next to the executable); nothing ever writes it. Rejections are one line on
/// <c>err</c> each: malformed json (the baseline is returned), an unknown field (ignored), a value of the wrong type or
/// outside its range (that field keeps the baseline).
/// </summary>
public static class TuningFile
{
    /// <summary>The file name, looked up next to the executable.</summary>
    public const string FileName = "runny-tuning.json";

    public const string GrayscaleAmountName = "grayscaleAmount";
    public const string LightningMeanSecondsName = "lightningMeanSeconds";
    public const string LongJumpGravFactorName = "longJumpGravFactor";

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
                    default:
                        err.WriteLine($"{FileName}: unknown field \"{OneLine(p.Name)}\" ignored");
                        break;
                }
            }

            return result;
        }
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
