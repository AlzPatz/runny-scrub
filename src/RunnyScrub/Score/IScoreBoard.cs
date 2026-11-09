namespace RunnyScrub.Score;

/// <summary>
/// A high-score list. <see cref="LocalFileScoreBoard"/> now; an HTTP one behind the same interface later
/// (<c>docs/online-highscores.md</c>).
/// </summary>
public interface IScoreBoard
{
    /// <summary>Stores one finished run.</summary>
    Task SubmitAsync(ScoreSubmission submission);

    /// <summary>The best <paramref name="n"/> entries: score descending, then the earlier start first.</summary>
    Task<IReadOnlyList<ScoreEntry>> TopAsync(int n);

    /// <summary>The best entry of one install, or null if it has none.</summary>
    Task<ScoreEntry?> PersonalBestAsync(string installToken);
}
