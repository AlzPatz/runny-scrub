using RunnyScrub.Engine;

namespace RunnyScrub.Graphics;

/// <summary>
/// The swDraw quads of the shockwave gradient buffer (<c>graphics.js:1381-1415</c> renderShockWaveGradient,
/// <c>graphics.js:2079-2167</c> updateShockWaveBuffer, <c>fx/shockwave.vert</c>/<c>.frag</c>): each live wave is a
/// "shockwave" (<c>explode_displace.png</c>) quad of Size×Size centred on (X, Y), rotation 0, UVs (0,1)-(1,0) (the
/// map flipped vertically), with premultiplied colour (i, i, i, i). Screen-space waves are converted to the world with the drawn step's camera
/// through <see cref="SpriteBatch.DrawScreenToWorld"/> (<c>returnWorldPoint</c>, size ×1/zoom,
/// <c>graphics.js:2099-2108</c>). The quads are drawn with the world camera (zoom included) into the 400×300 buffer.
/// Unlike sprites, this quad is flipped: the JS uploads textures with <c>UNPACK_FLIP_Y_WEBGL</c>
/// (<c>graphics.js:357</c>) and sprites undo that with <c>1 - y</c> in requestDraw, but updateShockWaveBuffer writes
/// texcoord (0,0) on the top-left vertex (<c>graphics.js:2131-2147</c>), so the original draws the map upside down.
/// </summary>
/// <remarks>
/// Correct alpha (Q27, E1): <see cref="SpriteBatch.TryMakeTint"/> turns (i, i, i, i) into the straight tint
/// (1, 1, 1, i), blended with <c>BlendState.Alpha</c>, instead of the JS's premultiplied texel × i blended again with
/// SRC_ALPHA (a double multiply). A wave whose intensity has reached 0 is dropped by <see cref="SpriteBatch.TryMakeTint"/>,
/// as the JS quad would have been invisible.
/// </remarks>
public static class ShockwaveQuads
{
    /// <summary>The texture table name of <c>system/explode_displace</c> (<c>core.js:157</c>).</summary>
    public const string Texture = "shockwave";

    /// <summary>
    /// The JS depth for a slot. <c>graphics.js:2085-2159</c> fills the buffer in slot order and the JS had no depth
    /// test, so slot order is draw order. <see cref="SpriteBatch.Flush"/> puts a larger JS depth further back: slot 0
    /// is drawn first (furthest back).
    /// </summary>
    public static float DepthFor(int slot) => Effects.SwavMaxNumber - slot;

    /// <summary>
    /// Records one quad per live wave of <paramref name="state"/> into <paramref name="batch"/>; nothing while
    /// shockwaves are off or no slot is live (<see cref="PassPlanner.WavesLive"/>). The batch's camera must be the
    /// drawn step's (<see cref="SpriteBatch.SetCamera"/>).
    /// </summary>
    public static void Record(RenderState state, SpriteBatch batch)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(batch);
        if (!PassPlanner.WavesLive(state))
        {
            return;
        }

        foreach (var w in state.Waves)
        {
            // shockwave.frag: gl_FragColor = vIntensity * texel → premultiplied (i, i, i, i).
            var i = w.Intensity;
            if (w.IsScreenSpace)
            {
                // graphics.js:2099-2108: returnWorldPoint, halfs *= camera_one_over_zoom.
                batch.DrawScreenToWorld(
                    Texture, w.X, w.Y, w.Size, w.Size, 0f, DepthFor(w.Slot), i, i, i, i, 0f, 1f, 1f, 0f);
            }
            else
            {
                batch.Draw(Texture, w.X, w.Y, w.Size, w.Size, 0f, DepthFor(w.Slot), i, i, i, i, 0f, 1f, 1f, 0f);
            }
        }
    }
}
