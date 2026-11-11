using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

/// <summary><see cref="TuningFile.Load"/>: the overlay rules and one stderr line per rejection.</summary>
public class TuningFileTests
{
    private static (Tuning Result, string[] Lines) Load(string json, Tuning? baseline = null)
    {
        var err = new StringWriter();
        var result = TuningFile.Load(json, baseline ?? Tuning.Default, err);
        var lines = err.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.TrimEnd('\r'))
            .Where(l => l.Length > 0)
            .ToArray();
        return (result, lines);
    }

    [Fact]
    public void EmptyObject_GivesTheBaseline()
    {
        var (t, lines) = Load("{}");
        Assert.Equal(Tuning.Default, t);
        Assert.Empty(lines);
    }

    [Fact]
    public void EachField_OverridesOnlyItself()
    {
        var (gray, l1) = Load("{ \"grayscaleAmount\": 0.25 }");
        Assert.Equal(Tuning.Default with { GrayscaleAmount = 0.25 }, gray);
        Assert.Empty(l1);

        var (mean, l2) = Load("{ \"lightningMeanSeconds\": 12.5 }");
        Assert.Equal(Tuning.Default with { LightningMeanSeconds = 12.5 }, mean);
        Assert.Empty(l2);

        var (grav, l3) = Load("{ \"longJumpGravFactor\": 0.5 }");
        Assert.Equal(Tuning.Default with { LongJumpGravFactor = 0.5 }, grav);
        Assert.Empty(l3);
    }

    [Fact]
    public void LightningNull_SelectsTheOriginalRoll()
    {
        var (t, lines) = Load("{ \"lightningMeanSeconds\": null }");
        Assert.Null(t.LightningMeanSeconds);
        Assert.Equal(Tuning.Default with { LightningMeanSeconds = null }, t);
        Assert.Empty(lines);
    }

    [Fact]
    public void OutOfRange_KeepsTheBaselineField_AndWritesOneLineNamingIt()
    {
        var (t, lines) = Load("{ \"grayscaleAmount\": 1.5, \"longJumpGravFactor\": 0.5 }");
        Assert.Equal(Tuning.Default with { LongJumpGravFactor = 0.5 }, t);
        var line = Assert.Single(lines);
        Assert.Contains("grayscaleAmount", line);
        Assert.Contains("1.5", line);
        Assert.Contains("0..1", line);
    }

    [Fact]
    public void WrongType_KeepsTheBaselineField_AndWritesOneLineNamingIt()
    {
        var (t, lines) = Load("{ \"longJumpGravFactor\": \"0.5\" }");
        Assert.Equal(Tuning.Default, t);
        var line = Assert.Single(lines);
        Assert.Contains("longJumpGravFactor", line);

        // null is only accepted for the lightning mean.
        (t, lines) = Load("{ \"grayscaleAmount\": null }");
        Assert.Equal(Tuning.Default, t);
        Assert.Contains("grayscaleAmount", Assert.Single(lines));

        // A multi-line value is still one line.
        (t, lines) = Load("{ \"lightningMeanSeconds\": {\n \"a\": 1\n} }");
        Assert.Equal(Tuning.Default, t);
        Assert.Contains("lightningMeanSeconds", Assert.Single(lines));
    }

    [Fact]
    public void MalformedJson_GivesTheBaseline_AndOneLine()
    {
        var (t, lines) = Load("{ \"grayscaleAmount\": 0.5, ");
        Assert.Equal(Tuning.Default, t);
        Assert.Single(lines);

        (t, lines) = Load("[1, 2]");
        Assert.Equal(Tuning.Default, t);
        Assert.Single(lines);
    }

    [Fact]
    public void UnknownField_WritesOneLine_AndChangesNothing()
    {
        var (t, lines) = Load("{ \"rampSpeed\": 3 }");
        Assert.Equal(Tuning.Default, t);
        Assert.Contains("rampSpeed", Assert.Single(lines));
    }

    [Fact]
    public void Baseline_IsTheOneGiven()
    {
        var (t, lines) = Load("{ \"grayscaleAmount\": 0.5 }", Tuning.Original);
        Assert.Equal(Tuning.Original with { GrayscaleAmount = 0.5 }, t);
        Assert.Empty(lines);
    }
}
