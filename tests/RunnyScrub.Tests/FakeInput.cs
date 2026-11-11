using System.Numerics;
using System.Reflection;
using Yak2D;

namespace RunnyScrub.Tests;

/// <summary>
/// A test <see cref="IInput"/> built with <see cref="DispatchProxy"/>: the mouse members <see cref="RunnyApp.SampleInput"/>
/// reads answer from the settable properties here, the three per-key members from the key sets; every other
/// <see cref="IInput"/> member (gamepad, lists, the raw snapshot) returns its type's default without being named.
/// </summary>
public class FakeInput : DispatchProxy
{
    public bool LeftPressed { get; set; }

    public bool LeftReleased { get; set; }

    public bool LeftHeld { get; set; }

    public bool RightPressed { get; set; }

    public bool RightReleased { get; set; }

    public bool RightHeld { get; set; }

    public Vector2 Position { get; set; }

    public bool OverWindow { get; set; }

    /// <summary>Keys pressed this frame (<c>WasKeyPressedThisFrame</c>).</summary>
    public HashSet<KeyCode> KeysPressed { get; } = [];

    /// <summary>Keys released this frame (<c>WasKeyReleasedThisFrame</c>).</summary>
    public HashSet<KeyCode> KeysReleased { get; } = [];

    /// <summary>Keys held down (<c>IsKeyCurrentlyPressed</c>).</summary>
    public HashSet<KeyCode> KeysHeld { get; } = [];

    /// <summary>Clears the three key sets.</summary>
    public void ClearKeys()
    {
        KeysPressed.Clear();
        KeysReleased.Clear();
        KeysHeld.Clear();
    }

    public static (IInput Input, FakeInput Fake) Create()
    {
        var proxy = DispatchProxy.Create<IInput, FakeInput>();
        return (proxy, (FakeInput)(object)proxy);
    }

    /// <summary>Sets every button flag to false (position and over-window are kept).</summary>
    public void ClearButtons()
    {
        LeftPressed = LeftReleased = LeftHeld = false;
        RightPressed = RightReleased = RightHeld = false;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var method = targetMethod!;
        switch (method.Name)
        {
            case "WasMousePressedThisFrame":
                return Pick((MouseButton)args![0]!, LeftPressed, RightPressed);
            case "WasMouseReleasedThisFrame":
                return Pick((MouseButton)args![0]!, LeftReleased, RightReleased);
            case "IsMouseCurrentlyPressed":
                return Pick((MouseButton)args![0]!, LeftHeld, RightHeld);
            case "get_MousePosition":
                return Position;
            case "get_IsMouseOverWindow":
                return OverWindow;
            case "WasKeyPressedThisFrame":
                return KeysPressed.Contains((KeyCode)args![0]!);
            case "WasKeyReleasedThisFrame":
                return KeysReleased.Contains((KeyCode)args![0]!);
            case "IsKeyCurrentlyPressed":
                return KeysHeld.Contains((KeyCode)args![0]!);
            default:
                if (method.ReturnType == typeof(void))
                {
                    return null;
                }

                return method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
        }
    }

    private static bool Pick(MouseButton button, bool left, bool right) =>
        button == MouseButton.Left ? left : button == MouseButton.Right && right;
}
