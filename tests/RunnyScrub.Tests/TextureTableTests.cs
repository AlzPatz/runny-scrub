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
        // core.js:109-165 system images: noise, black/white 1×1, explode_displace (as "shockwave").
        var expected = GameJsNames.Concat(new[] { "noise", "whitepixel", "blackpixel", "shockwave" }).Concat(PageNames)
            .Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(38, TextureTable.Files.Count);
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
        Assert.Equal("system/noise", TextureTable.Files["noise"]);
        Assert.Equal("system/explode_displace", TextureTable.Files["shockwave"]);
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

    [Theory]
    // The POT sizes of the runny textures (survey §5): crtShadowMask/droplet 64×16 (Q19), lightning_segment 64×2,
    // 64², 256², 512², spritesheet 1024², raindrop 2×32, searchlight 64×256, rsTitle 512×256; and the list's ends.
    [InlineData(64, 16)]
    [InlineData(64, 2)]
    [InlineData(64, 64)]
    [InlineData(256, 256)]
    [InlineData(512, 512)]
    [InlineData(1024, 1024)]
    [InlineData(2, 32)]
    [InlineData(64, 256)]
    [InlineData(512, 256)]
    [InlineData(2, 8192)]
    public void ForSize_PowerOfTwo_IsLinearMipmappedWrapped(int width, int height)
    {
        Assert.Equal(new TextureSampling(true, true, true), TextureSampling.ForSize(width, height));
    }

    [Theory]
    [InlineData(800, 600)]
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
    public void EveryTableTexture_SamplerFollowsItsPngHeader()
    {
        // The NPOT images: the two 800×600 screens and the 1×1 pixels (1 is not in the legacy POT list). Everything
        // else, shadowmask and rainsplash (64×16) included, is POT and so Linear (Q19).
        var point = new HashSet<string>(StringComparer.Ordinal) { "ppsplash", "deadmsg", "whitepixel", "blackpixel" };
        foreach (var name in TextureTable.Files.Keys)
        {
            var path = Path.Combine(
                AppContext.BaseDirectory,
                TextureTable.PathUnderRoot(RunnyApp.TextureFolderRoot, name).Replace('/', Path.DirectorySeparatorChar));
            var (width, height) = PngHeader.ReadSize(path);
            var linear = TextureSampling.ForSize(width, height).Linear;
            Assert.True(linear != point.Contains(name), $"{name} is {width}×{height}, Linear = {linear}");
        }
    }

    [Fact]
    public void PngHeader_ReadsFontPageSize()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assets", "textures", "fonts", "minstrel_96_0.png");
        Assert.Equal((256, 256), PngHeader.ReadSize(path));
    }
}
