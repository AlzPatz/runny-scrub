using RunnyScrub.Engine;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>game.js</c>: the game's constants and its top-level screens (<c>game.screen</c>, <c>game.js:3, 52-75</c>):
/// clicktoplay → splash → main.
/// </summary>
public static class RunnyGame
{
    /// <summary><c>game.splash_time</c> (<c>game.js:8</c>), seconds.</summary>
    public const double SplashTime = 3.0;

    /// <summary><c>game.splash_fadepercent</c> (<c>game.js:9</c>): the share of the splash spent fading in, and out.</summary>
    public const double SplashFadePercent = 0.333;

    /// <summary>
    /// The screens in order: <see cref="ClickToPlayScene"/> (the start screen, <c>game.js:3</c>),
    /// <see cref="SplashScene"/>, <see cref="MainScene"/>. <paramref name="random"/> is the global stream
    /// (<c>Math.random</c>); the main screen's platform builder draws from it.
    /// </summary>
    public static IReadOnlyList<IScene> Create(Effects effects, GameCamera camera, IRandomSource random)
    {
        var main = new MainScene(effects, camera, random);
        var splash = new SplashScene(effects, camera, main);
        var clickToPlay = new ClickToPlayScene(splash);
        return new IScene[] { clickToPlay, splash, main };
    }
}
