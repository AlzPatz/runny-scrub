using System.Security.Cryptography;

namespace RunnyScrub.Score;

/// <summary>
/// The per-install identity: 128 bits from <see cref="RandomNumberGenerator"/> as 32 lowercase hex chars, stored in
/// the file <c>token</c> in the data folder on first run and reused after. There are no logins: a lost token is a new
/// player.
/// </summary>
public static class InstallToken
{
    public const string FileName = "token";

    /// <summary>The token in <paramref name="folder"/>/token; a missing or malformed one is replaced by a new one.</summary>
    public static string LoadOrCreate(string folder)
    {
        var path = Path.Combine(folder, FileName);
        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path).Trim();
            if (IsValid(existing))
            {
                return existing;
            }
        }

        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        System.IO.Directory.CreateDirectory(folder);
        var temp = path + ".tmp";
        File.WriteAllText(temp, token);
        File.Move(temp, path, overwrite: true);
        return token;
    }

    /// <summary>True for exactly 32 chars of 0-9 and a-f.</summary>
    public static bool IsValid(string? value) =>
        value is { Length: 32 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
