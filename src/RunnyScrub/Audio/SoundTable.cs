namespace RunnyScrub.Audio;

/// <summary>One sound as <c>loadSound(name, [file], loop, volume)</c> declares it.</summary>
public readonly record struct SoundEntry(string Name, string File, bool Loop, float Volume);

/// <summary>
/// Every sound the game loads, keyed by the JS names with the JS file, loop flag and volume.
/// Files are relative to <see cref="AudioFolder"/>, which the csproj links into the build output.
/// </summary>
public static class SoundTable
{
    public const string AudioFolder = "assets/audio";

    // game.js:43 ("//Sounds") loads no sound. audio/fx/harp.wav and audio/music/piano.wav are referenced nowhere
    // (survey §5) and are not loaded.
    public static readonly IReadOnlyList<SoundEntry> Entries = [];

    /// <summary>The file's path relative to the output folder, '/'-separated.</summary>
    public static string PathUnderOutput(string file) => AudioFolder + "/" + file;

    /// <summary>Loads every entry from under <paramref name="baseDirectory"/>.</summary>
    public static void LoadAll(SoundManager sound, string baseDirectory)
    {
        foreach (var e in Entries)
        {
            var path = Path.Combine(baseDirectory, PathUnderOutput(e.File).Replace('/', Path.DirectorySeparatorChar));
            sound.Load(e.Name, path, e.Loop, e.Volume);
        }
    }

    /// <summary>
    /// Loads every entry from under <paramref name="baseDirectory"/>; a sound whose load throws (missing or
    /// undecodable file) gets one line in <paramref name="log"/> and is skipped, so later calls on it do nothing.
    /// </summary>
    public static void LoadAll(SoundManager sound, string baseDirectory, TextWriter log)
    {
        foreach (var e in Entries)
        {
            var path = Path.Combine(baseDirectory, PathUnderOutput(e.File).Replace('/', Path.DirectorySeparatorChar));
            try
            {
                sound.Load(e.Name, path, e.Loop, e.Volume);
            }
            catch (Exception ex)
            {
                log.WriteLine("audio load failed: " + e.Name + " (" + path + "): " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
