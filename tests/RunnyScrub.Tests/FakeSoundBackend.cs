using RunnyScrub.Audio;

namespace RunnyScrub.Tests;

/// <summary>In-memory <see cref="ISoundBackend"/> that records every call; no audio device.</summary>
internal sealed class FakeSoundBackend : ISoundBackend
{
    public List<string> Calls { get; } = new();

    public Dictionary<string, float> Volumes { get; } = new();

    public Dictionary<string, bool> Loops { get; } = new();

    public List<(string Name, float Volume)> VolumeHistory { get; } = new();

    public float MasterVolume { get; private set; } = 1f;

    public int PlayCount(string name) => Calls.Count(c => c == $"Play:{name}");

    public void Load(string name, string path, bool loop, float volume)
    {
        Calls.Add($"Load:{name}");
        Volumes[name] = volume;
        Loops[name] = loop;
    }

    public void Play(string name) => Calls.Add($"Play:{name}");

    public void Stop(string name) => Calls.Add($"Stop:{name}");

    public void SetVolume(string name, float volume)
    {
        Calls.Add($"SetVolume:{name}");
        Volumes[name] = volume;
        VolumeHistory.Add((name, volume));
    }

    public void SetLoop(string name, bool loop)
    {
        Calls.Add($"SetLoop:{name}");
        Loops[name] = loop;
    }

    public void SetMasterVolume(float volume)
    {
        Calls.Add("SetMasterVolume");
        MasterVolume = volume;
    }
}
