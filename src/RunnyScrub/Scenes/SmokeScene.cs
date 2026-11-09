using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Scenes;

/// <summary>
/// Debug scene behind <c>RUNNY_DEBUG=1</c>: the splash world sprite (<c>ppsplash</c>, 800×600 at (0,0), zoom 1;
/// survey §2) and the "Click To Play" string in minstrel_96 exactly as <c>game.js:55-62</c> draws it. It plays nothing
/// (the sound table is empty) and draws per frame in <see cref="Draw"/>; the step's draw list stays empty.
/// </summary>
public sealed class SmokeScene(SpriteBatch sprites) : IScene
{
    public string Name => "Smoke";

    public void Enter() { }

    public void Update(StepContext ctx) { }

    public void Draw(SceneDrawContext ctx)
    {
        sprites.Draw("ppsplash", 0f, 0f, CoordinateHelper.Width, CoordinateHelper.Height, 0f, 0.5f,
            1f, 1f, 1f, 1f, 0f, 0f, 1f, 1f);
        // game.js:55-62: (0.5 * c_width, 0.5 * c_height - 68), depth 0.1, centred, colour (0, 0.8, 0.95, 1).
        sprites.DrawGuiString("Click To Play", "minstrel_96", 96f,
            0.5f * CoordinateHelper.Width, 0.5f * CoordinateHelper.Height - 68f, 0.1f, Justify.Centre,
            0f, 0.8f, 0.95f, 1f);
    }

    public void Exit() { }
}
