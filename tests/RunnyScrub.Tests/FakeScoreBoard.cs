using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>How a <see cref="FakeScoreBoard"/> answers <see cref="IScoreBoard.PersonalBestAsync"/>.</summary>
public enum FakeBoardMode
{
    /// <summary>An already-completed task with <see cref="FakeScoreBoard.Best"/> (null by default).</summary>
    Completed,

    /// <summary>An already-faulted task.</summary>
    Faulted,

    /// <summary>Throws synchronously from the call itself.</summary>
    Throws,

    /// <summary>A task that never completes.</summary>
    Never,
}

/// <summary>An <see cref="IScoreBoard"/> whose personal-best lookup completes, faults, throws or never completes.</summary>
internal sealed class FakeScoreBoard(FakeBoardMode mode) : IScoreBoard
{
    public ScoreEntry? Best { get; init; }

    public List<string> Lookups { get; } = [];

    public Task SubmitAsync(ScoreSubmission submission) => Task.CompletedTask;

    public Task<IReadOnlyList<ScoreEntry>> TopAsync(int n) =>
        Task.FromResult<IReadOnlyList<ScoreEntry>>([]);

    public Task<ScoreEntry?> PersonalBestAsync(string installToken)
    {
        Lookups.Add(installToken);
        return mode switch
        {
            FakeBoardMode.Completed => Task.FromResult(Best),
            FakeBoardMode.Faulted => Task.FromException<ScoreEntry?>(new IOException("board down")),
            FakeBoardMode.Throws => throw new InvalidOperationException("board broken"),
            _ => new TaskCompletionSource<ScoreEntry?>().Task,
        };
    }
}
