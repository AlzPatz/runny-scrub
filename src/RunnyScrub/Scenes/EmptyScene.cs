namespace RunnyScrub.Scenes;

/// <summary>A scene that does nothing: the start scene until the first game scene is ported.</summary>
public sealed class EmptyScene : IScene
{
    public string Name => "Empty";

    public void Enter() { }

    public void Update(StepContext ctx) { }

    public void Draw(SceneDrawContext ctx) { }

    public void Exit() { }
}
