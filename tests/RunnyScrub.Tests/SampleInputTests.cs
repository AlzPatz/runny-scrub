using System.Numerics;
using RunnyScrub.Engine;
using Yak2D;
using InputMode = RunnyScrub.Engine.InputMode;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="RunnyApp.SampleInput(IInput, WindowLayout)"/>: yak2d's mouse members, and Space and the typed keys by
/// <see cref="InputMode"/>, to a <see cref="FrameInput"/>, over <see cref="FakeInput"/>.
/// </summary>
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

    private static readonly InputMode[] AllModes = [InputMode.Menu, InputMode.Game, InputMode.TextEntry];

    [Fact]
    public void Game_SpacePress_Held_Release_MapToLeftFields_WithNoMouseButton()
    {
        var (input, fake) = FakeInput.Create();

        fake.KeysPressed.Add(KeyCode.Space);
        fake.KeysHeld.Add(KeyCode.Space);
        var press = RunnyApp.SampleInput(input, Identity, InputMode.Game);
        Assert.Equal(new[] { true, false, true, false, false, false }, Buttons(press));
        Assert.Equal("", press.TypedKeys);

        fake.ClearKeys();
        fake.KeysHeld.Add(KeyCode.Space);
        Assert.Equal(new[] { false, false, true, false, false, false },
            Buttons(RunnyApp.SampleInput(input, Identity, InputMode.Game)));

        fake.ClearKeys();
        fake.KeysReleased.Add(KeyCode.Space);
        var release = RunnyApp.SampleInput(input, Identity, InputMode.Game);
        Assert.Equal(new[] { false, true, false, false, false, false }, Buttons(release));
        Assert.Equal("", release.TypedKeys);
    }

    [Fact]
    public void Game_SpaceReleasedWhileMouseHeld_GivesReleaseWithHeld_TheEdgesAreOred()
    {
        var (input, fake) = FakeInput.Create();
        fake.LeftHeld = true;
        fake.KeysReleased.Add(KeyCode.Space);

        var f = RunnyApp.SampleInput(input, Identity, InputMode.Game);
        Assert.True(f.LeftReleased);
        Assert.True(f.LeftHeld);
    }

    [Fact]
    public void MouseOnly_IsTheSameInEveryMode()
    {
        var layout = WindowLayout.Fit(1920, 1080);
        var (input, fake) = FakeInput.Create();
        fake.OverWindow = true;
        fake.Position = new Vector2(960f, 540f);
        var cases = new Action[]
        {
            () => { },
            () => fake.LeftPressed = true,
            () => fake.LeftHeld = true,
            () => fake.LeftReleased = true,
            () => fake.RightPressed = true,
            () => fake.RightHeld = true,
            () => fake.RightReleased = true,
        };

        foreach (var set in cases)
        {
            fake.ClearButtons();
            set();
            var expected = RunnyApp.SampleInput(input, layout);
            foreach (var mode in AllModes)
            {
                var f = RunnyApp.SampleInput(input, layout, mode);
                Assert.Equal(Buttons(expected), Buttons(f));
                Assert.Equal(expected.MousePosition, f.MousePosition);
                Assert.Equal(expected.MouseOverWindow, f.MouseOverWindow);
                Assert.Equal("", f.TypedKeys);
            }
        }
    }

    [Fact]
    public void Menu_Space_SetsNoLeftField_AndTypesASpace_OverPlayOrOffTheWindow()
    {
        var (input, fake) = FakeInput.Create();
        fake.KeysPressed.Add(KeyCode.Space);
        fake.KeysHeld.Add(KeyCode.Space);

        // Over Play (401, 373) and off the window.
        foreach (var (pos, over) in new[] { (new Vector2(401f, 373f), true), (new Vector2(401f, 373f), false) })
        {
            fake.Position = pos;
            fake.OverWindow = over;
            var f = RunnyApp.SampleInput(input, Identity, InputMode.Menu);
            Assert.All(Buttons(f), b => Assert.False(b));
            Assert.Equal(" ", f.TypedKeys);
        }

        // The release frame types nothing (press, not release) and still sets no left field.
        fake.ClearKeys();
        fake.KeysReleased.Add(KeyCode.Space);
        var release = RunnyApp.SampleInput(input, Identity, InputMode.Menu);
        Assert.All(Buttons(release), b => Assert.False(b));
        Assert.Equal("", release.TypedKeys);
    }

    [Fact]
    public void Menu_LettersTypeNothing()
    {
        var (input, fake) = FakeInput.Create();
        fake.KeysPressed.Add(KeyCode.A);
        fake.KeysPressed.Add(KeyCode.Number1);
        fake.KeysPressed.Add(KeyCode.Enter);
        Assert.Equal("", RunnyApp.SampleInput(input, Identity, InputMode.Menu).TypedKeys);
    }

    [Fact]
    public void TextEntry_Space_SetsNoLeftField_AndTypesAnUnderscore()
    {
        var (input, fake) = FakeInput.Create();
        fake.KeysPressed.Add(KeyCode.Space);
        fake.KeysHeld.Add(KeyCode.Space);

        var f = RunnyApp.SampleInput(input, Identity, InputMode.TextEntry);
        Assert.All(Buttons(f), b => Assert.False(b));
        Assert.Equal("_", f.TypedKeys);
    }

    [Fact]
    public void TextEntry_TypesPressedKeysInTableOrder_AltEnterIsNotOk()
    {
        var (input, fake) = FakeInput.Create();
        fake.KeysPressed.Add(KeyCode.Escape);
        fake.KeysPressed.Add(KeyCode.R);
        fake.KeysPressed.Add(KeyCode.Keypad7);
        fake.KeysPressed.Add(KeyCode.Enter);
        Assert.Equal("R7\n\x1b", RunnyApp.SampleInput(input, Identity, InputMode.TextEntry).TypedKeys);

        fake.KeysHeld.Add(KeyCode.AltRight);
        Assert.Equal("R7\x1b", RunnyApp.SampleInput(input, Identity, InputMode.TextEntry).TypedKeys);

        // Held or released keys type nothing.
        fake.ClearKeys();
        fake.KeysHeld.Add(KeyCode.R);
        fake.KeysReleased.Add(KeyCode.U);
        Assert.Equal("", RunnyApp.SampleInput(input, Identity, InputMode.TextEntry).TypedKeys);
    }

    [Fact]
    public void TheSpacePressThatStartsTheGame_CannotStartAJump()
    {
        // The frame-start mode on the main menu is Menu: the Space press goes to the director as ' ' (Play) and the
        // step's left button stays up, so the runner (which jumps on LeftHeld) sees nothing from it.
        var (input, fake) = FakeInput.Create();
        fake.KeysPressed.Add(KeyCode.Space);
        fake.KeysHeld.Add(KeyCode.Space);
        var steps = new StepInput([]);
        steps.Frame(RunnyApp.SampleInput(input, Identity, InputMode.Menu));
        var step = steps.Consume(1);
        Assert.False(step.LeftPressed);
        Assert.False(step.LeftHeld);
        Assert.Equal(" ", step.TypedKeys);

        // Later frames under Menu (the hand-off transitions) still keep the held Space out of the left button.
        fake.KeysPressed.Clear();
        steps.Frame(RunnyApp.SampleInput(input, Identity, InputMode.Menu));
        var next = steps.Consume(2);
        Assert.False(next.LeftHeld);
        Assert.Equal("", next.TypedKeys);
    }

    [Fact]
    public void Replay_SpaceAndMouseHeldPatterns_EncodeTheSame()
    {
        // The same held pattern from Space (Game mode) and from the mouse, through StepInput and the recorder.
        var pattern = new[] { false, true, true, true, false, false, true, false, true, true, false };
        var (spaceInput, space) = FakeInput.Create();
        var (mouseInput, mouse) = FakeInput.Create();
        var spaceSteps = new StepInput([]);
        var mouseSteps = new StepInput([]);
        var spaceRec = new RunnyScrub.Score.InputRecorder();
        var mouseRec = new RunnyScrub.Score.InputRecorder();
        spaceRec.Start();
        mouseRec.Start();

        var was = false;
        for (var i = 0; i < pattern.Length; i++)
        {
            var held = pattern[i];
            space.ClearKeys();
            mouse.ClearButtons();
            if (held)
            {
                space.KeysHeld.Add(KeyCode.Space);
                mouse.LeftHeld = true;
            }

            if (held && !was)
            {
                space.KeysPressed.Add(KeyCode.Space);
                mouse.LeftPressed = true;
            }

            if (!held && was)
            {
                space.KeysReleased.Add(KeyCode.Space);
                mouse.LeftReleased = true;
            }

            was = held;
            spaceSteps.Frame(RunnyApp.SampleInput(spaceInput, Identity, InputMode.Game));
            mouseSteps.Frame(RunnyApp.SampleInput(mouseInput, Identity, InputMode.Game));
            var s = spaceSteps.Consume(i + 1);
            var m = mouseSteps.Consume(i + 1);
            Assert.Equal(m, s);
            spaceRec.Record(s);
            mouseRec.Record(m);
        }

        Assert.Equal(mouseRec.Encode(), spaceRec.Encode());
        Assert.Equal(pattern.Length + 1, spaceRec.Bits.Count);
    }
}
