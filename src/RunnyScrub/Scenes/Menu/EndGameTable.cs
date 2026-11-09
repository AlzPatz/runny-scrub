using System.Globalization;
using RunnyScrub.Graphics;
using RunnyScrub.Score;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// What the end screen's table shows (A9; the JS's <c>draw_EndGame_HighScoreTableContent</c>, <c>director.js:1415-1417</c>,
/// was empty): this run's score, the install's personal best (null: none) and the board's top entries.
/// </summary>
public sealed record EndGameTable(int RunScore, ScoreEntry? PersonalBest, IReadOnlyList<ScoreEntry> Top)
{
    /// <summary>The table's font (the director's text box font).</summary>
    public const string Font = "minstrel_36";

    /// <summary>The table's text size.</summary>
    public const double Size = 36.0;

    /// <summary>The text depth: nearer than the box's literal 0.5 (a smaller depth draws on top).</summary>
    public const double TextDepth = 0.45;

    /// <summary>How many rows of <see cref="Top"/> are drawn.</summary>
    public const int Rows = 5;

    /// <summary>Shown for a missing personal best or an empty name.</summary>
    public const string Missing = "---";

    // A9 layout (planner's numbers, provisional): line tops measured from the box's top edge (y 160 for the director's
    // box), and the row columns inset from its left/right edges (x 334..731). Every line is 36 px high; the last row
    // ends at 160 + 142 + 4·40 + 36 = 498, inside the box's bottom at 558.
    private const double ScoreTop = 12.0;
    private const double BestTop = 52.0;
    private const double ChampionsTop = 102.0;
    private const double FirstRowTop = 142.0;
    private const double RowStep = 40.0;
    private const double ColumnInset = 16.0;

    /// <summary>
    /// Draws the table in <paramref name="box"/>'s table rectangle: "SCORE n" and "BEST n" (or "BEST ---") and
    /// "CHAMPIONS" centred, then up to <see cref="Rows"/> rows of "rank. name" left and the score right. The colour is
    /// the box's <see cref="MenuTextbox.ColTxt"/> scaled by <paramref name="fraction"/> clamped to [0, 1]
    /// (<c>game_end_stats_update</c>'s fraction: a 1 s fade in, then steady).
    /// </summary>
    public static void Draw(StepDrawList draw, double fraction, MenuTextbox box, EndGameTable table)
    {
        var c = box.ColTxt.Scale(Math.Clamp(fraction, 0.0, 1.0));
        var top = box.TableDisplayY - (0.5 * box.TableDisplayH);
        var left = box.TableDisplayX - (0.5 * box.TableDisplayW) + ColumnInset;
        var right = box.TableDisplayX + (0.5 * box.TableDisplayW) - ColumnInset;
        var cx = box.TableDisplayX;

        Text(draw, "SCORE " + Number(table.RunScore), cx, top + ScoreTop, Justify.Centre, c);
        Text(draw, "BEST " + (table.PersonalBest is { } best ? Number(best.Score) : Missing), cx, top + BestTop,
            Justify.Centre, c);
        Text(draw, "CHAMPIONS", cx, top + ChampionsTop, Justify.Centre, c);

        var i = 0;
        foreach (var entry in table.Top.Take(Rows))
        {
            var y = top + FirstRowTop + (RowStep * i);
            var name = string.IsNullOrEmpty(entry.Name) ? Missing : entry.Name;
            Text(draw, Number(i + 1) + ". " + name, left, y, Justify.Left, c);
            Text(draw, Number(entry.Score), right, y, Justify.Right, c);
            i++;
        }
    }

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static void Text(StepDrawList draw, string s, double x, double y, Justify justify, Col4 c) =>
        draw.DrawGuiString(s, Font, (float)Size, (float)x, (float)y, (float)TextDepth, justify,
            (float)c.R, (float)c.G, (float)c.B, (float)c.A);
}
