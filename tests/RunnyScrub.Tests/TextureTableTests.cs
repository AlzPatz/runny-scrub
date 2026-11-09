using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>The texture table (game.js:26-42, core.js:124-150, font pages) and the single sampler rule.</summary>
public class TextureTableTests
{
    // The 16 loader names of game.js:26-42, in file order.
    private static readonly string[] GameJsNames =
    [
        "ppsplash", "platform_1", "platform_2", "platform_3", "platform_4", "spritesheet_1", "rsLogo_large", "toggle",
        "rainsplash", "raindrop", "shadowmask", "lightning_seg", "lightning_point", "searchlight", "deadmsg", "test",
    ];

    private static readonly string[] PageNames =
    [
        "minstrel_22_0", "minstrel_28_0", "minstrel_36_0", "minstrel_36_1",
        "minstrel_96_0", "minstrel_96_1", "minstrel_96_2", "minstrel_96_3",
        "minstrel_96_4", "minstrel_96_5", "minstrel_96_6", "minstrel_96_7",
        "snappy_38_0", "snappy_38_1", "snappy_64_0", "snappy_64_1", "snappy_64_2", "snappy_64_3",
    ];

    [Fact]
    public void Files_HoldsGameNamesBuiltInsAndFontPages()
    {
        Assert.Equal(16, GameJsNames.Length);
        Assert.Equal(18, PageNames.Length);
        var expected = GameJsNames.Concat(new[] { "whitepixel", "blackpixel" }).Concat(PageNames)
            .Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(36, TextureTable.Files.Count);
        Assert.Equal(expected, TextureTable.Files.Keys.Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Files_MapsRenamedLoaderNames()
    {
        Assert.Equal("system/splash1", TextureTable.Files["ppsplash"]);
        Assert.Equal("rsTitle512x256", TextureTable.Files["rsLogo_large"]);
        Assert.Equal("toggles", TextureTable.Files["toggle"]);
        Assert.Equal("droplet", TextureTable.Files["rainsplash"]);
        Assert.Equal("crtShadowMask", TextureTable.Files["shadowmask"]);
        Assert.Equal("lightning_segment_new", TextureTable.Files["lightning_seg"]);
        Assert.Equal("lightning_point_new", TextureTable.Files["lightning_point"]);
        Assert.Equal("system/white_1x1", TextureTable.Files["whitepixel"]);
        Assert.Equal("system/black_1x1", TextureTable.Files["blackpixel"]);
        Assert.Equal("fonts/minstrel_96_7", TextureTable.Files["minstrel_96_7"]);
        Assert.Equal("assets/textures/system/splash1.png", TextureTable.PathUnderRoot("assets/textures", "ppsplash"));
    }

    [Fact]
    public void FontPageNames_MatchTheFntPageLines()
    {
        var fonts = GameFonts.Load(AppContext.BaseDirectory);
        Assert.Equal(
            PageNames.Order(StringComparer.Ordinal).ToArray(),
            GameFonts.PageTextureNames(fonts).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void ForSize_PowerOfTwo_IsLinearMipmappedWrapped()
    {
        Assert.Equal(new TextureSampling(true, true, true), TextureSampling.ForSize(256, 256));
        Assert.Equal(new TextureSampling(true, true, true), TextureSampling.ForSize(2, 8192));
    }

    [Theory]
    [InlineData(300, 200)]
    [InlineData(1, 1)]
    [InlineData(256, 300)]
    [InlineData(16384, 16384)]
    public void ForSize_Other_IsPointUnmippedClamped(int width, int height)
    {
        // The legacy isPowerOfTwo has no 1 and stops at 8192.
        Assert.Equal(new TextureSampling(false, false, false), TextureSampling.ForSize(width, height));
    }

    [Fact]
    public void PngHeader_ReadsFontPageSize()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "textures", "fonts", "minstrel_96_0.png");
        Assert.Equal((256, 256), PngHeader.ReadSize(path));
    }
}
