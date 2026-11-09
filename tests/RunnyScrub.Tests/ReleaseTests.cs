using System.Diagnostics;
using System.Text.Json;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// Runs <c>bash packaging/publish.sh &lt;temp outdir&gt;</c> once for <see cref="ReleaseTests"/>, from a working folder
/// that is not the repo, and keeps its result. Every temp folder is deleted on dispose.
/// </summary>
public sealed class PublishedRelease : IDisposable
{
    private readonly List<DirectoryInfo> _temps = [];

    public PublishedRelease()
    {
        Repo = RepoRoot.Find();
        OutDir = NewTempDir("runny-release-");
        var cwd = NewTempDir("runny-release-cwd-");

        // The test host may inherit the outer dotnet's MSBuild location variables; the child dotnet sets its own.
        var env = new Dictionary<string, string?>
        {
            ["MSBuildExtensionsPath"] = null,
            ["MSBuildSDKsPath"] = null,
            ["MSBUILD_EXE_PATH"] = null,
        };

        // Published twice into the same folder: the second run must accept and empty the first run's release.
        var first = ShellRunner.Run(
            "bash",
            [Path.Combine(Repo, "packaging", "publish.sh"), OutDir],
            cwd,
            env,
            TimeSpan.FromMinutes(5));
        FirstExitCode = first.ExitCode;
        FirstStderr = first.Stderr;

        var result = ShellRunner.Run(
            "bash",
            [Path.Combine(Repo, "packaging", "publish.sh"), OutDir],
            cwd,
            env,
            TimeSpan.FromMinutes(5));
        ExitCode = result.ExitCode;
        Stdout = result.Stdout;
        Stderr = result.Stderr;
    }

    public string Repo { get; }
    public string OutDir { get; }
    public int FirstExitCode { get; }
    public string FirstStderr { get; }

    /// <summary>The second publish run's result; the release tests read its output.</summary>
    public int ExitCode { get; }
    public string Stdout { get; }
    public string Stderr { get; }

    public string NewTempDir(string prefix)
    {
        var dir = Directory.CreateTempSubdirectory(prefix);
        _temps.Add(dir);
        return dir.FullName;
    }

    public string InOut(string relative) =>
        Path.Combine(OutDir, relative.Replace('/', Path.DirectorySeparatorChar));

    public void Dispose()
    {
        foreach (var dir in _temps)
        {
            try
            {
                dir.Delete(true);
            }
            catch (DirectoryNotFoundException)
            {
            }
        }
    }
}

/// <summary>The Linux release (P6b): publish output, launcher and menu entry.</summary>
public class ReleaseTests(PublishedRelease release) : IClassFixture<PublishedRelease>
{
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromSeconds(30);

    private void AssertPublished() =>
        Assert.True(
            release.ExitCode == 0,
            $"publish.sh exit {release.ExitCode}{Environment.NewLine}stdout:{Environment.NewLine}{release.Stdout}" +
            $"{Environment.NewLine}stderr:{Environment.NewLine}{release.Stderr}");

    private void AssertFile(string relative)
    {
        var path = release.InOut(relative);
        Assert.True(File.Exists(path), $"missing {path}");
    }

    private static string[] Lines(string text) =>
        text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');

    [Fact]
    public void PublishSucceeds()
    {
        AssertPublished();
        Assert.Equal($"published {release.OutDir}", Lines(release.Stdout)[^1]);
    }

    [Fact]
    public void PublishTwice_BothSucceed_MarkerWritten()
    {
        Assert.True(release.FirstExitCode == 0, $"first publish.sh exit {release.FirstExitCode}; stderr: {release.FirstStderr}");
        AssertPublished();
        AssertFile(".runny-scrub-release");
    }

    [Fact]
    public void Publish_RefusesForeignFolder_Exit2_KeepsFiles()
    {
        var foreign = release.NewTempDir("runny-foreign-");
        Directory.CreateDirectory(Path.Combine(foreign, "sub"));
        var files = new[] { Path.Combine(foreign, "keep.txt"), Path.Combine(foreign, "sub", "nested.txt") };
        foreach (var f in files)
        {
            File.WriteAllText(f, "keep");
        }

        var cwd = release.NewTempDir("runny-foreign-cwd-");
        var r = ShellRunner.Run(
            "bash",
            [Path.Combine(release.Repo, "packaging", "publish.sh"), foreign],
            cwd,
            new Dictionary<string, string?>(),
            ShortTimeout);

        Assert.True(r.ExitCode == 2, $"exit {r.ExitCode}; stdout: {r.Stdout}; stderr: {r.Stderr}");
        Assert.Contains($"refusing to empty {foreign}: not a runny-scrub release folder", r.Stderr);
        foreach (var f in files)
        {
            Assert.True(File.Exists(f), $"{f} was deleted");
        }

        Assert.Equal(
            new[] { "keep.txt", "sub" },
            Directory.GetFileSystemEntries(foreign).Select(e => Path.GetFileName(e)).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void OutputHoldsRuntimeFiles()
    {
        AssertPublished();
        AssertFile("RunnyScrub.dll");
        AssertFile("RunnyScrub.deps.json");
        AssertFile("RunnyScrub.runtimeconfig.json");

        using var doc = JsonDocument.Parse(File.ReadAllText(release.InOut("RunnyScrub.runtimeconfig.json")));
        var options = doc.RootElement.GetProperty("runtimeOptions");
        var frameworks = new List<JsonElement>();
        if (options.TryGetProperty("framework", out var single))
        {
            frameworks.Add(single);
        }

        if (options.TryGetProperty("frameworks", out var many))
        {
            frameworks.AddRange(many.EnumerateArray());
        }

        Assert.Contains(
            frameworks,
            f => f.GetProperty("name").GetString() == "Microsoft.NETCore.App"
                 && (f.GetProperty("version").GetString() ?? "").StartsWith("10.0", StringComparison.Ordinal));
    }

    [Fact]
    public void OutputHoldsAssets()
    {
        AssertPublished();
        AssertFile("assets/textures/spritesheet_1.png");
        AssertFile("assets/fonts/minstrel_36.fnt");
        AssertFile("assets/textures/fonts/minstrel_36_0.png");
        AssertFile("assets/audio/fx/harp.wav");
    }

    [Fact]
    public void OnlyLinuxRuntimes()
    {
        AssertPublished();
        AssertFile("runtimes/linux-x64/native/libminiaudioex.so");
        AssertFile("runtimes/linux-x64/native/libSDL2-2.0.so");

        var others = Directory.GetDirectories(release.InOut("runtimes"))
            .Select(d => Path.GetFileName(d))
            .Where(name => !name.StartsWith("linux-", StringComparison.Ordinal))
            .ToList();
        Assert.Empty(others);
    }

    [Fact]
    public void ReleaseExtras()
    {
        AssertPublished();
        foreach (var script in new[] { "runny-scrub", "install-desktop.sh" })
        {
            AssertFile(script);
            Assert.True(
                File.GetUnixFileMode(release.InOut(script)).HasFlag(UnixFileMode.UserExecute),
                $"{script} is not executable");
        }

        AssertFile("runny-scrub.desktop.in");
        AssertFile("runny-scrub.png");

        // The icon is the title logo (A10), copied unchanged: same size as the source file.
        Assert.Equal(
            PngHeader.ReadSize(Path.Combine(release.Repo, "runnyscrub.com", "assets", "textures", "rsTitle512x256.png")),
            PngHeader.ReadSize(release.InOut("runny-scrub.png")));
    }

    [Fact]
    public void NoToolOrTestAssemblies()
    {
        AssertPublished();
        var unwanted = Directory.GetFiles(release.OutDir, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetFileName(f))
            .Where(name => name.Contains("Tests", StringComparison.Ordinal)
                           || name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Empty(unwanted);
    }

    [Fact]
    public void DllVersion()
    {
        AssertPublished();
        var info = FileVersionInfo.GetVersionInfo(release.InOut("RunnyScrub.dll"));
        Assert.True(
            (info.ProductVersion ?? "").StartsWith("1.0.0", StringComparison.Ordinal)
            || (info.FileVersion ?? "").StartsWith("1.0.0", StringComparison.Ordinal),
            $"ProductVersion '{info.ProductVersion}', FileVersion '{info.FileVersion}'");
    }

    /// <summary>The first folder on this test's PATH holding an executable <c>readlink</c>.</summary>
    private static string ReadlinkFolder()
    {
        var folder = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(d =>
            {
                var candidate = Path.Combine(d, "readlink");
                return File.Exists(candidate)
                       && File.GetUnixFileMode(candidate).HasFlag(UnixFileMode.UserExecute);
            });
        Assert.NotNull(folder);
        return folder!;
    }

    [Fact]
    public void Launcher_RunsDotnetWithDllAndArgs()
    {
        AssertPublished();

        // A fake dotnet that prints its arguments, one per line.
        var fakeDir = release.NewTempDir("runny-fake-dotnet-");
        var fakeDotnet = Path.Combine(fakeDir, "dotnet");
        File.WriteAllText(fakeDotnet, "#!/bin/sh\nprintf '%s\\n' \"$@\"\n");
        File.SetUnixFileMode(fakeDotnet, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        // The launcher is run through a symlink in another folder, from a third working folder.
        var linkDir = release.NewTempDir("runny-link-");
        var link = Path.Combine(linkDir, "runny-scrub");
        File.CreateSymbolicLink(link, release.InOut("runny-scrub"));
        var cwd = release.NewTempDir("runny-launch-cwd-");

        // The fake folder comes first; the launcher's only external command is readlink.
        var path = fakeDir + Path.PathSeparator + ReadlinkFolder();
        var r = ShellRunner.Run(
            link, ["--alpha", "beta gamma"], cwd, new Dictionary<string, string?> { ["PATH"] = path }, ShortTimeout);

        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stderr: {r.Stderr}");
        Assert.Equal(
            new[] { Path.Combine(release.OutDir, "RunnyScrub.dll"), "--alpha", "beta gamma" },
            Lines(r.Stdout));
    }

    [Fact]
    public void Launcher_WithoutDotnet_Exit1()
    {
        AssertPublished();
        var emptyPath = release.NewTempDir("runny-empty-path-");
        var cwd = release.NewTempDir("runny-launch-cwd-");

        var r = ShellRunner.Run(
            release.InOut("runny-scrub"),
            [],
            cwd,
            new Dictionary<string, string?> { ["PATH"] = emptyPath },
            ShortTimeout);

        Assert.Equal(1, r.ExitCode);
        Assert.Contains("dotnet-runtime-10.0", r.Stderr);
    }

    [Fact]
    public void InstallDesktop_WritesAndUninstalls()
    {
        AssertPublished();
        var data = release.NewTempDir("runny-xdg-data-");
        var cwd = release.NewTempDir("runny-install-cwd-");
        var env = new Dictionary<string, string?> { ["XDG_DATA_HOME"] = data };
        var script = release.InOut("install-desktop.sh");
        var apps = Path.Combine(data, "applications");
        var entry = Path.Combine(apps, "runny-scrub.desktop");

        var r = ShellRunner.Run("bash", [script], cwd, env, ShortTimeout);
        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stderr: {r.Stderr}");
        Assert.True(File.Exists(entry), $"missing {entry}");
        Assert.Contains(entry, r.Stdout);

        var text = File.ReadAllText(entry);
        Assert.DoesNotContain("@APPDIR@", text);
        Assert.DoesNotContain("@APPDIR_EXEC@", text);
        var lines = Lines(text);
        foreach (var expected in new[]
                 {
                     "[Desktop Entry]",
                     "Type=Application",
                     "Version=1.5",
                     "Name=Runny Scrub",
                     "Comment=A one-button platform runner, preserved from its original website",
                     "Terminal=false",
                     "Categories=Game;",
                 })
        {
            Assert.Contains(expected, lines);
        }

        AssertExecAndIcon(lines, release.OutDir, ExecEscape(release.OutDir));

        r = ShellRunner.Run("bash", [script, "--uninstall"], cwd, env, ShortTimeout);
        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stderr: {r.Stderr}");
        Assert.False(File.Exists(entry), $"{entry} still there");
        Assert.Empty(Directory.GetFileSystemEntries(apps));
    }

    /// <summary>
    /// Desktop Entry spec escaping of a path inside a quoted Exec argument: \ " ` $ get a backslash, then % is doubled.
    /// Used for temp parents (normally plain); the odd folder names below spell their expected form out literally.
    /// </summary>
    private static string ExecEscape(string path) =>
        path.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$").Replace("%", "%%");

    private static void AssertExecAndIcon(string[] lines, string dir, string execDir)
    {
        var exec = Assert.Single(lines, l => l.StartsWith("Exec=", StringComparison.Ordinal));
        Assert.Equal($"Exec=\"{execDir}/runny-scrub\"", exec);
        Assert.True(File.Exists(Path.Combine(dir, "runny-scrub")), $"{dir}/runny-scrub does not exist");

        var icon = Assert.Single(lines, l => l.StartsWith("Icon=", StringComparison.Ordinal));
        Assert.Equal($"Icon={dir}/runny-scrub.png", icon);
        Assert.True(File.Exists(icon["Icon=".Length..]), $"{icon} does not exist");
    }

    [Fact]
    public void InstallDesktop_OddFolderName_ExecQuotedAndEscaped_IconRaw()
    {
        AssertPublished();

        // A release folder whose name holds a space, %, $, ", ` and \.
        const string leaf = "my games 100% $HOME \"q\" `b` \\s";
        const string leafExec = "my games 100%% \\$HOME \\\"q\\\" \\`b\\` \\\\s";
        var parent = release.NewTempDir("runny-odd-");
        var dir = Path.Combine(parent, leaf);
        Directory.CreateDirectory(dir);
        foreach (var name in new[] { "install-desktop.sh", "runny-scrub.desktop.in", "runny-scrub", "runny-scrub.png" })
        {
            File.Copy(release.InOut(name), Path.Combine(dir, name));
        }

        var data = release.NewTempDir("runny-xdg-data-");
        var cwd = release.NewTempDir("runny-install-cwd-");
        var env = new Dictionary<string, string?> { ["XDG_DATA_HOME"] = data };
        var entry = Path.Combine(data, "applications", "runny-scrub.desktop");

        var r = ShellRunner.Run("bash", [Path.Combine(dir, "install-desktop.sh")], cwd, env, ShortTimeout);
        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stderr: {r.Stderr}");
        Assert.True(File.Exists(entry), $"missing {entry}");

        var lines = Lines(File.ReadAllText(entry));
        AssertExecAndIcon(lines, dir, $"{ExecEscape(parent)}/{leafExec}");
    }
}
