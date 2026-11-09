namespace RunnyScrub.Audio;

/// <summary>
/// The audio device seam. <see cref="MiniAudioBackend"/> is the real implementation; tests use an in-memory fake.
/// </summary>
public interface ISoundBackend
{
    void Load(string name, string path, bool loop, float volume);
    void Play(string name);
    void Stop(string name);
    void SetVolume(string name, float volume);
    void SetLoop(string name, bool loop);
    void SetMasterVolume(float volume);
}
