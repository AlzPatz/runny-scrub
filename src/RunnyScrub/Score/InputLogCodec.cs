using System.Globalization;
using System.Text;

namespace RunnyScrub.Score;

/// <summary>
/// The <c>rle-left-held</c> input log: one left-held bit per fixed step ⇄ a run-length string.
/// </summary>
/// <remarks>
/// Format (assumption; the ticket names only the encoding): comma-separated decimal run lengths of alternating
/// state, the first run always "not held" (a log that starts held begins with <c>0,</c>); every run, including the
/// last, is written. The empty log is the empty string. 5000 steps held then 5000 released is <c>0,5000,5000</c>.
/// </remarks>
public static class InputLogCodec
{
    public const string Encoding = "rle-left-held";

    public static string Encode(IReadOnlyList<bool> leftHeldPerStep)
    {
        if (leftHeldPerStep.Count == 0)
        {
            return "";
        }

        var sb = new StringBuilder();
        var state = false;
        var run = 0;
        foreach (var held in leftHeldPerStep)
        {
            if (held != state)
            {
                Append(sb, run);
                state = held;
                run = 0;
            }

            run++;
        }

        Append(sb, run);
        return sb.ToString();
    }

    private static void Append(StringBuilder sb, int run)
    {
        if (sb.Length > 0)
        {
            sb.Append(',');
        }

        sb.Append(run.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Decodes <paramref name="data"/>; anything but the canonical form throws <see cref="FormatException"/>.</summary>
    public static bool[] Decode(string data)
    {
        if (data.Length == 0)
        {
            return [];
        }

        var tokens = data.Split(',');
        var runs = new int[tokens.Length];
        long total = 0;
        for (var i = 0; i < tokens.Length; i++)
        {
            if (!int.TryParse(tokens[i], NumberStyles.None, CultureInfo.InvariantCulture, out var run))
            {
                throw new FormatException($"input log: bad run length '{tokens[i]}' at {i}");
            }

            // Only the leading not-held run may be empty, and only when a held run follows it.
            if (run == 0 && (i != 0 || tokens.Length == 1))
            {
                throw new FormatException($"input log: empty run at {i}");
            }

            runs[i] = run;
            total += run;
            if (total > Array.MaxLength)
            {
                throw new FormatException("input log: too long");
            }
        }

        var bits = new bool[total];
        var pos = 0;
        for (var i = 0; i < runs.Length; i++)
        {
            var held = i % 2 == 1;
            if (held)
            {
                Array.Fill(bits, true, pos, runs[i]);
            }

            pos += runs[i];
        }

        return bits;
    }
}
