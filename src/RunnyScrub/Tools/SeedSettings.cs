using System.Collections;
using System.Globalization;
using System.Security.Cryptography;

namespace RunnyScrub.Tools;

/// <summary>
/// The seed of the global mulberry32 stream from the environment: RUNNY_SEED, a decimal uint (surrounding whitespace
/// ignored). Unset, blank, negative, out of range, hex or anything else gives no seed, and the app then seeds from
/// <see cref="RandomSeed"/> (<see cref="RandomNumberGenerator"/>).
/// </summary>
public sealed class SeedSettings
{
    public const string Key = "RUNNY_SEED";

    public uint? Seed { get; init; }

    public static SeedSettings FromEnvironment() => Parse(Environment.GetEnvironmentVariables());

    public static SeedSettings Parse(IDictionary env) =>
        uint.TryParse((env[Key] as string)?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var v)
            ? new SeedSettings { Seed = v }
            : new SeedSettings { Seed = null };

    /// <summary>A fresh seed from the OS's cryptographic generator, for runs without RUNNY_SEED.</summary>
    public static uint RandomSeed() => BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
}
