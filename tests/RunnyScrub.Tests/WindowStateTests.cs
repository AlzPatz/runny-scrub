using System.Text.RegularExpressions;
using Yak2D;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="RunnyApp.NextDisplayState"/>: F11 / Alt+Enter toggle borderless fullscreen, Esc leaves it, check runs
/// change nothing, and exclusive fullscreen is never chosen. Plus a source check on RunnyApp.cs.
/// </summary>
public class WindowStateTests
{
    private static DisplayState? Next(
        DisplayState current,
        bool f11 = false,
        bool enter = false,
        bool alt = false,
        bool esc = false,
        bool checkMode = false) =>
        RunnyApp.NextDisplayState(current, f11, enter, alt, esc, checkMode);

    [Fact]
    public void F11_TogglesNormalAndBorderless()
    {
        Assert.Equal(DisplayState.BorderlessFullScreen, Next(DisplayState.Normal, f11: true));
        Assert.Equal(DisplayState.Normal, Next(DisplayState.BorderlessFullScreen, f11: true));
    }

    [Fact]
    public void AltEnter_TogglesNormalAndBorderless()
    {
        Assert.Equal(DisplayState.BorderlessFullScreen, Next(DisplayState.Normal, enter: true, alt: true));
        Assert.Equal(DisplayState.Normal, Next(DisplayState.BorderlessFullScreen, enter: true, alt: true));
    }

    [Fact]
    public void EnterWithoutAlt_DoesNothing()
    {
        Assert.Null(Next(DisplayState.Normal, enter: true));
        Assert.Null(Next(DisplayState.BorderlessFullScreen, enter: true));
    }

    [Fact]
    public void AltAlone_DoesNothing()
    {
        Assert.Null(Next(DisplayState.Normal, alt: true));
    }

    [Fact]
    public void Esc_LeavesBorderless_AndDoesNothingInNormal()
    {
        Assert.Equal(DisplayState.Normal, Next(DisplayState.BorderlessFullScreen, esc: true));
        Assert.Null(Next(DisplayState.Normal, esc: true));
    }

    [Fact]
    public void NoKeys_DoesNothing()
    {
        Assert.Null(Next(DisplayState.Normal));
        Assert.Null(Next(DisplayState.BorderlessFullScreen));
    }

    [Fact]
    public void EveryInputCombination_CheckModeIsNull_AndExclusiveFullscreenIsNeverChosen()
    {
        foreach (var current in Enum.GetValues<DisplayState>())
        {
            for (var bits = 0; bits < 32; bits++)
            {
                bool Bit(int i) => (bits & (1 << i)) != 0;
                var result = RunnyApp.NextDisplayState(current, Bit(0), Bit(1), Bit(2), Bit(3), Bit(4));

                Assert.NotEqual(DisplayState.FullScreen, result);
                if (Bit(4))
                {
                    Assert.Null(result);
                }
                else if (result is { } r)
                {
                    Assert.True(
                        r == DisplayState.Normal || r == DisplayState.BorderlessFullScreen,
                        $"{current}, bits {bits}: {r}");
                }
            }
        }
    }

    [Fact]
    public void TextEntry_EscDoesNotLeaveBorderless_F11AndAltEnterStillToggle()
    {
        Assert.Null(RunnyApp.NextDisplayState(DisplayState.BorderlessFullScreen, false, false, false, true, false,
            textEntryActive: true));
        Assert.Equal(DisplayState.Normal, RunnyApp.NextDisplayState(DisplayState.BorderlessFullScreen, true, false,
            false, false, false, textEntryActive: true));
        Assert.Equal(DisplayState.BorderlessFullScreen, RunnyApp.NextDisplayState(DisplayState.Normal, true, false,
            false, false, false, textEntryActive: true));
        Assert.Equal(DisplayState.Normal, RunnyApp.NextDisplayState(DisplayState.BorderlessFullScreen, false, true,
            true, false, false, textEntryActive: true));
        Assert.Equal(DisplayState.BorderlessFullScreen, RunnyApp.NextDisplayState(DisplayState.Normal, false, true,
            true, false, false, textEntryActive: true));

        // Text entry off: today's behaviour, for every combination.
        foreach (var current in Enum.GetValues<DisplayState>())
        {
            for (var bits = 0; bits < 32; bits++)
            {
                bool Bit(int i) => (bits & (1 << i)) != 0;
                Assert.Equal(
                    RunnyApp.NextDisplayState(current, Bit(0), Bit(1), Bit(2), Bit(3), Bit(4)),
                    RunnyApp.NextDisplayState(current, Bit(0), Bit(1), Bit(2), Bit(3), Bit(4), textEntryActive: false));
            }
        }
    }

    // One frame of the app's Esc handling: the guard filters the release, NextDisplayState sees the result.
    private static DisplayState? EscFrame(
        RunnyScrub.Engine.EscapeGuard guard, DisplayState current, bool pressed, bool released, bool textEntry) =>
        RunnyApp.NextDisplayState(current, false, false, false, guard.FilterRelease(pressed, released, textEntry),
            false, textEntryActive: textEntry);

    [Fact]
    public void EscapeGuard_ThePressDuringTextEntry_SwallowsItsReleaseAFrameLater()
    {
        var guard = new RunnyScrub.Engine.EscapeGuard();

        // The Esc press cancels the name entry (frame-start mode: text entry); the director leaves login that step.
        Assert.Null(EscFrame(guard, DisplayState.BorderlessFullScreen, pressed: true, released: false, textEntry: true));
        // The release arrives one frame later with text entry already off: swallowed.
        Assert.Null(EscFrame(guard, DisplayState.BorderlessFullScreen, pressed: false, released: true, textEntry: false));

        // The guard is disarmed by that release: the next plain press/release outside text entry leaves fullscreen.
        Assert.Null(EscFrame(guard, DisplayState.BorderlessFullScreen, pressed: true, released: false, textEntry: false));
        Assert.Equal(DisplayState.Normal,
            EscFrame(guard, DisplayState.BorderlessFullScreen, pressed: false, released: true, textEntry: false));
    }

    [Fact]
    public void EscapeGuard_OutsideTextEntry_PassesThePlainRelease()
    {
        var guard = new RunnyScrub.Engine.EscapeGuard();
        Assert.False(guard.FilterRelease(true, false, false));
        Assert.True(guard.FilterRelease(false, true, false));
        // Press and release in one frame, outside text entry.
        Assert.True(guard.FilterRelease(true, true, false));
        // Press and release in one frame during text entry: swallowed, and the guard is left disarmed.
        Assert.False(guard.FilterRelease(true, true, true));
        Assert.True(guard.FilterRelease(false, true, false));
    }

    [Fact]
    public void AppSource_NeverNamesExclusiveFullscreen_AndCapturesOutRT()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot.Find(), "src", "RunnyScrub", "RunnyApp.cs"));

        Assert.False(Regex.IsMatch(text, @"DisplayState\.FullScreen\b"), "RunnyApp.cs names DisplayState.FullScreen");
        Assert.Contains("capture.Rendering(queue, outRT)", text);
    }
}
