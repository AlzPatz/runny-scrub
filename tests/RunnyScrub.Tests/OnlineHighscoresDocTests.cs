namespace RunnyScrub.Tests;

/// <summary>docs/online-highscores.md exists and has every section the scoreboard ticket asks for.</summary>
public class OnlineHighscoresDocTests
{
    [Fact]
    public void Doc_HasEveryHeading()
    {
        var path = Path.Combine(RepoRoot.Find(), "docs", "online-highscores.md");
        Assert.True(File.Exists(path), $"{path} is missing");

        var lines = File.ReadAllLines(path).Select(l => l.TrimEnd()).ToList();
        foreach (var heading in new[]
                 {
                     "# Online highscores",
                     "## Hosting",
                     "## API",
                     "## Token identity",
                     "## Anti-cheat",
                     "### Stage 1: plausibility",
                     "### Stage 2: headless replay",
                     "## Server-issued seed",
                     "## Privacy",
                     "## What the operator tests by hand",
                 })
        {
            Assert.True(lines.Contains(heading, StringComparer.Ordinal), $"missing heading line '{heading}'");
        }
    }

    [Fact]
    public void Doc_NamesTheEndpoints()
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot.Find(), "docs", "online-highscores.md"));
        foreach (var required in new[] { "POST /scores", "GET /scores/top?n", "GET /scores/best/{token}", "Cloudflare Worker", "D1", "ReplayDriver", "libm" })
        {
            Assert.Contains(required, text, StringComparison.Ordinal);
        }
    }
}
