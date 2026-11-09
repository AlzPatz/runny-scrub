using RunnyScrub.Audio;
using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

/// <summary>SoundManager over a fake backend. The sound names here are plain test data (runny loads no sound yet).</summary>
public class SoundManagerTests
{
    private readonly FakeSoundBackend _backend = new();
    private readonly SoundManager _sound;

    public SoundManagerTests()
    {
        _sound = new SoundManager(_backend);
        _sound.Load("toejam_1", "music/toejam_1.mp3", loop: true, volume: 0.8f);
        _sound.Load("pop", "fx/pop.wav", loop: false, volume: 1.0f);
    }

    private void Step(int steps)
    {
        for (var i = 0; i < steps; i++)
        {
            _sound.Update(FixedStepClock.StepSeconds);
        }
    }

    [Fact]
    public void Load_ForwardsLoopAndVolume()
    {
        Assert.True(_sound.IsLoaded("toejam_1"));
        Assert.Equal(0.8f, _backend.Volumes["toejam_1"]);
        Assert.True(_backend.Loops["toejam_1"]);
        Assert.False(_backend.Loops["pop"]);
    }

    [Fact]
    public void Play_ForwardsEveryCall_SoPlaysOverlap()
    {
        _sound.Play("pop");
        _sound.Play("pop");
        _sound.Play("pop");

        Assert.Equal(3, _backend.PlayCount("pop"));
        Assert.DoesNotContain("Stop:pop", _backend.Calls);
    }

    [Fact]
    public void Stop_AndPause_StopTheSound()
    {
        _sound.Stop("pop");
        _sound.Pause("toejam_1");

        Assert.Contains("Stop:pop", _backend.Calls);
        Assert.Contains("Stop:toejam_1", _backend.Calls);
    }

    [Fact]
    public void Fade_DrivesVolumeThroughUpdate_ThenStops()
    {
        _sound.Fade("toejam_1", 0.9f, 0f, 3000f);
        Assert.Equal(0.9f, _backend.Volumes["toejam_1"]);
        Assert.True(_sound.IsFading("toejam_1"));

        Step(90);
        Assert.Equal(0.45, _backend.Volumes["toejam_1"], 1e-3);

        Step(90);
        Assert.Equal(0f, _backend.Volumes["toejam_1"]);
        Assert.False(_sound.IsFading("toejam_1"));

        // Volume decreased monotonically over the ramp.
        var history = _backend.VolumeHistory.Where(h => h.Name == "toejam_1").Select(h => h.Volume).ToList();
        for (var i = 1; i < history.Count; i++)
        {
            Assert.True(history[i] <= history[i - 1]);
        }

        // Once complete, further updates leave the volume alone.
        var callsBefore = _backend.Calls.Count;
        Step(10);
        Assert.Equal(callsBefore, _backend.Calls.Count);
    }

    [Fact]
    public void SecondFade_ReplacesTheFirst()
    {
        _sound.Fade("toejam_1", 0.9f, 0f, 3000f);
        Step(30);

        _sound.Fade("toejam_1", 0.2f, 1f, 1000f);
        Assert.Equal(0.2f, _backend.Volumes["toejam_1"]);

        Step(30);
        Assert.Equal(0.6, _backend.Volumes["toejam_1"], 1e-3);

        Step(30);
        Assert.Equal(1f, _backend.Volumes["toejam_1"]);
        Assert.False(_sound.IsFading("toejam_1"));
    }

    [Fact]
    public void StopAll_StopsEveryLoadedSound_DropsFades_ThenPlayWorks()
    {
        _sound.Load("toejam_2", "music/toejam_2.mp3", loop: true, volume: 0.8f);
        _sound.Play("toejam_1"); // looping, playing
        _sound.Play("pop");      // one-shot, playing
        _sound.Play("toejam_2");
        _sound.Fade("toejam_2", 0.9f, 0f, 3000f);
        Step(30); // mid-fade
        Assert.True(_sound.IsFading("toejam_2"));

        var before = _backend.Calls.Count;
        _sound.StopAll();

        var stopCalls = _backend.Calls.Skip(before).ToList();
        Assert.Equal(
            new[] { "Stop:pop", "Stop:toejam_1", "Stop:toejam_2" },
            stopCalls.OrderBy(c => c, StringComparer.Ordinal));
        Assert.False(_sound.IsFading("toejam_1"));
        Assert.False(_sound.IsFading("pop"));
        Assert.False(_sound.IsFading("toejam_2"));
        // Loop settings untouched.
        Assert.True(_backend.Loops["toejam_1"]);
        Assert.True(_backend.Loops["toejam_2"]);
        Assert.False(_backend.Loops["pop"]);

        // Later updates send nothing: no volume or play calls for any sound.
        var afterStop = _backend.Calls.Count;
        Step(200);
        Assert.Equal(afterStop, _backend.Calls.Count);

        // The next Play reaches the backend normally.
        _sound.Play("toejam_1");
        Assert.Equal("Play:toejam_1", _backend.Calls[^1]);
        Assert.Equal(afterStop + 1, _backend.Calls.Count);
    }

    [Theory]
    [InlineData(1.7f, 1f)]
    [InlineData(-1f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(0.5f, 0.5f)]
    public void SetVolume_ClampsMaster(float requested, float expected)
    {
        _sound.SetVolume(requested);

        Assert.Equal(expected, _sound.MasterVolume);
        Assert.Equal(expected, _backend.MasterVolume);
    }

    [Fact]
    public void Mute_ZeroesMaster_UnmuteRestoresPrevious()
    {
        _sound.SetVolume(0.6f);

        _sound.Mute();
        Assert.Equal(0f, _backend.MasterVolume);
        Assert.True(_sound.IsMuted);

        _sound.Unmute();
        Assert.Equal(0.6f, _backend.MasterVolume);
        Assert.False(_sound.IsMuted);
    }

    [Fact]
    public void Muted_True_ZeroesMaster_False_RestoresPrevious()
    {
        _sound.SetVolume(0.6f);
        Assert.False(_sound.Muted);

        _sound.Muted = true;
        Assert.Equal(0f, _backend.MasterVolume);
        Assert.True(_sound.IsMuted);
        Assert.True(_sound.Muted);

        _sound.Muted = false;
        Assert.Equal(0.6f, _backend.MasterVolume);
        Assert.Equal(0.6f, _sound.MasterVolume);
        Assert.False(_sound.IsMuted);
        Assert.False(_sound.Muted);
    }

    [Fact]
    public void SetSoundVolume_AcceptsZero()
    {
        _sound.SetSoundVolume("toejam_1", 0f);

        Assert.Equal(0f, _backend.Volumes["toejam_1"]);
    }

    [Fact]
    public void SetLoop_IsApplied()
    {
        _sound.SetLoop("toejam_1", false);

        Assert.False(_backend.Loops["toejam_1"]);
    }

    [Fact]
    public void UnknownNames_AreNoOps()
    {
        var callsBefore = _backend.Calls.Count;

        _sound.Play("nope");
        _sound.Stop("nope");
        _sound.Pause("nope");
        _sound.Fade("nope", 1f, 0f, 100f);
        _sound.SetSoundVolume("nope", 0.5f);
        _sound.SetLoop("nope", true);
        Step(5);

        Assert.Equal(callsBefore, _backend.Calls.Count);
        Assert.False(_sound.IsFading("nope"));
    }
}
