using System.Numerics;

namespace RunnyScrub.Graphics;

/// <summary>One recorded draw call on a <see cref="StepDrawList"/>.</summary>
public abstract record SceneRequest;

/// <summary>
/// A recorded <see cref="SpriteBatch.Draw"/> (Gui false), <see cref="SpriteBatch.DrawGui"/> (Gui true) or
/// <see cref="SpriteBatch.DrawScreenToWorld"/> (Gui false, FromScreen true: X/Y/W/H are screen values, converted
/// on replay).
/// </summary>
public sealed record SpriteRequest(
    bool Gui, string Tex, float X, float Y, float W, float H, float RotDeg, float Depth,
    float R, float G, float B, float A, float U0, float V0, float U1, float V1, bool FromScreen = false) : SceneRequest;

/// <summary>
/// A recorded <see cref="SpriteBatch.DrawString"/> (Gui false) or <see cref="SpriteBatch.DrawGuiString"/> (Gui true).
/// </summary>
public sealed record TextRequest(
    bool Gui, string Text, string Font, float Size, float X, float Y, float Depth, Justify Justify,
    float R, float G, float B, float A) : SceneRequest;

/// <summary>
/// The draw requests of one fixed step. The JS submitted every draw inside its update (<c>core.js:378-386</c>); here a
/// scene's Update records into this list, the loop clears it at the start of each step, and every frame replays the
/// list of the last step that ran into the <see cref="SpriteBatch"/> (a frame with no step redraws the same list).
/// A pure recorder with <see cref="SpriteBatch"/>'s parameter lists: a = 0 requests are kept here and dropped by the
/// batch on replay.
/// </summary>
public sealed class StepDrawList
{
    private readonly List<SceneRequest> _requests = [];

    public IReadOnlyList<SceneRequest> Requests => _requests;

    /// <summary>
    /// The render camera position as it stood at the end of this step (<c>graphics.camera_x/y</c>); the app
    /// sets the yak2d camera focus to it when the list is drawn. (0,0) after <see cref="Clear"/>.
    /// </summary>
    public Vector2 CameraPosition { get; set; } = Vector2.Zero;

    /// <summary>The render camera zoom as it stood at the end of this step. 1 after <see cref="Clear"/>.</summary>
    public float CameraZoom { get; set; } = 1f;

    public void Clear()
    {
        _requests.Clear();
        CameraPosition = Vector2.Zero;
        CameraZoom = 1f;
    }

    public void Draw(
        string tex, float x, float y, float w, float h, float rotDeg, float depth,
        float r, float g, float b, float a, float u0, float v0, float u1, float v1) =>
        _requests.Add(new SpriteRequest(false, tex, x, y, w, h, rotDeg, depth, r, g, b, a, u0, v0, u1, v1));

    public void DrawGui(
        string tex, float x, float y, float w, float h, float rotDeg, float depth,
        float r, float g, float b, float a, float u0, float v0, float u1, float v1) =>
        _requests.Add(new SpriteRequest(true, tex, x, y, w, h, rotDeg, depth, r, g, b, a, u0, v0, u1, v1));

    /// <summary>Records a <see cref="SpriteBatch.DrawScreenToWorld"/> (<c>requestDraw</c> with convert_to_screen_space = true).</summary>
    public void DrawScreenToWorld(
        string tex, float x, float y, float w, float h, float rotDeg, float depth,
        float r, float g, float b, float a, float u0, float v0, float u1, float v1) =>
        _requests.Add(new SpriteRequest(false, tex, x, y, w, h, rotDeg, depth, r, g, b, a, u0, v0, u1, v1, FromScreen: true));

    public void DrawString(
        string s, string font, float size, float x, float y, float depth, Justify justify,
        float r, float g, float b, float a) =>
        _requests.Add(new TextRequest(false, s, font, size, x, y, depth, justify, r, g, b, a));

    public void DrawGuiString(
        string s, string font, float size, float x, float y, float depth, Justify justify,
        float r, float g, float b, float a) =>
        _requests.Add(new TextRequest(true, s, font, size, x, y, depth, justify, r, g, b, a));

    /// <summary>
    /// Sets the batch's camera to <see cref="CameraPosition"/>/<see cref="CameraZoom"/>, then calls the matching
    /// <see cref="SpriteBatch"/> method for every request, in recording order. Convert-to-world draws are converted
    /// here, with the camera the step ended with. In the JS the camera is written (<c>director.updateCameraBounds</c>)
    /// before the environment draws inside the same update (<c>mainscreen.js:161-188</c>), so it is the same camera
    /// the JS converted with.
    /// </summary>
    public void ReplayInto(SpriteBatch batch)
    {
        batch.SetCamera(CameraPosition, CameraZoom);
        foreach (var request in _requests)
        {
            switch (request)
            {
                case SpriteRequest { Gui: false, FromScreen: true } s:
                    batch.DrawScreenToWorld(s.Tex, s.X, s.Y, s.W, s.H, s.RotDeg, s.Depth, s.R, s.G, s.B, s.A, s.U0, s.V0, s.U1, s.V1);
                    break;
                case SpriteRequest { Gui: false } s:
                    batch.Draw(s.Tex, s.X, s.Y, s.W, s.H, s.RotDeg, s.Depth, s.R, s.G, s.B, s.A, s.U0, s.V0, s.U1, s.V1);
                    break;
                case SpriteRequest s:
                    batch.DrawGui(s.Tex, s.X, s.Y, s.W, s.H, s.RotDeg, s.Depth, s.R, s.G, s.B, s.A, s.U0, s.V0, s.U1, s.V1);
                    break;
                case TextRequest { Gui: false } t:
                    batch.DrawString(t.Text, t.Font, t.Size, t.X, t.Y, t.Depth, t.Justify, t.R, t.G, t.B, t.A);
                    break;
                case TextRequest t:
                    batch.DrawGuiString(t.Text, t.Font, t.Size, t.X, t.Y, t.Depth, t.Justify, t.R, t.G, t.B, t.A);
                    break;
            }
        }
    }
}
