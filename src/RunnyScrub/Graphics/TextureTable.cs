namespace RunnyScrub.Graphics;

/// <summary>
/// Every texture the draw layer can name, keyed by the JS loader name so scene code ports with the same strings.
/// Values are file names relative to the texture root (<see cref="RunnyApp.TextureFolderRoot"/>), without ".png".
/// 38 entries: the 16 <c>game.js:26-42</c> names, the four system images of <c>core.js:109-165</c> (noise,
/// whitepixel, blackpixel, shockwave = explode_displace) and the 18 font pages. Every entry is loaded through the
/// same POT sampler rule (<see cref="TextureSampling.ForSize"/>). In the JS, noise and explode_displace get their own
/// samplers (<c>graphics.js:559-577</c>); the effects tickets bind them with those when used as shader inputs.
/// </summary>
public static class TextureTable
{
    public static readonly IReadOnlyDictionary<string, string> Files = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // game.js:26-42
        ["ppsplash"] = "system/splash1",
        ["platform_1"] = "platform_1",
        ["platform_2"] = "platform_2",
        ["platform_3"] = "platform_3",
        ["platform_4"] = "platform_4",
        ["spritesheet_1"] = "spritesheet_1",
        ["rsLogo_large"] = "rsTitle512x256",
        ["toggle"] = "toggles",
        ["rainsplash"] = "droplet",
        ["raindrop"] = "raindrop",
        ["shadowmask"] = "crtShadowMask",
        ["lightning_seg"] = "lightning_segment_new",
        ["lightning_point"] = "lightning_point_new",
        ["searchlight"] = "searchlight",
        ["deadmsg"] = "deadmsg",
        ["test"] = "test",

        // System images (core.js:109-165), loaded from the legacy system pngs: noise (core.js:114-115), the
        // 1×1 pixels (core.js:124-150) and the shockwave gradient (core.js:157).
        ["noise"] = "system/noise",
        ["whitepixel"] = "system/white_1x1",
        ["blackpixel"] = "system/black_1x1",
        ["shockwave"] = "system/explode_displace",

        // Font pages "<font>_<page>" (game.js:18-23 page counts), linked under the texture root by the csproj.
        ["minstrel_22_0"] = "fonts/minstrel_22_0",
        ["minstrel_28_0"] = "fonts/minstrel_28_0",
        ["minstrel_36_0"] = "fonts/minstrel_36_0",
        ["minstrel_36_1"] = "fonts/minstrel_36_1",
        ["minstrel_96_0"] = "fonts/minstrel_96_0",
        ["minstrel_96_1"] = "fonts/minstrel_96_1",
        ["minstrel_96_2"] = "fonts/minstrel_96_2",
        ["minstrel_96_3"] = "fonts/minstrel_96_3",
        ["minstrel_96_4"] = "fonts/minstrel_96_4",
        ["minstrel_96_5"] = "fonts/minstrel_96_5",
        ["minstrel_96_6"] = "fonts/minstrel_96_6",
        ["minstrel_96_7"] = "fonts/minstrel_96_7",
        ["snappy_38_0"] = "fonts/snappy_38_0",
        ["snappy_38_1"] = "fonts/snappy_38_1",
        ["snappy_64_0"] = "fonts/snappy_64_0",
        ["snappy_64_1"] = "fonts/snappy_64_1",
        ["snappy_64_2"] = "fonts/snappy_64_2",
        ["snappy_64_3"] = "fonts/snappy_64_3",
    };

    /// <summary>The png path of a texture relative to the output folder: "&lt;root&gt;/&lt;file&gt;.png".</summary>
    public static string PathUnderRoot(string textureRoot, string name) => textureRoot + "/" + Files[name] + ".png";
}

/// <summary>How a texture is sampled: filter, mipmaps and wrap, chosen per image by <see cref="ForSize"/>.</summary>
public readonly record struct TextureSampling(bool Linear, bool MipMaps, bool Wrap)
{
    // The legacy isPowerOfTwo string switch in graphics.js; 1 is not in it.
    private static readonly HashSet<int> LegacyPowersOfTwo = [2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192];

    /// <summary>
    /// The single sampler rule, from <c>graphics.js</c> initTextures with isPowerOfTwo: both dimensions a power of
    /// two (2..8192) → Linear + mipmaps + Wrap (repeat); otherwise Point (nearest), no mipmaps, no wrap (clamp).
    /// </summary>
    public static TextureSampling ForSize(int width, int height) =>
        LegacyPowersOfTwo.Contains(width) && LegacyPowersOfTwo.Contains(height)
            ? new TextureSampling(Linear: true, MipMaps: true, Wrap: true)
            : new TextureSampling(Linear: false, MipMaps: false, Wrap: false);
}
