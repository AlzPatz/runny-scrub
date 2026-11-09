using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>How a <see cref="FakeScoreBoard"/> answers a call.</summary>
public enum FakeBoardMode
{
    /// <summary>An already-completed task (<see cref="FakeScoreBoard.Best"/>, <see cref="FakeScoreBoard.Top"/>).</summary>
    Completed,

    /// <summary>An already-faulted task.</summary>
    Faulted,

    /// <summary>Throws synchronously from the call itself.</summary>
    Throws,

    /// <summary>A task that never completes.</summary>
    Never,
}

/// <summary>
/// An <see cref="IScoreBoard"/> whose lookups (personal best, top) answer per the constructor's mode and whose submit
/// answers per <see cref="SubmitMode"/>; every submission is recorded first.
/// </summary>
internal sealed class FakeScoreBoard(FakeBoardMode mode) : IScoreBoard
{
    public ScoreEntry? Best { get; init; }

    public List<ScoreEntry> Top { get; init; } = [];

    public FakeBoardMode SubmitMode { get; init; } = FakeBoardMode.Completed;

    public List<string> Lookups { get; } = [];

    public List<ScoreSubmission> Submissions { get; } = [];

    public List<int> TopRequests { get; } = [];

    public Task SubmitAsync(ScoreSubmission submission)
    {
        Submissions.Add(submission);
        return SubmitMode switch
        {
            FakeBoardMode.Completed => Task.CompletedTask,
            FakeBoardMode.Faulted => Task.FromException(new IOException("board down")),
            FakeBoardMode.Throws => throw new InvalidOperationException("board broken"),
            _ => new TaskCompletionSource().Task,
        };
    }

    public Task<IReadOnlyList<ScoreEntry>> TopAsync(int n)
    {
        TopRequests.Add(n);
        return mode switch
        {
            FakeBoardMode.Completed => Task.FromResult<IReadOnlyList<ScoreEntry>>(Top.Take(n).ToList()),
            FakeBoardMode.Faulted => Task.FromException<IReadOnlyList<ScoreEntry>>(new IOException("board down")),
            FakeBoardMode.Throws => throw new InvalidOperationException("board broken"),
            _ => new TaskCompletionSource<IReadOnlyList<ScoreEntry>>().Task,
        };
    }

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
