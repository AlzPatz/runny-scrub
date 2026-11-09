using System.Globalization;
using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// Text measure and layout on the real minstrel_96.fnt ("Click To Play", game.js:63 screen), with the expected
/// values parsed in the test straight from the .fnt char lines (graphics.js measureString / requestDrawGUIString).
/// </summary>
public class TextLayoutTests
{
    private const string ClickToPlay = "Click To Play";

    private static readonly IReadOnlyDictionary<string, BitmapFont> Fonts = GameFonts.Load(AppContext.BaseDirectory);

    /// <summary>The char lines after "chars count=" of a .fnt in the build output, id → (field → value).</summary>
    private static Dictionary<int, Dictionary<string, int>> ParseCharLines(string fontName)
    {
        var path = Path.Combine(
            AppContext.BaseDirectory, GameFonts.FntRelativePath(fontName).Replace('/', Path.DirectorySeparatorChar));
        var chars = new Dictionary<int, Dictionary<string, int>>();
        var inChars = false;
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.TrimEnd('\r');
            if (!inChars)
            {
                inChars = line.Contains("chars count=", StringComparison.Ordinal);
                continue;
            }

            if (!line.StartsWith("char id=", StringComparison.Ordinal))
            {
                continue;
            }

            var fields = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = token.IndexOf('=');
                if (eq > 0 && int.TryParse(token[(eq + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
                {
                    fields[token[..eq]] = v;
                }
            }

            chars[fields["id"]] = fields;
        }

        return chars;
    }

    [Fact]
    public void MeasureString_ClickToPlay_Minstrel96_IsSumOfXAdvance()
    {
        var chars = ParseCharLines("minstrel_96");
        // Every character of the string has its own glyph (no '#' fallback): 32,67,80,84,97,99,105,107,108,111,121.
        Assert.All(ClickToPlay, c => Assert.True(chars.ContainsKey(c), $"no glyph for '{c}'"));
        var expected = ClickToPlay.Sum(c => chars[c]["xadvance"]);

        // Cross-check against a hand sum of minstrel_96.fnt: C47 l31 i18 c40 k45 ␠14 T42 o54 ␠14 P56 l31 a49 y47.
        Assert.Equal(488, expected);
        // Size 96 = the font's own size, so the scale is 1.
        Assert.Equal((float)expected, new SpriteBatch(Fonts).MeasureString(ClickToPlay, "minstrel_96", 96f));
    }

    [Fact]
    public void DrawGuiString_Centred_FirstGlyphCentreFromMeasure()
    {
        var batch = new SpriteBatch(Fonts);
        var measure = batch.MeasureString(ClickToPlay, "minstrel_96", 96f);
        batch.DrawGuiString(ClickToPlay, "minstrel_96", 96f, 400f, 232f, 0.1f, Justify.Centre, 0f, 0.8f, 0.95f, 1f);
        var quads = batch.Flush();

        Assert.Equal(ClickToPlay.Length, quads.Count);
        var first = quads[0];
        // minstrel_96.fnt: char id=67 x=199 y=55 width=45 height=54 xoffset=1 yoffset=23 xadvance=47 page=5
        var c = ParseCharLines("minstrel_96")['C'];
        Assert.Equal("minstrel_96_" + c["page"].ToString(CultureInfo.InvariantCulture), first.Texture);
        Assert.Equal(SpriteSpace.Gui, first.Space);

        // Centred: the line starts at x − ½·measure; the glyph centre is start + xoffset + width/2, y + yoffset + height/2.
        var expected = CoordinateHelper.GuiToScreen(
            400f - 0.5f * measure + c["xoffset"] + 0.5f * c["width"],
            232f + c["yoffset"] + 0.5f * c["height"]);
        var centre = (first.Positions[0] + first.Positions[1] + first.Positions[2] + first.Positions[3]) / 4f;
        Assert.InRange(centre.X, expected.X - 1e-3f, expected.X + 1e-3f);
        Assert.InRange(centre.Y, expected.Y - 1e-3f, expected.Y + 1e-3f);
        Assert.Equal(new Vector2(c["x"] / 256f, c["y"] / 256f), first.TexCoords[0]);
    }
}
