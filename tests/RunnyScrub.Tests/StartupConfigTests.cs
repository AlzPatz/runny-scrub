using Yak2D;
using RunnyScrub.Engine;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <remarks>
/// Edited for the variable time step: normal play (<see cref="RunnyApp.CreateStartupConfig()"/>) is now
/// <c>UpdatePeriod.Variable</c> with a 1/500 floor and vsync on, so the fixed-60 Hz asserts take the fixed config
/// (<c>CreateStartupConfig(capture, variableStep: false)</c>, the check-run config), which keeps today's values; the
/// one-argument <c>CreateStartupConfig(CaptureSettings)</c> was replaced by the two-argument overload. The vsync test
/// compares the fixed config without and with capture, and <see cref="StepMode_CheckAndCaptureAreFixed"/> is new.
/// </remarks>
public class StartupConfigTests
{
    [Fact]
    public void UpdatePeriod_IsFixedSixtyHertz_AndTicksTheClockOncePerUpdate()
    {
        // Changed: the fixed config (check runs), not the parameterless one, which is now variable.
        var config = RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, variableStep: false);

        // Both fields must be set, or yak2d calls Update with dt = 0 and no step ever runs (the dead clock).
        Assert.Equal(UpdatePeriod.Fixed, config.UpdatePeriodType);
        Assert.True(
            Math.Abs(config.FixedOrSmallestUpdateTimeStepInSeconds - 1.0 / 60.0) <= 1e-6,
            $"FixedOrSmallestUpdateTimeStepInSeconds = {config.FixedOrSmallestUpdateTimeStepInSeconds}");
        Assert.False(config.ProcessFractionalUpdatesBeforeDraw);
        Assert.False(config.RequireAtleastOneUpdatePerDraw);
        Assert.True(config.SyncToVerticalBlank);
        Assert.Equal(1f, (float)config.FpsCalculationUpdatePeriod);

        // The dt yak2d passes to Update is this step; each one must be exactly one logic tick.
        var dt = (float)config.FixedOrSmallestUpdateTimeStepInSeconds;
        var clock = new FixedStepClock();
        var total = 0;
        for (var i = 0; i < 600; i++)
        {
            var steps = clock.Advance(dt);
            Assert.Equal(1, steps);
            total += steps;
        }

        Assert.Equal(600, total);
    }

    [Fact]
    public void Vsync_IsOnInNormalPlay_AndOffWhileCapturing()
    {
        // Changed: both sides are the fixed config (a capture is always fixed-step), without and with capture.
        var off = RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, variableStep: false);
        var capture = CaptureSettings.Parse(new Dictionary<string, string?> { [CaptureSettings.DirKey] = "/tmp/shots" });
        Assert.True(capture.Enabled);
        var on = RunnyApp.CreateStartupConfig(capture, variableStep: false);

        Assert.True(off.SyncToVerticalBlank);
        Assert.False(on.SyncToVerticalBlank);
        // The parameterless config is normal play.
        Assert.True(RunnyApp.CreateStartupConfig().SyncToVerticalBlank);

        // Nothing else changes with capture on.
        Assert.Equal(off.UpdatePeriodType, on.UpdatePeriodType);
        Assert.Equal(off.FixedOrSmallestUpdateTimeStepInSeconds, on.FixedOrSmallestUpdateTimeStepInSeconds);
        Assert.Equal(off.ProcessFractionalUpdatesBeforeDraw, on.ProcessFractionalUpdatesBeforeDraw);
        Assert.Equal(off.RequireAtleastOneUpdatePerDraw, on.RequireAtleastOneUpdatePerDraw);
        Assert.Equal(off.FpsCalculationUpdatePeriod, on.FpsCalculationUpdatePeriod);
        Assert.Equal(off.WindowTitle, on.WindowTitle);
        Assert.Equal(off.WindowWidth, on.WindowWidth);
        Assert.Equal(off.WindowHeight, on.WindowHeight);
        Assert.Equal(off.WindowIsResizable, on.WindowIsResizable);
        Assert.Equal(off.TextureFolderRootName, on.TextureFolderRootName);
        Assert.Equal(off.FontFolder, on.FontFolder);
    }

    [Fact]
    public void StepMode_CheckAndCaptureAreFixed()
    {
        var capture = CaptureSettings.Parse(new Dictionary<string, string?> { [CaptureSettings.DirKey] = "/tmp/shots" });
        Assert.True(capture.Enabled);
        var check = new WindowSettings { CheckMode = true };

        Assert.False(RunnyApp.UseVariableStep(check, CaptureSettings.Disabled));
        Assert.False(RunnyApp.UseVariableStep(check, capture));
        Assert.False(RunnyApp.UseVariableStep(WindowSettings.Normal, capture));
        Assert.True(RunnyApp.UseVariableStep(WindowSettings.Normal, CaptureSettings.Disabled));

        // The fixed configs are today's, field for field.
        foreach (var fixedConfig in new[]
                 {
                     RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, variableStep: false),
                     RunnyApp.CreateStartupConfig(capture, variableStep: false),
                 })
        {
            Assert.Equal(UpdatePeriod.Fixed, fixedConfig.UpdatePeriodType);
            Assert.Equal(1f / 60f, fixedConfig.FixedOrSmallestUpdateTimeStepInSeconds);
            Assert.False(fixedConfig.ProcessFractionalUpdatesBeforeDraw);
            Assert.False(fixedConfig.RequireAtleastOneUpdatePerDraw);
            Assert.Equal(1f, (float)fixedConfig.FpsCalculationUpdatePeriod);
            Assert.Equal("Runny Scrub", fixedConfig.WindowTitle);
            Assert.Equal(800, (int)fixedConfig.WindowWidth);
            Assert.Equal(600, (int)fixedConfig.WindowHeight);
            Assert.True(fixedConfig.WindowIsResizable);
            Assert.Equal(RunnyApp.TextureFolderRoot, fixedConfig.TextureFolderRootName);
            Assert.Equal(RunnyApp.FontFolder, fixedConfig.FontFolder);
        }

        Assert.True(RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, variableStep: false).SyncToVerticalBlank);
        Assert.False(RunnyApp.CreateStartupConfig(capture, variableStep: false).SyncToVerticalBlank);

        // Normal play: variable with the 1/500 floor and vsync on; every other field as the fixed config.
        var variable = RunnyApp.CreateStartupConfig();
        var reference = RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, variableStep: false);
        Assert.Equal(UpdatePeriod.Variable, variable.UpdatePeriodType);
        Assert.Equal(1f / 500f, variable.FixedOrSmallestUpdateTimeStepInSeconds);
        Assert.True(variable.SyncToVerticalBlank);
        Assert.Equal(reference.ProcessFractionalUpdatesBeforeDraw, variable.ProcessFractionalUpdatesBeforeDraw);
        Assert.Equal(reference.RequireAtleastOneUpdatePerDraw, variable.RequireAtleastOneUpdatePerDraw);
        Assert.Equal(reference.FpsCalculationUpdatePeriod, variable.FpsCalculationUpdatePeriod);
        Assert.Equal(reference.WindowTitle, variable.WindowTitle);
        Assert.Equal(reference.WindowWidth, variable.WindowWidth);
        Assert.Equal(reference.WindowHeight, variable.WindowHeight);
        Assert.Equal(reference.WindowIsResizable, variable.WindowIsResizable);
        Assert.Equal(reference.TextureFolderRootName, variable.TextureFolderRootName);
        Assert.Equal(reference.FontFolder, variable.FontFolder);
    }

    [Theory]
    [InlineData("OpenGL", GraphicsApi.OpenGL)]
    [InlineData("Vulkan", GraphicsApi.Vulkan)]
    [InlineData(" OpenGL ", GraphicsApi.OpenGL)]
    [InlineData("", GraphicsApi.SystemDefault)]
    [InlineData("opengl", GraphicsApi.SystemDefault)]
    [InlineData("opengl2", GraphicsApi.SystemDefault)]
    [InlineData("DirectX", GraphicsApi.SystemDefault)]
    public void GraphicsApi_FromRunnyGraphicsApi_SetsPreferredGraphicsApi(string value, GraphicsApi expected)
    {
        var api = GraphicsApiSettings.Parse(new System.Collections.Hashtable { [GraphicsApiSettings.Key] = value });
        Assert.Equal(expected, api);
        Assert.Equal(expected, RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, false, api).PreferredGraphicsApi);
        Assert.Equal(expected, RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, true, api).PreferredGraphicsApi);
    }

    [Fact]
    public void GraphicsApi_UnsetIsSystemDefault_AndIsNotCheckMode()
    {
        Assert.Equal("RUNNY_GRAPHICS_API", GraphicsApiSettings.Key);
        Assert.Equal(GraphicsApi.SystemDefault, GraphicsApiSettings.Parse(new System.Collections.Hashtable()));
        Assert.Equal(GraphicsApi.SystemDefault, RunnyApp.CreateStartupConfig().PreferredGraphicsApi);
        Assert.Equal(
            GraphicsApi.SystemDefault,
            RunnyApp.CreateStartupConfig(CaptureSettings.Disabled, variableStep: false).PreferredGraphicsApi);

        // Setting it alone is not a check run: the window is normal and normal play keeps the variable step.
        foreach (var value in new[] { "OpenGL", "Vulkan" })
        {
            var window = WindowSettings.Parse(new System.Collections.Hashtable { [GraphicsApiSettings.Key] = value });
            Assert.False(window.CheckMode);
            Assert.True(RunnyApp.UseVariableStep(window, CaptureSettings.Disabled));
        }
    }

    [Fact]
    public void WindowAndAssetSettings()
    {
        var config = RunnyApp.CreateStartupConfig();

        // The original page title (index.html:3).
        Assert.Equal("Runny Scrub", config.WindowTitle);
        Assert.Equal("Runny Scrub", RunnyApp.WindowTitle);
        Assert.Equal(800, (int)config.WindowWidth);
        Assert.Equal(600, (int)config.WindowHeight);
        // Resizable; the window grows to the default size in CreateResources outside check runs (T17).
        Assert.True(config.WindowIsResizable);
        Assert.Equal(RunnyApp.TextureFolderRoot, config.TextureFolderRootName);
        Assert.Equal(RunnyApp.FontFolder, config.FontFolder);
    }
}
