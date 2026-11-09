using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="CrtMesh"/> against the test's own transcription of <c>graphics.js:1871-2033</c> (the vertices) and
/// <c>:1332-1357</c> (the indices), with the <see cref="CrtParameters.Default"/> constants (curvature .18, edge
/// curvature .28, depth 100, 100 divisions).
/// </summary>
public class CrtMeshTests
{
    private static readonly CrtParameters P = CrtParameters.Default;

    private const int Divs = 100;

    // graphics.js:1891-1986 transcribed for grid vertex (h, v): returns the scaled position before the float store.
    private static (double X, double Y, double Z, double Tx) JsVertex(int h, int v)
    {
        var range = Math.PI * 0.18;
        var half = 0.5 * range;
        var xMin = Math.Sin(0.5 * Math.PI) * Math.Sin(-half);
        var yMax = Math.Cos((0.5 * Math.PI) - half);
        var xMax = Math.Sin(0.5 * Math.PI) * Math.Sin(half);
        var yMin = Math.Cos((0.5 * Math.PI) + half);
        var xScalar = 1.0 / (xMax - xMin);
        var yScalar = 1.0 / (yMax - yMin);
        var r = 0.5 * 0.28;

        var fx = h / (double)(Divs - 1);
        var fy = v / (double)(Divs - 1);
        if (fy <= r)
        {
            var adjacent = r - fy;
            var delta = r - Math.Sqrt((r * r) - (adjacent * adjacent));
            fx = delta + (fx * (1.0 - (2.0 * delta)));
        }

        if (fy > 1.0 - r)
        {
            var adjacent = r - (1.0 - fy);
            var delta = r - Math.Sqrt((r * r) - (adjacent * adjacent));
            fx = delta + (fx * (1.0 - (2.0 * delta)));
        }

        var hAngle = -half + (fx * range);
        var vAngle = (0.5 * Math.PI) - half + (fy * range);
        var z = Math.Sin(vAngle) * Math.Cos(hAngle) * 100.0;
        var x = Math.Sin(vAngle) * Math.Sin(hAngle) * xScalar;
        var y = Math.Cos(vAngle) * yScalar;
        return (x, y, z, fx);
    }

    [Fact]
    public void Build_Is58806Vertices_InTheJsIndexOrder_Scaled()
    {
        var grid = CrtMesh.Grid(P);
        var list = CrtMesh.Build(P);

        Assert.Equal(Divs * Divs, grid.Length);
        // 99 x 99 cells, two triangles each.
        Assert.Equal(58806, list.Length);

        var scale = new Vector3(800f, 600f, 1f);

        // graphics.js:1341-1352 for cell (v 0, h 0): b+h, b+h+1, n+h, n+h, b+h+1, n+h+1 with b = 0, n = 100.
        var first = new[] { 0, 1, 100, 100, 1, 101 };
        // The last cell (v 98, h 98): b = 9800, n = 9900.
        var last = new[] { 9898, 9899, 9998, 9998, 9899, 9999 };
        for (var i = 0; i < 6; i++)
        {
            AssertScaled(grid[first[i]], list[i], scale);
            AssertScaled(grid[last[i]], list[list.Length - 6 + i], scale);
        }

        // The second cell continues along the row: (b+1, b+2, n+1, ...).
        AssertScaled(grid[1], list[6], scale);
        AssertScaled(grid[2], list[7], scale);
        AssertScaled(grid[101], list[8], scale);

        Assert.Equal(new[] { 0, 1, 100, 100, 1, 101 }, CrtMesh.Indices(Divs).Take(6).ToArray());
        Assert.Equal(58806, CrtMesh.Indices(Divs).Length);
    }

    private static void AssertScaled(CrtVertex grid, CrtVertex built, Vector3 scale)
    {
        Assert.Equal(grid.Position * scale, built.Position);
        // Normals and texture coordinates are not scaled.
        Assert.Equal(grid.Normal, built.Normal);
        Assert.Equal(grid.TexCoord, built.TexCoord);
    }

    [Fact]
    public void Centre_IsAtDepth_AndInnermostVerticesMirror()
    {
        // A 100 x 100 grid has no vertex at frac 0.5; the surface map at (0.5, 0.5) is the centre point.
        var (position, normal) = CrtMesh.Surface(0.5, 0.5, P);
        Assert.Equal(0.0, position.X, 1e-12);
        Assert.Equal(0.0, position.Y, 1e-12);
        Assert.Equal(100.0, position.Z, 1e-12);
        Assert.Equal(0.0, normal.X, 1e-12);
        Assert.Equal(0.0, normal.Y, 1e-12);
        Assert.Equal(1.0, normal.Z, 1e-12);

        var grid = CrtMesh.Grid(P);
        var topLeft = grid[(49 * Divs) + 49].Position;
        var topRight = grid[(49 * Divs) + 50].Position;
        var bottomLeft = grid[(50 * Divs) + 49].Position;
        var bottomRight = grid[(50 * Divs) + 50].Position;

        // Mirror symmetric about x = 0 and y = 0 (float storage: tolerance of a few float ulps at these magnitudes).
        Assert.Equal(-topLeft.X, topRight.X, 1e-6f);
        Assert.Equal(topLeft.Y, topRight.Y, 1e-6f);
        Assert.Equal(-topLeft.Y, bottomLeft.Y, 1e-6f);
        Assert.Equal(topLeft.X, bottomLeft.X, 1e-6f);
        Assert.Equal(-topLeft.X, bottomRight.X, 1e-6f);
        Assert.Equal(-topLeft.Y, bottomRight.Y, 1e-6f);
        Assert.True(topLeft.X < 0f && topLeft.Y > 0f, $"top-left inner vertex at {topLeft}");

        foreach (var p in new[] { topLeft, topRight, bottomLeft, bottomRight })
        {
            Assert.True(p.Z < 100f, $"inner vertex z {p.Z} not below the centre depth");
            Assert.Equal(topLeft.Z, p.Z, 1e-4f);
        }
    }

    [Fact]
    public void Corners_MatchTheJs_AndSitInsideTheCornerRadius()
    {
        var grid = CrtMesh.Grid(P);
        var limit = (0.5 - 0.14) * 800.0;

        foreach (var (h, v) in new[] { (0, 0), (99, 0), (0, 99), (99, 99) })
        {
            var js = JsVertex(h, v);
            var vertex = grid[(v * Divs) + h];

            // Float32Array storage of the JS doubles.
            Assert.Equal((float)js.X, vertex.Position.X, 1e-5f);
            Assert.Equal((float)js.Y, vertex.Position.Y, 1e-5f);
            Assert.Equal((float)js.Z, vertex.Position.Z, 1e-4f);
            Assert.Equal((float)js.Tx, vertex.TexCoord.X, 1e-6f);

            var length = Math.Sqrt((js.X * js.X) + (js.Y * js.Y) + (js.Z * js.Z));
            Assert.Equal((float)(js.X / length), vertex.Normal.X, 1e-6f);
            Assert.Equal((float)(js.Y / length), vertex.Normal.Y, 1e-6f);
            Assert.Equal((float)(js.Z / length), vertex.Normal.Z, 1e-6f);

            // The top and bottom rows are pulled in by the corner radius (graphics.js:1950-1968).
            var scaledX = vertex.Position.X * 800f;
            Assert.True(Math.Abs(scaledX) <= limit, $"corner ({h},{v}) at |x| = {Math.Abs(scaledX)} > {limit}");
        }

        // The top-left corner's u is the corner remap's delta = r = 0.14 (frac_y = 0: opposite = 0).
        Assert.Equal(0.14f, grid[0].TexCoord.X);
        Assert.Equal(0.14, CrtMesh.RemapFracX(0.0, 0.0, P));
        Assert.Equal(0.86, CrtMesh.RemapFracX(1.0, 1.0, P), 1e-12);
        // Outside the corner band the x range is untouched.
        Assert.Equal(0.0, CrtMesh.RemapFracX(0.0, 0.5, P));
        Assert.Equal(1.0, CrtMesh.RemapFracX(1.0, 0.5, P));
    }

    [Fact]
    public void TexCoordV_IsFlipped_TopRowZero()
    {
        var grid = CrtMesh.Grid(P);
        for (var h = 0; h < Divs; h++)
        {
            var top = grid[h];
            var bottom = grid[((Divs - 1) * Divs) + h];

            // The JS stores ty = 1 - frac_y (graphics.js:2009, GL bottom-up); yak2d is top-down, so v = frac_y.
            Assert.Equal(0f, top.TexCoord.Y);
            Assert.Equal(1f, bottom.TexCoord.Y);

            // The top row is the one with positive y (up in the CRT camera's view).
            Assert.True(top.Position.Y > 0f, $"top row vertex {h} has y {top.Position.Y}");
            Assert.True(bottom.Position.Y < 0f, $"bottom row vertex {h} has y {bottom.Position.Y}");
        }

        // Left column has u below 0.5 and negative x: not mirrored.
        Assert.True(grid[50 * Divs].Position.X < 0f);
        Assert.True(grid[50 * Divs].TexCoord.X < 0.5f);
    }
}
