using System.Collections;
using RunnyScrub.Engine;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>
/// The port's mulberry32 against a literal int32 transcription of the reference harness's JS
/// (a-f1b0c32f32aa0209 <c>tool/harness.js:46-52</c>), its seed switch, and the ban on the .NET random class.
/// </summary>
public class Mulberry32Tests
{
    // Math.imul: the low 32 bits of the signed product.
    private static int Imul(int a, int b) => unchecked((int)((long)a * b));

    // x >>> n on a JS int32.
    private static int Ushr(int x, int n) => (int)((uint)x >> n);

    // s = s + 0x6D2B79F5 | 0; t = imul(s ^ s>>>15, 1|s); t = (t + imul(t ^ t>>>7, 61|t)) ^ t;
    // return ((t ^ t>>>14)>>>0)/4294967296
    private static double Js(ref int s)
    {
        s = unchecked(s + 0x6D2B79F5);
        int t = Imul(s ^ Ushr(s, 15), 1 | s);
        t = unchecked(t + Imul(t ^ Ushr(t, 7), 61 | t)) ^ t;
        return (uint)(t ^ Ushr(t, 14)) / 4294967296.0;
    }

    [Fact]
    public void Seed12345_FirstFive_MatchTheJsTranscription()
    {
        var rng = new Mulberry32(12345);
        var s = 12345;
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(Js(ref s), rng.NextDouble());
        }
    }

    [Fact]
    public void Seed12345_FirstValue_IsPinned()
    {
        // Worked by hand from the JS ops: s = 0x6D2BAA2E, t = 0x4CFD0037, t = 0xFACC93F7, out = 0xFACF78C5.
        var rng = new Mulberry32(12345);
        Assert.Equal(12345u, rng.State);

        var first = rng.NextDouble();

        Assert.Equal(4207900869.0 / 4294967296.0, first);
        Assert.Equal(4207900869u, (uint)(first * 4294967296.0));
        Assert.Equal(1831578158u, rng.State);
    }

    [Fact]
    public void State_RoundTrips()
    {
        var rng = new Mulberry32(12345);
        for (var i = 0; i < 3; i++)
        {
            rng.NextDouble();
        }

        var saved = rng.State;
        var first = Enumerable.Range(0, 5).Select(_ => rng.NextDouble()).ToArray();

        rng.State = saved;
        var replay = Enumerable.Range(0, 5).Select(_ => rng.NextDouble()).ToArray();

        Assert.Equal(first, replay);
    }

    [Fact]
    public void SameSeed_SameSequence_AllInZeroOne()
    {
        IRandomSource a = new Mulberry32(987654321);
        IRandomSource b = new Mulberry32(987654321);
        for (var i = 0; i < 100; i++)
        {
            var x = a.NextDouble();
            Assert.Equal(x, b.NextDouble());
            Assert.True(x >= 0.0 && x < 1.0, $"value {x} outside [0, 1)");
        }
    }

    [Theory]
    [InlineData("12345", 12345u)]
    [InlineData("4294967295", 4294967295u)]
    [InlineData(" 7 ", 7u)]
    public void SeedSettings_ParsesDecimalUint(string value, uint expected)
    {
        var env = new Hashtable { [SeedSettings.Key] = value };
        Assert.Equal(expected, SeedSettings.Parse(env).Seed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("4294967296")]
    [InlineData("0x10")]
    public void SeedSettings_InvalidOrUnset_IsNull(string? value)
    {
        var env = new Hashtable();
        if (value is not null)
        {
            env[SeedSettings.Key] = value;
        }

        Assert.Null(SeedSettings.Parse(env).Seed);
    }

    [Fact]
    public void SeedSettings_KeyIsRunnySeed() => Assert.Equal("RUNNY_SEED", SeedSettings.Key);

    [Fact]
    public void Sources_UseNoDotNetRandom()
    {
        var src = Path.Combine(RepoRoot.Find(), "src");
        var hits = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f =>
            {
                var parts = Path.GetRelativePath(src, f).Split(Path.DirectorySeparatorChar);
                return !parts.Contains("bin") && !parts.Contains("obj");
            })
            .Where(f =>
            {
                var text = File.ReadAllText(f);
                return text.Contains("new Random(", StringComparison.Ordinal)
                    || text.Contains("System.Random", StringComparison.Ordinal);
            })
            .ToList();

        Assert.Empty(hits);
    }
}
