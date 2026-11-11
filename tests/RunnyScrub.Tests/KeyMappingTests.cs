using Yak2D;
using InputMode = RunnyScrub.Engine.InputMode;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="RunnyApp.KeyToChar"/>: the typed-key table by key position. Name entry: A-Z, both digit rows, Space as
/// '_', Backspace, Enter (not with Alt), keypad Enter and Esc; menus: only Space, as ' '; in game: nothing.
/// </summary>
public class KeyMappingTests
{
    private static readonly (KeyCode Key, char Char)[] Letters =
    [
        (KeyCode.A, 'A'), (KeyCode.B, 'B'), (KeyCode.C, 'C'), (KeyCode.D, 'D'), (KeyCode.E, 'E'), (KeyCode.F, 'F'),
        (KeyCode.G, 'G'), (KeyCode.H, 'H'), (KeyCode.I, 'I'), (KeyCode.J, 'J'), (KeyCode.K, 'K'), (KeyCode.L, 'L'),
        (KeyCode.M, 'M'), (KeyCode.N, 'N'), (KeyCode.O, 'O'), (KeyCode.P, 'P'), (KeyCode.Q, 'Q'), (KeyCode.R, 'R'),
        (KeyCode.S, 'S'), (KeyCode.T, 'T'), (KeyCode.U, 'U'), (KeyCode.V, 'V'), (KeyCode.W, 'W'), (KeyCode.X, 'X'),
        (KeyCode.Y, 'Y'), (KeyCode.Z, 'Z'),
    ];

    private static readonly (KeyCode Key, char Char)[] Digits =
    [
        (KeyCode.Number0, '0'), (KeyCode.Number1, '1'), (KeyCode.Number2, '2'), (KeyCode.Number3, '3'),
        (KeyCode.Number4, '4'), (KeyCode.Number5, '5'), (KeyCode.Number6, '6'), (KeyCode.Number7, '7'),
        (KeyCode.Number8, '8'), (KeyCode.Number9, '9'),
        (KeyCode.Keypad0, '0'), (KeyCode.Keypad1, '1'), (KeyCode.Keypad2, '2'), (KeyCode.Keypad3, '3'),
        (KeyCode.Keypad4, '4'), (KeyCode.Keypad5, '5'), (KeyCode.Keypad6, '6'), (KeyCode.Keypad7, '7'),
        (KeyCode.Keypad8, '8'), (KeyCode.Keypad9, '9'),
    ];

    private static readonly (KeyCode Key, char Char)[] Controls =
    [
        (KeyCode.Space, '_'), (KeyCode.BackSpace, '\b'), (KeyCode.Enter, '\n'), (KeyCode.KeypadEnter, '\n'),
        (KeyCode.Escape, '\x1b'),
    ];

    private static IEnumerable<(KeyCode Key, char Char)> All => Letters.Concat(Digits).Concat(Controls);

    [Fact]
    public void TextEntry_EveryKeyMapsToItsCharacter()
    {
        foreach (var (key, c) in All)
        {
            Assert.Equal(c, RunnyApp.KeyToChar(key, false, InputMode.TextEntry));
        }

        // 26 letters, 20 digit keys, 5 controls.
        Assert.Equal(51, All.Count());
    }

    [Fact]
    public void TextEntry_WithAltHeld_EnterMapsToNothing_TheRestUnchanged()
    {
        Assert.Null(RunnyApp.KeyToChar(KeyCode.Enter, true, InputMode.TextEntry));
        Assert.Equal('\n', RunnyApp.KeyToChar(KeyCode.KeypadEnter, true, InputMode.TextEntry));
        Assert.Equal('R', RunnyApp.KeyToChar(KeyCode.R, true, InputMode.TextEntry));
    }

    [Fact]
    public void TextEntry_OtherKeysMapToNothing()
    {
        foreach (var key in new[] { KeyCode.Tab, KeyCode.F11, KeyCode.AltLeft, KeyCode.AltRight })
        {
            Assert.Null(RunnyApp.KeyToChar(key, false, InputMode.TextEntry));
        }
    }

    [Fact]
    public void Menu_OnlySpaceMaps_ToASpace()
    {
        Assert.Equal(' ', RunnyApp.KeyToChar(KeyCode.Space, false, InputMode.Menu));
        foreach (var (key, _) in All.Where(k => k.Key != KeyCode.Space))
        {
            Assert.Null(RunnyApp.KeyToChar(key, false, InputMode.Menu));
            Assert.Null(RunnyApp.KeyToChar(key, true, InputMode.Menu));
        }
    }

    [Fact]
    public void Game_NoKeyMaps()
    {
        foreach (var (key, _) in All)
        {
            Assert.Null(RunnyApp.KeyToChar(key, false, InputMode.Game));
        }
    }

    [Fact]
    public void TheSampledTable_HoldsEveryMappedKeyOnce()
    {
        var table = RunnyApp.TypedKeyTable;
        Assert.Equal(All.Count(), table.Count);
        Assert.Equal(table.Count, table.Distinct().Count());
        Assert.All(All, k => Assert.Contains(k.Key, table));
    }
}
