using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// Flush's same-depth cull: the JS LESS depth test (graphics.js:361) rejects a quad fully covered by an earlier quad at
/// the same depth, so the port drops it; partial overlaps and different depths keep both.
/// </summary>
public class SpriteCullTests
{
    private static SpriteBatch NewBatch() => new(new Dictionary<string, BitmapFont>());

    private delegate void DrawFn(SpriteBatch b, string tex, float x, float y, float w, float h, float depth);

    private static void Gui(SpriteBatch b, string tex, float x, float y, float w, float h, float depth) =>
        b.DrawGui(tex, x, y, w, h, 0f, depth, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1f, 1f);

    private static void World(SpriteBatch b, string tex, float x, float y, float w, float h, float depth) =>
        b.Draw(tex, x, y, w, h, 0f, depth, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1f, 1f);

    public static TheoryData<string> Spaces => new() { "gui", "world" };

    private static DrawFn For(string space) => space == "gui" ? new DrawFn(Gui) : new DrawFn(World);

    [Theory]
    [MemberData(nameof(Spaces))]
    public void SameTextureRectDepth_Twice_OneQuad(string space)
    {
        var draw = For(space);
        var b = NewBatch();
        draw(b, "box", 600f, 300f, 200f, 100f, 0.5f);
        draw(b, "box", 600f, 300f, 200f, 100f, 0.5f);

        var quad = Assert.Single(b.Flush());
        Assert.Equal("box", quad.Texture);
    }

    [Theory]
    [MemberData(nameof(Spaces))]
    public void SmallerRectInside_SameDepth_OneQuad_TheEarlierKept(string space)
    {
        var draw = For(space);
        var b = NewBatch();
        draw(b, "big", 600f, 300f, 200f, 100f, 0.5f);
        draw(b, "small", 620f, 310f, 40f, 20f, 0.5f);

        var quad = Assert.Single(b.Flush());
        Assert.Equal("big", quad.Texture);
    }

    [Theory]
    [MemberData(nameof(Spaces))]
    public void PartialOverlap_SameDepth_TwoQuads(string space)
    {
        var draw = For(space);
        var b = NewBatch();
        draw(b, "a", 600f, 300f, 200f, 100f, 0.5f);
        draw(b, "b", 650f, 300f, 200f, 100f, 0.5f);

        Assert.Equal(new[] { "a", "b" }, b.Flush().Select(q => q.Texture));
    }

    [Theory]
    [MemberData(nameof(Spaces))]
    public void SameRect_DifferentDepths_TwoQuads(string space)
    {
        var draw = For(space);
        var b = NewBatch();
        draw(b, "front", 600f, 300f, 200f, 100f, 0.4f);
        draw(b, "back", 600f, 300f, 200f, 100f, 0.5f);

        Assert.Equal(new[] { "back", "front" }, b.Flush().Select(q => q.Texture));
    }

    [Theory]
    [MemberData(nameof(Spaces))]
    public void LaterLargerRect_SameDepth_TwoQuads(string space)
    {
        // Only an earlier kept quad covers: the later, larger one passes LESS outside the earlier rect.
        var draw = For(space);
        var b = NewBatch();
        draw(b, "small", 620f, 310f, 40f, 20f, 0.5f);
        draw(b, "big", 600f, 300f, 200f, 100f, 0.5f);

        Assert.Equal(new[] { "small", "big" }, b.Flush().Select(q => q.Texture));
    }

    [Fact]
    public void WorldAndGui_NeverCullEachOther_KeptDepthsStayUnique()
    {
        var b = NewBatch();
        // GuiToScreen(400, 300) and WorldToScreen(0, 0) are both the screen origin, so the rects coincide.
        Gui(b, "g", 400f, 300f, 200f, 100f, 0.5f);
        World(b, "w", 0f, 0f, 200f, 100f, 0.5f);
        Gui(b, "g", 400f, 300f, 200f, 100f, 0.5f);

        var quads = b.Flush();

        Assert.Equal(new[] { SpriteSpace.World, SpriteSpace.Gui }, quads.Select(q => q.Space));
        // Depths are assigned after the cull: (N − i) / (N + 1) over the two kept quads.
        Assert.Equal(new[] { 2f / 3f, 1f / 3f }, quads.Select(q => q.Depth));
    }
}
