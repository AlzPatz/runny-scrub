using System.Numerics;
using StbImageSharp;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>The frame-capture png encoder, checked by decoding with StbImageSharp (Yak2D's own loader).</summary>
public class PngWriterTests
{
    [Fact]
    public void ThreeByTwoRgba_RoundTripsThroughStbImageSharp()
    {
        byte[] bytes =
        [
            255, 0, 0, 255,     0, 255, 0, 128,     0, 0, 255, 0,
            1, 2, 3, 4,         200, 100, 50, 255,  17, 34, 51, 68,
        ];

        var png = PngWriter.Encode(3, 2, bytes);
        var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);

        Assert.Equal(3, image.Width);
        Assert.Equal(2, image.Height);
        Assert.Equal(bytes, image.Data);
    }

    [Fact]
    public void Encode_RejectsWrongByteCount()
    {
        Assert.Throws<ArgumentException>(() => PngWriter.Encode(3, 2, new byte[23]));
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(1f, 255)]
    [InlineData(0.5f, 128)]
    [InlineData(-0.2f, 0)]
    [InlineData(1.3f, 255)]
    public void FloatToByte_RoundsAndClamps(float value, int expected)
    {
        Assert.Equal((byte)expected, PngWriter.FloatToByte(value));
    }

    [Fact]
    public void FloatToByte_NaNIsZero()
    {
        Assert.Equal((byte)0, PngWriter.FloatToByte(float.NaN));
    }

    [Fact]
    public void ToBytes_FloatAndVectorPixelsAgree()
    {
        float[] floats = [0f, 0.5f, 1f, 1.3f, -0.2f, 0.25f, 0.75f, 1f];
        Vector4[] vectors = [new(0f, 0.5f, 1f, 1.3f), new(-0.2f, 0.25f, 0.75f, 1f)];
        byte[] expected = [0, 128, 255, 255, 0, 64, 191, 255];

        Assert.Equal(expected, PngWriter.ToBytes(floats, 2, 1));
        Assert.Equal(expected, PngWriter.ToBytes(vectors, 2, 1));
    }
}
