using System.Numerics;
using RunnyScrub.Tools;

namespace RunnyScrub.Engine;

/// <summary>
/// What one engine frame reports for the mouse: this frame's edges, the held state, the position in game pixels
/// (window pixels = game pixels: the window is fixed 800×600 (T17 adds scaling); top-left origin) and whether the
/// mouse is over the game picture (<c>input.inputMouse_isOverCanvas</c> in the original <c>input.js</c>).
/// </summary>
public readonly record struct FrameInput(
    bool LeftPressed,
    bool LeftReleased,
    bool LeftHeld,
    bool RightPressed,
    bool RightReleased,
    bool RightHeld,
    Vector2 MousePosition,
    bool MouseOverWindow = false);

/// <summary>
/// The input one fixed step sees. In the JS the pressed/released flags live for exactly one update
/// (<c>core.js:378-386</c> clears the buffers after each frame); here they live for one step.
/// <see cref="MousePosition"/> is in game pixels (window pixels = game pixels: the window is fixed 800×600 (T17 adds
/// scaling); top-left origin); world and GUI positions go through <see cref="CoordinateHelper"/>.
/// </summary>
public readonly record struct StepInputState(
    bool LeftPressed,
    bool LeftReleased,
    bool LeftHeld,
    bool RightPressed,
    bool RightReleased,
    bool RightHeld,
    Vector2 MousePosition,
    bool MouseOverWindow = false)
{
    public Vector2 MouseWorld => CoordinateHelper.MouseToWorld(MousePosition);

    public Vector2 MouseGui => CoordinateHelper.MouseToGui(MousePosition);
}

/// <summary>
/// Per-step input latch. Each frame ORs its pressed/released edges into the latch and overwrites the held flags, the
/// position and the over-window flag; the first step that runs consumes the edges. An edge seen in a frame that runs no
/// step is kept for the next step; in a frame that runs two steps only the first sees it. Pure: no yak2d types.
/// Touch is not ported (Q7).
/// </summary>
public sealed class StepInput
{
    /// <summary>Where a scripted click is released: the picture centre, in game pixels (800×600, top-left origin).</summary>
    public static readonly Vector2 AutoclickPosition = new(400f, 300f);

    private readonly HashSet<int> _autoclick;
    private readonly Dictionary<int, List<InputScriptEvent>> _script = new();

    private bool _leftPressed;
    private bool _leftReleased;
    private bool _rightPressed;
    private bool _rightReleased;
    private bool _leftHeld;
    private bool _rightHeld;
    private Vector2 _mouse;
    private bool _overWindow;

    // RUNNY_INPUT_SCRIPT state: held from a scripted press until a scripted release; the position from the first move.
    private bool _scriptHeld;
    private bool _scriptPositionActive;
    private Vector2 _scriptPosition;

    /// <param name="autoclickTicks">
    /// Steps (numbered by the tick they complete, as FrameCapture counts) that report a scripted left release at the
    /// window centre (RUNNY_AUTOCLICK_TICKS).
    /// </param>
    /// <param name="script">
    /// Scripted events (RUNNY_INPUT_SCRIPT, <see cref="InputScriptSettings"/>), on the steps numbered the same way.
    /// </param>
    public StepInput(IReadOnlyCollection<int> autoclickTicks, IReadOnlyList<InputScriptEvent> script)
    {
        _autoclick = [.. autoclickTicks];
        foreach (var e in script)
        {
            if (!_script.TryGetValue(e.Tick, out var list))
            {
                list = [];
                _script[e.Tick] = list;
            }

            list.Add(e);
        }
    }

    public StepInput(IReadOnlyCollection<int> autoclickTicks)
        : this(autoclickTicks, [])
    {
    }

    public StepInput()
        : this([])
    {
    }

    /// <summary>Records one engine frame's input.</summary>
    public void Frame(FrameInput f)
    {
        _leftPressed |= f.LeftPressed;
        _leftReleased |= f.LeftReleased;
        _rightPressed |= f.RightPressed;
        _rightReleased |= f.RightReleased;
        _leftHeld = f.LeftHeld;
        _rightHeld = f.RightHeld;
        _mouse = f.MousePosition;
        _overWindow = f.MouseOverWindow;
    }

    /// <summary>
    /// The input for the step that completes tick <paramref name="stepTick"/>. Clears the pressed/released latch;
    /// held flags, position and over-window persist.
    /// </summary>
    public StepInputState Consume(int stepTick)
    {
        var state = new StepInputState(
            _leftPressed, _leftReleased, _leftHeld, _rightPressed, _rightReleased, _rightHeld, _mouse, _overWindow);
        _leftPressed = false;
        _leftReleased = false;
        _rightPressed = false;
        _rightReleased = false;

        if (_autoclick.Contains(stepTick))
        {
            state = state with { LeftReleased = true, MousePosition = AutoclickPosition };
        }

        if (_script.TryGetValue(stepTick, out var events))
        {
            foreach (var e in events)
            {
                switch (e.Kind)
                {
                    case InputScriptKind.Press:
                        state = state with { LeftPressed = true };
                        _scriptHeld = true;
                        break;
                    case InputScriptKind.Release:
                        state = state with { LeftReleased = true };
                        _scriptHeld = false;
                        break;
                    case InputScriptKind.Move:
                        _scriptPosition = e.Position;
                        _scriptPositionActive = true;
                        break;
                }
            }
        }

        // From the first scripted move on, the scripted position is reported with the mouse over the window; before
        // it, the real mouse.
        if (_scriptPositionActive)
        {
            state = state with { MousePosition = _scriptPosition, MouseOverWindow = true };
        }

        if (_scriptHeld)
        {
            state = state with { LeftHeld = true };
        }

        return state;
    }
}
