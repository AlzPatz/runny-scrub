using System.Text.RegularExpressions;
using RunnyScrub.Audio;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// Every asset the app loads exists in the real build output (survey §5), and the excluded legacy files do not.
/// Paths are resolved under AppContext.BaseDirectory, which Program.cs makes the current directory before yak2d starts.
/// </summary>
public class AssetPathTests
{
    private static readonly Regex PageFile = new("^page\\b.*\\bfile=\"([^\"]+)\"", RegexOptions.Compiled);

    private static string UnderBase(string relative) =>
        Path.Combine(AppContext.BaseDirectory, relative.Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public void EveryTableTexture_ExistsUnderTextureRoot()
    {
        // Yak2DSpriteRenderer loads each entry as Path.Combine(TextureFolderRootName, file + ".png"); font pages come
        // from the csproj's extra assets/textures/fonts/ link, white/black pixels and the splash from
        // assets/textures/system/.
        Assert.Equal(36, TextureTable.Files.Count);
        var missing = TextureTable.Files.Keys
            .Select(name => UnderBase(TextureTable.PathUnderRoot(RunnyApp.TextureFolderRoot, name)))
            .Where(path => !File.Exists(path))
            .ToList();

        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("splash1.png")]
    [InlineData("noise.png")]
    [InlineData("black_1x1.png")]
    [InlineData("white_1x1.png")]
    [InlineData("explode_displace.png")]
    public void SystemTexture_Exists(string file)
    {
        var path = UnderBase(RunnyApp.TextureFolderRoot + "/system/" + file);
        Assert.True(File.Exists(path), $"missing {path}");
    }

    [Fact]
    public void EveryGameFont_FntExistsUnderOutput()
    {
        Assert.Equal(6, GameFonts.All.Count);
        foreach (var (name, _) in GameFonts.All)
        {
            var path = UnderBase(GameFonts.FntRelativePath(name));
            Assert.True(File.Exists(path), $"missing font {path}");
        }
    }

    [Fact]
    public void EveryFontPage_ExistsInFontFolderAndUnderTextureRoot_AndMatchesTheTable()
    {
        var pages = new List<string>();
        foreach (var (name, _) in GameFonts.All)
        {
            var fnt = UnderBase(GameFonts.FntRelativePath(name));
            var filePages = File.ReadLines(fnt)
                .Select(line => PageFile.Match(line.Trim()))
                .Where(m => m.Success)
                .Select(m => m.Groups[1].Value)
                .ToList();
            Assert.NotEmpty(filePages);

            foreach (var page in filePages)
            {
                var inFonts = UnderBase(RunnyApp.FontFolder + "/" + page);
                var inTextures = UnderBase(RunnyApp.TextureFolderRoot + "/fonts/" + page);
                Assert.True(File.Exists(inFonts), $"{name}: missing page {inFonts}");
                Assert.True(File.Exists(inTextures), $"{name}: missing page {inTextures}");
            }

            pages.AddRange(filePages);
        }

        var fromFnt = pages.Select(p => Path.GetFileNameWithoutExtension(p)).Order(StringComparer.Ordinal).ToArray();
        var fromTable = TextureTable.Files.Values
            .Where(v => v.StartsWith("fonts/", StringComparison.Ordinal))
            .Select(v => v["fonts/".Length..])
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(18, fromFnt.Length);
        Assert.Equal(fromTable, fromFnt);
    }

    [Fact]
    public void ExcludedLegacyFiles_AreNotInTheOutput()
    {
        Assert.False(Directory.Exists(UnderBase("assets/textures/Backup")), "assets/textures/Backup was copied");
        Assert.False(File.Exists(UnderBase("assets/textures/system/explode_displace copy.png")));
        Assert.False(File.Exists(UnderBase("assets/textures/system/splash1 - BU.png")));
    }

    [Fact]
    public void EverySoundFile_ExistsUnderOutput()
    {
        // SoundTable.LoadAll loads Path.Combine(AppContext.BaseDirectory, "assets/audio/<file>"); the table is empty.
        var missing = SoundTable.Entries
            .Select(e => UnderBase(SoundTable.PathUnderOutput(e.File)))
            .Where(path => !File.Exists(path))
            .ToList();

        Assert.Empty(missing);
    }
}
