using System.Collections;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>RUNNY_SHOT_* parsing, given a non-generic IDictionary as Environment.GetEnvironmentVariables() returns.</summary>
public class CaptureSettingsTests
{
    private static CaptureSettings Parse(string? dir, string? ticks = null, string? exit = null)
    {
        var env = new Hashtable();
        if (dir != null) env["RUNNY_SHOT_DIR"] = dir;
        if (ticks != null) env["RUNNY_SHOT_TICKS"] = ticks;
        if (exit != null) env["RUNNY_SHOT_EXIT"] = exit;
        return CaptureSettings.Parse(env);
    }

    [Fact]
    public void UnsetDir_IsDisabled_EvenWithTicks()
    {
        var settings = Parse(null, "60,180", "1");

        Assert.False(settings.Enabled);
        Assert.Empty(settings.Ticks);
        Assert.False(settings.ExitAfterLast);
    }

    [Fact]
    public void BlankDir_IsDisabled()
    {
        Assert.False(Parse("  ", "60").Enabled);
    }

    [Fact]
    public void DirAndTicks_AreParsed()
    {
        var settings = Parse("/tmp/shots", "60,180");

        Assert.True(settings.Enabled);
        Assert.Equal("/tmp/shots", settings.Directory);
        Assert.Equal(new[] { 60, 180 }, settings.Ticks);
    }

    [Fact]
    public void UnsortedTicks_ComeBackSorted()
    {
        Assert.Equal(new[] { 60, 180 }, Parse("/tmp/shots", "180,60").Ticks);
    }

    [Fact]
    public void BadAndEmptyEntries_AreIgnored()
    {
        Assert.Equal(new[] { 60, 180 }, Parse("/tmp/shots", "60,abc,,-5, 180 ,60").Ticks);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData(" 1 ", true)]
    [InlineData("0", false)]
    [InlineData(null, false)]
    public void Exit_IsParsed(string? exit, bool expected)
    {
        Assert.Equal(expected, Parse("/tmp/shots", "60", exit).ExitAfterLast);
    }

    [Fact]
    public void GenericDictionary_WorksAsEnvironment()
    {
        IDictionary env = new Dictionary<string, string?> { ["RUNNY_SHOT_DIR"] = "/tmp/shots", ["RUNNY_SHOT_TICKS"] = "5" };

        Assert.Equal(new[] { 5 }, CaptureSettings.Parse(env).Ticks);
    }
}
