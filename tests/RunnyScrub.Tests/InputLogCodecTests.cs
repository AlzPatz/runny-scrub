using System.Text;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>The rle-left-held input log codec.</summary>
public class InputLogCodecTests
{
    // Test data only; the app sources never use the .NET random class.
    private static bool[] RandomBits(int length, int seed)
    {
        var rng = new Random(seed);
        var bits = new bool[length];
        // Runs of random length, so the log looks like held/released stretches rather than noise.
        var pos = 0;
        var state = rng.Next(2) == 1;
        while (pos < length)
        {
            var run = Math.Min(length - pos, 1 + rng.Next(rng.Next(2) == 0 ? 3 : 120));
            Array.Fill(bits, state, pos, run);
            pos += run;
            state = !state;
        }

        return bits;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(59)]
    [InlineData(60)]
    [InlineData(1000)]
    [InlineData(20000)]
    public void RandomBits_RoundTrip(int length)
    {
        for (var seed = 1; seed <= 4; seed++)
        {
            var bits = RandomBits(length, seed * 7919 + length);
            Assert.Equal(bits, InputLogCodec.Decode(InputLogCodec.Encode(bits)));
        }
    }

    [Fact]
    public void RandomLengths_RoundTrip()
    {
        var rng = new Random(20261109);
        for (var i = 0; i < 20; i++)
        {
            var length = rng.Next(0, 20001);
            var bits = RandomBits(length, i);
            Assert.Equal(bits, InputLogCodec.Decode(InputLogCodec.Encode(bits)));
        }
    }

    [Fact]
    public void Noise_RoundTrips()
    {
        var rng = new Random(42);
        var bits = Enumerable.Range(0, 20000).Select(_ => rng.Next(2) == 1).ToArray();
        Assert.Equal(bits, InputLogCodec.Decode(InputLogCodec.Encode(bits)));
    }

    [Fact]
    public void TenThousandSteps_HeldThenReleased_IsUnder64Bytes()
    {
        var bits = Enumerable.Repeat(true, 5000).Concat(Enumerable.Repeat(false, 5000)).ToArray();
        var data = InputLogCodec.Encode(bits);

        Assert.Equal("0,5000,5000", data);
        Assert.True(Encoding.UTF8.GetByteCount(data) < 64, $"'{data}' is {Encoding.UTF8.GetByteCount(data)} bytes");
        Assert.Equal(bits, InputLogCodec.Decode(data));
    }

    [Fact]
    public void EmptyLog_IsEmptyString()
    {
        Assert.Equal("", InputLogCodec.Encode([]));
        Assert.Empty(InputLogCodec.Decode(""));
    }

    [Fact]
    public void StartsReleased_HasNoLeadingZero()
    {
        Assert.Equal("2,1", InputLogCodec.Encode([false, false, true]));
        Assert.Equal("0,1", InputLogCodec.Encode([true]));
    }

    [Theory]
    [InlineData("x")]
    [InlineData("1,,2")]
    [InlineData("1,0,2")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData(" 1")]
    [InlineData("1,")]
    public void BadData_Throws(string data) => Assert.Throws<FormatException>(() => InputLogCodec.Decode(data));
}
