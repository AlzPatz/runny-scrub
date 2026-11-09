using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>The player name file (A6, A1: next to the token), always in temp folders (never the real data folder).</summary>
public sealed class PlayerNameFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("runny-scrub-tests-").FullName;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void SaveThenLoad_RoundTrips_InTheFileName_NoTmpLeft()
    {
        PlayerNameFile.Save(_folder, "RUN1");

        Assert.Equal("RUN1", PlayerNameFile.Load(_folder));
        Assert.Equal("name", PlayerNameFile.FileName);
        Assert.Equal("RUN1", File.ReadAllText(Path.Combine(_folder, "name")));
        Assert.False(File.Exists(Path.Combine(_folder, "name.tmp")));
    }

    [Fact]
    public void Save_CreatesTheFolder_AndOverwrites()
    {
        var sub = Path.Combine(_folder, "sub");
        PlayerNameFile.Save(sub, "OLD");
        PlayerNameFile.Save(sub, "NEW");

        Assert.Equal("NEW", PlayerNameFile.Load(sub));
    }

    [Fact]
    public void Load_NoFile_IsNull()
    {
        Assert.Null(PlayerNameFile.Load(_folder));
        Assert.Null(PlayerNameFile.Load(Path.Combine(_folder, "missing")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n")]
    public void Load_BlankFile_IsNull(string content)
    {
        File.WriteAllText(Path.Combine(_folder, "name"), content);
        Assert.Null(PlayerNameFile.Load(_folder));
    }

    [Fact]
    public void Load_TrimsTheContent()
    {
        File.WriteAllText(Path.Combine(_folder, "name"), " RUN1\n");
        Assert.Equal("RUN1", PlayerNameFile.Load(_folder));
    }

    [Fact]
    public void Save_LeavesTheTokenFileUnchanged()
    {
        InstallToken.LoadOrCreate(_folder);
        var tokenPath = Path.Combine(_folder, InstallToken.FileName);
        var before = File.ReadAllBytes(tokenPath);

        PlayerNameFile.Save(_folder, "RUN1");

        Assert.Equal(before, File.ReadAllBytes(tokenPath));
        Assert.Equal("RUN1", PlayerNameFile.Load(_folder));
    }

    [Theory]
    [InlineData(null, "RUNNER")]
    [InlineData("", "RUNNER")]
    [InlineData("RUN1", "RUN1")]
    public void OrDefault_FallsBackToRunner(string? name, string expected)
    {
        Assert.Equal("RUNNER", PlayerNameFile.DefaultName);
        Assert.Equal(expected, PlayerNameFile.OrDefault(name));
    }
}
