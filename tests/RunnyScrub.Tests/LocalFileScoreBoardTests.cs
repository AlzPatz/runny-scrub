using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>The offline score file, always in a temp folder (never the real data folder).</summary>
public sealed class LocalFileScoreBoardTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("runny-scrub-tests-").FullName;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static readonly DateTimeOffset Early = new(2026, 11, 9, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Late = new(2026, 11, 9, 11, 0, 0, TimeSpan.Zero);

    private static ScoreSubmission Run(string token, string name, int score, DateTimeOffset started) => new()
    {
        GameVersion = "1.0.0",
        InstallToken = token,
        Name = name,
        Score = score,
        Distance = score * 7.5,
        Seconds = 1.5,
        Platforms = 2,
        RunSeed = 4058110442,
        StartedAtUtc = started,
        Steps = 90,
        InputLog = new InputLog { Data = "30,60" },
    };

    private const string TokenA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string TokenB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string TokenC = "cccccccccccccccccccccccccccccccc";

    private async Task SubmitThree(IScoreBoard board)
    {
        await board.SubmitAsync(Run(TokenA, "LOW", 10, Early));
        await board.SubmitAsync(Run(TokenB, "LATER", 30, Late));
        await board.SubmitAsync(Run(TokenC, "EARLIER", 30, Early));
    }

    [Fact]
    public async Task Top_IsScoreDescThenEarlierStart()
    {
        var board = new LocalFileScoreBoard(_folder);
        await SubmitThree(board);

        var top = await board.TopAsync(2);

        Assert.Equal(2, top.Count);
        Assert.Equal(("EARLIER", 30, Early), (top[0].Name, top[0].Score, top[0].StartedAtUtc));
        Assert.Equal(("LATER", 30, Late), (top[1].Name, top[1].Score, top[1].StartedAtUtc));
    }

    [Fact]
    public async Task PersonalBest_PerToken_NullForUnknown()
    {
        var board = new LocalFileScoreBoard(_folder);
        await SubmitThree(board);
        await board.SubmitAsync(Run(TokenA, "LOW2", 25, Late));

        Assert.Equal(25, (await board.PersonalBestAsync(TokenA))?.Score);
        Assert.Equal("LATER", (await board.PersonalBestAsync(TokenB))?.Name);
        Assert.Equal("EARLIER", (await board.PersonalBestAsync(TokenC))?.Name);
        Assert.Null(await board.PersonalBestAsync("dddddddddddddddddddddddddddddddd"));
    }

    [Fact]
    public async Task NewInstance_SameFolder_SeesTheSameList()
    {
        var first = new LocalFileScoreBoard(_folder);
        await SubmitThree(first);
        var before = await first.TopAsync(3);

        var second = new LocalFileScoreBoard(_folder);
        var after = await second.TopAsync(3);

        Assert.Equal(3, after.Count);
        Assert.Equal(before, after);
        Assert.Equal(TokenC, (await second.PersonalBestAsync(TokenC))?.InstallToken);
    }

    [Fact]
    public async Task Submit_LeavesNoTempFile_AndWritesAnArray()
    {
        var board = new LocalFileScoreBoard(_folder);
        await board.SubmitAsync(Run(TokenA, "ONE", 5, Early));

        var path = Path.Combine(_folder, "scores.json");
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(Path.Combine(_folder, "scores.json.tmp")));
        Assert.StartsWith("[", File.ReadAllText(path).TrimStart(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingFolder_IsEmpty_AndCreatedOnSubmit()
    {
        var folder = Path.Combine(_folder, "sub", "runny-scrub");
        var board = new LocalFileScoreBoard(folder);

        Assert.Empty(await board.TopAsync(10));
        await board.SubmitAsync(Run(TokenA, "ONE", 5, Early));
        Assert.True(File.Exists(Path.Combine(folder, "scores.json")));
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("{\"schema\":1}")]
    [InlineData("null")]
    [InlineData("[null]")]
    public async Task CorruptFile_IsSetAside_AndAFreshOneStarted(string content)
    {
        var path = Path.Combine(_folder, "scores.json");
        var bad = Path.Combine(_folder, "scores.json.bad");
        File.WriteAllText(path, content);

        var board = new LocalFileScoreBoard(_folder);
        Assert.Empty(await board.TopAsync(10));

        Assert.False(File.Exists(path));
        Assert.True(File.Exists(bad));
        Assert.Equal(content, File.ReadAllText(bad));

        await board.SubmitAsync(Run(TokenA, "FRESH", 7, Early));
        Assert.True(File.Exists(path));
        var reloaded = await new LocalFileScoreBoard(_folder).TopAsync(10);
        Assert.Equal("FRESH", Assert.Single(reloaded).Name);
        Assert.Equal(content, File.ReadAllText(bad));
    }

    [Fact]
    public void DefaultFolder_EndsInRunnyScrub()
    {
        Assert.Equal("runny-scrub", Path.GetFileName(LocalFileScoreBoard.DefaultFolder()));
    }
}
