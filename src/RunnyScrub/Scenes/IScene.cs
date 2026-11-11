using RunnyScrub.Engine;

namespace RunnyScrub.Scenes;

/// <summary>A game scene: entered once, updated every logic step, drawn every frame, exited on change.</summary>
public interface IScene
{
    string Name { get; }

    /// <summary>
    /// What the keyboard means while this scene is current (<see cref="Engine.InputMode"/>); read once per frame at
    /// frame start, before the input is sampled. Default: <see cref="Engine.InputMode.Menu"/>.
    /// </summary>
    InputMode InputMode => InputMode.Menu;

    void Enter();

    /// <summary>
    /// One fixed 60 Hz logic step. The scene reads <see cref="StepContext.Input"/>, fills <see cref="StepContext.Draw"/>
    /// (replayed every frame until the next step) and may ask <see cref="StepContext.Scenes"/> to change scene.
    /// </summary>
    void Update(StepContext ctx);

    void Draw(SceneDrawContext ctx);

    void Exit();
}
