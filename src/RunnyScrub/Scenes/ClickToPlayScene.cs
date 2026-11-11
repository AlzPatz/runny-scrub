using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// The "clicktoplay" screen (<c>game.js:54-67</c>): one GUI string each step; a left release anywhere starts the
/// splash.
/// </summary>
public sealed class ClickToPlayScene(IScene splash) : IScene
{
    public string Name => "ClickToPlay";

    /// <summary>Space is merged into the left button here, so a Space release proceeds like a click.</summary>
    public InputMode InputMode => InputMode.Game;

    public void Enter() { }

    public void Update(StepContext ctx)
    {
        // game.js:55-62: (400, 232), drawn on the release step too.
        ctx.Draw.DrawGuiString(
            "Click To Play", "minstrel_96", 96f,
            0.5f * CoordinateHelper.Width, (0.5f * CoordinateHelper.Height) - 68f,
            0.1f, Justify.Centre, 0f, 0.8f, 0.95f, 1f);

        // game.js:63-66: any left release, no over-canvas or position check. The splash's initialise is its Enter.
        if (ctx.Input.LeftReleased)
        {
            ctx.Scenes.ChangeTo(splash);
        }
    }

    public void Draw(SceneDrawContext ctx) { }

    public void Exit() { }
}
