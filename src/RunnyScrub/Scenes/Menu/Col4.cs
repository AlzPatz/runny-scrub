namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// The JS <c>col4</c> (<c>js/engine/useful.js:62-109</c>) as an immutable value in doubles. The menu code passes colours
/// to the draw API premultiplied, exactly as the JS does; <see cref="Graphics.SpriteBatch.TryMakeTint"/> applies the
/// alpha rule.
/// </summary>
public readonly record struct Col4(double R, double G, double B, double A)
{
    /// <summary><c>col4.scale</c> / <c>scaleSelf</c> (<c>useful.js:97-109</c>): every channel times <paramref name="s"/>.</summary>
    public Col4 Scale(double s) => new(R * s, G * s, B * s, A * s);
}
