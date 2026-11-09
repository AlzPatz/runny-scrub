using System.Text.Json;

namespace RunnyScrub.Score;

/// <summary>
/// The offline score board: a JSON array of <see cref="ScoreSubmission"/> (in <see cref="ScoreJson.Options"/>) in
/// <c>scores.json</c> under <paramref name="folder"/>. Every submit rewrites the whole file atomically
/// (<c>scores.json.tmp</c> in the same folder, then a rename over the old file). A file that can't be read as such an
/// array is moved to <c>scores.json.bad</c> and the board starts empty.
/// </summary>
/// <param name="folder">The data folder; <see cref="DefaultFolder"/> in the app, a temp folder in tests.</param>
public sealed class LocalFileScoreBoard(string folder) : IScoreBoard
{
    public const string FileName = "scores.json";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<ScoreSubmission>? _entries;

    public string Folder { get; } = folder;

    public string FilePath => Path.Combine(Folder, FileName);

    public string TempPath => Path.Combine(Folder, FileName + ".tmp");

    public string BadPath => Path.Combine(Folder, FileName + ".bad");

    /// <summary>
    /// <c>$XDG_DATA_HOME/runny-scrub</c> when XDG_DATA_HOME is set and not empty, else
    /// <c>~/.local/share/runny-scrub</c> (default A1).
    /// </summary>
    public static string DefaultFolder()
    {
        var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrEmpty(xdg))
        {
            return Path.Combine(xdg, "runny-scrub");
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".local", "share", "runny-scrub");
    }

    public async Task SubmitAsync(ScoreSubmission submission)
    {
        ArgumentNullException.ThrowIfNull(submission);
        await _gate.WaitAsync();
        try
        {
            var next = new List<ScoreSubmission>(await LoadAsync()) { submission };
            var json = JsonSerializer.Serialize(next, ScoreJson.Options);
            System.IO.Directory.CreateDirectory(Folder);
            await File.WriteAllTextAsync(TempPath, json);
            File.Move(TempPath, FilePath, overwrite: true);
            _entries = next;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<ScoreEntry>> TopAsync(int n)
    {
        await _gate.WaitAsync();
        try
        {
            var entries = await LoadAsync();
            return Ordered(entries).Take(Math.Max(0, n)).Select(ScoreEntry.From).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ScoreEntry?> PersonalBestAsync(string installToken)
    {
        await _gate.WaitAsync();
        try
        {
            var entries = await LoadAsync();
            var best = Ordered(entries)
                .FirstOrDefault(e => string.Equals(e.InstallToken, installToken, StringComparison.Ordinal));
            return best is null ? null : ScoreEntry.From(best);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Score descending, then the earlier start; ties on both keep file order (LINQ ordering is stable).</summary>
    private static IEnumerable<ScoreSubmission> Ordered(IEnumerable<ScoreSubmission> entries) =>
        entries.OrderByDescending(e => e.Score).ThenBy(e => e.StartedAtUtc);

    /// <summary>Reads the file once (callers hold the gate); a corrupt file is set aside as scores.json.bad.</summary>
    private async Task<List<ScoreSubmission>> LoadAsync()
    {
        if (_entries is not null)
        {
            return _entries;
        }

        if (!File.Exists(FilePath))
        {
            return _entries = new List<ScoreSubmission>();
        }

        var json = await File.ReadAllTextAsync(FilePath);
        List<ScoreSubmission?>? list;
        try
        {
            list = JsonSerializer.Deserialize<List<ScoreSubmission?>>(json, ScoreJson.Options);
        }
        catch (JsonException)
        {
            list = null;
        }

        if (list is null || list.Any(e => e is null))
        {
            File.Move(FilePath, BadPath, overwrite: true);
            return _entries = new List<ScoreSubmission>();
        }

        return _entries = list.Select(e => e!).ToList();
    }
}
