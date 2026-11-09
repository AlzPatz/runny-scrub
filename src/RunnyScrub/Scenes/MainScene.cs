using RunnyScrub.Engine;

namespace RunnyScrub.Scenes;

/// <summary>
/// The "main" screen (<c>mainscreen.js</c>), a stub until T9/T12: only the parts of <c>initialise</c> that need no game
/// objects. <c>mainscreen.js:161-188</c> (the update and every draw, including the base-colour reset at <c>:170</c>)
/// belongs to T9/T12, so nothing is recorded here yet.
/// </summary>
public sealed class MainScene(Effects fx, GameCamera camera) : IScene
{
    public string Name => "Main";

    /// <summary><c>initialise</c> (<c>mainscreen.js:153-159</c>), lines <c>:157-158</c> only.</summary>
    public void Enter()
    {
        camera.Zoom = 0.7f;
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
    }

    public void Update(StepContext ctx) { }

    public void Draw(SceneDrawContext ctx) { }

    public void Exit() { }
}
