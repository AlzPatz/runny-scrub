namespace RunnyScrub.Score;

/// <summary>
/// The player's display name (A6), kept in the file <c>name</c> next to <see cref="InstallToken"/>'s <c>token</c> in the
/// data folder (A1: <see cref="LocalFileScoreBoard.DefaultFolder"/>). No length cap: the JS name entry has none
/// (<c>director.js:467, :879</c> only check length &gt; 0).
/// </summary>
public static class PlayerNameFile
{
    public const string FileName = "name";

    /// <summary>The name used on a submission when none is set (A6).</summary>
    public const string DefaultName = "RUNNER";

    /// <summary>The trimmed content of <paramref name="folder"/>/name; null when the file is missing or blank.</summary>
    public static string? Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path))
        {
            return null;
        }

        var name = File.ReadAllText(path).Trim();
        return name.Length == 0 ? null : name;
    }

    /// <summary>Writes <paramref name="name"/> to <paramref name="folder"/>/name atomically (a .tmp file, then a move).</summary>
    public static void Save(string folder, string name)
    {
        System.IO.Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FileName);
        var temp = path + ".tmp";
        File.WriteAllText(temp, name);
        File.Move(temp, path, overwrite: true);
    }

    /// <summary><paramref name="name"/>, or <see cref="DefaultName"/> when it is null or empty.</summary>
    public static string OrDefault(string? name) => string.IsNullOrEmpty(name) ? DefaultName : name;
}
