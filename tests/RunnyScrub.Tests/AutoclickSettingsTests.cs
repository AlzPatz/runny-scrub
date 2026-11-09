using System.Collections;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>RUNNY_AUTOCLICK_TICKS parsing, given a non-generic IDictionary as Environment.GetEnvironmentVariables() returns.</summary>
public class AutoclickSettingsTests
{
    private static AutoclickSettings Parse(string? ticks)
    {
        var env = new Hashtable();
        if (ticks != null) env["RUNNY_AUTOCLICK_TICKS"] = ticks;
        return AutoclickSettings.Parse(env);
    }

    [Fact]
    public void Unset_IsEmpty()
    {
        Assert.Empty(Parse(null).Ticks);
    }

    [Fact]
    public void Blank_IsEmpty()
    {
        Assert.Empty(Parse("  ").Ticks);
    }

    [Fact]
    public void BadAndEmptyEntries_AreIgnored_AndSorted()
    {
        Assert.Equal(new[] { 60, 180 }, Parse("60,abc,,-5, 180 ,60").Ticks);
        Assert.Equal(new[] { 60, 180 }, Parse("180,60").Ticks);
    }

    [Fact]
    public void GenericDictionary_WorksAsEnvironment()
    {
        IDictionary env = new Dictionary<string, string?> { [AutoclickSettings.TicksKey] = "5" };

        Assert.Equal(new[] { 5 }, AutoclickSettings.Parse(env).Ticks);
        Assert.Equal("RUNNY_AUTOCLICK_TICKS", AutoclickSettings.TicksKey);
    }
}
