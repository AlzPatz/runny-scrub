namespace RunnyScrub.Engine;

/// <summary>
/// One colour-effect state (<c>effectsstate.js:1-8</c>): the four effect toggles, the colourise mix colour, the
/// pixellate divisions, the frame-feedback blur and the old-movie flag. JS numbers stay double.
/// </summary>
public sealed class EffectsState
{
    /// <summary>Index of the negative toggle in <see cref="Effects"/>.</summary>
    public const int Negative = 0;

    /// <summary>Index of the grayscale toggle in <see cref="Effects"/>.</summary>
    public const int Grayscale = 1;

    /// <summary>Index of the colourise toggle in <see cref="Effects"/>.</summary>
    public const int Colourise = 2;

    /// <summary>Index of the pixellate toggle in <see cref="Effects"/>.</summary>
    public const int Pixellate = 3;

    /// <summary>[NEGATIVE, GRAYSCALE, COLOURISE, PIXELATE] (<c>effectsstate.js:2</c>).</summary>
    public double[] Effects { get; set; } = new double[4];

    /// <summary>R, G, B, A (<c>effectsstate.js:3</c>).</summary>
    public double[] MixColour { get; set; } = new double[4];

    public double PixDivX { get; set; }

    public double PixDivY { get; set; }

    /// <summary>0 to 1 (<c>effectsstate.js:6</c>).</summary>
    public double Blur { get; set; }

    public bool OldMovie { get; set; }

    /// <summary>A deep copy (the arrays are copied too).</summary>
    public EffectsState Clone()
    {
        var copy = new EffectsState();
        copy.CopyFrom(this);
        return copy;
    }

    /// <summary>Copies every field of <paramref name="other"/> into this state; the arrays are copied, not shared.</summary>
    public void CopyFrom(EffectsState other)
    {
        Set(other.Effects, other.MixColour, other.PixDivX, other.PixDivY, other.Blur, other.OldMovie);
    }

    /// <summary>Sets every field; the arrays are copied, so a caller's array is never aliased.</summary>
    public void Set(double[] effects, double[] mixColour, double pixDivX, double pixDivY, double blur, bool oldMovie)
    {
        Effects = (double[])effects.Clone();
        MixColour = (double[])mixColour.Clone();
        PixDivX = pixDivX;
        PixDivY = pixDivY;
        Blur = blur;
        OldMovie = oldMovie;
    }
}
