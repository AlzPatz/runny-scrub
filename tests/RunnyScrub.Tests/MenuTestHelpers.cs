using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;
using RunnyScrub.Scenes.Menu;

namespace RunnyScrub.Tests;

/// <summary>Records every <see cref="IScreenShockwaves"/> trigger.</summary>
internal sealed class FakeScreenShockwaves : IScreenShockwaves
{
    public List<(double X, double Y, double Size, double Seconds)> Triggers { get; } = [];

    public void TriggerSimpleScreenSpaceShockWave(double x, double y, double size, double seconds) =>
        Triggers.Add((x, y, size, seconds));
}

/// <summary>A <see cref="Mulberry32"/> that counts its <see cref="NextDouble"/> calls.</summary>
internal sealed class CountingRandom(Mulberry32 inner) : IRandomSource
{
    public int Calls { get; private set; }

    public uint State
    {
        get => inner.State;
        set => inner.State = value;
    }

    public double NextDouble()
    {
        Calls++;
        return inner.NextDouble();
    }
}

/// <summary>
/// Builds a <see cref="Director"/> for tests: its text box measures "_" in minstrel_36 at construction, so it needs
/// the real fonts (<see cref="GameFonts.Load"/> from the test output, headless).
/// </summary>
internal static class Directors
{
    private static readonly Lazy<IReadOnlyDictionary<string, BitmapFont>> LoadedFonts =
        new(() => GameFonts.Load(AppContext.BaseDirectory));

    public static IReadOnlyDictionary<string, BitmapFont> Fonts => LoadedFonts.Value;

    /// <summary>A sprite batch over the loaded fonts (for measuring only; nothing is drawn).</summary>
    public static SpriteBatch Measure() => new(Fonts);

    public static Director Create(Effects? fx = null, IRandomSource? rng = null) =>
        new(fx ?? new Effects(), rng ?? new ScriptedRandomSource(), Measure());
}

/// <summary>Builds the expected <see cref="StepDrawList"/> requests from JS doubles, narrowed as the port narrows.</summary>
internal static class MenuRequests
{
    public static SpriteRequest Gui(
        string tex, double x, double y, double w, double h, double depth, Col4 c,
        double u0 = 0.0, double v0 = 0.0, double u1 = 1.0, double v1 = 1.0) =>
        new(true, tex, (float)x, (float)y, (float)w, (float)h, 0f, (float)depth,
            (float)c.R, (float)c.G, (float)c.B, (float)c.A, (float)u0, (float)v0, (float)u1, (float)v1);

    public static TextRequest Text(
        string s, string font, double size, double x, double y, double depth, Justify justify, Col4 c) =>
        new(true, s, font, (float)size, (float)x, (float)y, (float)depth, justify,
            (float)c.R, (float)c.G, (float)c.B, (float)c.A);

    public static Col4 Grey(double v) => new(v, v, v, v);
}
