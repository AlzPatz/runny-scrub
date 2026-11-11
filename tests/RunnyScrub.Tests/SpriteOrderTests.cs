using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>Flush order and assigned yak2d depths.</summary>
public class SpriteOrderTests
{
    private static SpriteBatch NewBatch() => new(new Dictionary<string, BitmapFont>());

    // Each helper quad gets its own x (1 wide, 2 apart), so no quad covers another and Flush's same-depth cull keeps
    // them all; these tests are about order and depths only.
    private static int _slot;

    private static float NextX() => Interlocked.Increment(ref _slot) * 2f;

    private static void World(SpriteBatch b, string tex, float depth) =>
        b.Draw(tex, NextX(), 0f, 1f, 1f, 0f, depth, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);

    private static void Gui(SpriteBatch b, string tex, float depth) =>
        b.DrawGui(tex, NextX(), 0f, 1f, 1f, 0f, depth, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);

    [Fact]
    public void World_SortsByDepthDescending_TiesKeepSubmissionOrder()
    {
        var b = NewBatch();
        World(b, "d0.2", 0.2f);
        World(b, "a0.5", 0.5f);
        World(b, "b0.5", 0.5f);
        World(b, "d0.1", 0.1f);

        var quads = b.Flush();

        Assert.Equal(new[] { "a0.5", "b0.5", "d0.2", "d0.1" }, quads.Select(q => q.Texture));
    }

    [Fact]
    public void Gui_AlwaysAfterWorld()
    {
        var b = NewBatch();
        Gui(b, "g0.9", 0.9f);
        World(b, "w0.1", 0.1f);
        Gui(b, "g0.05", 0.05f);
        World(b, "w0.3", 0.3f);

        var quads = b.Flush();

        Assert.Equal(new[] { "w0.3", "w0.1", "g0.9", "g0.05" }, quads.Select(q => q.Texture));
        Assert.Equal(
            new[] { SpriteSpace.World, SpriteSpace.World, SpriteSpace.Gui, SpriteSpace.Gui },
            quads.Select(q => q.Space));
    }

    [Fact]
    public void AssignedDepths_StrictlyDecreasingInsideZeroOne_For2000()
    {
        var b = NewBatch();
        for (var i = 0; i < 2000; i++)
        {
            // Mixed spaces and many equal depths.
            var depth = (i % 7) / 7f;
            if (i % 3 == 0)
            {
                Gui(b, "g" + i, depth);
            }
            else
            {
                World(b, "w" + i, depth);
            }
        }

        var quads = b.Flush();

        Assert.Equal(2000, quads.Count);
        for (var i = 0; i < quads.Count; i++)
        {
            Assert.True(quads[i].Depth > 0f && quads[i].Depth < 1f, $"depth {quads[i].Depth} at {i}");
            Assert.Equal((2000 - i) / 2001f, quads[i].Depth);
            if (i > 0)
            {
                Assert.True(quads[i].Depth < quads[i - 1].Depth, $"not decreasing at {i}");
            }
        }
    }

    [Fact]
    public void Flush_ClearsPending()
    {
        var b = NewBatch();
        World(b, "w", 0.5f);
        Assert.Single(b.Flush());
        Assert.Empty(b.Flush());
    }
}
