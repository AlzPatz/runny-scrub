using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

public class StepInputTests
{
    private static FrameInput Released(bool left = true) =>
        new(false, left, false, false, false, false, new Vector2(10f, 20f));

    private static readonly FrameInput Nothing = new(false, false, false, false, false, false, new Vector2(10f, 20f));

    [Fact]
    public void ReleaseInZeroStepFrame_SeenByNextStepOnce()
    {
        var input = new StepInput([]);

        input.Frame(Released());      // frame with no step
        input.Frame(Nothing);         // next frame, release not repeated

        Assert.True(input.Consume(1).LeftReleased);
        Assert.False(input.Consume(2).LeftReleased);
    }

    [Fact]
    public void ReleaseInTwoStepFrame_OnlyFirstStepSeesIt()
    {
        var input = new StepInput([]);

        input.Frame(Released());

        Assert.True(input.Consume(1).LeftReleased);
        Assert.False(input.Consume(2).LeftReleased);
    }

    [Fact]
    public void NoRelease_NoEvent()
    {
        var input = new StepInput([]);
        for (var tick = 1; tick <= 10; tick++)
        {
            input.Frame(Nothing);
            var s = input.Consume(tick);
            Assert.False(s.LeftReleased);
            Assert.False(s.RightReleased);
            Assert.False(s.LeftPressed);
            Assert.False(s.RightPressed);
        }
    }

    [Fact]
    public void AllEdges_AreLatchedAndCleared()
    {
        var input = new StepInput([]);
        input.Frame(new FrameInput(true, false, false, false, false, false, Vector2.Zero));
        input.Frame(new FrameInput(false, false, false, true, true, false, Vector2.Zero));

        var s = input.Consume(1);
        Assert.True(s.LeftPressed);
        Assert.False(s.LeftReleased);
        Assert.True(s.RightPressed);
        Assert.True(s.RightReleased);

        var next = input.Consume(2);
        Assert.False(next.LeftPressed || next.RightPressed || next.RightReleased);
    }

    [Fact]
    public void HeldAndPosition_PersistAcrossConsume()
    {
        var input = new StepInput([]);
        input.Frame(new FrameInput(false, false, true, false, false, true, new Vector2(100f, 50f)));

        var first = input.Consume(1);
        var second = input.Consume(2);

        Assert.True(second.LeftHeld);
        Assert.True(second.RightHeld);
        Assert.Equal(new Vector2(100f, 50f), first.MousePosition);
        Assert.Equal(new Vector2(100f, 50f), second.MousePosition);
        // Conversions come from CoordinateHelper: world (mx − 400, 300 − my), GUI identity.
        Assert.Equal(new Vector2(-300f, 250f), second.MouseWorld);
        Assert.Equal(new Vector2(100f, 50f), second.MouseGui);

        input.Frame(new FrameInput(false, false, false, false, false, false, new Vector2(7f, 8f)));
        var third = input.Consume(3);
        Assert.False(third.LeftHeld);
        Assert.Equal(new Vector2(7f, 8f), third.MousePosition);
    }

    [Fact]
    public void MouseOverWindow_LatchedFromFrame_PersistsAcrossConsume()
    {
        var input = new StepInput([]);
        Assert.False(input.Consume(1).MouseOverWindow);

        input.Frame(Nothing with { MouseOverWindow = true });
        Assert.True(input.Consume(2).MouseOverWindow);
        Assert.True(input.Consume(3).MouseOverWindow);

        input.Frame(Nothing);
        Assert.False(input.Consume(4).MouseOverWindow);

        // The seven-argument form defaults to not over the window.
        Assert.False(new FrameInput(false, false, false, false, false, false, Vector2.Zero).MouseOverWindow);
        Assert.False(new StepInputState(false, false, false, false, false, false, Vector2.Zero).MouseOverWindow);
    }

    [Fact]
    public void Autoclick_FiresOnceOnItsTick_AtWindowCentre()
    {
        const int n = 42;
        var input = new StepInput([n]);

        input.Frame(Nothing);
        Assert.False(input.Consume(n - 1).LeftReleased);

        input.Frame(Nothing);
        var hit = input.Consume(n);
        Assert.True(hit.LeftReleased);
        Assert.Equal(new Vector2(400f, 300f), hit.MousePosition);
        Assert.Equal(Vector2.Zero, hit.MouseWorld);

        input.Frame(Nothing);
        var after = input.Consume(n + 1);
        Assert.False(after.LeftReleased);
        Assert.Equal(new Vector2(10f, 20f), after.MousePosition);
    }

    [Fact]
    public void TypedKeys_ZeroStepFrameKept_TwoStepFrameFirstOnly_ClearedByConsume_OrderAcrossFrames()
    {
        var input = new StepInput([]);
        Assert.Equal("", input.Consume(1).TypedKeys);

        // Two frames with no step between them: both frames' keys reach the next step, in order.
        input.Frame(Nothing with { TypedKeys = "R" });
        input.Frame(Nothing with { TypedKeys = "UN" });
        input.Frame(Nothing);
        Assert.Equal("RUN", input.Consume(2).TypedKeys);
        // Cleared by Consume: the second step of a two-step frame sees none.
        Assert.Equal("", input.Consume(3).TypedKeys);

        input.Frame(Nothing with { TypedKeys = "\n" });
        Assert.Equal("\n", input.Consume(4).TypedKeys);
        Assert.Equal("", input.Consume(5).TypedKeys);

        // The defaults are empty.
        Assert.Equal("", new FrameInput(false, false, false, false, false, false, Vector2.Zero).TypedKeys);
        Assert.Equal("", new StepInputState(false, false, false, false, false, false, Vector2.Zero, true).TypedKeys);
    }

    [Fact]
    public void TypedKeys_AutoclickAndHeldState_DoNotTouchTheQueue()
    {
        var input = new StepInput([2]);
        input.Frame(Nothing with { TypedKeys = " ", LeftHeld = true });
        var first = input.Consume(1);
        Assert.Equal(" ", first.TypedKeys);
        Assert.True(first.LeftHeld);

        input.Frame(Nothing with { TypedKeys = "A" });
        var click = input.Consume(2);
        Assert.True(click.LeftReleased);
        Assert.Equal("A", click.TypedKeys);
    }

    [Fact]
    public void EmptyAutoclick_ChangesNothing()
    {
        var plain = new StepInput([]);
        var none = new StepInput(AutoclickSettings.Parse(new System.Collections.Hashtable()).Ticks);
        for (var tick = 0; tick <= 400; tick++)
        {
            var frame = tick % 7 == 0 ? Released() : Nothing;
            plain.Frame(frame);
            none.Frame(frame);
            Assert.Equal(plain.Consume(tick), none.Consume(tick));
        }
    }
}
