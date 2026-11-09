using RunnyScrub.Audio;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>The RUNNY_DEBUG smoke scene: the splash sprite and one minstrel_96 string (game.js:55-62).</summary>
public class SmokeSceneTests
{
    [Fact]
    public void Draw_EmitsSplashAndMinstrel96GlyphsOnly()
    {
        var sprites = new SpriteBatch(GameFonts.Load(AppContext.BaseDirectory));
        var scene = new SmokeScene(sprites);

        // The scene uses no member of the context.
        scene.Draw(new SceneDrawContext(null!, null!, null!, new SoundManager(new FakeSoundBackend())));
        var quads = sprites.Flush();

        var textures = quads.Select(q => q.Texture).ToList();
        Assert.Contains("ppsplash", textures);
        Assert.Equal(1, textures.Count(t => t == "ppsplash"));

        var glyphs = textures.Where(t => t != "ppsplash").ToList();
        // "Click To Play" is 13 characters, each one glyph quad.
        Assert.Equal("Click To Play".Length, glyphs.Count);
        Assert.All(glyphs, t => Assert.Matches("^minstrel_96_[0-7]$", t));

        var splash = Assert.Single(quads, q => q.Texture == "ppsplash");
        Assert.Equal(SpriteSpace.World, splash.Space);
        // 800x600 centred at the origin.
        Assert.Equal(new System.Numerics.Vector2(-400f, 300f), splash.Positions[0]);
        Assert.Equal(new System.Numerics.Vector2(400f, -300f), splash.Positions[3]);
        Assert.All(quads.Where(q => q.Texture != "ppsplash"), q => Assert.Equal(SpriteSpace.Gui, q.Space));
    }
}
