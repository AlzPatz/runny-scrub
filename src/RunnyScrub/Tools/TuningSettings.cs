using System.Collections;

namespace RunnyScrub.Tools;

/// <summary>
/// The tuning override from the environment: RUNNY_TUNING=original makes a normal run use
/// <see cref="Engine.Tuning.Original"/> (for side-by-side comparison) and skips <c>runny-tuning.json</c>. Only the value
/// <c>original</c> (surrounding whitespace ignored) counts; unset, empty or anything else is ignored silently.
/// </summary>
public sealed class TuningSettings
{
    public const string Key = "RUNNY_TUNING";

    public static readonly TuningSettings None = new();

    public bool ForceOriginal { get; init; }

    public static TuningSettings FromEnvironment() => Parse(Environment.GetEnvironmentVariables());

    public static TuningSettings Parse(IDictionary env) =>
        (env[Key] as string)?.Trim() == "original" ? new TuningSettings { ForceOriginal = true } : None;
}
