namespace RunnyScrub.Engine;

/// <summary>
/// A seedable random stream standing in for the JS <c>Math.random</c>. <see cref="State"/> is the whole internal
/// state, so saving and restoring it replays the same values.
/// </summary>
public interface IRandomSource
{
    /// <summary>The next value in [0, 1).</summary>
    double NextDouble();

    /// <summary>The internal state (uint32).</summary>
    uint State { get; set; }
}
