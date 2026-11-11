namespace RunnyScrub.Engine;

/// <summary>
/// What the keyboard means this frame, decided once at frame start from the current scene
/// (<see cref="RunnyScrub.Scenes.IScene.InputMode"/>): on <see cref="Menu"/> screens Space reaches the director as a
/// <c>' '</c> in <see cref="StepInputState.TypedKeys"/> (the screen's default button); in <see cref="Game"/> Space is
/// merged into the left button (held = jump); in <see cref="TextEntry"/> (the Set Name screen) letters, digits, Space
/// (<c>'_'</c>), Backspace, Enter and Esc are typed.
/// </summary>
public enum InputMode
{
    Menu,
    Game,
    TextEntry,
}
