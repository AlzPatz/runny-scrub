using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using static RunnyScrub.Tests.MenuRequests;

namespace RunnyScrub.Tests;

/// <summary>
/// The "Play" button (<c>director.js:2066</c>: snappy_38, 38, (401,373) 92×56, thickness 5) against the JS draw
/// requests of <c>menu_button.js:103-174</c>, and the flash that ignores presses (<c>:93-101</c>, update in draw_intro
/// <c>:104</c>).
/// </summary>
public class MenuButtonTests
{
    private static readonly Col4 Edge = Grey(0.7);
    private static readonly Col4 Txt = Grey(0.8);
    private static readonly Col4 Inactive = new(0.3, 0.3, 0.3, 0.8);
    private const double Depth = 0.79;

    private static MenuButton Play(bool active = true)
    {
        var button = new MenuButton("snappy_38", 38, "Play", 401, 373, 92, 56, 5, Edge, Txt, active: false);
        button.Active = active;
        return button;
    }

    /// <summary>
    /// The JS draw_intro (<c>menu_button.js:105-174</c>) transcribed in double for the Play button, with the same
    /// f0/f1/f2 comparisons, so a boundary falls the same way as in the port.
    /// </summary>
    private static List<SceneRequest> Transcribed(double fraction, Col4 edge, Col4 txt)
    {
        double x = 401, y = 373, w = 92, h = 56, t = 5, halfThick = 0.5 * t;
        double tlX = x - (0.5 * w), tlY = y - (0.5 * h), brX = x + (0.5 * w), brY = y + (0.5 * h);
        var totl = 2.0 * (w + h);
        var f0 = w / totl;
        var f1 = f0 + (h / totl);
        var f2 = f1 + f0;
        var list = new List<SceneRequest>();

        void Top(double p) { var len = p * w; list.Add(Gui("whitepixel", tlX + (0.5 * len), tlY + halfThick, len, t, Depth, edge)); }
        void Right(double p) { var len = p * (h - t); list.Add(Gui("whitepixel", brX - halfThick, tlY + t + (0.5 * len), t, len, Depth, edge)); }
        void Bottom(double p) { var len = p * (w - t); list.Add(Gui("whitepixel", brX - t - (0.5 * len), brY - halfThick, len, t, Depth, edge)); }
        void Left(double p) { var len = p * (h - (2.0 * t)); list.Add(Gui("whitepixel", tlX + halfThick, brY - t - (0.5 * len), t, len, Depth, edge)); }

        fraction = Math.Min(Math.Max(fraction, 0.0), 1.0);
        if (fraction <= f0)
        {
            Top(fraction / f0);
        }
        else if (fraction <= f1)
        {
            Top(1.0);
            Right((fraction - f0) / (f1 - f0));
        }
        else if (fraction <= f2)
        {
            Top(1.0);
            Right(1.0);
            Bottom((fraction - f1) / (f2 - f1));
        }
        else
        {
            Top(1.0);
            Right(1.0);
            Bottom(1.0);
            Left((fraction - f2) / (1.0 - f2));
        }

        list.Add(Text("Play", "snappy_38", 38, x, y - 20.0, Depth, Justify.Centre, txt.Scale(fraction)));
        return list;
    }

    [Fact]
    public void DrawIntro_Full_RecordsTheFourEdgesThenTheLabel()
    {
        var draw = new StepDrawList();
        Play().DrawIntro(draw, 1.0);

        SceneRequest[] expected =
        [
            new SpriteRequest(true, "whitepixel", 401f, 347.5f, 92f, 5f, 0f, (float)Depth, 0.7f, 0.7f, 0.7f, 0.7f, 0f, 0f, 1f, 1f),
            new SpriteRequest(true, "whitepixel", 444.5f, 375.5f, 5f, 51f, 0f, (float)Depth, 0.7f, 0.7f, 0.7f, 0.7f, 0f, 0f, 1f, 1f),
            new SpriteRequest(true, "whitepixel", 398.5f, 398.5f, 87f, 5f, 0f, (float)Depth, 0.7f, 0.7f, 0.7f, 0.7f, 0f, 0f, 1f, 1f),
            new SpriteRequest(true, "whitepixel", 357.5f, 373f, 5f, 46f, 0f, (float)Depth, 0.7f, 0.7f, 0.7f, 0.7f, 0f, 0f, 1f, 1f),
            new TextRequest(true, "Play", "snappy_38", 38f, 401f, 353f, (float)Depth, Justify.Centre, 0.8f, 0.8f, 0.8f, 0.8f),
        ];
        Assert.Equal<SceneRequest>(expected, draw.Requests);
    }

    [Fact]
    public void DrawIntro_Half_EqualsTheJsTranscription()
    {
        var draw = new StepDrawList();
        Play().DrawIntro(draw, 0.5);

        var expected = Transcribed(0.5, Edge, Txt);
        Assert.Equal<SceneRequest>(expected, draw.Requests);
        var text = Assert.IsType<TextRequest>(draw.Requests[^1]);
        Assert.Equal((0.4f, 0.4f, 0.4f, 0.4f), (text.R, text.G, text.B, text.A));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.31081081081081086)]
    [InlineData(0.6)]
    [InlineData(0.85)]
    public void DrawIntro_OtherFractions_EqualTheJsTranscription(double fraction)
    {
        var draw = new StepDrawList();
        Play().DrawIntro(draw, fraction);
        Assert.Equal<SceneRequest>(Transcribed(fraction, Edge, Txt), draw.Requests);
    }

    [Fact]
    public void DrawIntro_Inactive_DrawsBothColoursInactive()
    {
        var draw = new StepDrawList();
        Play(active: false).DrawIntro(draw, 1.0);

        Assert.Equal<SceneRequest>(Transcribed(1.0, Inactive, Inactive), draw.Requests);
        foreach (var s in draw.Requests.OfType<SpriteRequest>())
        {
            Assert.Equal((0.3f, 0.3f, 0.3f, 0.8f), (s.R, s.G, s.B, s.A));
        }

        var text = Assert.IsType<TextRequest>(draw.Requests[^1]);
        Assert.Equal((0.3f, 0.3f, 0.3f, 0.8f), (text.R, text.G, text.B, text.A));
    }

    [Fact]
    public void Flash_IgnoresPressesUntilThe30thUpdate()
    {
        // 29 steps of the widened float 1/60 stay at or under the 0.5 s flash; the 30th passes it
        // (30 × 0.016666667535 = 0.50000002605), so the flash ends on the 30th draw_intro.
        var s = 0.0;
        for (var i = 0; i < 29; i++)
        {
            s += (double)FixedStepClock.StepSeconds;
        }

        Assert.True(s <= 0.5);
        Assert.True(s + (double)FixedStepClock.StepSeconds > 0.5);

        var button = Play();
        Assert.True(button.CheckCollision(401, 373));
        Assert.True(button.IsFlashing);
        Assert.False(button.CheckCollision(401, 373));

        var draw = new StepDrawList();
        for (var i = 0; i < 29; i++)
        {
            button.DrawIntro(draw, 1.0);
        }

        Assert.True(button.IsFlashing);
        Assert.False(button.CheckCollision(401, 373));

        button.DrawIntro(draw, 1.0);
        Assert.False(button.IsFlashing);
        Assert.True(button.CheckCollision(401, 373));
    }

    [Fact]
    public void Flash_ColoursFollowTheJsLines()
    {
        var button = Play();
        Assert.True(button.CheckCollision(401, 373));
        var draw = new StepDrawList();
        button.DrawIntro(draw, 1.0);

        // menu_button.js:63-78 after one step.
        var count = (double)FixedStepClock.StepSeconds;
        var frac = 1.0 - Math.Sin((count / 0.5) * Math.PI * 4 * 2.0);
        var edge = new Col4(0.7 * frac, 0.1 * frac, 0.0 * frac, 0.8 * frac);
        var txt = new Col4(0.8, 0.1, 0.0, 0.8).Scale(frac);
        Assert.Equal<SceneRequest>(Transcribed(1.0, edge, txt), draw.Requests);
    }

    [Fact]
    public void CheckCollision_InactiveOrOutside_IsFalse()
    {
        Assert.False(Play(active: false).CheckCollision(401, 373));

        var button = Play();
        Assert.False(button.CheckCollision(354.9, 373));
        Assert.False(button.CheckCollision(401, 401.1));
        Assert.False(button.IsFlashing);

        // Inclusive bounds (>= / <=): the corner (355, 345) is a hit.
        Assert.True(button.CheckCollision(355, 345));
    }
}
