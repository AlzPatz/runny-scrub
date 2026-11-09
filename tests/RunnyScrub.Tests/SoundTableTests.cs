using RunnyScrub.Audio;

namespace RunnyScrub.Tests;

public class SoundTableTests
{
    [Fact]
    public void Entries_AreEmpty()
    {
        // game.js:43 loads no sound; harp.wav and piano.wav are referenced nowhere.
        Assert.Empty(SoundTable.Entries);
    }

    [Fact]
    public void LoadAll_MakesNoBackendLoad()
    {
        var backend = new FakeSoundBackend();
        var sound = new SoundManager(backend);

        SoundTable.LoadAll(sound, "/base");

        Assert.DoesNotContain(backend.Calls, c => c.StartsWith("Load:", StringComparison.Ordinal));
        Assert.Empty(backend.Calls);
    }

    [Fact]
    public void PathUnderOutput_IsUnderAssetsAudio()
    {
        Assert.Equal("assets/audio/fx/x.wav", SoundTable.PathUnderOutput("fx/x.wav"));
    }
}
