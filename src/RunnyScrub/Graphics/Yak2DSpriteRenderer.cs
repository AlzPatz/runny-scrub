using Yak2D;

namespace RunnyScrub.Graphics;

/// <summary>
/// The thin yak2d bridge: loads <see cref="TextureTable"/> with the <see cref="TextureSampling"/> rule and submits
/// flushed <see cref="SpriteQuad"/>s as textured draw requests. The only file in Graphics/ that references yak2d.
/// </summary>
public sealed class Yak2DSpriteRenderer
{
    // Two triangles per quad over the JS corner order.
    private static readonly int[] QuadIndices = [0, 1, 2, 2, 1, 3];
    private static readonly Colour White = new(1f, 1f, 1f, 1f);

    private readonly Dictionary<string, (ITexture Texture, bool Wrap)> _textures = new(StringComparer.Ordinal);

    /// <summary>
    /// Loads every <see cref="TextureTable.Files"/> entry. The png's size is read first so the sampler, mipmaps
    /// and wrap follow <see cref="TextureSampling.ForSize"/>. Names are relative to yak2d's TextureFolderRootName,
    /// which Program.cs resolves against the output folder.
    /// </summary>
    public void LoadTextures(ISurfaces surfaces, string textureRoot)
    {
        foreach (var (name, file) in TextureTable.Files)
        {
            var pngPath = Path.Combine(
                AppContext.BaseDirectory,
                TextureTable.PathUnderRoot(textureRoot, name).Replace('/', Path.DirectorySeparatorChar));
            var (width, height) = PngHeader.ReadSize(pngPath);
            var sampling = TextureSampling.ForSize(width, height);

            var texture = surfaces.LoadTexture(
                file,
                AssetSourceEnum.File,
                ImageFormat.PNG,
                sampling.Linear ? SamplerType.Linear : SamplerType.Point,
                sampling.MipMaps);
            _textures[name] = (texture, sampling.Wrap);
        }
    }

    /// <summary>
    /// A loaded texture by its <see cref="TextureTable"/> name (e.g. "shadowmask" for the crtlit pass), with the
    /// sampler <see cref="LoadTextures"/> gave it. Throws if the name was not loaded.
    /// </summary>
    public ITexture Texture(string name)
    {
        if (!_textures.TryGetValue(name, out var entry))
        {
            throw new InvalidOperationException($"texture '{name}' is not loaded");
        }

        return entry.Texture;
    }

    /// <summary>
    /// Submits the quads of one <see cref="SpriteBatch.Flush"/>, all on layer 0: <see cref="SpriteSpace.World"/> quads
    /// to <paramref name="worldStage"/>, <see cref="SpriteSpace.Gui"/> quads to <paramref name="guiStage"/>. Flush's
    /// unique decreasing depths stay valid within each stage.
    /// </summary>
    public void Submit(IDrawing drawing, IDrawStage worldStage, IDrawStage guiStage, IReadOnlyList<SpriteQuad> quads)
    {
        foreach (var quad in quads)
        {
            if (!_textures.TryGetValue(quad.Texture, out var entry))
            {
                throw new InvalidOperationException($"texture '{quad.Texture}' is not in the texture table");
            }

            var vertices = new Vertex2D[4];
            for (var i = 0; i < 4; i++)
            {
                vertices[i] = new Vertex2D
                {
                    Position = quad.Positions[i],
                    TexCoord0 = quad.TexCoords[i],
                    TexCoord1 = quad.TexCoords[i],
                    TexWeighting = 1f,
                    Colour = White,
                };
            }

            var request = new DrawRequest
            {
                CoordinateSpace = quad.Space == SpriteSpace.World ? CoordinateSpace.World : CoordinateSpace.Screen,
                FillType = FillType.Textured,
                Vertices = vertices,
                Indices = QuadIndices,
                Colour = new Colour(quad.Tint.R, quad.Tint.G, quad.Tint.B, quad.Tint.A),
                Texture0 = entry.Texture,
                TextureWrap0 = entry.Wrap ? TextureCoordinateMode.Wrap : TextureCoordinateMode.None,
                Depth = quad.Depth,
                Layer = 0,
            };

            drawing.Draw(quad.Space == SpriteSpace.World ? worldStage : guiStage, ref request, false);
        }
    }
}
