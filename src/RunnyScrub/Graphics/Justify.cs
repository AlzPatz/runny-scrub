namespace RunnyScrub.Graphics;

/// <summary>
/// Text justification for <see cref="SpriteBatch.DrawString"/> and <see cref="SpriteBatch.DrawGuiString"/>.
/// The JS passed the strings "left"/"centre"/"right" (<c>graphics.js</c>); an enum makes a raw code reaching the
/// draw call impossible.
/// </summary>
public enum Justify
{
    Left,
    Centre,
    Right,
}

/// <summary>Maps one-letter justify codes to <see cref="Justify"/>.</summary>
public static class JustifyCode
{
    /// <summary>
    /// 'L' → Left, 'C' → Centre, 'R' → Right. Any other code throws <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public static Justify FromCode(char code) => code switch
    {
        'L' => Justify.Left,
        'C' => Justify.Centre,
        'R' => Justify.Right,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "justify code must be 'L', 'C' or 'R'"),
    };
}
