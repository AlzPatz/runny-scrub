namespace RunnyScrub.Engine;

/// <summary>
/// mulberry32, ported from the reference harness that seeded the original's <c>Math.random</c>
/// (asset a-f1b0c32f32aa0209, <c>tool/harness.js:46-52</c>):
/// <c>s = s + 0x6D2B79F5 | 0; t = imul(s ^ s&gt;&gt;&gt;15, 1|s); t = (t + imul(t ^ t&gt;&gt;&gt;7, 61|t)) ^ t;
/// return ((t ^ t&gt;&gt;&gt;14)&gt;&gt;&gt;0)/4294967296</c>.
/// </summary>
/// <remarks>
/// JS → C#: <c>Math.imul</c> is the low 32 bits of the product, i.e. an unchecked uint multiply; <c>&gt;&gt;&gt;</c> is a
/// uint <c>&gt;&gt;</c>; <c>|</c> and <c>^</c> are bit-identical on int and uint; <c>&gt;&gt;&gt; 0</c> is the uint itself.
/// Not the .NET random class: its sequence is not stable across .NET versions (survey §3). This is the one global
/// stream (default A3); the platform builder's own stream is a later ticket.
/// </remarks>
public sealed class Mulberry32(uint seed) : IRandomSource
{
    /// <inheritdoc />
    public uint State { get; set; } = seed;

    /// <inheritdoc />
    public double NextDouble()
    {
        unchecked
        {
            uint s = State + 0x6D2B79F5u;             // s = s + 0x6D2B79F5 | 0
            State = s;
            uint t = (s ^ (s >> 15)) * (1u | s);      // t = imul(s ^ s>>>15, 1|s)
            t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t; // t = (t + imul(t ^ t>>>7, 61|t)) ^ t
            return (t ^ (t >> 14)) / 4294967296.0;    // ((t ^ t>>>14)>>>0)/4294967296
        }
    }
}
