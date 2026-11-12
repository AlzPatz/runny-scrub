using System.Numerics;
using RunnyScrub.Engine;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>splashscreen.js</c>: the 3 s splash. The <c>ppsplash</c> picture is faded in and out through the post-process
/// base colour, with one screen-space shockwave at 30 %; at 3 s it hands over to the main screen.
/// </summary>
/// <remarks>
/// Q3 fixed: the JS's <c>inTime</c>/<c>outTime</c> fields (<c>splashscreen.js:3-4, 11-12</c>) were computed from the
/// undefined <c>this.splash_fadepercent</c> (NaN) and never read, so they are dropped. The fade uses the game's
/// constant, as <c>game.splash_fadepercent</c> at <c>:41-46</c> did.
/// </remarks>
public sealed class SplashScene(Effects fx, GameCamera camera, IScene main, StepTime? time = null) : IScene
{
    // The step's time (null: the fixed step).
    private readonly StepTime _time = time ?? StepTime.Fixed;

    // splashscreen.js:2, 5, 6
    private double _timeCount;

    /// <summary>The splash's elapsed time in seconds (<c>timeCount</c>).</summary>
    public double TimeCount => _timeCount;
    private double _alpha;
    private bool _shockwaveTriggered;

    public string Name => "Splash";

    /// <summary><c>initialise</c> (<c>splashscreen.js:9-18</c>).</summary>
    public void Enter()
    {
        _timeCount = 0.0;
        _shockwaveTriggered = false;
        // :14-15; :16 setCameraRot(0.0) has no port member (rotation is always 0).
        camera.Zoom = 1f;
        camera.Position = Vector2.Zero;
        // :17
        EffectsController.Trigger(fx, EffectsPreset.SplashScreenStart);
    }

    /// <summary><c>update</c> (<c>splashscreen.js:20-73</c>).</summary>
    public void Update(StepContext ctx)
    {
        if (_timeCount >= RunnyGame.SplashTime)
        {
            // :21-27; main's Enter is mainScreen.initialise (:25), applied after this Update.
            _timeCount = RunnyGame.SplashTime;
            ctx.Scenes.ChangeTo(main);
            _alpha = 0.0;
        }
        else
        {
            // :28-53
            var percent = _timeCount / RunnyGame.SplashTime;
            if (!_shockwaveTriggered && percent >= 0.3)
            {
                _shockwaveTriggered = true;
                // :33-38: isScreenSpace, x, y, min, max, duration, intensity (min 25, so not the "simple" variant).
                fx.TriggerShockWave(
                    true, 0.5 * CoordinateHelper.Width, 0.5 * CoordinateHelper.Height,
                    25.0, 1600.0, 0.5 * RunnyGame.SplashTime, 1.0);
            }

            if (percent <= RunnyGame.SplashFadePercent)
            {
                _alpha = percent / RunnyGame.SplashFadePercent;
            }
            else if (percent >= (1.0 - RunnyGame.SplashFadePercent))
            {
                _alpha = 1.0 - ((percent - (1.0 - RunnyGame.SplashFadePercent)) / RunnyGame.SplashFadePercent);
            }
            else
            {
                _alpha = 1.0;
            }
        }

        // :54
        fx.SetBasePostProcessColour(_alpha, _alpha, _alpha, _alpha);
        // :55-71: a world draw (no convert to screen space), centre (0,0), 800x600, depth 0.5.
        ctx.Draw.Draw(
            "ppsplash", 0f, 0f, CoordinateHelper.Width, CoordinateHelper.Height, 0f, 0.5f,
            1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
        // :72, frameTimer.seconds: the step's time (fixed: the float step widened to double).
        _timeCount += _time.Seconds;
    }

    public void Draw(SceneDrawContext ctx) { }

    public void Exit() { }
}
