namespace RunnyScrub.Scenes;

/// <summary>A game scene: entered once, updated every logic step, drawn every frame, exited on change.</summary>
public interface IScene
{
    string Name { get; }

    void Enter();

    /// <summary>
    /// One fixed 60 Hz logic step. The scene reads <see cref="StepContext.Input"/>, fills <see cref="StepContext.Draw"/>
    /// (replayed every frame until the next step) and may ask <see cref="StepContext.Scenes"/> to change scene.
    /// </summary>
    void Update(StepContext ctx);

    void Draw(SceneDrawContext ctx);

    void Exit();
}
