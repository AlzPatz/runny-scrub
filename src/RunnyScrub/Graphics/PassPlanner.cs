using RunnyScrub.Engine;

namespace RunnyScrub.Graphics;

/// <summary>The render targets of the effects pipeline (effects-fit §2).</summary>
public enum PassTarget
{
    /// <summary>The world sprites (the JS OFFSCREEN1).</summary>
    GameRT,

    /// <summary>The post-process output (the JS OFFSCREEN2).</summary>
    PpRT,

    /// <summary>Frame-feedback buffer 0 (<c>alternatingTexture[0]</c>).</summary>
    Alt0,

    /// <summary>Frame-feedback buffer 1 (<c>alternatingTexture[1]</c>).</summary>
    Alt1,

    /// <summary>The flat, lit CRT image (no JS counterpart: the crtlit pass of the split CRT).</summary>
    CrtLitRT,

    /// <summary>The JS SHOCKWAVE_ADDITIONAL buffer: CRT + GUI before the ALL-mode shockwave.</summary>
    SwAddRT,

    /// <summary>The 400×300 shockwave gradient buffer.</summary>
    SwGradRT,

    /// <summary>The final 800×600 image (the JS backbuffer); capture reads it.</summary>
    OutRT,
}

/// <summary>One pass of the effects pipeline, as <see cref="PassPlanner.Plan"/> lists them.</summary>
public abstract record RenderPass
{
    /// <summary>
    /// Clear the shockwave gradient buffer to (.5, .5, .5, 1) and draw the live wave quads (swDraw,
    /// <see cref="ShockwaveQuads"/>) into it with the world camera (<c>graphics.js:1381-1415</c>).
    /// </summary>
    public sealed record ClearGradient : RenderPass;

    /// <summary>Clear gameRT to black (<c>graphics.js:130</c>) and draw the world stage into it.</summary>
    public sealed record World : RenderPass;

    /// <summary>ppMax gameRT → ppRT; <paramref name="WithWave"/>: the GAMEONLY shockwave is applied inside it.</summary>
    public sealed record PostProcess(bool WithWave) : RenderPass;

    /// <summary>Frame-feedback combine: ppRT + <paramref name="Read"/> → <paramref name="Write"/>.</summary>
    public sealed record Combine(PassTarget Read, PassTarget Write) : RenderPass;

    /// <summary>The flat crtlit pass: <paramref name="Source"/> + shadow mask → crtLitRT.</summary>
    public sealed record CrtLit(PassTarget Source) : RenderPass;

    /// <summary>Clear <paramref name="Target"/> to (.05, .05, .05) and warp crtLitRT onto it with the curved mesh.</summary>
    public sealed record CrtMesh(PassTarget Target) : RenderPass;

    /// <summary>A depth clear, then the GUI stage drawn into <paramref name="Target"/> (<c>graphics.js:1596-1601</c>).</summary>
    public sealed record Gui(PassTarget Target) : RenderPass;

    /// <summary>The ALL-mode shockwave (<c>shockwaveonly.frag</c>): <paramref name="Source"/> + gradient → <paramref name="Target"/>.</summary>
    public sealed record ShockwaveOnly(PassTarget Source, PassTarget Target) : RenderPass;

    /// <summary>A straight copy of <paramref name="Source"/> to <paramref name="Target"/>.</summary>
    public sealed record Copy(PassTarget Source, PassTarget Target) : RenderPass;
}

/// <summary>A frame's passes in order, and the ping-pong index for the next frame.</summary>
public sealed record PassPlan(IReadOnlyList<RenderPass> Passes, int NextPing);

/// <summary>
/// The pass order of <c>graphics.js:1103-1329</c> for a <see cref="RenderState"/> (effects-fit §0 and §2's
/// pseudo-code). Pure C#: the yak2d bridge (<c>RenderPipeline.Render</c>) executes the plan.
/// </summary>
public static class PassPlanner
{
    /// <summary>
    /// The passes for one frame with ping-pong index <paramref name="ping"/> (0 or 1). Shockwaves count as live when
    /// they are on and at least one slot is live (<c>sfx.swav_num_active &gt; 0</c>, <c>graphics.js:1107</c>). The
    /// combine pass reads <c>alt[1 − ping]</c> and writes <c>alt[ping]</c>; the index flips only when combine ran
    /// (<c>graphics.js:1855-1869</c>).
    /// </summary>
    /// <remarks>
    /// Only the <c>renderGUIOverEffects == true</c> branch is ported: every preset sets it (<c>effects.js:48</c>,
    /// <c>effectscontroller.js:23,33</c>). The false branch (<c>graphics.js:1184-1192, 1297-1304, 1317-1319</c>) is not
    /// ported and throws <see cref="NotSupportedException"/>.
    /// </remarks>
    public static PassPlan Plan(RenderState s, int ping)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (ping is not (0 or 1))
        {
            throw new ArgumentOutOfRangeException(nameof(ping), ping, "the ping-pong index is 0 or 1");
        }

        if (!s.RenderGuiOverEffects)
        {
            throw new NotSupportedException(
                "renderGUIOverEffects == false is not ported (graphics.js:1184-1192, 1297-1304, 1317-1319)");
        }

        var waves = WavesLive(s);
        var allWave = waves && s.Mode == ShockwaveMode.All;
        var passes = new List<RenderPass>();

        if (waves)
        {
            passes.Add(new RenderPass.ClearGradient());
        }

        passes.Add(new RenderPass.World());
        passes.Add(new RenderPass.PostProcess(GameOnlyWave(s)));

        var src = PassTarget.PpRT;
        if (s.CombineOn)
        {
            passes.Add(new RenderPass.Combine(Read: Alt(1 - ping), Write: Alt(ping)));
            src = Alt(ping);
        }

        if (s.CrtOn)
        {
            var dst = allWave ? PassTarget.SwAddRT : PassTarget.OutRT;
            passes.Add(new RenderPass.CrtLit(src));
            passes.Add(new RenderPass.CrtMesh(dst));
            // graphics.js:1596 switches on the misspelt SHOCWAVE_ADDITIONAL and works because renderCRT left SWADD
            // bound (:1694): ported as GUI → the CRT's target.
            passes.Add(new RenderPass.Gui(dst));
            if (allWave)
            {
                passes.Add(new RenderPass.ShockwaveOnly(PassTarget.SwAddRT, PassTarget.OutRT));
            }
        }
        else if (allWave)
        {
            // The splash branch with waves: the GUI goes into the feedback buffer (the splash draws no GUI).
            passes.Add(new RenderPass.Gui(src));
            passes.Add(new RenderPass.ShockwaveOnly(src, PassTarget.OutRT));
        }
        else
        {
            passes.Add(new RenderPass.Copy(src, PassTarget.OutRT));
            passes.Add(new RenderPass.Gui(PassTarget.OutRT));
        }

        // graphics.js:1860-1866
        var nextPing = s.CombineOn ? 1 - ping : ping;
        return new PassPlan(passes, nextPing);
    }

    /// <summary>
    /// <c>graphics.js:1107</c>: shockwaves are live when they are on and at least one slot is live. The planner, the
    /// pp uniforms and <see cref="ShockwaveQuads"/> share this predicate.
    /// </summary>
    public static bool WavesLive(RenderState s) => s.ShockwaveOn && s.Waves.Count > 0;

    /// <summary>The GAMEONLY wave is applied inside pp (<c>ppMax.frag:83-87</c>): live waves in GameOnly mode.</summary>
    public static bool GameOnlyWave(RenderState s) => WavesLive(s) && s.Mode == ShockwaveMode.GameOnly;

    private static PassTarget Alt(int index) => index == 0 ? PassTarget.Alt0 : PassTarget.Alt1;
}
