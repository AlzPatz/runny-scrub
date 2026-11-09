using RunnyScrub.Audio;

namespace RunnyScrub.Tests;

/// <summary>The silent audio fallback: <see cref="SoundStartup"/>, the logging <see cref="SoundTable.LoadAll(SoundManager, string, TextWriter)"/> and <see cref="SilentSoundBackend"/>.</summary>
public class SoundStartupTests
{
    private static string[] Lines(StringWriter log) =>
        log.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [Fact]
    public void InitThrows_SilentBackend_OneLogLine_NoContextCalls()
    {
        var log = new StringWriter();
        var made = 0;

        var s = SoundStartup.Create(
            () => throw new InvalidOperationException("no device"),
            () =>
            {
                made++;
                return new FakeSoundBackend();
            },
            log);

        Assert.IsType<SilentSoundBackend>(s.Backend);
        Assert.False(s.ContextInitialized);
        Assert.Equal(0, made);
        var line = Assert.Single(Lines(log));
        Assert.StartsWith("audio unavailable: ", line);
        Assert.Contains("InvalidOperationException", line);
        Assert.Contains("no device", line);

        var calls = 0;
        s.Update(() => calls++);
        s.Update(() => calls++);
        s.Shutdown(() => calls++);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void InitSucceeds_UsesMadeBackend_AndCallsContext()
    {
        var log = new StringWriter();
        var backend = new FakeSoundBackend();
        var inits = 0;

        var s = SoundStartup.Create(() => inits++, () => backend, log);

        Assert.Equal(1, inits);
        Assert.Same(backend, s.Backend);
        Assert.True(s.ContextInitialized);
        Assert.Equal(string.Empty, log.ToString());

        var updates = 0;
        var shutdowns = 0;
        s.Update(() => updates++);
        s.Shutdown(() => shutdowns++);
        Assert.Equal(1, updates);
        Assert.Equal(1, shutdowns);
    }

    [Fact]
    public void LoadAll_EmptyTable_NoBackendCall_NoLogLine()
    {
        var log = new StringWriter();
        var fake = new FakeSoundBackend();
        var sound = new SoundManager(fake);

        SoundTable.LoadAll(sound, "/any", log);

        Assert.Empty(fake.Calls);
        Assert.Equal(string.Empty, log.ToString());
    }

    [Fact]
    public void SilentSoundBackend_AcceptsEveryCall()
    {
        ISoundBackend b = new SilentSoundBackend();

        var ex = Record.Exception(() =>
        {
            b.Load("made_up", "/nowhere/made_up.wav", true, 0.5f);
            b.Play("made_up");
            b.Stop("made_up");
            b.SetVolume("made_up", 0.2f);
            b.SetLoop("made_up", false);
            b.SetMasterVolume(0f);
        });

        Assert.Null(ex);
    }
}
