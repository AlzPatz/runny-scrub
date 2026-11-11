using System.Numerics;
using RunnyScrub.Engine;

namespace RunnyScrub.Graphics;

/// <summary>Which space a request was made in: world (centre origin, y up) or GUI (top-left, y down).</summary>
public enum SpriteSpace
{
    World,
    Gui,
}

/// <summary>Straight-alpha tint handed to yak2d, built from the game's premultiplied colour by <see cref="SpriteBatch.TryMakeTint"/>.</summary>
public readonly record struct Tint(float R, float G, float B, float A);

/// <summary>
/// One flushed quad, ready for the renderer. <see cref="Positions"/> and <see cref="TexCoords"/> are the four corners
/// in the JS order 0 = TL (u0,v0), 1 = TR (u1,v0), 2 = BL (u0,v1), 3 = BR (u1,v1), positions in yak2d units
/// (world space for <see cref="SpriteSpace.World"/>, screen space for <see cref="SpriteSpace.Gui"/>).
/// <see cref="Depth"/> is the assigned yak2d depth, unique and strictly decreasing over a flush.
/// </summary>
public sealed record SpriteQuad(
    string Texture,
    SpriteSpace Space,
    Vector2[] Positions,
    Vector2[] TexCoords,
    Tint Tint,
    float Depth);

/// <summary>
/// The original's immediate-mode draw API (<c>graphics.js</c> requestDraw / requestDrawGUI / requestDrawString /
/// requestDrawGUIString / measureString). Requests are collected per frame and turned into sorted quads by
/// <see cref="Flush"/>. Pure: no yak2d types; every position and angle goes through <see cref="CoordinateHelper"/>.
/// </summary>
public sealed class SpriteBatch(IReadOnlyDictionary<string, BitmapFont> fonts)
{
    private readonly List<Request> _world = [];
    private readonly List<Request> _gui = [];
    private Vector2 _cameraPosition = Vector2.Zero;
    private float _cameraZoom = 1f;

    /// <summary>
    /// The render camera that <see cref="DrawScreenToWorld"/> converts with. <see cref="StepDrawList.ReplayInto"/>
    /// sets it from the list's <see cref="StepDrawList.CameraPosition"/>/<see cref="StepDrawList.CameraZoom"/> before
    /// replaying. Defaults to (0,0), zoom 1.
    /// </summary>
    public void SetCamera(Vector2 position, float zoom)
    {
        _cameraPosition = position;
        _cameraZoom = zoom;
    }

    /// <summary>
    /// World sprite, from <c>requestDraw</c> (<c>graphics.js</c>; the validate flag is not ported, and the
    /// convert_to_screen_space = true path is <see cref="DrawScreenToWorld"/>). (x, y) is the centre, w and h full sizes, rotDeg degrees counter-clockwise (<c>fx/sprite.vert</c>),
    /// depth the JS depth (larger is further back), colour premultiplied (r·a, g·a, b·a, a), UVs top-left origin and
    /// unflipped (u0 &gt; u1 mirrors). Dropped when a = 0.
    /// </summary>
    public void Draw(
        string tex, float x, float y, float w, float h, float rotDeg, float depth,
        float r, float g, float b, float a, float u0, float v0, float u1, float v1)
    {
        if (!TryMakeTint(r, g, b, a, out var tint))
        {
            return;
        }

        var centre = CoordinateHelper.WorldToScreen(new Vector2(x, y));
        var radians = CoordinateHelper.WorldDegreesToYakRadians(rotDeg);
        _world.Add(Build(tex, SpriteSpace.World, centre, w, h, radians, depth, tint, u0, v0, u1, v1));
    }

    /// <summary>
    /// World sprite placed by screen position, from <c>requestDraw(..., convert_to_screen_space = true)</c>
    /// (<c>graphics.js:2550-2558</c>): (x, y) is a top-left-origin, y-down screen point mapped to the world with
    /// <see cref="CoordinateHelper.ScreenTopLeftToWorld(float, float, Vector2, float)"/> under the camera set by
    /// <see cref="SetCamera"/>, and w, h are scaled by 1/zoom. The JS's <c>rotation -= camera_rotation</c> is a no-op
    /// (the camera rotation is always 0), so rotDeg passes through. The result is an ordinary World-space request,
    /// sorted with the world sprites. Used by raindrops (<c>environment.js:686</c>) and the screen-space shockwaves
    /// (<c>graphics.js:2099-2108</c>, a later ticket). <c>requestDrawString(true, …)</c> is never called by the game,
    /// so there is no text variant.
    /// </summary>
    public void DrawScreenToWorld(
        string tex, float x, float y, float w, float h, float rotDeg, float depth,
        float r, float g, float b, float a, float u0, float v0, float u1, float v1)
    {
        var p = CoordinateHelper.ScreenTopLeftToWorld(x, y, _cameraPosition, _cameraZoom);
        Draw(tex, p.X, p.Y,
            CoordinateHelper.ScreenSizeToWorld(w, _cameraZoom), CoordinateHelper.ScreenSizeToWorld(h, _cameraZoom),
            rotDeg, depth, r, g, b, a, u0, v0, u1, v1);
    }

    /// <summary>
    /// GUI sprite, from <c>requestDrawGUI</c>. Same arguments as <see cref="Draw"/>, but (x, y) is the centre in GUI
    /// pixels (top-left origin, y down) and a positive rotDeg looks clockwise, because the JS builds GUI corners y-down.
    /// A translucent GUI tint (a &lt; 1) has its rgb multiplied by its alpha (<see cref="FadeLook"/> option B).
    /// </summary>
    public void DrawGui(
        string tex, float x, float y, float w, float h, float rotDeg, float depth,
        float r, float g, float b, float a, float u0, float v0, float u1, float v1)
    {
        if (!TryMakeTint(r, g, b, a, out var tint))
        {
            return;
        }

        // FadeLook option B (GUI only; decision 56e1bc8b, chosen by the operator): a translucent GUI sprite darkens its
        // colour by its own alpha, the original's tint rule. Game sprites (Draw) and the full-screen passes keep the
        // corrected alpha; TryMakeTint is unchanged.
        if (tint.A < 1f)
        {
            tint = tint with { R = tint.R * tint.A, G = tint.G * tint.A, B = tint.B * tint.A };
        }

        var centre = CoordinateHelper.GuiToScreen(x, y);
        var radians = CoordinateHelper.GuiDegreesToYakRadians(rotDeg);
        _gui.Add(Build(tex, SpriteSpace.Gui, centre, w, h, radians, depth, tint, u0, v0, u1, v1));
    }

    /// <summary>
    /// The colour rule replacing the JS double premultiply: the game's premultiplied colour C becomes the straight
    /// tint (C.rgb / C.a, C.a), each channel clamped to 1. Returns false when a &lt;= 0, meaning the draw is skipped.
    /// </summary>
    public static bool TryMakeTint(float r, float g, float b, float a, out Tint tint)
    {
        if (!(a > 0f))
        {
            tint = default;
            return false;
        }

        tint = new Tint(MathF.Min(1f, r / a), MathF.Min(1f, g / a), MathF.Min(1f, b / a), MathF.Min(1f, a));
        return true;
    }

    /// <summary>
    /// Line width, from <c>measureString</c>: (size / font.Size) · Σ xadvance. A missing glyph counts '#'.xadvance.
    /// </summary>
    public float MeasureString(string s, string font, float size)
    {
        var f = Font(font);
        var sum = 0f;
        foreach (var c in s)
        {
            sum += GlyphFor(f, c).XAdvance;
        }

        return sum * (size / f.Size);
    }

    /// <summary>
    /// World text, from <c>requestDrawString</c>. (x, y) is the top-left of the line; each glyph is a world sprite
    /// centred at (x_cur + s·xoffset + s·w/2, y − s·yoffset − s·h/2), s = size / font.Size, all at the string's depth.
    /// Centre/Right shift x by −½ / −1 times <see cref="MeasureString"/>. A missing glyph draws '#' like any glyph,
    /// from '#''s page.
    /// </summary>
    public void DrawString(
        string s, string font, float size, float x, float y, float depth, Justify justify,
        float r, float g, float b, float a) =>
        LayOut(s, font, size, x, y, depth, justify, r, g, b, a, gui: false);

    /// <summary>
    /// GUI text, from <c>requestDrawGUIString</c>. As <see cref="DrawString"/> in GUI pixels: glyph centres
    /// (x_cur + s·xoffset + s·w/2, y + s·yoffset + s·h/2).
    /// </summary>
    public void DrawGuiString(
        string s, string font, float size, float x, float y, float depth, Justify justify,
        float r, float g, float b, float a) =>
        LayOut(s, font, size, x, y, depth, justify, r, g, b, a, gui: true);

    /// <summary>
    /// Ends the frame: world requests stable-sorted by JS depth descending, then GUI requests sorted the same way and
    /// drawn over the world; equal depths keep submission order (later on top). Quad i of N gets yak2d Depth
    /// (N − i) / (N + 1): unique, strictly decreasing, strictly inside (0, 1), all on one layer. Clears the pending
    /// requests.
    /// <para>
    /// Before the depths are assigned, each list (world and GUI separately) drops a request whose quad bounds lie
    /// inside the bounds of an earlier kept request with the same JS depth. This is the JS depth rule for the fully
    /// covered case: the original writes depth over every quad's whole rect (no shader discards) and tests with the
    /// default <c>LESS</c> (<c>graphics.js:361</c>), so a later quad at the same depth over an earlier one is rejected.
    /// yak2d tests <c>LessEqual</c> and sorts by depth, so the cull has to happen here. A partial overlap at equal
    /// depth still draws both quads (a known approximation), and the earlier submission wins regardless of texture.
    /// </para>
    /// </summary>
    public IReadOnlyList<SpriteQuad> Flush()
    {
        // OrderByDescending is a stable sort.
        var ordered = CullCovered(_world.OrderByDescending(q => q.JsDepth).ToList())
            .Concat(CullCovered(_gui.OrderByDescending(q => q.JsDepth).ToList()))
            .ToList();
        _world.Clear();
        _gui.Clear();

        var n = ordered.Count;
        var quads = new SpriteQuad[n];
        for (var i = 0; i < n; i++)
        {
            quads[i] = ordered[i].Quad with { Depth = (n - i) / (n + 1f) };
        }

        return quads;
    }

    // Slack on the containment test, in yak2d units (pixels for GUI). Provisional: identical requests produce bitwise
    // equal corners, so this only has to absorb rounding between different rects that share an edge.
    private const float CoverEpsilon = 1e-3f;

    /// <summary>
    /// The JS LESS rule for fully covered quads (see <see cref="Flush"/>): over one depth-sorted list, drops a request
    /// whose axis-aligned bounds lie inside those of an earlier kept request with the same JS depth.
    /// </summary>
    private static List<Request> CullCovered(List<Request> sorted)
    {
        var kept = new List<Request>(sorted.Count);
        var sameDepth = new List<(Vector2 Min, Vector2 Max)>();
        var runDepth = float.NaN;
        foreach (var request in sorted)
        {
            // The list is sorted by depth, so equal depths are contiguous: only the current run can cover.
            if (request.JsDepth != runDepth)
            {
                runDepth = request.JsDepth;
                sameDepth.Clear();
            }

            var (min, max) = Bounds(request.Quad.Positions);
            var covered = false;
            foreach (var (keptMin, keptMax) in sameDepth)
            {
                if (min.X >= keptMin.X - CoverEpsilon && min.Y >= keptMin.Y - CoverEpsilon
                    && max.X <= keptMax.X + CoverEpsilon && max.Y <= keptMax.Y + CoverEpsilon)
                {
                    covered = true;
                    break;
                }
            }

            if (!covered)
            {
                kept.Add(request);
                sameDepth.Add((min, max));
            }
        }

        return kept;
    }

    private static (Vector2 Min, Vector2 Max) Bounds(Vector2[] positions)
    {
        var min = positions[0];
        var max = positions[0];
        for (var i = 1; i < positions.Length; i++)
        {
            min = Vector2.Min(min, positions[i]);
            max = Vector2.Max(max, positions[i]);
        }

        return (min, max);
    }

    private void LayOut(
        string s, string font, float size, float x, float y, float depth, Justify justify,
        float r, float g, float b, float a, bool gui)
    {
        var f = Font(font);
        var scalar = size / f.Size;
        var xCur = x - justify switch
        {
            Justify.Centre => 0.5f * MeasureString(s, font, size),
            Justify.Right => MeasureString(s, font, size),
            _ => 0f,
        };

        foreach (var c in s)
        {
            var glyph = GlyphFor(f, c);
            var w = scalar * glyph.Width;
            var h = scalar * glyph.Height;
            var cx = xCur + scalar * glyph.XOffset + 0.5f * w;
            var tex = f.PageTextureName(glyph.Page);
            if (gui)
            {
                DrawGui(tex, cx, y + scalar * glyph.YOffset + 0.5f * h, w, h, 0f, depth,
                    r, g, b, a, glyph.U0, glyph.V0, glyph.U1, glyph.V1);
            }
            else
            {
                Draw(tex, cx, y - scalar * glyph.YOffset - 0.5f * h, w, h, 0f, depth,
                    r, g, b, a, glyph.U0, glyph.V0, glyph.U1, glyph.V1);
            }

            xCur += scalar * glyph.XAdvance;
        }
    }

    private BitmapFont Font(string name) =>
        fonts.TryGetValue(name, out var f) ? f : throw new ArgumentException($"unknown font {name}", nameof(name));

    private static Glyph GlyphFor(BitmapFont font, char c) => font.TryGetGlyph(c, out var g) ? g : font.Fallback;

    private static Request Build(
        string tex, SpriteSpace space, Vector2 centre, float w, float h, float radians, float depth, Tint tint,
        float u0, float v0, float u1, float v1)
    {
        var (yu0, yv0, yu1, yv1) = CoordinateHelper.GameUvToYak(u0, v0, u1, v1);
        var hw = 0.5f * w;
        var hh = 0.5f * h;

        // Local corners in yak2d's y-up space (the GUI's y-down corners are the same vectors once GUI is mapped to
        // y-up screen space).
        Vector2[] local = [new(-hw, hh), new(hw, hh), new(-hw, -hh), new(hw, -hh)];

        // yak2d radians are clockwise in y-up space.
        var cos = MathF.Cos(radians);
        var sin = MathF.Sin(radians);
        var positions = new Vector2[4];
        for (var i = 0; i < 4; i++)
        {
            var l = local[i];
            positions[i] = centre + new Vector2(l.X * cos + l.Y * sin, -l.X * sin + l.Y * cos);
        }

        Vector2[] uvs = [new(yu0, yv0), new(yu1, yv0), new(yu0, yv1), new(yu1, yv1)];
        return new Request(depth, new SpriteQuad(tex, space, positions, uvs, tint, 0f));
    }

    private sealed record Request(float JsDepth, SpriteQuad Quad);
}
