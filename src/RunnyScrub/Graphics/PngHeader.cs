namespace RunnyScrub.Graphics;

/// <summary>Reads a png's pixel size from its IHDR chunk, so the sampler rule can be chosen before loading.</summary>
public static class PngHeader
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Width and height: big-endian uint32s at byte offsets 16 and 20 (8-byte signature, IHDR length and type).
    /// </summary>
    public static (int Width, int Height) ReadSize(string path)
    {
        Span<byte> header = stackalloc byte[24];
        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            stream.ReadExactly(header);
        }

        if (!header[..8].SequenceEqual(Signature) || header[12] != (byte)'I' || header[13] != (byte)'H'
            || header[14] != (byte)'D' || header[15] != (byte)'R')
        {
            throw new InvalidDataException($"not a png with an IHDR chunk: {path}");
        }

        return (ReadBigEndian(header[16..20]), ReadBigEndian(header[20..24]));
    }

    private static int ReadBigEndian(ReadOnlySpan<byte> b) => (b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3];
}
