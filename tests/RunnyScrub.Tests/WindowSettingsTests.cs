using System.Collections;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>Check mode from the environment, given a non-generic IDictionary as Environment.GetEnvironmentVariables() returns.</summary>
public class WindowSettingsTests
{
    private static readonly string[] Keys =
    [
        "RUNNY_SHOT_DIR",
        "RUNNY_SHOT_TICKS",
        "RUNNY_SHOT_EXIT",
        "RUNNY_INPUT_SCRIPT",
        "RUNNY_AUTOCLICK_TICKS",
    ];

    [Fact]
    public void EmptyEnvironment_IsNotCheckMode()
    {
        Assert.False(WindowSettings.Parse(new Hashtable()).CheckMode);
    }

    [Fact]
    public void OtherVariables_AreNotCheckMode()
    {
        var env = new Hashtable { ["RUNNY_DEBUG"] = "1", ["HOME"] = "/home/someone" };

        Assert.False(WindowSettings.Parse(env).CheckMode);
    }

    [Theory]
    [InlineData("RUNNY_SHOT_DIR")]
    [InlineData("RUNNY_SHOT_TICKS")]
    [InlineData("RUNNY_SHOT_EXIT")]
    [InlineData("RUNNY_INPUT_SCRIPT")]
    [InlineData("RUNNY_AUTOCLICK_TICKS")]
    public void EmptyValue_IsNotCheckMode(string key)
    {
        Assert.False(WindowSettings.Parse(new Hashtable { [key] = "" }).CheckMode);
    }

    [Fact]
    public void AllFiveEmpty_IsNotCheckMode()
    {
        var env = new Hashtable();
        foreach (var key in Keys)
        {
            env[key] = "";
        }

        Assert.False(WindowSettings.Parse(env).CheckMode);
    }

    [Theory]
    [InlineData("RUNNY_SHOT_DIR")]
    [InlineData("RUNNY_SHOT_TICKS")]
    [InlineData("RUNNY_SHOT_EXIT")]
    [InlineData("RUNNY_INPUT_SCRIPT")]
    [InlineData("RUNNY_AUTOCLICK_TICKS")]
    public void EachVariableAlone_IsCheckMode(string key)
    {
        Assert.True(WindowSettings.Parse(new Hashtable { [key] = "1" }).CheckMode);
    }
}
