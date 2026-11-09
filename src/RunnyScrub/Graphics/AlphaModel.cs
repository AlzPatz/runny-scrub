namespace RunnyScrub.Graphics;

/// <summary>
/// How the full-screen passes treat alpha (Q27, effects-fit §5 Q-A). The one use site is <see cref="PpMath.Model"/>.
/// </summary>
public enum AlphaModel
{
    /// <summary>
    /// Decided (Q27): the full-screen passes carry <c>col.rgb</c> through unchanged and never multiply rgb by alpha;
    /// alpha only flows along. The JS's SRC_ALPHA blend on premultiplied colour (<c>graphics.js:359-365</c>), which
    /// darkens translucent areas again on every pass, is not reproduced (expected difference E1).
    /// </summary>
    Correct,

    /// <summary>
    /// The original's arithmetic (rgb re-multiplied by alpha on every full-screen pass). Documentation only: nothing
    /// implements it.
    /// </summary>
    JsSourceAlpha,
}
