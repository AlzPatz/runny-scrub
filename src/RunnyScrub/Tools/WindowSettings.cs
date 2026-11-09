using System.Collections;

namespace RunnyScrub.Tools;

/// <summary>
/// Window behaviour from the environment. A check run (any of RUNNY_SHOT_DIR, RUNNY_SHOT_TICKS, RUNNY_SHOT_EXIT,
/// RUNNY_INPUT_SCRIPT or RUNNY_AUTOCLICK_TICKS set to a non-empty value) is <see cref="CheckMode"/>: the window keeps
/// its 800×600 start size (no default-size growth) and the fullscreen keys are off.
/// </summary>
public sealed class WindowSettings
{
    public static readonly WindowSettings Normal = new();

    public bool CheckMode { get; init; }

    public static WindowSettings FromEnvironment() => Parse(Environment.GetEnvironmentVariables());

    public static WindowSettings Parse(IDictionary env)
    {
        var keys = new[]
        {
            CaptureSettings.DirKey,
            CaptureSettings.TicksKey,
            CaptureSettings.ExitKey,
            InputScriptSettings.Key,
            AutoclickSettings.TicksKey,
        };

        return keys.Any(k => !string.IsNullOrEmpty(env[k] as string)) ? new WindowSettings { CheckMode = true } : Normal;
    }
}
