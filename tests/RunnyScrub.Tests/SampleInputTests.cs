using System.Numerics;
using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

/// <summary><see cref="RunnyApp.SampleInput"/>: yak2d's mouse members to a <see cref="FrameInput"/>, over <see cref="FakeInput"/>.</summary>
public class SampleInputTests
{
    // An 800x600 window: the letterbox mapping is the identity, so the original pass-through tests stand as they were.
    private static readonly WindowLayout Identity = WindowLayout.Fit(800, 600);

    private static bool[] Buttons(FrameInput f) =>
        [f.LeftPressed, f.LeftReleased, f.LeftHeld, f.RightPressed, f.RightReleased, f.RightHeld];

    [Fact]
    public void NothingPressed_AllButtonsFalse_PositionAndOverWindowPassThrough()
    {
        var (input, fake) = FakeInput.Create();
        fake.Position = new Vector2(12f, 34f);
        fake.OverWindow = true;

        var f = RunnyApp.SampleInput(input, Identity);

        Assert.All(Buttons(f), b => Assert.False(b));
        Assert.Equal(new Vector2(12f, 34f), f.MousePosition);
        Assert.True(f.MouseOverWindow);

        fake.OverWindow = false;
        Assert.False(RunnyApp.SampleInput(input, Identity).MouseOverWindow);
    }

    [Fact]
    public void LeftPress_Held_Release_MapToLeftFields()
    {
        var (input, fake) = FakeInput.Create();

        fake.ClearButtons();
        fake.LeftPressed = true;
        Assert.Equal(new[] { true, false, false, false, false, false }, Buttons(RunnyApp.SampleInput(input, Identity)));

        fake.ClearButtons();
        fake.LeftHeld = true;
        Assert.Equal(new[] { false, false, true, false, false, false }, Buttons(RunnyApp.SampleInput(input, Identity)));

        fake.ClearButtons();
        fake.LeftReleased = true;
        Assert.Equal(new[] { false, true, false, false, false, false }, Buttons(RunnyApp.SampleInput(input, Identity)));
    }

    [Fact]
    public void RightPress_Held_Release_MapToRightFields()
    {
        var (input, fake) = FakeInput.Create();

        fake.ClearButtons();
        fake.RightPressed = true;
        Assert.Equal(new[] { false, false, false, true, false, false }, Buttons(RunnyApp.SampleInput(input, Identity)));

        fake.ClearButtons();
        fake.RightHeld = true;
        Assert.Equal(new[] { false, false, false, false, false, true }, Buttons(RunnyApp.SampleInput(input, Identity)));

        fake.ClearButtons();
        fake.RightReleased = true;
        Assert.Equal(new[] { false, false, false, false, true, false }, Buttons(RunnyApp.SampleInput(input, Identity)));
    }

    [Fact]
    public void ScaledLayout_MapsMouseThroughLetterbox_BarIsNotOverWindow_ButtonsPassThrough()
    {
        var layout = WindowLayout.Fit(1920, 1080);
        var (input, fake) = FakeInput.Create();
        fake.OverWindow = true;
        fake.LeftPressed = true;
        fake.RightHeld = true;
        var expectedButtons = new[] { true, false, false, false, false, true };

        fake.Position = new Vector2(960f, 540f);
        var inside = RunnyApp.SampleInput(input, layout);
        Assert.Equal(new Vector2(400f, 300f), inside.MousePosition);
        Assert.True(inside.MouseOverWindow);
        Assert.Equal(expectedButtons, Buttons(inside));

        fake.Position = new Vector2(100f, 540f);
        var bar = RunnyApp.SampleInput(input, layout);
        Assert.False(bar.MouseOverWindow);
        Assert.Equal(expectedButtons, Buttons(bar));
    }
}
