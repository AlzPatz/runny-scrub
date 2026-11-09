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
    public void AppSource_NeverNamesExclusiveFullscreen_AndCapturesOutRT()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot.Find(), "src", "RunnyScrub", "RunnyApp.cs"));

        Assert.False(Regex.IsMatch(text, @"DisplayState\.FullScreen\b"), "RunnyApp.cs names DisplayState.FullScreen");
        Assert.Contains("capture.Rendering(queue, outRT)", text);
    }
}
