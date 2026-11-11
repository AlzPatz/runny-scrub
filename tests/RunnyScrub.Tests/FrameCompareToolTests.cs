using System.ComponentModel;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>
/// <c>tools/frame_compare.py</c> (Python 3 + Pillow), run with <c>python3 -I</c> from a fresh temporary directory: the
/// <c>--ticks</c> and <c>--script</c> views of a manifest, and the comparison's compositing of a translucent reference
/// over black. A missing python3 (or Pillow, on the comparison path) fails the test with the tool's message; it is
/// not skipped.
/// </summary>
public sealed class FrameCompareToolTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private const string ManifestJson =
        "{\"shots\":[{\"file\":\"05_x.png\",\"state\":{\"frame\":5}}]," +
        "\"inputLog\":[{\"frame\":1,\"type\":\"mousedown\",\"x\":400,\"y\":300}]}";

    private readonly string _dir = Directory.CreateTempSubdirectory("runny-frame-compare-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private static string Tool => Path.Combine(RepoRoot.Find(), "tools", "frame_compare.py");

    private (int ExitCode, string Stdout, string Stderr) Run(params string[] args)
    {
        try
        {
            return ShellRunner.Run(
                "python3", new[] { "-I", Tool }.Concat(args).ToArray(), _dir, new Dictionary<string, string?>(), Timeout);
        }
        catch (Win32Exception e)
        {
            Assert.Fail($"python3 could not be started (frame_compare.py needs Python 3 + Pillow): {e.Message}");
            throw;
        }
    }

    private string MakeReference()
    {
        var refs = Path.Combine(_dir, "frames");
        Directory.CreateDirectory(refs);
        File.WriteAllText(Path.Combine(refs, "manifest.json"), ManifestJson);
        return refs;
    }

    private static byte[] Fill(byte r, byte g, byte b, byte a)
    {
        var rgba = new byte[4 * 4 * 4];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = r;
            rgba[i + 1] = g;
            rgba[i + 2] = b;
            rgba[i + 3] = a;
        }

        return rgba;
    }

    [Fact]
    public void Script_PutsEachEventAtFramePlusOne_WithAMoveBeforeThePress()
    {
        var refs = MakeReference();
        var r = Run("--script", refs);
        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stderr: {r.Stderr}");
        Assert.Equal("2:move=400/300,2:press", r.Stdout.Trim());
    }

    [Fact]
    public void Ticks_PrintsTheShotFrames()
    {
        var refs = MakeReference();
        var r = Run("--ticks", refs);
        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stderr: {r.Stderr}");
        Assert.Equal("5", r.Stdout.Trim());
    }

    [Fact]
    public void Compare_CompositesAHalfAlphaReferenceOverBlack()
    {
        var refs = MakeReference();
        PngWriter.Write(Path.Combine(refs, "05_x.png"), 4, 4, Fill(200, 100, 50, 128));
        var shots = Path.Combine(_dir, "shots");
        Directory.CreateDirectory(shots);
        var port = Path.Combine(shots, "tick_5.png");

        // The port at half brightness matches the composited reference (200·128/255 = 100.4 …): mean ≤ 0.5.
        PngWriter.Write(port, 4, 4, Fill(100, 50, 25, 255));
        var r = Run(refs, shots);
        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stdout: {r.Stdout}; stderr: {r.Stderr}");
        Assert.InRange(Mean(r.Stdout), 0.0, 0.5);

        // The port at full brightness: (99.6 + 49.8 + 24.9) / 3 = 58.1 against the half-bright reference.
        PngWriter.Write(port, 4, 4, Fill(200, 100, 50, 255));
        r = Run(refs, shots);
        Assert.True(r.ExitCode == 0, $"exit {r.ExitCode}; stdout: {r.Stdout}; stderr: {r.Stderr}");
        Assert.InRange(Mean(r.Stdout), 57.0, 59.0);

        // Under a limit of 10 for shot 05 it fails with exit 1.
        var limits = Path.Combine(_dir, "limits.json");
        File.WriteAllText(limits, "{\"05\": 10.0}");
        r = Run(refs, shots, "--limits", limits);
        Assert.True(r.ExitCode == 1, $"exit {r.ExitCode}; stdout: {r.Stdout}; stderr: {r.Stderr}");
        Assert.Contains("FAIL", r.Stdout);
    }

    [Fact]
    public void Compare_MissingPortPng_Fails()
    {
        var refs = MakeReference();
        PngWriter.Write(Path.Combine(refs, "05_x.png"), 4, 4, Fill(200, 100, 50, 128));
        var shots = Path.Combine(_dir, "shots");
        Directory.CreateDirectory(shots);

        var r = Run(refs, shots);
        Assert.True(r.ExitCode == 1, $"exit {r.ExitCode}; stdout: {r.Stdout}; stderr: {r.Stderr}");
        Assert.Contains("missing", r.Stdout);
    }

    // The "mean X" line of the comparison's output.
    private static double Mean(string stdout)
    {
        var line = Assert.Single(
            stdout.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            l => l.StartsWith("mean ", StringComparison.Ordinal));
        return double.Parse(line["mean ".Length..].Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
    }
}
