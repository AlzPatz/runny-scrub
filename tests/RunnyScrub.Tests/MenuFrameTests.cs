using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using static RunnyScrub.Tests.MenuRequests;

namespace RunnyScrub.Tests;

/// <summary>
/// The director's menu chrome (<c>director.js:1569-2061</c>) and <c>fractionModifier</c> (<c>:2155-2159</c>). The rects
/// are worked by hand from the JS with offset 20, bar 5, corner square 10 on 800×600 (<c>director.js:1444-1494</c>).
/// </summary>
public class MenuFrameTests
{
    private static readonly Col4 Border = Grey(0.95);

    private static SpriteRequest B(double x, double y, double w, double h) => Gui("whitepixel", x, y, w, h, 0.5, Border);

    private static readonly SpriteRequest[] Squares =
    [
        B(35, 35, 10, 10), B(765, 35, 10, 10), B(35, 565, 10, 10), B(765, 565, 10, 10),
    ];

    // Each group: s1 outer, s1 inner, s2 outer-outer, s2 outer-inner, s2 inner, s3 outer-outer, s3 outer-inner, s3 inner.
    private static readonly SpriteRequest[] GroupBR =
    [
        B(777.5, 302.5, 5, 505), B(767.5, 302.5, 5, 485),
        B(777.5, 567.5, 5, 25), B(762.5, 552.5, 25, 5), B(752.5, 542.5, 25, 5),
        B(762.5, 577.5, 25, 5), B(752.5, 565, 5, 20), B(742.5, 557.5, 5, 25),
    ];

    private static readonly SpriteRequest[] GroupTL =
    [
        B(22.5, 297.5, 5, 505), B(32.5, 297.5, 5, 485),
        B(22.5, 32.5, 5, 25), B(37.5, 47.5, 25, 5), B(47.5, 57.5, 25, 5),
        B(37.5, 22.5, 25, 5), B(47.5, 35, 5, 20), B(57.5, 42.5, 5, 25),
    ];

    private static readonly SpriteRequest[] GroupBL =
    [
        B(397.5, 577.5, 705, 5), B(397.5, 567.5, 685, 5),
        B(32.5, 577.5, 25, 5), B(47.5, 562.5, 5, 25), B(57.5, 552.5, 5, 25),
        B(22.5, 562.5, 5, 25), B(35, 552.5, 20, 5), B(42.5, 542.5, 25, 5),
    ];

    private static readonly SpriteRequest[] GroupTR =
    [
        B(402.5, 22.5, 705, 5), B(402.5, 32.5, 685, 5),
        B(767.5, 22.5, 25, 5), B(752.5, 37.5, 5, 25), B(742.5, 47.5, 5, 25),
        B(777.5, 37.5, 5, 25), B(765, 47.5, 20, 5), B(757.5, 57.5, 25, 5),
    ];

    [Fact]
    public void DrawBgFrameBorder_Full_Records36WhitepixelRequestsInJsOrder()
    {
        var draw = new StepDrawList();
        new MenuFrame().DrawBgFrameBorder(draw, 1.0);

        Assert.Equal(36, draw.Requests.Count);
        foreach (var s in draw.Requests)
        {
            var r = Assert.IsType<SpriteRequest>(s);
            Assert.True(r.Gui);
            Assert.Equal("whitepixel", r.Tex);
            Assert.Equal((float)0.5, r.Depth);
            Assert.Equal(((float)0.95, (float)0.95, (float)0.95, (float)0.95), (r.R, r.G, r.B, r.A));
        }

        var expected = Squares.Concat(GroupBR).Concat(GroupTL).Concat(GroupBL).Concat(GroupTR).ToArray();
        Assert.Equal<SceneRequest>(expected, draw.Requests);
    }

    [Fact]
    public void DrawBgFrameBorder_Zero_DrawsOnlyTheCornerSquares()
    {
        // fraction 0 → BL(0), TR(0): every stage percent is 0 and the JS draws a stage only when its percent > 0.
        var draw = new StepDrawList();
        new MenuFrame().DrawBgFrameBorder(draw, 0.0);
        Assert.Equal<SceneRequest>(Squares, draw.Requests);
    }

    [Fact]
    public void DrawBgFrameBorder_AtTheHorizontalShare_DrawsTheFullHorizontalRunsOnly()
    {
        // hori_fracPercentage = (2·800 − 4·20) / (2·800 + 2·600 − 8·20) = 1520/2640; t = 1 for BL and TR.
        var draw = new StepDrawList();
        new MenuFrame().DrawBgFrameBorder(draw, 1520.0 / 2640.0);
        var expected = Squares.Concat(GroupBL).Concat(GroupTR).ToArray();
        Assert.Equal<SceneRequest>(expected, draw.Requests);
    }

    [Fact]
    public void DrawBgFrameBorder_PartWayAlongTheFirstStage_GrowsTheOuterAndInnerLines()
    {
        // t = 0.25 / (1520/2640) on BL/TR; stage 1 percent = t / (705/755).
        var draw = new StepDrawList();
        new MenuFrame().DrawBgFrameBorder(draw, 0.25);

        var t = 0.25 / (((2.0 * 800) - (4.0 * 20)) / ((2.0 * 800) + (2.0 * 600) - (8.0 * 20)));
        var s1 = t / (705.0 / 755.0);
        Assert.True(s1 < 1.0);
        var outer = 705 * s1;
        var inner = 685 * s1;
        SceneRequest[] expected =
        [
            .. Squares,
            B((800 - 20 - 10 - 20) - (0.5 * outer), 577.5, outer, 5),
            B((800 - 20 - 10 - 30) - (0.5 * inner), 567.5, inner, 5),
            B((20 + 10 + 20) + (0.5 * outer), 22.5, outer, 5),
            B((20 + 10 + 30) + (0.5 * inner), 32.5, inner, 5),
        ];
        Assert.Equal<SceneRequest>(expected, draw.Requests);
    }

    [Fact]
    public void DrawBgGrayBorders_RecordsTheBarsAndPiping()
    {
        var draw = new StepDrawList();
        new MenuFrame().DrawBgGrayBorders(draw);

        SceneRequest[] expected =
        [
            Gui("blackpixel", 400, 75, 800, 150, 0.9, Grey(0.7)),
            Gui("whitepixel", 400, 150, 800, 5, 0.89, Grey(0.75)),
            Gui("blackpixel", 400, 525, 800, 150, 0.9, Grey(0.7)),
            Gui("whitepixel", 400, 450, 800, 5, 0.89, Grey(0.75)),
        ];
        Assert.Equal<SceneRequest>(expected, draw.Requests);
    }

    [Fact]
    public void DrawBgGrayBordersFrac_ScalesWithTheSquare()
    {
        var draw = new StepDrawList();
        new MenuFrame().DrawBgGrayBordersFrac(draw, 0.5);

        var d = 0.5 * (0.5 * 0.5) * 0.5 * 600; // 37.5
        SceneRequest[] expected =
        [
            Gui("blackpixel", 400, 0.5 * d, 800, d, 0.9, Grey(0.7)),
            Gui("whitepixel", 400, d, 800, 5, 0.89, Grey(0.75)),
            Gui("blackpixel", 400, 600 - (0.5 * d), 800, d, 0.9, Grey(0.7)),
            Gui("whitepixel", 400, 600 - d, 800, 5, 0.89, Grey(0.75)),
        ];
        Assert.Equal<SceneRequest>(expected, draw.Requests);
    }

    [Fact]
    public void DrawBgFrameBackground_RecordsTheFrameRect()
    {
        var draw = new StepDrawList();
        new MenuFrame().DrawBgFrameBackground(draw);
        var request = Assert.IsType<SpriteRequest>(Assert.Single(draw.Requests));
        Assert.Equal(Gui("blackpixel", 400, 300, 760, 560, 0.88, Grey(0.8)), request);
    }

    [Fact]
    public void DrawFrameIn_Half_QuarterSizeBackground_ThenFourTurnedCornerSquaresQuarterWayOut()
    {
        // director.js:1359-1392 at fraction 0.5: truefrac 0.25. Background 760·0.25 × 560·0.25 = 190 × 140 at the
        // centre; squares 10·0.25 = 2.5 px, turned 2·360·0.25 = 180°, at (400,300) + (corner − (400,300))·0.25 with
        // corners (35,35), (765,35), (35,565), (765,565) (bg_frame_borderoffset 20 + 2·5 + 0.5·10).
        var draw = new StepDrawList();
        new MenuFrame().DrawFrameIn(draw, 0.5);

        var requests = draw.Requests.Cast<SpriteRequest>().ToArray();
        Assert.Equal(5, requests.Length);
        Assert.Equal(Gui("blackpixel", 400, 300, 190, 140, 0.88, Grey(0.8)), requests[0]);
        static SpriteRequest Square(double x, double y) =>
            Gui("whitepixel", x, y, 2.5, 2.5, 0.5, Grey(0.95)) with { RotDeg = 180f };
        Assert.Equal(Square(308.75, 233.75), requests[1]);
        Assert.Equal(Square(491.25, 233.75), requests[2]);
        Assert.Equal(Square(308.75, 366.25), requests[3]);
        Assert.Equal(Square(491.25, 366.25), requests[4]);
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.5, 0.5)]
    [InlineData(1.0, 1.0)]
    public void FractionModifier_IsTheSineEase(double fraction, double expected) =>
        Assert.Equal(expected, MenuFrame.FractionModifier(fraction), 1e-12);
}
