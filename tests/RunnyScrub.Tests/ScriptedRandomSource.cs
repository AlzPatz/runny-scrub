using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

/// <summary>
/// An <see cref="IRandomSource"/> that returns queued values in order and throws when it runs out, so a test knows
/// exactly how many draws the code under test made.
/// </summary>
internal sealed class ScriptedRandomSource(IEnumerable<double>? values = null) : IRandomSource
{
    private readonly Queue<double> _values = new(values ?? []);

    /// <summary>Values queued and not drawn yet.</summary>
    public int Remaining => _values.Count;

    /// <summary>Values drawn so far.</summary>
    public int Drawn { get; private set; }

    /// <summary>Unused by the scripted source; kept to satisfy the interface.</summary>
    public uint State { get; set; }

    public void Enqueue(double value) => _values.Enqueue(value);

    public double NextDouble()
    {
        if (_values.Count == 0)
        {
            throw new InvalidOperationException($"scripted random source is empty after {Drawn} draws");
        }

        Drawn++;
        return _values.Dequeue();
    }
}
