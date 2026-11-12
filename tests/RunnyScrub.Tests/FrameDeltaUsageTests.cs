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
        // Changed for the variable time step: the variable path's one other use, setting the step's time from the
        // frame's dt, is also allowed: StepTime.SetFrame caps it at 1/30, refuses a non-finite or non-positive dt and
        // returns the frame's substep count (at most 2).
        const string variableFeed = "_time.SetFrame(dtSeconds)";

        var other = lines
            .Where(l => !l.Contains("Frame(float dtSeconds", StringComparison.Ordinal)
                && !l.Contains(feed, StringComparison.Ordinal)
                && !l.Contains(variableFeed, StringComparison.Ordinal))
            .Select(l => l.Trim())
            .ToList();
        Assert.Empty(other);
        Assert.Equal(1, lines.Count(l => l.Contains(feed, StringComparison.Ordinal)));
    }

    /// <summary>
    /// The fixed step constant only where the fixed step is meant: its own clock, <c>StepTime.Fixed</c>, the score's
    /// steps-to-seconds, the ramp's planning integrator, the runner's default step, and GameLogic's fixed RampTime
    /// branch. Every other step reads its <c>StepTime</c>. The intro's and the menu scroll's literal 0.016666667 only
    /// on a line that branches on <c>IsFixed</c>.
    /// </summary>
    [Fact]
    public void FixedStepSecondsOnlyWhereAllowed()
    {
        var allowed = new[]
        {
            Rel("RunnyScrub", "Engine", "FixedStepClock.cs"),
            Rel("RunnyScrub", "Engine", "StepTime.cs"),
            Rel("RunnyScrub", "Score", "ScoreFormula.cs"),
            Rel("RunnyScrub", "Scenes", "DifficultyRamp.cs"),
            Rel("RunnyScrub", "Scenes", "Character.cs"),
            Rel("RunnyScrub", "Scenes", "GameLogic.cs"),
        };
        var gameLogic = Rel("RunnyScrub", "Scenes", "GameLogic.cs");
        var files = SourceFiles();

        var stepHits = files
            .SelectMany(f => f.Code
                .Where(l => l.Contains("FixedStepClock.StepSeconds", StringComparison.Ordinal))
                .Select(l => (f.Rel, Line: l.Trim())))
            .ToList();
        Assert.NotEmpty(stepHits);
        Assert.Empty(stepHits.Where(h => !allowed.Contains(h.Rel)).Select(h => $"{h.Rel}: {h.Line}"));
        Assert.Empty(stepHits
            .Where(h => h.Rel == gameLogic
                && !(h.Line.Contains("RampTime", StringComparison.Ordinal)
                    && h.Line.Contains("IsFixed", StringComparison.Ordinal)))
            .Select(h => $"{h.Rel}: {h.Line}"));

        var literalAllowed = new[] { gameLogic, Rel("RunnyScrub", "Scenes", "Director.cs") };
        var literalHits = files
            .SelectMany(f => f.Code
                .Where(l => l.Contains("0.016666667", StringComparison.Ordinal))
                .Select(l => (f.Rel, Line: l.Trim())))
            .ToList();
        Assert.Equal(2, literalHits.Count);
        Assert.Empty(literalHits
            .Where(h => !literalAllowed.Contains(h.Rel) || !h.Line.Contains("IsFixed", StringComparison.Ordinal))
            .Select(h => $"{h.Rel}: {h.Line}"));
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
