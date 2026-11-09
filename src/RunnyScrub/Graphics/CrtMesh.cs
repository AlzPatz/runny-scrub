using System.Numerics;
using RunnyScrub.Engine;

namespace RunnyScrub.Graphics;

/// <summary>One CRT mesh vertex: position, normal and texture coordinate (the JS's 8 floats, <c>graphics.js:1895</c>).</summary>
public readonly record struct CrtVertex(Vector3 Position, Vector3 Normal, Vector2 TexCoord);

/// <summary>
/// The curved CRT screen mesh, a line-cited port of <c>createCRTMesh_Vertices</c> (<c>graphics.js:1871-2033</c>) and
/// <c>createCRTMesh_Indices</c> (<c>graphics.js:1332-1357</c>): a patch of a sphere's surface, scaled to a 1×1 box in x
/// and y, pushed out to <see cref="CrtParameters.Depth"/> in z, with rounded corners. The maths runs in double (JS
/// numbers) and is stored as float (the JS vertex buffer is a Float32Array). Pure C#, no yak2d: the yak2d bridge
/// (<c>RenderPipeline</c>) turns <see cref="Build"/> into the MeshRender stage's Vertex3D list, and the crtlit shader and
/// <see cref="CrtLighting"/> share <see cref="Surface"/> as the texture coordinate → mesh point map.
/// </summary>
public static class CrtMesh
{
    /// <summary><c>c_width</c>: the canvas width the JS scales the mesh to (<c>graphics.js:1044</c>).</summary>
    public const double ScreenWidth = 800.0;

    /// <summary><c>c_height</c>: the canvas height the JS scales the mesh to (<c>graphics.js:1044</c>).</summary>
    public const double ScreenHeight = 600.0;

    /// <summary>The derived constants of <c>graphics.js:1884-1939</c>, shared with the crtlit uniform block.</summary>
    public readonly record struct Constants(
        double AngularRange, double HalfAngularRange, double CornerRadius, double XScalar, double YScalar);

    /// <summary>
    /// <c>graphics.js:1884-1939</c>: the curvature clamped to [0.1, 1] (<c>:1884-1889</c>), the angular range π·curvature
    /// and its half, the corner radius 0.5·edge curvature, and the x/y scalars that map the patch to a 1×1 box.
    /// </summary>
    public static Constants ConstantsFor(CrtParameters p)
    {
        // graphics.js:1884-1889: a curvature of 0 does not work in these calcs.
        var curvature = p.Curvature;
        if (curvature < 0.1) { curvature = 0.1; }
        if (curvature > 1.0) { curvature = 1.0; }

        // graphics.js:1891-1892
        var range = Math.PI * curvature;
        var half = 0.5 * range;

        // graphics.js:1917-1928: the extremities. MIN ANGLE then MAX ANGLE.
        var h = -half;
        var v = (0.5 * Math.PI) - half;
        var xMin = Math.Sin(0.5 * Math.PI) * Math.Sin(h);
        var yMax = Math.Cos(v);
        h = half;
        v = (0.5 * Math.PI) + half;
        var xMax = Math.Sin(0.5 * Math.PI) * Math.Sin(h);
        var yMin = Math.Cos(v);

        // graphics.js:1934-1935
        var xScalar = 1.0 / (xMax - xMin);
        var yScalar = 1.0 / (yMax - yMin);

        // graphics.js:1939: the tweakable is 0 to 1, the max corner radius of a 1x1 square is 0.5.
        var cornerRadius = 0.5 * p.EdgeCurvature;

        return new Constants(range, half, cornerRadius, xScalar, yScalar);
    }

    /// <summary>
    /// The rounded-corner remap of <c>graphics.js:1950-1968</c>: inside the corner radius from the top
    /// (<paramref name="fracY"/> ≤ r) or the bottom (<paramref name="fracY"/> &gt; 1 − r), the x range is pulled in by
    /// delta = r − √(r² − adjacent²) on each side. The result is also the vertex's texture u (<c>:2008</c>).
    /// </summary>
    public static double RemapFracX(double fracX, double fracY, CrtParameters p)
    {
        var r = ConstantsFor(p).CornerRadius;

        // Top corners (graphics.js:1952-1959)
        if (fracY <= r)
        {
            var adjacent = r - fracY;
            var opposite = Math.Sqrt((r * r) - (adjacent * adjacent));
            var delta = r - opposite;
            fracX = delta + (fracX * (1.0 - (2.0 * delta)));
        }

        // Bottom corners (graphics.js:1961-1968)
        if (fracY > 1.0 - r)
        {
            var adjacent = r - (1.0 - fracY);
            var opposite = Math.Sqrt((r * r) - (adjacent * adjacent));
            var delta = r - opposite;
            fracX = delta + (fracX * (1.0 - (2.0 * delta)));
        }

        return fracX;
    }

    /// <summary>
    /// The mesh point and normal for an already-remapped <paramref name="tx"/> (the texture u) and
    /// <paramref name="fracY"/> (<c>graphics.js:1970-1997</c>): H = −h + tx·range, V = π/2 − h + fracY·range,
    /// position = (sinV·sinH·x_scalar, cosV·y_scalar, sinV·cosH·depth), normal = position / |position| (normalised
    /// after the scaling, as the JS does). (0.5, 0.5) is (0, 0, depth). Unscaled by the 800×600 canvas.
    /// </summary>
    public static ((double X, double Y, double Z) Position, (double X, double Y, double Z) Normal) Surface(
        double tx, double fracY, CrtParameters p)
    {
        var c = ConstantsFor(p);

        // graphics.js:1970-1971
        var h = -c.HalfAngularRange + (tx * c.AngularRange);
        var v = (0.5 * Math.PI) - c.HalfAngularRange + (fracY * c.AngularRange);

        // graphics.js:1973-1977
        var sinH = Math.Sin(h);
        var cosH = Math.Cos(h);
        var sinV = Math.Sin(v);
        var cosV = Math.Cos(v);

        // graphics.js:1980-1986
        var z = sinV * cosH;
        var x = sinV * sinH;
        var y = cosV;
        z *= p.Depth;
        x *= c.XScalar;
        y *= c.YScalar;

        // graphics.js:1989-1997
        var length = Math.Sqrt((x * x) + (y * y) + (z * z));
        return ((x, y, z), (x / length, y / length, z / length));
    }

    /// <summary>
    /// The <see cref="CrtParameters.MeshNumDivs"/>² grid vertices in the JS order (v outer, h inner,
    /// <c>graphics.js:1944-1945</c>), frac = i / (divs − 1). TexCoord = (remapped frac_x, frac_y): v is flipped from the
    /// JS's <c>ty = 1 − frac_y</c> (<c>:2009</c>, GL bottom-up) because yak2d texture coordinates are top-down, so the
    /// top row (y &gt; 0) has v = 0.
    /// </summary>
    public static CrtVertex[] Grid(CrtParameters p)
    {
        var divs = p.MeshNumDivs;
        var grid = new CrtVertex[divs * divs];
        var n = 0;
        for (var v = 0; v < divs; v++)
        {
            for (var h = 0; h < divs; h++)
            {
                // graphics.js:1947-1948
                var fracX = h / (double)(divs - 1);
                var fracY = v / (double)(divs - 1);
                var tx = RemapFracX(fracX, fracY, p);
                var (position, normal) = Surface(tx, fracY, p);

                grid[n++] = new CrtVertex(
                    new Vector3((float)position.X, (float)position.Y, (float)position.Z),
                    new Vector3((float)normal.X, (float)normal.Y, (float)normal.Z),
                    new Vector2((float)tx, (float)fracY));
            }
        }

        return grid;
    }

    /// <summary>
    /// <c>createCRTMesh_Indices</c> (<c>graphics.js:1336-1354</c>) literally: per cell (v, h), with b = v·divs and
    /// n = (v + 1)·divs, the triangles (b+h, b+h+1, n+h) and (n+h, b+h+1, n+h+1).
    /// </summary>
    public static int[] Indices(int divs)
    {
        var indices = new int[(divs - 1) * (divs - 1) * 6];
        var i = 0;
        for (var v = 0; v < divs - 1; v++)
        {
            for (var h = 0; h < divs - 1; h++)
            {
                var thisBase = v * divs;
                var nextBase = (v + 1) * divs;
                // Tri one
                indices[i++] = thisBase + h;
                indices[i++] = thisBase + h + 1;
                indices[i++] = nextBase + h;
                // Tri two
                indices[i++] = nextBase + h;
                indices[i++] = thisBase + h + 1;
                indices[i++] = nextBase + h + 1;
            }
        }

        return indices;
    }

    /// <summary>
    /// The MeshRender triangle list: <see cref="Grid"/> expanded through <see cref="Indices"/> (99·99·6 = 58 806
    /// vertices for 100 divisions; yak2d's SetMeshRenderMesh takes no index buffer), each position multiplied by
    /// (<paramref name="scaleX"/>, <paramref name="scaleY"/>, 1). That is the JS's
    /// <c>mat4.scale(MV, [c_width, c_height, 1])</c> (<c>graphics.js:1044</c>) moved into the vertices, because the
    /// MeshRender stage has no model matrix. Normals and texture coordinates are not scaled.
    /// </summary>
    public static CrtVertex[] Build(CrtParameters p, float scaleX = 800f, float scaleY = 600f)
    {
        var grid = Grid(p);
        var indices = Indices(p.MeshNumDivs);
        var scale = new Vector3(scaleX, scaleY, 1f);
        var list = new CrtVertex[indices.Length];
        for (var i = 0; i < indices.Length; i++)
        {
            var g = grid[indices[i]];
            list[i] = g with { Position = g.Position * scale };
        }

        return list;
    }
}
