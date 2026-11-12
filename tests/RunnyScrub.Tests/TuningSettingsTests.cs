using System.Collections;
using RunnyScrub.Engine;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>RUNNY_TUNING and the start-up profile choice (<see cref="RunnyApp.ChooseTuning"/>), without a window.</summary>
public class TuningSettingsTests
{
    // A file that sets every field away from Default and Original.
    private const string EveryField =
        "{ \"grayscaleAmount\": 0.5, \"lightningMeanSeconds\": 20, \"longJumpGravFactor\": 0.6, " +
        "\"rampSeconds\": 300, \"difficultyStart\": 0.2, \"difficultyMax\": 0.7, \"speedStart\": 450, " +
        "\"speedMax\": 550, \"upJumpCapFraction\": 0.8, \"rampExponent\": 0.75 }";

    [Theory]
    [InlineData("original", true)]
    [InlineData(" original ", true)]
    [InlineData("Original", false)]
    [InlineData("default", false)]
    [InlineData("", false)]
    public void Parse_OnlyOriginalForces(string value, bool expected)
    {
        Assert.Equal(expected, TuningSettings.Parse(new Hashtable { [TuningSettings.Key] = value }).ForceOriginal);
    }

    [Fact]
    public void Parse_Unset_IsOff()
    {
        Assert.False(TuningSettings.Parse(new Hashtable()).ForceOriginal);
    }

    [Theory]
    [InlineData("RUNNY_SHOT_DIR", "x")]
    [InlineData("RUNNY_SHOT_TICKS", "60")]
    [InlineData("RUNNY_SHOT_EXIT", "1")]
    [InlineData("RUNNY_INPUT_SCRIPT", "x")]
    [InlineData("RUNNY_AUTOCLICK_TICKS", "60")]
    public void CheckMode_GivesOriginal_AndNeverReadsTheFile(string key, string value)
    {
        var env = new Hashtable { [key] = value };
        var window = WindowSettings.Parse(env);
        Assert.True(window.CheckMode);
        var reads = 0;
        var err = new StringWriter();

        var t = RunnyApp.ChooseTuning(window, env, () => { reads++; return EveryField; }, err);

        Assert.Same(Tuning.Original, t);
        Assert.Equal(0, reads);
        Assert.Equal("", err.ToString());
    }

    [Fact]
    public void RunnyTuningOriginal_GivesOriginal_AndNeverReadsTheFile()
    {
        var env = new Hashtable { [TuningSettings.Key] = "original" };
        var reads = 0;

        var t = RunnyApp.ChooseTuning(WindowSettings.Parse(env), env, () => { reads++; return EveryField; },
            new StringWriter());

        Assert.Same(Tuning.Original, t);
        Assert.Equal(0, reads);
    }

    [Fact]
    public void Otherwise_DefaultOverlaidByTheFile()
    {
        var env = new Hashtable();
        var reads = 0;

        var t = RunnyApp.ChooseTuning(WindowSettings.Parse(env), env, () => { reads++; return EveryField; },
            new StringWriter());

        Assert.Equal(1, reads);
        Assert.Equal(
            new Tuning
            {
                GrayscaleAmount = 0.5, LightningMeanSeconds = 20, LongJumpGravFactor = 0.6, RampSeconds = 300,
                DifficultyStart = 0.2, DifficultyMax = 0.7, SpeedStart = 450, SpeedMax = 550, UpJumpCapFraction = 0.8,
                RampExponent = 0.75,
            },
            t);
    }

    [Fact]
    public void NoFile_GivesDefault_Silently()
    {
        var env = new Hashtable();
        var err = new StringWriter();

        var t = RunnyApp.ChooseTuning(WindowSettings.Parse(env), env, () => null, err);

        Assert.Same(Tuning.Default, t);
        Assert.Equal("", err.ToString());
    }

    [Fact]
    public void BadFile_GivesDefault_WithItsLine()
    {
        var env = new Hashtable();
        var err = new StringWriter();

        var t = RunnyApp.ChooseTuning(WindowSettings.Parse(env), env, () => "not json", err);

        Assert.Equal(Tuning.Default, t);
        Assert.NotEqual("", err.ToString());
    }
}
