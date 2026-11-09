using Yak2D;
using RunnyScrub.Engine;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

public class StartupConfigTests
{
    [Fact]
    public void UpdatePeriod_IsFixedSixtyHertz_AndTicksTheClockOncePerUpdate()
    {
        var config = RunnyApp.CreateStartupConfig();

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
        var off = RunnyApp.CreateStartupConfig(CaptureSettings.Disabled);
        var capture = CaptureSettings.Parse(new Dictionary<string, string?> { [CaptureSettings.DirKey] = "/tmp/shots" });
        Assert.True(capture.Enabled);
        var on = RunnyApp.CreateStartupConfig(capture);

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
