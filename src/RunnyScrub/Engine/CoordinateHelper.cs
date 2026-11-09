using System.Numerics;

namespace RunnyScrub.Engine;

/// <summary>
/// The single place for every coordinate, rotation and texture-coordinate conversion between the original
/// game's spaces and yak2d's. Nothing else in the app subtracts the half-screen offsets, converts degrees,
/// or builds UVs.
/// </summary>
/// <remarks>
/// Spaces:
/// <list type="bullet">
/// <item><b>Game world</b>: centre origin, y up, pixels (camera at the origin, zoom 1).</item>
/// <item><b>Game GUI</b>: top-left origin, y down, pixels (the original <c>graphics.js</c> GUI camera).</item>
/// <item><b>Mouse</b>: top-left origin, y down, game pixels (window pixels = game pixels: the window is fixed 800×600
/// (T17 adds scaling)).</item>
/// <item><b>yak2d world/screen</b>: centre origin, y up, virtual-resolution units (800×600 here).</item>
/// </list>
/// </remarks>
public static class CoordinateHelper
{
    public const float Width = 800f;
    public const float Height = 600f;
    public const float HalfWidth = 400f;
    public const float HalfHeight = 300f;

    private const float DegreesToRadians = MathF.PI / 180f;
    private const float RadiansToDegrees = 180f / MathF.PI;

    // ---- world <-> yak2d screen -------------------------------------------------------------

    /// <summary>Game world to yak2d world/screen. Identity at an 800×600 virtual resolution.</summary>
    public static Vector2 WorldToScreen(Vector2 world) => world;

    /// <summary>yak2d world/screen to game world. Identity at an 800×600 virtual resolution.</summary>
    public static Vector2 ScreenToWorld(Vector2 screen) => screen;

    // ---- GUI <-> yak2d screen ---------------------------------------------------------------

    /// <summary>Game GUI (top-left, y down) to yak2d screen (centre, y up): x − 400, 300 − y.</summary>
    public static Vector2 GuiToScreen(float x, float y) => new(x - HalfWidth, HalfHeight - y);

    public static Vector2 GuiToScreen(Vector2 gui) => GuiToScreen(gui.X, gui.Y);

    /// <summary>yak2d screen to game GUI: x + 400, 300 − y.</summary>
    public static Vector2 ScreenToGui(float x, float y) => new(x + HalfWidth, HalfHeight - y);

    public static Vector2 ScreenToGui(Vector2 screen) => ScreenToGui(screen.X, screen.Y);

    // ---- mouse <-> game world / GUI ---------------------------------------------------------

    /// <summary>
    /// Mouse game pixels (window pixels = game pixels: the window is fixed 800×600 (T17 adds scaling); top-left
    /// origin) to game world: mx − 400, 300 − my (zoom 1, camera at the origin). This is the zoom-1, camera-(0,0)
    /// special case of <see cref="ScreenTopLeftToWorld(float, float, Vector2, float)"/>.
    /// </summary>
    public static Vector2 MouseToWorld(float mx, float my) => new(mx - HalfWidth, HalfHeight - my);

    public static Vector2 MouseToWorld(Vector2 mouse) => MouseToWorld(mouse.X, mouse.Y);

    /// <summary>
    /// Screen point (top-left origin, y down, 800×600 game pixels) to game world under a camera at
    /// <paramref name="cameraPosition"/> with <paramref name="zoom"/>: <c>returnWorldPoint</c> (<c>graphics.js:200-210</c>):
    /// x − 400, −(y − 300), both × 1/zoom (<c>camera_one_over_zoom</c>, <c>graphics.js:253</c>), then + camera.
    /// The JS's <c>rotateSelf(camera_rotation)</c> step is omitted: the camera rotation is always 0 (GameCamera has no
    /// rotation; <c>splashscreen.js:16</c> is the only setCameraRot call and sets 0). Pure maths, no yak2d call.
    /// </summary>
    public static Vector2 ScreenTopLeftToWorld(float x, float y, Vector2 cameraPosition, float zoom)
    {
        var oneOverZoom = 1f / zoom;
        return new Vector2(
            (x - HalfWidth) * oneOverZoom + cameraPosition.X,
            -(y - HalfHeight) * oneOverZoom + cameraPosition.Y);
    }

    /// <summary><see cref="ScreenTopLeftToWorld(float, float, Vector2, float)"/> with a <see cref="GameCamera"/>'s position and zoom.</summary>
    public static Vector2 ScreenTopLeftToWorld(float x, float y, GameCamera camera) =>
        ScreenTopLeftToWorld(x, y, camera.Position, camera.Zoom);

    /// <summary>A screen size to world units: size × 1/zoom (<c>graphics.js:2556-2557</c>, <c>width *= camera_one_over_zoom</c>).</summary>
    public static float ScreenSizeToWorld(float size, float zoom) => size * (1f / zoom);

    /// <summary>Game world to mouse game pixels: wx + 400, 300 − wy.</summary>
    public static Vector2 WorldToMouse(float wx, float wy) => new(wx + HalfWidth, HalfHeight - wy);

    public static Vector2 WorldToMouse(Vector2 world) => WorldToMouse(world.X, world.Y);

    /// <summary>
    /// Mouse game pixels (window pixels = game pixels: the window is fixed 800×600 (T17 adds scaling); top-left
    /// origin) to game GUI: identity (both top-left, y down, 800×600).
    /// </summary>
    public static Vector2 MouseToGui(float mx, float my) => new(mx, my);

    public static Vector2 MouseToGui(Vector2 mouse) => MouseToGui(mouse.X, mouse.Y);

    /// <summary>Game GUI to mouse game pixels: identity.</summary>
    public static Vector2 GuiToMouse(float gx, float gy) => new(gx, gy);

    public static Vector2 GuiToMouse(Vector2 gui) => GuiToMouse(gui.X, gui.Y);

    // ---- rotation ---------------------------------------------------------------------------

    /// <summary>
    /// Game world rotation (degrees, counter-clockwise in the y-up world: <c>fx/sprite.vert</c>) to yak2d rotation
    /// (clockwise radians).
    /// </summary>
    public static float WorldDegreesToYakRadians(float degrees) => -degrees * DegreesToRadians;

    public static float YakRadiansToWorldDegrees(float radians) => -radians * RadiansToDegrees;

    /// <summary>
    /// Game GUI rotation (degrees) to yak2d rotation (clockwise radians). The same rotation matrix under the
    /// GUI's y-down projection appears clockwise on screen, so the sign is kept.
    /// </summary>
    public static float GuiDegreesToYakRadians(float degrees) => degrees * DegreesToRadians;

    public static float YakRadiansToGuiDegrees(float radians) => radians * RadiansToDegrees;

    // ---- texture coordinates ----------------------------------------------------------------

    /// <summary>
    /// The game's sprite UVs in its own top-left convention: (0,0,1,1), or horizontally mirrored (1,0,0,1)
    /// (mirroring is u0 = 1, u1 = 0).
    /// </summary>
    public static (float U0, float V0, float U1, float V1) SpriteUv(bool mirrored) =>
        mirrored ? (1f, 0f, 0f, 1f) : (0f, 0f, 1f, 1f);

    /// <summary>
    /// Game UVs to yak2d UVs. Identity: the original flips v internally for GL's bottom-left texture origin
    /// (in <c>graphics.js</c>); yak2d takes top-left UVs directly, so that flip is not replicated.
    /// </summary>
    public static (float U0, float V0, float U1, float V1) GameUvToYak(float u0, float v0, float u1, float v1) =>
        (u0, v0, u1, v1);
}
