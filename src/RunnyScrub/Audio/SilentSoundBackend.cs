namespace RunnyScrub.Audio;

/// <summary>
/// An <see cref="ISoundBackend"/> where every call does nothing. Used when the audio device can't start, so the game
/// runs silent.
/// </summary>
public sealed class SilentSoundBackend : ISoundBackend
{
    public void Load(string name, string path, bool loop, float volume) { }

    public void Play(string name) { }

    public void Stop(string name) { }

    public void SetVolume(string name, float volume) { }

    public void SetLoop(string name, bool loop) { }

    public void SetMasterVolume(float volume) { }
}
