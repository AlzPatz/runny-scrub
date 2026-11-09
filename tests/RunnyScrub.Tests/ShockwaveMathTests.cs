using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="ShockwaveMath"/>, the CPU twin of <c>shockwaveonly.frag:13-17</c> / <c>ppMax.frag:83-87</c> with the y
/// term negated for yak2d's top-down FTex.
/// </summary>
public class ShockwaveMathTests
{
    [Fact]
    public void Grey05_NoShift()
    {
        var (u, v) = ShockwaveMath.Displace(0.5, 0.5, (0.5, 0.5, 0.5, 1.0));
        Assert.Equal(0.5, u, 1e-12);
        Assert.Equal(0.5, v, 1e-12);
    }

    [Fact]
    public void Bg11_ShiftsPlusX_MinusY_InFTexSpace()
    {
        var (u, v) = ShockwaveMath.Displace(0.5, 0.5, (R: 0.0, G: 1.0, B: 1.0, A: 1.0));
        Assert.Equal(0.51, u, 1e-12);
        Assert.Equal(0.49, v, 1e-12);
    }

    [Fact]
    public void UsesBlueForX_GreenForY()
    {
        // Red is ignored; blue 1 shifts x, green .5 leaves y.
        var (u, v) = ShockwaveMath.Displace(0.5, 0.5, (1.0, 0.5, 1.0, 1.0));
        Assert.Equal(0.51, u, 1e-12);
        Assert.Equal(0.5, v, 1e-12);
    }

    [Fact]
    public void DisplacedUv_IsClampedToTheHalfTexel()
    {
        var (u, _) = ShockwaveMath.Displace(0.999, 0.5, (0.5, 0.5, 1.0, 1.0));
        Assert.Equal(1.0 - (0.5 / 800.0), u, 1e-12);

        // Green 0 pushes v up by +0.01 in FTex space: past the bottom edge, clamped.
        var (_, v) = ShockwaveMath.Displace(0.5, 0.999, (0.5, 0.0, 0.5, 1.0));
        Assert.Equal(1.0 - (0.5 / 600.0), v, 1e-12);
    }
}
