using System.Numerics;
using RunnyScrub.Engine;

namespace RunnyScrub.Scenes;

/// <summary>
/// <c>director.js</c>, the camera part (T9): the camera focus and its world bounds, the menu state, and the menu
/// background scroll. The menus themselves (the other states of <c>update</c>, <c>:171-1335</c>, and the entry
/// actions of <c>changestate_menu</c>, <c>:1433-1567</c>) are T10's, which extends this class. The <c>main</c> values
/// it reads are <see cref="MainWorld"/>'s constants.
/// </summary>
public sealed class Director
{
    /// <summary><c>cameraFocus.x</c> (<c>director.js:9</c>, vec2(0,0)).</summary>
    public double CameraFocusX { get; set; }

    /// <summary><c>cameraFocus.y</c> (<c>director.js:9</c>).</summary>
    public double CameraFocusY { get; set; }

    // director.js:10-13 declare the bounds without a value, so they are undefined until the first updateCameraBounds
    // (mainscreen.js:179). The scenery update (mainscreen.js:176) reads them before that on the main screen's first
    // update; NaN keeps the JS's result there (every comparison with undefined is false, arithmetic gives NaN).
    public double CameraWorldLeft { get; set; } = double.NaN;
    public double CameraWorldRight { get; set; } = double.NaN;
    public double CameraWorldTop { get; set; } = double.NaN;
    public double CameraWorldBottom { get; set; } = double.NaN;

    /// <summary><c>state</c> (<c>director.js:18</c>); null (undefined) until <see cref="InitialiseMenu"/>.</summary>
    public string? State { get; private set; }

    /// <summary><c>stageTimer</c> (<c>director.js:20</c>), seconds.</summary>
    public double StageTimer { get; private set; }

    /// <summary><c>menuFrameWidth</c> (<c>director.js:26</c>).</summary>
    public double MenuFrameWidth { get; private set; }

    /// <summary><c>menuFrameHeight</c> (<c>director.js:27</c>).</summary>
    public double MenuFrameHeight { get; private set; }

    /// <summary><c>manu_targetY</c> (<c>director.js:1353</c>, the JS's spelling).</summary>
    public double ManuTargetY { get; private set; }

    /// <summary><c>deltaY</c> (<c>director.js:1354</c>).</summary>
    public double DeltaY { get; private set; }

    /// <summary>
    /// <c>updateCameraBounds</c> (<c>director.js:121-131</c>): the render camera = the focus (<c>graphics.camera_x/y</c>),
    /// then the world bounds from the focus ± the half screen × <c>camera_one_over_zoom</c>. <c>centreScreen</c>
    /// (<c>:131</c>) is the menus' (T10).
    /// </summary>
    public void UpdateCameraBounds(GameCamera camera)
    {
        // :123-124
        camera.Position = new Vector2((float)CameraFocusX, (float)CameraFocusY);
        // graphics.camera_one_over_zoom
        var oneOverZoom = 1.0 / camera.Zoom;
        // :127-130 (graphics.c_halfwidth / c_halfheight)
        CameraWorldLeft = CameraFocusX - (CoordinateHelper.HalfWidth * oneOverZoom);
        CameraWorldRight = CameraFocusX + (CoordinateHelper.HalfWidth * oneOverZoom);
        CameraWorldTop = CameraFocusY + (CoordinateHelper.HalfHeight * oneOverZoom);
        CameraWorldBottom = CameraFocusY - (CoordinateHelper.HalfHeight * oneOverZoom);
    }

    /// <summary><c>initialise_menu</c> (<c>director.js:134-136</c>).</summary>
    public void InitialiseMenu()
    {
        State = "start";
    }

    /// <summary>
    /// <c>update</c> (<c>director.js:138-343</c>), T9 part: the <c>"start"</c> case (<c>:163-170</c>), the menu scroll
    /// for every state but <c>"game"</c> (<c>:1338-1340</c>) and the stage timer (<c>:1342</c>). Every other state is
    /// T10's and does nothing here yet.
    /// </summary>
    public void Update(PlatformBuilder platforms)
    {
        switch (State)
        {
            case "start":
                // :164-169
                CameraFocusX = 0.0;
                CameraFocusY = 0.0;
                StageTimer = 0.0;
                ChangeStateMenu("bg_grayborder_in");
                MenuFrameWidth = CoordinateHelper.Width - (2.0 * MainWorld.BgFrameBorderoffset);
                MenuFrameHeight = CoordinateHelper.Height - (2.0 * MainWorld.BgFrameBorderoffset);
                break;
            default:
                // :171-1335: the menu and game states (T10, T13).
                break;
        }

        // :1338-1340
        if (State != "game")
        {
            ApplyStandardMenuBackgroundScroll(platforms);
        }

        // :1342, frameTimer.seconds = the float step widened to double.
        StageTimer += FixedStepClock.StepSeconds;
    }

    /// <summary>
    /// <c>applyStandardMenuBackgroundScroll</c> (<c>director.js:1345-1357</c>): x moves a fixed
    /// floor(0.016666667 · 2000) = 33 px per step (Q18: a per-frame amount, exact under the fixed 1/60 step), and y
    /// eases 10 % of the way toward the nearest platform's top, then is floored.
    /// </summary>
    public void ApplyStandardMenuBackgroundScroll(PlatformBuilder platforms)
    {
        // :1350
        CameraFocusX += Math.Floor(0.016666667 * MainWorld.WorldMenuScrollSpeed);
        // :1353-1356
        ManuTargetY = platforms.FindNearestPlatformHeight(CameraFocusX);
        DeltaY = MainWorld.WorldMenuTargetYAttractionScalar * (ManuTargetY - CameraFocusY);
        CameraFocusY += DeltaY;
        CameraFocusY = Math.Floor(CameraFocusY);
    }

    /// <summary>
    /// <c>changestate_menu</c> (<c>director.js:1433-1567</c>): only the state change (<c>:1435</c>) for now; the entry
    /// actions per state are T10's.
    /// </summary>
    public void ChangeStateMenu(string state)
    {
        State = state;
    }
}
