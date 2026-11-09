namespace RunnyScrub.Scenes.Menu;

/// <summary>
/// The seam for <c>graphics.sfx.triggerSimpleScreenSpaceShockWave(x, y, size, seconds)</c> (<c>effects.js</c>), which
/// the keyboard keys call on a hit (<c>menu_keyboard.js:40</c>). The effects port implements it in a later ticket.
/// </summary>
public interface IScreenShockwaves
{
    /// <summary>A screen-space shockwave at GUI point (x, y), growing to <paramref name="size"/> px over <paramref name="seconds"/>.</summary>
    void TriggerSimpleScreenSpaceShockWave(double x, double y, double size, double seconds);
}

/// <summary>A no-op <see cref="IScreenShockwaves"/> until the effects ticket lands one.</summary>
public sealed class NullScreenShockwaves : IScreenShockwaves
{
    /// <inheritdoc />
    public void TriggerSimpleScreenSpaceShockWave(double x, double y, double size, double seconds)
    {
    }
}
