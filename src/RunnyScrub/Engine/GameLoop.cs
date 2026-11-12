using RunnyScrub.Audio;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Engine;

/// <summary>
/// The fixed 60 Hz step loop, without yak2d. Per step, in the original order (<c>core.js:378-386</c>: <c>game.update</c>
/// then <c>graphics.update</c>): the step's input, a fresh draw list, the scene's Update, then any scene change the
/// Update asked for (the old scene's Exit and the new scene's Enter, i.e. the JS screen's <c>initialise</c> inside
/// <c>game.update</c>; the new scene's first Update is the next step), then the <see cref="Effects"/> hook, then the
/// render camera as the step left it (including the new scene's Enter), the sound fades, then the tick. The camera is
/// never reset between steps.
/// <paramref name="holdSteps"/> (frame capture) is asked before every step; while it returns true no further step
/// runs, and the clock's remaining steps for that frame are dropped. Null (the default) never holds.
/// With <paramref name="time"/> null or <see cref="StepTime.Fixed"/> (check runs, capture, lockstep, tests) a frame
/// runs the whole 1/60 steps the <see cref="FixedStepClock"/> makes of its dt. With a variable time (normal play) a
/// frame's dt is capped at <see cref="StepTime.MaxSeconds"/> and the frame runs n = ceil(dt / (1/60)) equal steps of
/// dt/n (<see cref="StepTime.SetFrame"/>; at most 2 at the cap); a dt of 1/60 or less is one step, a non-finite or
/// non-positive dt none; <paramref name="holdSteps"/> is never asked then.
/// </summary>
public sealed class GameLoop(
    SceneManager scenes,
    SoundManager sound,
    GameCamera camera,
    StepInput input,
    Action<int>? onTick = null,
    Func<bool>? holdSteps = null,
    StepTime? time = null)
{
    private readonly FixedStepClock _clock = new();
    private readonly StepTime _time = time ?? StepTime.Fixed;

    /// <summary>The draw requests of the last step that ran; replayed every frame.</summary>
    public StepDrawList Requests { get; } = new();

    /// <summary>Completed fixed steps; tick N is the state after N steps.</summary>
    public int Tick { get; private set; }

    /// <summary>
    /// Runs once per step after the scene's Update and any scene change it asked for, as <c>graphics.update</c>
    /// follows <c>game.update</c> (<c>core.js:378-386</c>). Null is a no-op; the app plugs the effects update in here.
    /// </summary>
    public Action? Effects { get; set; }

    /// <summary>
    /// The input recorder seam (survey §7, <c>docs/online-highscores.md</c>): called with each step's
    /// <see cref="StepInputState"/> right after it is consumed, before the scene's Update. Null is a no-op; the app
    /// plugs <see cref="Score.InputRecorder.Record"/> in here.
    /// </summary>
    public Action<StepInputState>? OnInput { get; set; }

    /// <summary>Feeds one engine frame and runs the whole steps it makes. Returns the number of steps run.</summary>
    public int Frame(float dtSeconds, FrameInput frameInput)
    {
        input.Frame(frameInput);
        int steps;
        if (_time.IsFixed)
        {
            steps = _clock.Advance(dtSeconds);
        }
        else
        {
            steps = _time.SetFrame(dtSeconds);
        }

        for (var i = 0; i < steps; i++)
        {
            if (_time.IsFixed && holdSteps is not null && holdSteps())
            {
                // The listed tick's draw list stays in Requests until its frame has been rendered.
                return i;
            }

            // The step is numbered by the tick it completes.
            var state = input.Consume(Tick + 1);
            OnInput?.Invoke(state);
            Requests.Clear();
            scenes.Current.Update(new StepContext(state, Requests, scenes));
            // A change asked for in this Update applies now (Exit, then the new scene's Enter), before the effects
            // update and the camera snapshot: in the JS the new screen's initialise runs inside game.update
            // (game.js:64-65, splashscreen.js:23-25), before graphics.update (core.js:378-386). The new scene's first
            // Update is the next step.
            scenes.ApplyPendingChange();
            Effects?.Invoke();
            // The render camera as the step left it; applied when this list is drawn. It is not reset afterwards,
            // so the next step starts from the same position and zoom.
            Requests.CameraPosition = camera.Position;
            Requests.CameraZoom = camera.Zoom;
            sound.Update((float)_time.Seconds);
            Tick++;
            onTick?.Invoke(Tick);
        }

        return steps;
    }
}
