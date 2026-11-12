using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Score;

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
    /// (<c>Math.random</c>); the main screen's platform builder and menu title text draw from it.
    /// <paramref name="measure"/> measures text for the director's text box (it needs the loaded fonts).
    /// <paramref name="scoreBoard"/>, <paramref name="installToken"/> and <paramref name="recorder"/> go to the main
    /// screen's game logic (see <see cref="MainScene"/>); <paramref name="playerName"/> and
    /// <paramref name="savePlayerName"/> to its director's name entry (A6). <paramref name="tuning"/> is the main
    /// screen's profile (null: <see cref="Tuning.Original"/>, as every test and capture uses). <paramref name="time"/>
    /// is the step's time for the splash and main screens (null: <see cref="StepTime.Fixed"/>).
    /// </summary>
    public static IReadOnlyList<IScene> Create(
        Effects effects,
        GameCamera camera,
        IRandomSource random,
        SpriteBatch measure,
        IScoreBoard? scoreBoard = null,
        string installToken = "",
        InputRecorder? recorder = null,
        string? playerName = null,
        Action<string>? savePlayerName = null,
        Tuning? tuning = null,
        StepTime? time = null)
    {
        var main = new MainScene(effects, camera, random, measure, scoreBoard, installToken, recorder, playerName,
            savePlayerName, tuning, time);
        var splash = new SplashScene(effects, camera, main, time);
        var clickToPlay = new ClickToPlayScene(splash);
        return new IScene[] { clickToPlay, splash, main };
    }
}
