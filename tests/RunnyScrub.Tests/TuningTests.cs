using RunnyScrub.Engine;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>The two tuning profiles: Original equals the consts it replaces; Default is the operator's game.</summary>
public class TuningTests
{
    [Fact]
    public void Original_EqualsTheConstantsItReplaces()
    {
        var o = Tuning.Original;
        Assert.Equal(MainWorld.CharacterLongJumpGravFactor, o.LongJumpGravFactor);
        Assert.Equal(MainWorld.CharacterLongjumpgravfactor, o.LongJumpGravFactor);
        Assert.Null(o.LightningMeanSeconds);
        Assert.Equal(1.0, o.GrayscaleAmount);
        // No ramp: the main screen's fixed 0.3 and 475 px/s, K2 at the jump height itself.
        Assert.Equal(0.0, o.RampSeconds);
        Assert.Equal(0.3, o.DifficultyStart);
        Assert.Equal(0.3, o.DifficultyMax);
        Assert.Equal(MainWorld.CharacterSpeedBase, o.SpeedStart);
        Assert.Equal(MainWorld.CharacterSpeedBase, o.SpeedMax);
        Assert.Equal(1.0, o.UpJumpCapFraction);
        Assert.Equal(0.5, o.RampExponent);
    }

    [Fact]
    public void Default_IsColourLightningEvery6Point4sAndOriginalGravity()
    {
        var d = Tuning.Default;
        Assert.Equal(0.0, d.GrayscaleAmount);
        Assert.Equal(6.4, d.LightningMeanSeconds);
        Assert.Equal(0.3, d.LongJumpGravFactor);
        // The front-loaded 8-minute ramp and K2 at 90 %.
        Assert.Equal(480.0, d.RampSeconds);
        Assert.Equal(0.3, d.DifficultyStart);
        Assert.Equal(0.8, d.DifficultyMax);
        Assert.Equal(475.0, d.SpeedStart);
        Assert.Equal(600.0, d.SpeedMax);
        Assert.Equal(0.9, d.UpJumpCapFraction);
        Assert.Equal(0.5, d.RampExponent);
    }

    [Fact]
    public void IsGameplayOriginal_ComparesOnlyTheGameplayFields()
    {
        Assert.True(Tuning.Original.IsGameplayOriginal);
        // The look fields are not compared.
        Assert.True((Tuning.Original with { GrayscaleAmount = 0.0, LightningMeanSeconds = 6.4 }).IsGameplayOriginal);
        // Default has a ramp, so its gameplay is not Original's.
        Assert.False(Tuning.Default.IsGameplayOriginal);
        Assert.False((Tuning.Original with { LongJumpGravFactor = 0.5 }).IsGameplayOriginal);
        Assert.False((Tuning.Original with { RampSeconds = 480 }).IsGameplayOriginal);
        Assert.False((Tuning.Original with { DifficultyStart = 0.2 }).IsGameplayOriginal);
        Assert.False((Tuning.Original with { DifficultyMax = 0.8 }).IsGameplayOriginal);
        Assert.False((Tuning.Original with { SpeedStart = 400 }).IsGameplayOriginal);
        Assert.False((Tuning.Original with { SpeedMax = 600 }).IsGameplayOriginal);
        Assert.False((Tuning.Original with { UpJumpCapFraction = 0.9 }).IsGameplayOriginal);
        Assert.False((Tuning.Original with { RampExponent = 1.0 }).IsGameplayOriginal);
    }

    [Fact]
    public void NewWorldsAndEnvironments_DefaultToOriginal()
    {
        Assert.Same(Tuning.Original, new MainWorld().Tuning);
    }
}
