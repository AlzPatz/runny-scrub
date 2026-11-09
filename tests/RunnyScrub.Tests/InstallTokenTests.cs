using System.Text.RegularExpressions;
using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>The per-install token, always in temp folders (never the real data folder).</summary>
public sealed class InstallTokenTests : IDisposable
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
    public void CreatedOnce_ThenReused_As32LowercaseHex()
    {
        var first = InstallToken.LoadOrCreate(_folder);
        var second = InstallToken.LoadOrCreate(_folder);

        Assert.Equal(first, second);
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), first);
        Assert.Equal("token", InstallToken.FileName);
        Assert.Equal(first, File.ReadAllText(Path.Combine(_folder, "token")));
        Assert.False(File.Exists(Path.Combine(_folder, "token.tmp")));
    }

    [Fact]
    public void TwoFolders_GetDifferentTokens()
    {
        var a = Path.Combine(_folder, "a");
        var b = Path.Combine(_folder, "b");
        Assert.NotEqual(InstallToken.LoadOrCreate(a), InstallToken.LoadOrCreate(b));
    }

    [Fact]
    public void MalformedFile_IsReplaced()
    {
        File.WriteAllText(Path.Combine(_folder, "token"), "not-a-token");
        var token = InstallToken.LoadOrCreate(_folder);

        Assert.True(InstallToken.IsValid(token));
        Assert.Equal(token, InstallToken.LoadOrCreate(_folder));
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef", true)]
    [InlineData("0123456789ABCDEF0123456789ABCDEF", false)]
    [InlineData("0123456789abcdef0123456789abcde", false)]
    [InlineData("0123456789abcdef0123456789abcdeg", false)]
    [InlineData("", false)]
    public void IsValid_Checks32LowercaseHex(string value, bool valid) =>
        Assert.Equal(valid, InstallToken.IsValid(value));
}
