using MiniAudioEx.Core.StandardAPI;

namespace RunnyScrub.Audio;

/// <summary>
/// <see cref="ISoundBackend"/> on MiniAudioEx: one <see cref="AudioClip"/> and one <see cref="AudioSource"/> per
/// named sound. This is the only file in the app that references MiniAudioEx types; the app drives the
/// device lifetime through <see cref="InitializeContext"/>, <see cref="UpdateContext"/> and
/// <see cref="DeinitializeContext"/>.
/// </summary>
/// <remarks>
/// MiniAudioEx has no fade or pause; fades are driven by <see cref="SoundManager"/> through <see cref="SetVolume"/>.
/// </remarks>
public sealed class MiniAudioBackend : ISoundBackend
{
    public const int SampleRate = 44100;
    public const int Channels = 2;

    /// <summary>Voices per source, so repeated <see cref="Play"/> calls overlap like howler's play.</summary>
    private const int MaxSourcesPerSound = 8;

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary><c>AudioContext.Initialize(44100, 2)</c>; call once from the app's OnStartup.</summary>
    public static void InitializeContext() => AudioContext.Initialize(SampleRate, Channels);

    /// <summary><c>AudioContext.Update()</c>; MiniAudioEx requires this every frame.</summary>
    public static void UpdateContext() => AudioContext.Update();

    /// <summary><c>AudioContext.Deinitialize()</c>; call once on shutdown.</summary>
    public static void DeinitializeContext() => AudioContext.Deinitialize();

    public void Load(string name, string path, bool loop, float volume)
    {
        // Stream music (.mp3) from disk; decode short effects into memory.
        var streamFromDisk = path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase);
        var clip = new AudioClip(path, streamFromDisk);
        var source = new AudioSource(MaxSourcesPerSound);
        source.Volume = volume;
        source.Loop = loop;
        _entries[name] = new Entry(clip, source) { Loop = loop };
    }

    public void Play(string name)
    {
        if (!_entries.TryGetValue(name, out var e))
        {
            return;
        }

        // Looping music plays on the source (so Loop applies); effects use PlayOneShot so repeats overlap.
        if (e.Loop)
        {
            e.Source.Play(e.Clip);
        }
        else
        {
            e.Source.PlayOneShot(e.Clip);
        }
    }

    public void Stop(string name)
    {
        if (_entries.TryGetValue(name, out var e))
        {
            e.Source.Stop();
        }
    }

    public void SetVolume(string name, float volume)
    {
        if (_entries.TryGetValue(name, out var e))
        {
            e.Source.Volume = volume;
        }
    }

    public void SetLoop(string name, bool loop)
    {
        if (_entries.TryGetValue(name, out var e))
        {
            e.Loop = loop;
            e.Source.Loop = loop;
        }
    }

    public void SetMasterVolume(float volume) => AudioContext.MasterVolume = volume;

    private sealed class Entry(AudioClip clip, AudioSource source)
    {
        public AudioClip Clip { get; } = clip;
        public AudioSource Source { get; } = source;
        public bool Loop { get; set; }
    }
}
