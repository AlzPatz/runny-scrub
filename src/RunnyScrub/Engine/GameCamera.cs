using System.Numerics;

namespace RunnyScrub.Engine;

/// <summary>
/// The render camera (<c>graphics.camera_x/y</c> and the camera zoom). It is never reset per step: it keeps the last
/// value a scene set (survey §2 "Timing model"). Rotation is always 0 (<c>splashscreen.js:16</c> is the only
/// <c>setCameraRot</c> call, and it sets 0), so there is no rotation member.
/// </summary>
public sealed class GameCamera
{
    /// <summary>The camera position in world pixels (<c>graphics.camera_x/y</c>).</summary>
    public Vector2 Position { get; set; } = Vector2.Zero;

    /// <summary>The camera zoom; 1 shows 800×600 world pixels.</summary>
    public float Zoom { get; set; } = 1f;
}
