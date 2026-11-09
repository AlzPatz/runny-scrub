using System.Collections;
using System.Globalization;
using System.Numerics;

namespace RunnyScrub.Tools;

/// <summary>What a scripted input event does: left press, left release, or a mouse move.</summary>
public enum InputScriptKind
{
    Press,
    Release,
    Move,
}

/// <summary>
/// One scripted input event on fixed step <paramref name="Tick"/> (numbered as GameLoop, CaptureSettings and
/// AutoclickSettings count). <paramref name="Position"/> is in game pixels (800×600, top-left origin) and only used by
/// <see cref="InputScriptKind.Move"/>.
/// </summary>
public readonly record struct InputScriptEvent(int Tick, InputScriptKind Kind, Vector2 Position);

/// <summary>
/// A scripted input track from the environment: RUNNY_INPUT_SCRIPT, comma-separated <c>tick:kind</c> entries with kind
/// <c>press</c>, <c>release</c> (left button) or <c>move=X/Y</c> (game px, top-left), e.g.
/// <c>791:move=780/270,800:press,860:release</c>. Blank entries, a non-integer or negative tick, an unknown kind or a
/// malformed move are ignored. Events are ordered by tick; events on the same tick keep their listed order. Unset or
/// blank means no script. RUNNY_AUTOCLICK_TICKS (<see cref="AutoclickSettings"/>) is separate and unchanged.
/// </summary>
public sealed class InputScriptSettings
{
    public const string Key = "RUNNY_INPUT_SCRIPT";

    public static readonly InputScriptSettings None = new();

    public IReadOnlyList<InputScriptEvent> Events { get; init; } = [];

    public static InputScriptSettings FromEnvironment() => Parse(Environment.GetEnvironmentVariables());

    public static InputScriptSettings Parse(IDictionary env)
    {
        var raw = env[Key] as string;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return None;
        }

        var events = new List<InputScriptEvent>();
        foreach (var entry in raw.Split(','))
        {
            if (TryParseEntry(entry.Trim(), out var e))
            {
                events.Add(e);
            }
        }

        // OrderBy is stable: same-tick events keep their listed order.
        return new InputScriptSettings { Events = events.OrderBy(e => e.Tick).ToArray() };
    }

    private static bool TryParseEntry(string entry, out InputScriptEvent result)
    {
        result = default;
        var colon = entry.IndexOf(':');
        if (colon <= 0)
        {
            return false;
        }

        if (!int.TryParse(entry[..colon].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tick)
            || tick < 0)
        {
            return false;
        }

        var kind = entry[(colon + 1)..].Trim();
        if (kind == "press")
        {
            result = new InputScriptEvent(tick, InputScriptKind.Press, Vector2.Zero);
            return true;
        }

        if (kind == "release")
        {
            result = new InputScriptEvent(tick, InputScriptKind.Release, Vector2.Zero);
            return true;
        }

        const string movePrefix = "move=";
        if (!kind.StartsWith(movePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var coords = kind[movePrefix.Length..].Split('/');
        if (coords.Length != 2
            || !float.TryParse(coords[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !float.TryParse(coords[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            || !float.IsFinite(x)
            || !float.IsFinite(y))
        {
            return false;
        }

        result = new InputScriptEvent(tick, InputScriptKind.Move, new Vector2(x, y));
        return true;
    }
}
