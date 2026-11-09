using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>The BMFont parser on the real minstrel/snappy .fnt files in the build output (graphics.js, font.js).</summary>
public class BitmapFontTests
{
    private static readonly IReadOnlyDictionary<string, BitmapFont> Fonts = GameFonts.Load(AppContext.BaseDirectory);

    [Theory]
    [InlineData("minstrel_22", 1)]
    [InlineData("minstrel_28", 1)]
    [InlineData("minstrel_36", 2)]
    [InlineData("minstrel_96", 8)]
    [InlineData("snappy_38", 2)]
    [InlineData("snappy_64", 4)]
    public void PageCounts_MatchGameJs(string name, int pages)
    {
        // game.js:18-23 passes 1, 1, 2, 8, 2, 4 pages.
        Assert.Equal(pages, Fonts[name].PageCount);
    }

    [Fact]
    public void EveryFont_FallbackIsHash()
    {
        foreach (var (name, _) in GameFonts.All)
        {
            var font = Fonts[name];
            Assert.Equal(35, font.Fallback.Id);
            Assert.Same(font.Glyphs[35], font.Fallback);
        }
    }

    [Fact]
    public void Minstrel96Hash_MatchesTheFntLine_OnPage1()
    {
        // minstrel_96.fnt:15: char id=35 x=57 y=209 width=42 height=46 xoffset=1 yoffset=23 xadvance=43 page=1
        var font = Fonts["minstrel_96"];
        var g = font.Glyphs[35];
        Assert.Equal(new Glyph(35, 57, 209, 42, 46, 1, 23, 43, 1), g);
        Assert.Equal(96f, font.Size);
        Assert.Equal("minstrel_96_1", font.PageTextureName(g.Page));
        Assert.Equal(57f / 256f, g.U0);
        Assert.Equal(209f / 256f, g.V0);
    }

    [Fact]
    public void Parse_IgnoresHeaderAndKerning_AndRunsOfSpaces()
    {
        const string text =
            "info face=\"X\" size=8\r\n" +
            "common lineHeight=8 base=7 scaleW=256 scaleH=256 pages=1\r\n" +
            "page id=0 file=\"x_0.png\"\r\n" +
            "char id=99 x=1 y=1 width=1 height=1 xoffset=0 yoffset=0 xadvance=1 page=0\r\n" +
            "chars count=2\r\n" +
            "char id=35   x=2     y=3   width=4  height=5  xoffset=6  yoffset=7  xadvance=8  page=0  chnl=15\r\n" +
            "char id=65 x=10 y=11 width=12 height=13 xoffset=-1 yoffset=2 xadvance=14 page=0 chnl=15\r\n" +
            "kernings count=1\r\n" +
            "kerning first=65 second=35 amount=-3\r\n";

        var font = BitmapFont.Parse("x", 8f, text);

        // The char line before "chars count=" is ignored, as in graphics.js initFonts.
        Assert.Equal(new[] { 35, 65 }, font.Glyphs.Keys.Order());
        Assert.Equal(new Glyph(35, 2, 3, 4, 5, 6, 7, 8, 0), font.Glyphs[35]);
        Assert.Equal(new Glyph(65, 10, 11, 12, 13, -1, 2, 14, 0), font.Glyphs[65]);
        Assert.Equal(1, font.PageCount);
    }
}
