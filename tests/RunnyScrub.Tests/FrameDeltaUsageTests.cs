namespace RunnyScrub.Tests;

/// <summary>
/// Grep-backed checks over src/: no game, menu or effect state reads a wall clock or the engine's per-frame delta.
/// The per-frame dt goes from yak2d's Update into GameLoop.Frame and from there only into the FixedStepClock
/// accumulator; everything else advances on the fixed step.
/// </summary>
public class FrameDeltaUsageTests
{
    private static readonly string Src = Path.Combine(RepoRoot.Find(), "src");

    /// <summary>Every *.cs under src/ outside bin/ and obj/, as (path relative to src/, code lines).</summary>
    private static List<(string Rel, string[] Code)> SourceFiles() =>
        Directory.GetFiles(Src, "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Src, f))
            .Where(rel =>
            {
                var parts = rel.Split(Path.DirectorySeparatorChar);
                return !parts.Contains("bin") && !parts.Contains("obj");
            })
            .Select(rel => (rel, CodeLines(Path.Combine(Src, rel))))
            .ToList();

    /// <summary>The file's lines whose trimmed text does not start with // (line and doc comments are skipped).</summary>
    private static string[] CodeLines(string path) =>
        File.ReadAllLines(path).Where(l => !l.Trim().StartsWith("//", StringComparison.Ordinal)).ToArray();

    private static string Rel(params string[] parts) => Path.Combine(parts);

    [Fact]
    public void Sources_ReadNoWallClock()
    {
        var banned = new[] { "Stopwatch", "DateTime.Now", "DateTime.UtcNow", "Environment.TickCount", "TimeProvider" };
        var hits = SourceFiles()
            .SelectMany(f => f.Code
                .Where(l => banned.Any(b => l.Contains(b, StringComparison.Ordinal)))
                .Select(l => $"{f.Rel}: {l.Trim()}"))
            .ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public void EngineFrameDeltas_AppearOnlyInRunnyApp()
    {
        var app = Rel("RunnyScrub", "RunnyApp.cs");
        var hits = SourceFiles()
            .Where(f => f.Rel != app)
            .SelectMany(f => f.Code
                .Where(l => l.Contains("timeSinceLastDrawSeconds", StringComparison.Ordinal)
                    || l.Contains("timeSinceLastUpdateSeconds", StringComparison.Ordinal))
                .Select(l => $"{f.Rel}: {l.Trim()}"))
            .ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public void RunnyApp_UsesTheUpdateDeltaOnlyToFeedTheLoop()
    {
        var lines = CodeLines(Path.Combine(Src, "RunnyScrub", "RunnyApp.cs"))
            .Where(l => l.Contains("timeSinceLast", StringComparison.Ordinal))
            .ToList();
        const string feed = "_loop.Frame(timeSinceLastUpdateSeconds";

        // Parameter declarations of Update, PreDrawing and Drawing, or the one Frame call.
        var other = lines
            .Where(l => !l.Contains("float timeSinceLast", StringComparison.Ordinal)
                && !l.Contains(feed, StringComparison.Ordinal))
            .Select(l => l.Trim())
            .ToList();
        Assert.Empty(other);
        Assert.Equal(1, lines.Count(l => l.Contains(feed, StringComparison.Ordinal)));
    }

    [Fact]
    public void GameLoop_UsesFrameDeltaOnlyToFeedTheAccumulator()
    {
        var lines = CodeLines(Path.Combine(Src, "RunnyScrub", "Engine", "GameLoop.cs"))
            .Where(l => l.Contains("dtSeconds", StringComparison.Ordinal))
            .ToList();
        const string feed = "_clock.Advance(dtSeconds)";

        var other = lines
            .Where(l => !l.Contains("Frame(float dtSeconds", StringComparison.Ordinal)
                && !l.Contains(feed, StringComparison.Ordinal))
            .Select(l => l.Trim())
            .ToList();
        Assert.Empty(other);
        Assert.Equal(1, lines.Count(l => l.Contains(feed, StringComparison.Ordinal)));
    }

    [Fact]
    public void SceneDrawContext_CarriesNoTime()
    {
        var hits = CodeLines(Path.Combine(Src, "RunnyScrub", "Scenes", "SceneDrawContext.cs"))
            .Where(l => l.Contains("float", StringComparison.Ordinal) || l.Contains("double", StringComparison.Ordinal))
            .Select(l => l.Trim())
            .ToList();

        Assert.Empty(hits);
    }
}
