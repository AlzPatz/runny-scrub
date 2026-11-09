using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>
/// The end table (A9, the JS's empty <c>draw_EndGame_HighScoreTableContent</c>, <c>director.js:1415-1417</c>) as
/// <see cref="StepDrawList"/> requests: minstrel_36 size 36 at depth 0.45 inside the director's table box (centre
/// (532.5, 359), 397×398, so x 334..731 and y 160..558).
/// </summary>
public class EndGameTableTests
{
    // The text box's col_txt (director.js:97).
    private static readonly Col4 Txt = new(0.0, 0.8, 0.8, 0.8);

    private static ScoreEntry Entry(string name, int score) =>
        new(name, score, 1.0, 2.0, 3, "t-" + name, DateTimeOffset.UnixEpoch);

    private static TextRequest Text(string s, double x, double y, Justify j, Col4 c) =>
        MenuRequests.Text(s, "minstrel_36", 36.0, x, y, 0.45, j, c);

    [Fact]
    public void TheDirectorsTableBox_Is397By398_At532Point5_359()
    {
        var box = Directors.Create().Textbox;
        Assert.Equal(532.5, box.TableDisplayX);
        Assert.Equal(359.0, box.TableDisplayY);
        Assert.Equal(397.0, box.TableDisplayW);
        Assert.Equal(398.0, box.TableDisplayH);
        Assert.Equal(Txt, box.ColTxt);
    }

    [Fact]
    public void Draw_AtFullFraction_ScoreBestChampionsAndFiveRows()
    {
        var box = Directors.Create().Textbox;
        var best = Entry("me", 2500);
        var top = new List<ScoreEntry>
        {
            Entry("alpha", 5000), Entry("bravo", 4000), Entry("charlie", 3000), Entry("delta", 2500), Entry("echo", 2093),
            Entry("foxtrot", 10),
        };
        var list = new StepDrawList();

        EndGameTable.Draw(list, 1.0, box, new EndGameTable(2093, best, top));

        Assert.Equal<SceneRequest>(
            new SceneRequest[]
            {
                Text("SCORE 2093", 532.5, 172.0, Justify.Centre, Txt),
                Text("BEST 2500", 532.5, 212.0, Justify.Centre, Txt),
                Text("CHAMPIONS", 532.5, 262.0, Justify.Centre, Txt),
                Text("1. alpha", 350.0, 302.0, Justify.Left, Txt),
                Text("5000", 715.0, 302.0, Justify.Right, Txt),
                Text("2. bravo", 350.0, 342.0, Justify.Left, Txt),
                Text("4000", 715.0, 342.0, Justify.Right, Txt),
                Text("3. charlie", 350.0, 382.0, Justify.Left, Txt),
                Text("3000", 715.0, 382.0, Justify.Right, Txt),
                Text("4. delta", 350.0, 422.0, Justify.Left, Txt),
                Text("2500", 715.0, 422.0, Justify.Right, Txt),
                Text("5. echo", 350.0, 462.0, Justify.Left, Txt),
                Text("2093", 715.0, 462.0, Justify.Right, Txt),
            },
            list.Requests);
    }

    [Fact]
    public void Draw_NoBest_EmptyName_FewerRows_HalfFraction()
    {
        var box = Directors.Create().Textbox;
        var list = new StepDrawList();
        var half = Txt.Scale(0.5);

        EndGameTable.Draw(list, 0.5, box, new EndGameTable(0, null, new List<ScoreEntry> { Entry("", 7) }));

        Assert.Equal<SceneRequest>(
            new SceneRequest[]
            {
                Text("SCORE 0", 532.5, 172.0, Justify.Centre, half),
                Text("BEST ---", 532.5, 212.0, Justify.Centre, half),
                Text("CHAMPIONS", 532.5, 262.0, Justify.Centre, half),
                Text("1. ---", 350.0, 302.0, Justify.Left, half),
                Text("7", 715.0, 302.0, Justify.Right, half),
            },
            list.Requests);
    }

    [Fact]
    public void Draw_TheFractionIsClampedTo0And1()
    {
        var box = Directors.Create().Textbox;
        var over = new StepDrawList();
        var under = new StepDrawList();
        var table = new EndGameTable(1, null, new List<ScoreEntry>());

        EndGameTable.Draw(over, 1.7, box, table);
        EndGameTable.Draw(under, -0.3, box, table);

        var o = Assert.IsType<TextRequest>(over.Requests[0]);
        Assert.Equal((float)0.8, o.A);
        var u = Assert.IsType<TextRequest>(under.Requests[0]);
        Assert.Equal(0f, u.A);
        Assert.Equal(3, over.Requests.Count);
    }

    [Fact]
    public void Director_TableContent_DrawsTheTableInItsTextbox()
    {
        var director = Directors.Create();
        var direct = new StepDrawList();
        var viaDirector = new StepDrawList();
        var table = new EndGameTable(12, Entry("x", 34), new List<ScoreEntry> { Entry("y", 56) });

        EndGameTable.Draw(direct, 0.25, director.Textbox, table);
        director.DrawEndGameHighScoreTableContent(viaDirector, 0.25, table);

        Assert.Equal<SceneRequest>(direct.Requests, viaDirector.Requests);
    }
}
