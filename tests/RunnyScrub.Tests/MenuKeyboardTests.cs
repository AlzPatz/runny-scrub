using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using static RunnyScrub.Tests.MenuRequests;

namespace RunnyScrub.Tests;

/// <summary>
/// The on-screen keyboard as the director builds it (<c>director.js:112</c>: (70,219)-(730,482), snappy_38 38,
/// colour 0.8×4, thickness 2): key width 66, key height 65.75 (<c>menu_keyboard.js:152-155</c>).
/// </summary>
public class MenuKeyboardTests
{
    private static readonly Col4 Col = Grey(0.8);

    private static MenuKeyboard Keyboard(FakeScreenShockwaves fake) =>
        new(fake, 70, 219, 730, 482, "snappy_38", 38, Col, 2.0);

    [Fact]
    public void Layout_Has52KeysWith38LetterKeys()
    {
        var kb = Keyboard(new FakeScreenShockwaves());
        Assert.Equal(52, kb.Keys.Count);
        Assert.Equal(38, kb.Keys.Count(k => k.Letter));
        Assert.Equal(
            "0123456789QWERTYUIOPASDFGHJKL_ZXCVBNMDEL",
            string.Concat(kb.Keys.Where(k => k.Letter).Select(k => k.Text)));
        Assert.Equal(66.0, kb.KeyWidth);
    }

    [Fact]
    public void CheckTouch_A_ReturnsItAndFiresOneKeyShockwave()
    {
        var fake = new FakeScreenShockwaves();
        var kb = Keyboard(fake);

        Assert.Equal("A", kb.CheckTouch(136, 383));
        Assert.Equal((136.0, 383.375, 200.0, 0.3), Assert.Single(fake.Triggers));
    }

    [Fact]
    public void CheckTouch_Del_ReturnsItAtItsCentre()
    {
        var fake = new FakeScreenShockwaves();
        Assert.Equal("DEL", Keyboard(fake).CheckTouch(680, 449));
        Assert.Equal((680.5, 449.125, 200.0, 0.3), Assert.Single(fake.Triggers));
    }

    [Fact]
    public void CheckTouch_Zero()
    {
        var fake = new FakeScreenShockwaves();
        Assert.Equal("0", Keyboard(fake).CheckTouch(103, 251));
        Assert.Equal((103.0, 251.875, 200.0, 0.3), Assert.Single(fake.Triggers));
    }

    [Fact]
    public void Press_FindsTheKeyByLabel_AndFiresTheSameWaveAsCheckTouch()
    {
        foreach (var (label, x, y) in new[] { ("A", 136.0, 383.0), ("DEL", 680.0, 449.0), ("0", 103.0, 251.0), ("_", 103.0, 449.0) })
        {
            var touched = new FakeScreenShockwaves();
            Assert.Equal(label, Keyboard(touched).CheckTouch(x, y));

            var pressed = new FakeScreenShockwaves();
            Assert.True(Keyboard(pressed).Press(label));
            Assert.Equal(Assert.Single(touched.Triggers), Assert.Single(pressed.Triggers));
        }
    }

    [Fact]
    public void Press_UnknownLabelOrBlank_ReturnsFalseWithoutShockwave()
    {
        var fake = new FakeScreenShockwaves();
        var kb = Keyboard(fake);
        Assert.False(kb.Press("a"));
        Assert.False(kb.Press(""));
        Assert.False(kb.Press("!"));
        Assert.Empty(fake.Triggers);
    }

    [Fact]
    public void Press_FlashesTheLetterAsATouchDoes()
    {
        var touched = Keyboard(new FakeScreenShockwaves());
        var pressed = Keyboard(new FakeScreenShockwaves());
        touched.CheckTouch(136, 383);
        pressed.Press("A");

        var a = new StepDrawList();
        var b = new StepDrawList();
        touched.DrawIntro(a, 1.0);
        pressed.DrawIntro(b, 1.0);
        Assert.Equal<SceneRequest>(a.Requests, b.Requests);
    }

    [Fact]
    public void CheckTouch_MissOrBlank_ReturnsNullWithoutShockwave()
    {
        var fake = new FakeScreenShockwaves();
        var kb = Keyboard(fake);

        Assert.Null(kb.CheckTouch(10, 10));

        // Row 1's blank key i = 10 spans 730..796 × 219..284.75; it is not a letter, so it is never tested.
        var blank = kb.Keys[10];
        Assert.False(blank.Letter);
        Assert.Equal((730.0, 796.0, 219.0, 284.75), (blank.X0, blank.X1, blank.Y0, blank.Y1));
        Assert.Null(kb.CheckTouch(760, 250));

        // Strict bounds: the shared edge x = 136 between "0" and "1" hits neither.
        Assert.Null(kb.CheckTouch(136, 251));
        Assert.Empty(fake.Triggers);
    }

    [Fact]
    public void DrawIntro_Full_DrawsEachKeysLinesAndLetter()
    {
        var kb = Keyboard(new FakeScreenShockwaves());
        var draw = new StepDrawList();
        kb.DrawIntro(draw, 1.0);

        // menu_keyboard.js:89-138 at fraction 1: kfx = kfy = 1, line colour col·1, letter colour col·1.
        var expected = new List<SceneRequest>();
        foreach (var k in kb.Keys)
        {
            if (k.Hori)
            {
                var len = k.X1 - k.X0;
                expected.Add(Gui("whitepixel", k.X1 - (0.5 * len), k.Y0, len, 2.0, 0.7, Col));
            }

            if (k.Vert)
            {
                var x = k.X0 + (k.Letter && k.Text == "A" ? 0.5 * 66.0 : 0.0);
                var len = k.Y1 - k.Y0;
                expected.Add(Gui("whitepixel", x, k.Y1 - (0.5 * len), 2.0, len, 0.7, Col));
            }

            if (k.Letter)
            {
                expected.Add(Text(k.Text, "snappy_38", 38, k.X, k.Y - 19.0, 0.7, Justify.Centre, Col));
            }
        }

        Assert.Equal<SceneRequest>(expected, draw.Requests);

        // 38 letter keys × 3, the 4 end blanks of rows 1-4 (vertical line only), 9 row-5 blanks (horizontal only).
        Assert.Equal((38 * 3) + 4 + 9, draw.Requests.Count);
        foreach (var k in kb.Keys.Skip(42))
        {
            Assert.False(k.Vert);
            Assert.False(k.Letter);
        }

        Assert.Equal(9, kb.Keys.Skip(42).Count(k => k.Hori));

        // The "0" key's lines, and the "A" key's vertical line shifted half a key (:101-103).
        Assert.Equal<SceneRequest>(Gui("whitepixel", 103, 219, 66, 2, 0.7, Col), draw.Requests[0]);
        Assert.Equal<SceneRequest>(Gui("whitepixel", 70, 251.875, 2, 65.75, 0.7, Col), draw.Requests[1]);
        var a = kb.Keys.Single(k => k.Text == "A");
        Assert.Contains<SceneRequest>(Gui("whitepixel", 103, 383.375, 2, 65.75, 0.7, Col), draw.Requests);
        Assert.Equal((70.0, 169.0, 350.5, 416.25), (a.X0, a.X1, a.Y0, a.Y1));
    }

    [Fact]
    public void Touch_FlashesTheLetterThenSettles()
    {
        var kb = Keyboard(new FakeScreenShockwaves());
        Assert.Equal("A", kb.CheckTouch(136, 383));

        var draw = new StepDrawList();
        kb.DrawIntro(draw, 1.0);
        var a = draw.Requests.OfType<TextRequest>().Single(t => t.Text == "A");

        // menu_keyboard.js:119-133 after one step: aniFrac = 1 − ½(sin(s/0.6 · 8π) + 1), colour = flash·aniFrac.
        var s = (double)RunnyScrub.Engine.FixedStepClock.StepSeconds;
        var frac = 1.0 - (0.5 * (Math.Sin((s / 0.6) * (2.0 * 4 * Math.PI)) + 1.0));
        var flash = new Col4(0.8, 0.1, 0.0, 0.8).Scale(frac);
        Assert.Equal(((float)flash.R, (float)flash.G, (float)flash.B, (float)flash.A), (a.R, a.G, a.B, a.A));

        // 0.6 s = 36 steps; by 40 steps the flash has stopped and the letter is back to its colour.
        for (var i = 0; i < 40; i++)
        {
            draw.Clear();
            kb.DrawIntro(draw, 1.0);
        }

        a = draw.Requests.OfType<TextRequest>().Single(t => t.Text == "A");
        Assert.Equal((0.8f, 0.8f, 0.8f, 0.8f), (a.R, a.G, a.B, a.A));
    }
}
