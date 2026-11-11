namespace RunnyScrub.Engine;

/// <summary>
/// Esc on the Set Name screen is Cancel, and acts on the press; the fullscreen keys act on the release
/// (<see cref="RunnyApp.NextDisplayState"/>). The press cancels the name entry and the director leaves <c>login</c> in
/// that step, so the release can arrive a frame later with text entry already off. This guard remembers that the Esc
/// press happened during text entry and swallows the matching release. Pure: one instance per app.
/// </summary>
public sealed class EscapeGuard
{
    private bool _armed;

    /// <summary>
    /// The Esc release the fullscreen keys may act on: false while <paramref name="textEntryActive"/>, and false for
    /// the first release after an Esc press seen during text entry (even if text entry has ended since). Any release
    /// disarms the guard.
    /// </summary>
    public bool FilterRelease(bool escPressed, bool escReleased, bool textEntryActive)
    {
        if (escPressed && textEntryActive)
        {
            _armed = true;
        }

        var result = escReleased && !_armed && !textEntryActive;
        if (escReleased)
        {
            _armed = false;
        }

        return result;
    }
}
