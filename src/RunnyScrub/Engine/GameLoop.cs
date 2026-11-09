using RunnyScrub.Audio;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Engine;

/// <summary>
/// The fixed 60 Hz step loop, without yak2d. Per step, in the original order (<c>core.js:378-386</c>: <c>game.update</c>
/// then <c>graphics.update</c>): the step's input, a fresh draw list, the scene's Update, then the <see cref="Effects"/>
/// hook, then the render camera as the step left it, the sound fades, any scene change the step asked for (the new
/// scene's first Update is the next step), then the tick. The camera is never reset between steps.
/// <paramref name="holdSteps"/> (frame capture) is asked before every step; while it returns true no further step
/// runs, and the clock's remaining steps for that frame are dropped. Null (the default) never holds.
/// </summary>
public sealed class GameLoop(
    SceneManager scenes,
    SoundManager sound,
    GameCamera camera,
    StepInput input,
    Action<int>? onTick = null,
    Func<bool>? holdSteps = null)
{
    private readonly FixedStepClock _clock = new();

    /// <summary>The draw requests of the last step that ran; replayed every frame.</summary>
    public StepDrawList Requests { get; } = new();

    /// <summary>Completed fixed steps; tick N is the state after N steps.</summary>
    public int Tick { get; private set; }

    /// <summary>
    /// Runs once per step right after the scene's Update, as <c>graphics.update</c> follows <c>game.update</c>
    /// (<c>core.js:378-386</c>). Null is a no-op; the effects update plugs in here later.
    /// </summary>
    public Action? Effects { get; set; }

    /// <summary>Feeds one engine frame and runs the whole steps it makes. Returns the number of steps run.</summary>
    public int Frame(float dtSeconds, FrameInput frameInput)
    {
        input.Frame(frameInput);
        var steps = _clock.Advance(dtSeconds);
        for (var i = 0; i < steps; i++)
        {
            if (holdSteps is not null && holdSteps())
            {
                // The listed tick's draw list stays in Requests until its frame has been rendered.
                return i;
            }

            // The step is numbered by the tick it completes.
            var state = input.Consume(Tick + 1);
            Requests.Clear();
            scenes.Current.Update(new StepContext(state, Requests, scenes));
            Effects?.Invoke();
            // The render camera as the step left it; applied when this list is drawn. It is not reset afterwards,
            // so the next step starts from the same position and zoom.
            Requests.CameraPosition = camera.Position;
            Requests.CameraZoom = camera.Zoom;
            sound.Update(FixedStepClock.StepSeconds);
            scenes.ApplyPendingChange();
            Tick++;
            onTick?.Invoke(Tick);
        }

        return steps;
    }
}
