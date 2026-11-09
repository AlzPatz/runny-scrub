using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;

namespace RunnyScrub.Tests;

/// <summary>
/// The scrambled title's RNG use (<c>menu_titletext.js:18-49</c>, draws at <c>:30</c> and <c>:46</c>) pinned to the
/// reference trace (asset a-f1b0c32f32aa0209 v3, <c>trace/trace.jsonl</c>): f=388 ends with global state 3241735191;
/// f=389 draws 25 from menu_titletext.js and 185 from environment.js and ends at 1323499281 (the director runs before
/// the environment, <c>mainscreen.js:172</c>). f=486 ends at 1467051579; f=487 draws 48 + 184 and ends at 1188557891.
/// </summary>
public class MenuTitleTextTests
{
    private static readonly Col4 Col = new(0.9, 0.9, 0.9, 0.9);

    private static CountingRandom At(uint state) => new(new Mulberry32(0) { State = state });

    [Fact]
    public void Title_DrawsLikeTheTraceFrame389()
    {
        var rng = At(3241735191u);
        var title = new MenuTitleText(rng, "snappy_64", 64.0, "TITLE", 250, 60, Col);

        Assert.Equal(25, rng.Calls);
        for (var i = 0; i < 185; i++)
        {
            rng.NextDouble();
        }

        Assert.Equal(1323499281u, rng.State);
        AssertRndCharsRules(title);
    }

    [Fact]
    public void HighscoreTable_DrawsLikeTheTraceFrame487()
    {
        // The director's title is built once (with "TITLE") and re-texted later; build it on the counted stream, then
        // put the stream at the f=486 state so only the SetText draws are measured.
        var rng = At(0u);
        var title = new MenuTitleText(rng, "snappy_64", 64.0, "TITLE", 250, 60, Col);
        rng.State = 1467051579u;
        var before = rng.Calls;

        title.SetText("HIGHSCORE TABLE");

        Assert.Equal(48, rng.Calls - before);
        for (var i = 0; i < 184; i++)
        {
            rng.NextDouble();
        }

        Assert.Equal(1188557891u, rng.State);
        Assert.Equal("HIGHSCORE TABLE", title.Text);
        AssertRndCharsRules(title);
    }

    [Fact]
    public void Draw_RevealsLettersAndOneScrambledLetter()
    {
        var title = new MenuTitleText(At(3241735191u), "snappy_64", 64.0, "TITLE", 250, 60, Col);

        var draw = new StepDrawList();
        title.Draw(draw, 0.5);
        var half = Assert.IsType<TextRequest>(Assert.Single(draw.Requests));
        Assert.Equal("TI" + "TITLE"[title.RndChars[7]], half.Text);
        Assert.True(half.Gui);
        Assert.Equal("snappy_64", half.Font);
        Assert.Equal(64f, half.Size);
        Assert.Equal((250f, 60f), (half.X, half.Y));
        Assert.Equal(Justify.Left, half.Justify);
        Assert.Equal((float)0.79, half.Depth);
        Assert.Equal(((float)0.9, (float)0.9, (float)0.9, (float)0.9), (half.R, half.G, half.B, half.A));

        draw.Clear();
        title.Draw(draw, 1.0);
        var full = Assert.IsType<TextRequest>(Assert.Single(draw.Requests));
        Assert.Equal("TITLE", full.Text);
        Assert.Equal(Justify.Left, full.Justify);
        Assert.Equal((float)0.79, full.Depth);
    }

    [Fact]
    public void Draw_DrawsNoRandom()
    {
        var rng = At(3241735191u);
        var title = new MenuTitleText(rng, "snappy_64", 64.0, "TITLE", 250, 60, Col);
        var calls = rng.Calls;
        var draw = new StepDrawList();
        foreach (var f in new[] { 0.0, 0.1, 0.5, 0.99, 1.0 })
        {
            title.Draw(draw, f);
        }

        Assert.Equal(calls, rng.Calls);
    }

    private static void AssertRndCharsRules(MenuTitleText title)
    {
        var text = title.Text;
        var r = title.RndChars;
        Assert.Equal(3 * text.Length, r.Count);
        Assert.All(r, v => Assert.InRange(v, 0, text.Length - 1));
        for (var i = 1; i < r.Count; i++)
        {
            Assert.NotEqual(r[i - 1], r[i]);
        }

        // letcount reaches 3 at i = 2, 5, 8, …: that entry's letter differs from letter k being revealed.
        for (var k = 0; 3 * k + 2 < r.Count; k++)
        {
            Assert.NotEqual(text[k], text[r[(3 * k) + 2]]);
        }
    }
}
