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

    [Theory]
    [InlineData("rampSeconds", 300.0)]
    [InlineData("difficultyStart", 0.1)]
    [InlineData("difficultyMax", 0.7)]
    [InlineData("speedStart", 400.0)]
    [InlineData("speedMax", 650.0)]
    [InlineData("upJumpCapFraction", 0.75)]
    [InlineData("rampExponent", 1.0)]
    public void EachRampField_OverridesOnlyItself(string name, double value)
    {
        var json = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{{ \"{name}\": {value} }}");
        var (t, lines) = Load(json);
        Assert.Empty(lines);
        Assert.Equal(WithField(Tuning.Default, name, value), t);
        Assert.NotEqual(Tuning.Default, t);
    }

    [Theory]
    [InlineData("rampSeconds", "10", "0, or 30..3600")]
    [InlineData("rampSeconds", "5000", "0, or 30..3600")]
    [InlineData("rampSeconds", "-1", "0, or 30..3600")]
    [InlineData("difficultyStart", "-0.1", "0..0.8")]
    [InlineData("difficultyMax", "1.5", "0..0.8")]
    [InlineData("difficultyMax", "0.9", "0..0.8")]
    [InlineData("speedStart", "200", "300..700")]
    [InlineData("speedMax", "800", "300..700")]
    [InlineData("upJumpCapFraction", "0.4", "0.5..1")]
    [InlineData("rampExponent", "3", "0.25..2")]
    public void RampField_OutOfRange_KeepsTheBaseline_AndWritesOneLineNamingIt(string name, string raw, string range)
    {
        var (t, lines) = Load($"{{ \"{name}\": {raw} }}");
        Assert.Equal(Tuning.Default, t);
        var line = Assert.Single(lines);
        Assert.Contains(name, line);
        Assert.Contains(raw, line);
        Assert.Contains(range, line);
    }

    [Theory]
    [InlineData("0", 0.0)]
    [InlineData("30", 30.0)]
    [InlineData("3600", 3600.0)]
    public void RampSeconds_ZeroOrTheRangeIsAccepted(string raw, double expected)
    {
        var (t, lines) = Load($"{{ \"rampSeconds\": {raw} }}");
        Assert.Empty(lines);
        Assert.Equal(Tuning.Default with { RampSeconds = expected }, t);
    }

    [Fact]
    public void MaxBelowStart_KeepsTheBaselinePair_WithOneLineNamingBoth()
    {
        var (t, lines) = Load("{ \"difficultyStart\": 0.3, \"difficultyMax\": 0.2 }");
        Assert.Equal(Tuning.Default, t);
        var line = Assert.Single(lines);
        Assert.Contains("difficultyMax", line);
        Assert.Contains("difficultyStart", line);

        (t, lines) = Load("{ \"speedStart\": 500, \"speedMax\": 450, \"rampSeconds\": 60 }");
        // The other field still applies; only the speed pair keeps the baseline.
        Assert.Equal(Tuning.Default with { RampSeconds = 60 }, t);
        line = Assert.Single(lines);
        Assert.Contains("speedMax", line);
        Assert.Contains("speedStart", line);

        // Raising the start above the baseline's max alone is a max below the start as well.
        (t, lines) = Load("{ \"speedStart\": 650 }");
        Assert.Equal(Tuning.Default, t);
        Assert.Contains("speedMax", Assert.Single(lines));

        // Equal is allowed (a flat ramp).
        (t, lines) = Load("{ \"difficultyMax\": 0.3 }");
        Assert.Empty(lines);
        Assert.Equal(Tuning.Default with { DifficultyMax = 0.3 }, t);
    }

    private static Tuning WithField(Tuning t, string name, double v) => name switch
    {
        "rampSeconds" => t with { RampSeconds = v },
        "difficultyStart" => t with { DifficultyStart = v },
        "difficultyMax" => t with { DifficultyMax = v },
        "speedStart" => t with { SpeedStart = v },
        "speedMax" => t with { SpeedMax = v },
        "upJumpCapFraction" => t with { UpJumpCapFraction = v },
        "rampExponent" => t with { RampExponent = v },
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    [Fact]
    public void Baseline_IsTheOneGiven()
    {
        var (t, lines) = Load("{ \"grayscaleAmount\": 0.5 }", Tuning.Original);
        Assert.Equal(Tuning.Original with { GrayscaleAmount = 0.5 }, t);
        Assert.Empty(lines);
    }
}
