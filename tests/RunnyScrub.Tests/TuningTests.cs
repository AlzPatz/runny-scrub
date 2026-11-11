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
    }

    [Fact]
    public void Default_IsColourLightningEvery6Point4sAndOriginalGravity()
    {
        var d = Tuning.Default;
        Assert.Equal(0.0, d.GrayscaleAmount);
        Assert.Equal(6.4, d.LightningMeanSeconds);
        Assert.Equal(0.3, d.LongJumpGravFactor);
    }

    [Fact]
    public void IsGameplayOriginal_ComparesOnlyTheGameplayFields()
    {
        Assert.True(Tuning.Original.IsGameplayOriginal);
        Assert.True(Tuning.Default.IsGameplayOriginal);
        Assert.False((Tuning.Original with { LongJumpGravFactor = 0.5 }).IsGameplayOriginal);
    }

    [Fact]
    public void NewWorldsAndEnvironments_DefaultToOriginal()
    {
        Assert.Same(Tuning.Original, new MainWorld().Tuning);
    }
}
