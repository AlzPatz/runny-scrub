using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using static RunnyScrub.Tests.MenuRequests;

namespace RunnyScrub.Tests;

/// <summary>The menu logo's drop-in (<c>menu_logo.js:24-57</c>) and its move to the top left (<c>:59-80</c>).</summary>
public class MenuLogoTests
{
    [Fact]
    public void DrawIntro_Start_IsAboveTheFrameAndDrawsNothing()
    {
        // fraction 0: Amp 1, Angle π, y = 160 − 310 = −150; y + 100 < 20.
        var draw = new StepDrawList();
        new MenuLogo().DrawIntro(draw, 0.0);
        Assert.Empty(draw.Requests);
    }

    [Fact]
    public void DrawIntro_End_DrawsTheWholeLogo()
    {
        // fraction 1: Amp = 1/(20·3), Angle = 7π, y = 160 + 310·Amp·cos(7π).
        var draw = new StepDrawList();
        new MenuLogo().DrawIntro(draw, 1.0);
        var y = 160.0 + (310.0 * (1.0 / (20.0 * (1.0 / (1.0 / 3.0)))) * Math.Cos(Math.PI + (2.0 * 1.0 * 3.0 * Math.PI)));
        Assert.Equal<SceneRequest>(Gui("rsLogo_large", 400, y, 400, 200, 0.8, Grey(0.9)), Assert.Single(draw.Requests));
    }

    [Fact]
    public void DrawIntro_AcrossTheFrameEdge_CutsHeightAndUvs()
    {
        // Find a fraction whose y puts the logo across the 20 px edge, then check the JS partial-draw arithmetic.
        var fraction = 0.05;
        var amp = 1.0 / (20.0 * (fraction / (1.0 / 3.0)));
        var y = 160.0 + (310.0 * amp * Math.Cos(Math.PI + (2.0 * fraction * 3.0 * Math.PI)));
        Assert.True(y + 100.0 >= 20.0 && y - 100.0 <= 20.0, $"y = {y}");

        var draw = new StepDrawList();
        new MenuLogo().DrawIntro(draw, fraction);
        var h = y + 100.0 - 20.0;
        Assert.Equal<SceneRequest>(
            Gui("rsLogo_large", 400, 20.0 + (0.5 * h), 400, h, 0.8, Grey(0.9), 0.0, 1.0 - (h / 200.0), 1.0, 1.0),
            Assert.Single(draw.Requests));
    }

    [Fact]
    public void TopLeft_MovesAndFades()
    {
        var logo = new MenuLogo();
        var draw = new StepDrawList();
        logo.DrawMoveToTopLeft(draw, 1.0);
        logo.DrawAppearInTopLeft(draw, 0.5);
        Assert.Equal<SceneRequest>(
            [Gui("rsLogo_large", 130, 95, 200, 100, 0.8, Grey(0.9)), Gui("rsLogo_large", 130, 95, 200, 100, 0.8, Grey(0.5 * 0.9))],
            draw.Requests);
    }
}
