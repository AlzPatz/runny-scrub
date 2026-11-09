namespace RunnyScrub.Audio;

/// <summary>
/// A linear volume ramp from <c>from</c> to <c>to</c> over <c>durationMs</c>, advanced once per logic step.
/// MiniAudioEx has no fade API, so this replaces howler's <c>fade(from, to, duration)</c>.
/// </summary>
public sealed class FadeRamp(float from, float to, float durationMs)
{
    private readonly float _durationSeconds = durationMs / 1000f;
    private double _elapsedSeconds;

    public float From { get; } = from;
    public float To { get; } = to;

    /// <summary>Current volume; equals <see cref="From"/> before the first step.</summary>
    public float Current { get; private set; } = from;

    public bool IsComplete { get; private set; }

    /// <summary>Advances the ramp by one step and returns the new <see cref="Current"/>.</summary>
    public float Advance(float stepSeconds)
    {
        if (IsComplete)
        {
            return Current;
        }

        if (stepSeconds > 0f)
        {
            _elapsedSeconds += stepSeconds;
        }

        // Small epsilon so 180 steps of 1/60 s land exactly on a 3 s duration despite float rounding.
        if (_durationSeconds <= 0f || _elapsedSeconds + 1e-6 >= _durationSeconds)
        {
            Current = To;
            IsComplete = true;
            return Current;
        }

        var t = (float)(_elapsedSeconds / _durationSeconds);
        Current = From + (To - From) * t;
        return Current;
    }
}
