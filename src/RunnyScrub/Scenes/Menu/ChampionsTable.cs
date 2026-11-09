using System.Globalization;
using RunnyScrub.Graphics;
using RunnyScrub.Score;

namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// View Champions' rows (T15): the board's top entries in the highscore box. The JS box was empty (its content draw,
/// <c>director.js:1415-1417</c>, is "Nothing for now"), so the layout is the planner's, not the JS's (provisional).
/// </summary>
public static class ChampionsTable
{
    /// <summary>The rows' font (the director's text box font).</summary>
    public const string Font = "minstrel_36";

    /// <summary>The rows' text size.</summary>
    public const double Size = 36.0;

    /// <summary>How many entries are drawn.</summary>
    public const int Rows = 10;

    /// <summary>Shown for an empty name.</summary>
    public const string Missing = "---";

    // Planner's layout (provisional): the first line top 16 px below the box's top edge (y 160 for the director's box),
    // 36 px per row, columns 16 px in from the box's edges (x 334..731). The tenth row ends at
    // 160 + 16 + 9·36 + 36 = 536, inside the box's bottom at 558.
    public const double FirstRowTop = 16.0;
    public const double RowStep = 36.0;
    public const double ColumnInset = 16.0;

    /// <summary>
    /// Draws up to <see cref="Rows"/> rows of "rank. name" (left) and the score (right) in <paramref name="box"/>'s
    /// table rectangle, at <see cref="MenuStyle.TextboxTxtDepth"/> (nearer than the box's
    /// <see cref="MenuStyle.TextboxBgDepth"/>) in the box's <see cref="MenuTextbox.ColTxt"/>.
    /// </summary>
    public static void Draw(StepDrawList draw, MenuTextbox box, IReadOnlyList<ScoreEntry> top)
    {
        var c = box.ColTxt;
        var y0 = box.TableDisplayY - (0.5 * box.TableDisplayH);
        var left = box.TableDisplayX - (0.5 * box.TableDisplayW) + ColumnInset;
        var right = box.TableDisplayX + (0.5 * box.TableDisplayW) - ColumnInset;

        var i = 0;
        foreach (var entry in top.Take(Rows))
        {
            var y = y0 + FirstRowTop + (RowStep * i);
            var name = string.IsNullOrEmpty(entry.Name) ? Missing : entry.Name;
            Text(draw, Number(i + 1) + ". " + name, left, y, Justify.Left, c);
            Text(draw, Number(entry.Score), right, y, Justify.Right, c);
            i++;
        }
    }

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static void Text(StepDrawList draw, string s, double x, double y, Justify justify, Col4 c) =>
        draw.DrawGuiString(s, Font, (float)Size, (float)x, (float)y, (float)MenuStyle.TextboxTxtDepth, justify,
            (float)c.R, (float)c.G, (float)c.B, (float)c.A);
}
