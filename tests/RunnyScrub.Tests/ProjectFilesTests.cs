using System.Text.RegularExpressions;

namespace RunnyScrub.Tests;

/// <summary>Repo-level rules: exact package pins, no RuntimeIdentifier, no nuget.config, README contents, names.</summary>
public class ProjectFilesTests
{
    private static readonly Regex PackageVersion =
        new("<PackageReference\\b[^>]*\\bVersion=\"([^\"]*)\"", RegexOptions.Compiled);

    private static readonly Regex PlainVersion = new("^[0-9]+\\.[0-9]+\\.[0-9]+$", RegexOptions.Compiled);

    private static readonly Regex RunnyConstant = new("\"(RUNNY_[A-Z0-9_]+)\"", RegexOptions.Compiled);

    private static readonly Regex QNumber = new("\\bQ([0-9]{1,2})\\b", RegexOptions.Compiled);

    private static bool UnderBinObjOrGit(string folder, string file)
    {
        var parts = Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar);
        return parts.Contains("bin") || parts.Contains("obj") || parts.Contains(".git");
    }

    /// <summary>Files under <paramref name="folder"/> matching <paramref name="pattern"/>, skipping bin/ and obj/.</summary>
    private static IEnumerable<string> SourceFiles(string folder, string pattern) =>
        Directory.GetFiles(folder, pattern, SearchOption.AllDirectories)
            .Where(f => !UnderBinObjOrGit(folder, f));

    // Only src/ and tests/ exist (there is no tools/ folder).
    private static List<string> AllProjects()
    {
        var root = RepoRoot.Find();
        return new[] { "src", "tests" }
            .SelectMany(d => SourceFiles(Path.Combine(root, d), "*.csproj"))
            .ToList();
    }

    [Fact]
    public void Projects_SetNoRuntimeIdentifier_AndPinExactVersions()
    {
        var projects = AllProjects();
        Assert.NotEmpty(projects);

        var versions = 0;
        foreach (var project in projects)
        {
            var text = File.ReadAllText(project);
            foreach (var forbidden in new[] { "<RuntimeIdentifier", "<RuntimeIdentifiers", "<SelfContained" })
            {
                Assert.False(text.Contains(forbidden, StringComparison.Ordinal), $"{project} contains {forbidden}");
            }

            foreach (Match m in PackageVersion.Matches(text))
            {
                versions++;
                Assert.True(PlainVersion.IsMatch(m.Groups[1].Value), $"{project}: version '{m.Groups[1].Value}'");
            }
        }

        Assert.True(versions > 0, "no PackageReference versions found");
    }

    [Fact]
    public void Projects_HoldTheExactPinLines()
    {
        var root = RepoRoot.Find();
        var app = File.ReadAllText(Path.Combine(root, "src", "RunnyScrub", "RunnyScrub.csproj"));
        foreach (var line in new[]
                 {
                     "<PackageReference Include=\"Yak2D\" Version=\"1.3.0\" />",
                     "<PackageReference Include=\"JAJ.Packages.MiniAudioEx\" Version=\"3.3.0\" />",
                     "<PackageReference Include=\"Silk.NET.SDL\" Version=\"2.23.0\" />",
                 })
        {
            Assert.True(app.Contains(line, StringComparison.Ordinal), $"app csproj lacks {line}");
        }

        var tests = File.ReadAllText(Path.Combine(root, "tests", "RunnyScrub.Tests", "RunnyScrub.Tests.csproj"));
        foreach (var line in new[]
                 {
                     "<PackageReference Include=\"xunit.v3\" Version=\"3.2.2\" />",
                     "<PackageReference Include=\"xunit.runner.visualstudio\" Version=\"3.1.5\" />",
                     "<PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"18.5.1\" />",
                     "<PackageReference Include=\"StbImageSharp\" Version=\"2.30.16\" />",
                     "<GenerateProgramFile>false</GenerateProgramFile>",
                 })
        {
            Assert.True(tests.Contains(line, StringComparison.Ordinal), $"tests csproj lacks {line}");
        }
    }

    [Fact]
    public void Repo_HasNoNugetConfig()
    {
        var root = RepoRoot.Find();
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var hits = Directory.EnumerateFiles(root, "*", options)
            .Where(f => !UnderBinObjOrGit(root, f))
            .Where(f => string.Equals(Path.GetFileName(f), "nuget.config", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public void Projects_NameNoImageSharpPackage()
    {
        foreach (var project in AllProjects())
        {
            Assert.DoesNotContain("SixLabors.ImageSharp", File.ReadAllText(project), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void NoYappyStringLeft()
    {
        // Built by concatenation so this file does not match itself.
        var prefix = "YAP" + "PY";
        var oldNamespace = "Yappy" + "Birthday";
        var root = RepoRoot.Find();
        var files = new[] { "src", "tests" }
            .SelectMany(d => SourceFiles(Path.Combine(root, d), "*"))
            .ToList();
        Assert.NotEmpty(files);

        var hits = files.Where(f =>
        {
            var text = File.ReadAllText(f);
            return text.Contains(prefix, StringComparison.Ordinal) || text.Contains(oldNamespace, StringComparison.Ordinal);
        }).ToList();

        Assert.Empty(hits);
    }

    [Fact]
    public void Developing_HoldsCommandsAndEverySwitch()
    {
        var root = RepoRoot.Find();
        var readme = File.ReadAllText(Path.Combine(root, "docs", "DEVELOPING.md"));

        foreach (var required in new[]
                 {
                     "dotnet test RunnyScrub.slnx -p:NuGetAudit=false",
                     "dotnet run --project src/RunnyScrub",
                 })
        {
            Assert.True(readme.Contains(required, StringComparison.Ordinal), $"README.md lacks '{required}'");
        }

        var switches = SourceFiles(Path.Combine(root, "src"), "*.cs")
            .SelectMany(f => RunnyConstant.Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();
        Assert.NotEmpty(switches);
        foreach (var known in new[]
                 {
                     "RUNNY_DEBUG", "RUNNY_SEED", "RUNNY_SHOT_DIR", "RUNNY_SHOT_TICKS", "RUNNY_SHOT_EXIT",
                     "RUNNY_AUTOCLICK_TICKS", "RUNNY_INPUT_SCRIPT",
                 })
        {
            Assert.Contains(known, switches);
        }

        var missing = switches.Where(s => !readme.Contains(s, StringComparison.Ordinal)).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Developing_ListsEveryQNumberCitedInSource()
    {
        var root = RepoRoot.Find();
        var readme = File.ReadAllText(Path.Combine(root, "docs", "DEVELOPING.md"));
        var lines = readme.Replace("\r\n", "\n").Split('\n');

        Assert.Contains("## Porting notes (the Q list)", lines);

        var numbers = SourceFiles(Path.Combine(root, "src"), "*.cs")
            .SelectMany(f => QNumber.Matches(File.ReadAllText(f)).Select(m => int.Parse(m.Groups[1].Value)))
            .Distinct()
            .Order()
            .ToList();
        Assert.NotEmpty(numbers);
        foreach (var known in new[] { 1, 8, 10, 11, 13, 25, 26, 27, 28 })
        {
            Assert.Contains(known, numbers);
        }

        var missing = numbers
            .Where(n => !lines.Any(l => l.TrimStart().StartsWith($"| Q{n} |", StringComparison.Ordinal)))
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Developing_HoldsReleaseAndScoreLocation()
    {
        var root = RepoRoot.Find();
        var readme = File.ReadAllText(Path.Combine(root, "docs", "DEVELOPING.md"));
        foreach (var required in new[]
                 {
                     "bash packaging/publish.sh", "install-desktop.sh", "runny-scrub", "scores.json",
                     "~/.local/share/runny-scrub", "XDG_DATA_HOME",
                 })
        {
            Assert.True(readme.Contains(required, StringComparison.Ordinal), $"README.md lacks '{required}'");
        }
    }
}
