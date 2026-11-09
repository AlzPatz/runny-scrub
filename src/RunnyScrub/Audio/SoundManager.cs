namespace RunnyScrub.Audio;

/// <summary>
/// Named sounds with per-sound and master volume and manual fades, in place of the original
/// <c>js/engine/sound.js</c> wrapper.
/// </summary>
/// <remarks>
/// Runny's <c>sound.js</c> is not ported (Q2: <c>fadeOut</c> calls <c>fadeIn</c> at <c>sound.js:89</c>, and
/// <c>setloop</c> reads an undefined volume at <c>sound.js:102</c>); this class replaces it.
/// <list type="bullet">
/// <item><see cref="Load"/>: name, file, loop flag, volume.</item>
/// <item><see cref="Play"/>: always overlapping, like howler's play.</item>
/// <item><see cref="Stop"/>; <see cref="Pause"/> stops too, because MiniAudioEx has no pause.</item>
/// <item><see cref="Fade"/>: a <see cref="FadeRamp"/> advanced by <see cref="Update"/> each logic step.</item>
/// <item><see cref="SetSoundVolume"/> (0 is a valid volume) and <see cref="SetLoop"/>.</item>
/// <item><see cref="SetVolume"/> (master, clamped to 0..1), <see cref="Mute"/> / <see cref="Unmute"/> and the
///   settable <see cref="Muted"/> flag the speaker toggle uses: master to 0, then restore the previous master.</item>
/// </list>
/// Unknown sound names are ignored, as in sound.js.
/// </remarks>
public sealed class SoundManager(ISoundBackend backend)
{
    private readonly ISoundBackend _backend = backend;
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FadeRamp> _fades = new(StringComparer.Ordinal);
    private float _masterBeforeMute = 1f;

    /// <summary>Current master volume (0..1).</summary>
    public float MasterVolume { get; private set; } = 1f;

    public bool IsMuted { get; private set; }

    /// <summary>The speaker toggle's flag: true calls <see cref="Mute"/>, false calls <see cref="Unmute"/>.</summary>
    public bool Muted
    {
        get => IsMuted;
        set
        {
            if (value)
            {
                Mute();
            }
            else
            {
                Unmute();
            }
        }
    }

    public bool IsLoaded(string name) => _names.Contains(name);

    public bool IsFading(string name) => _fades.ContainsKey(name);

    public void Load(string name, string path, bool loop, float volume)
    {
        _backend.Load(name, path, loop, volume);
        _names.Add(name);
    }

    public void Play(string name)
    {
        if (_names.Contains(name))
        {
            _backend.Play(name);
        }
    }

    public void Stop(string name)
    {
        if (_names.Contains(name))
        {
            _backend.Stop(name);
        }
    }

    /// <summary>
    /// Hard cut for the debug Tab skip: drops every running fade first (so no later <see cref="Update"/> touches a
    /// sound), then stops every loaded sound. Volumes and loop settings are left as they are; <see cref="Play"/>
    /// works afterwards as before.
    /// </summary>
    public void StopAll()
    {
        _fades.Clear();
        foreach (var name in _names)
        {
            _backend.Stop(name);
        }
    }

    /// <summary>MiniAudioEx has no pause; this stops the sound (documented divergence).</summary>
    public void Pause(string name) => Stop(name);

    /// <summary>Starts a linear volume ramp; a new fade on the same name replaces any active one.</summary>
    public void Fade(string name, float from, float to, float durationMs)
    {
        if (!_names.Contains(name))
        {
            return;
        }

        var ramp = new FadeRamp(from, to, durationMs);
        _fades[name] = ramp;
        _backend.SetVolume(name, ramp.Current);
    }

    public void SetSoundVolume(string name, float volume)
    {
        if (_names.Contains(name))
        {
            _backend.SetVolume(name, volume);
        }
    }

    public void SetLoop(string name, bool loop)
    {
        if (_names.Contains(name))
        {
            _backend.SetLoop(name, loop);
        }
    }

    /// <summary>Sets the master volume, clamped to 0..1. While muted, the value is kept for <see cref="Unmute"/>.</summary>
    public void SetVolume(float volume)
    {
        if (float.IsNaN(volume))
        {
            return;
        }

        volume = Math.Clamp(volume, 0f, 1f);
        if (IsMuted)
        {
            _masterBeforeMute = volume;
            return;
        }

        MasterVolume = volume;
        _backend.SetMasterVolume(volume);
    }

    public void Mute()
    {
        if (IsMuted)
        {
            return;
        }

        _masterBeforeMute = MasterVolume;
        IsMuted = true;
        MasterVolume = 0f;
        _backend.SetMasterVolume(0f);
    }

    public void Unmute()
    {
        if (!IsMuted)
        {
            return;
        }

        IsMuted = false;
        MasterVolume = _masterBeforeMute;
        _backend.SetMasterVolume(MasterVolume);
    }

    /// <summary>Advances every active fade by one logic step and pushes the volumes to the backend.</summary>
    public void Update(float stepSeconds)
    {
        if (_fades.Count == 0)
        {
            return;
        }

        List<string>? finished = null;
        foreach (var (name, ramp) in _fades)
        {
            _backend.SetVolume(name, ramp.Advance(stepSeconds));
            if (ramp.IsComplete)
            {
                (finished ??= new List<string>()).Add(name);
            }
        }

        if (finished is not null)
        {
            foreach (var name in finished)
            {
                _fades.Remove(name);
            }
        }
    }
}
