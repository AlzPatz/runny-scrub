using RunnyScrub.Engine;

namespace RunnyScrub.Graphics;

/// <summary>
/// Advances the frame feedback (the combine pass and the alt[0]/alt[1] ping-pong index) once per completed fixed step,
/// not once per rendered frame. Pure C#: <c>RunnyApp.Rendering</c> asks it for the plans to execute on each render.
/// </summary>
/// <remarks>
/// <para>
/// The original runs one render per <c>requestAnimationFrame</c> and swaps the feedback buffers at its end
/// (<c>graphics.js:1855-1869</c>); the reference capture steps exactly one rAF per 1/60 s (asset a-f1b0c32f32aa0209,
/// <c>tool/harness.js:5, 107-110, 138</c>). So the trail's build-up in the reference frames is a function of the step
/// count. yak2d draws on a loop decoupled from the fixed update (<c>Yak2D.Api.xml</c>,
/// <c>StartupConfig.UpdatePeriodType</c>: "Framework update and draw iterations are on different loop cycles"), so a
/// per-draw feedback would build up by how often the window is drawn instead.
/// </para>
/// <para>
/// <c>k = tick − RenderedTick</c> steps since the last render (negative counts as 0):
/// </para>
/// <list type="bullet">
/// <item>k ≥ 1 → min(k, <see cref="MaxAdvancesPerRender"/>) plans, each <see cref="PassPlanner.Plan"/> at the current
/// index followed by <c>Ping = plan.NextPing</c>, so the index flips only when a plan holds a Combine pass, as
/// <see cref="PassPlanner"/> decides.</item>
/// <item>k = 0 → one plan and <see cref="Ping"/> unchanged: the last advance's plan again (planned at the index that
/// advance used). It reads the same alt buffer, which nothing has written since, with the same step's state and draw
/// list, so it rewrites the target with identical values and shows the same image: re-rendering a step is idempotent.
/// (Planning at <see cref="Ping"/> instead would show one more advance than steps taken until the next step.) Before
/// any advance it is the plan at <see cref="Ping"/>.</item>
/// </list>
/// <para>
/// For k ≥ 2 the intermediate steps' draw lists are gone (<see cref="StepDrawList"/> keeps the last step only), so the
/// last step's state and draw list are reused for every advance. That is exact for one step or fewer per render, for
/// the reference schedule, and while the state is constant; after a longer stall the cap leaves the trail within
/// 0.735^10 (the red channel's feedback factor at blur 0.7, about 0.046) of the fixed point the skipped advances would
/// have converged it to. Capture runs hold the step loop on <see cref="IsBehind"/> (<c>RunnyApp.OnStartup</c>), so
/// there k ≤ 1 and every advance uses its own step's state, as the reference schedule does.
/// </para>
/// </remarks>
public sealed class FeedbackClock
{
    /// <summary>The most feedback advances one render executes (after a stall).</summary>
    public const int MaxAdvancesPerRender = 10;

    // The index the last advance was planned at; null before the first advance.
    private int? _lastAdvancePing;

    /// <summary>The ping-pong index of the next advance: write alt[Ping], read alt[1 − Ping].</summary>
    public int Ping { get; private set; }

    /// <summary>The fixed-step tick the feedback has advanced to.</summary>
    public int RenderedTick { get; private set; }

    /// <summary>
    /// True while a completed step (<paramref name="tick"/>, <c>GameLoop.Tick</c>) has not been rendered yet, i.e. the
    /// next render would advance the feedback. Pure: changes nothing.
    /// </summary>
    public bool IsBehind(int tick) => tick > RenderedTick;

    /// <summary>
    /// The plans to execute, in order, for a render of step <paramref name="tick"/> (<c>GameLoop.Tick</c>) with that
    /// step's <paramref name="state"/>.
    /// </summary>
    public IReadOnlyList<PassPlan> PlansForRender(RenderState state, int tick)
    {
        ArgumentNullException.ThrowIfNull(state);

        var k = Math.Max(0, tick - RenderedTick);
        if (k == 0)
        {
            return new[] { PassPlanner.Plan(state, _lastAdvancePing ?? Ping) };
        }

        var advances = Math.Min(k, MaxAdvancesPerRender);
        var plans = new PassPlan[advances];
        for (var i = 0; i < advances; i++)
        {
            var plan = PassPlanner.Plan(state, Ping);
            plans[i] = plan;
            _lastAdvancePing = Ping;
            Ping = plan.NextPing;
        }

        RenderedTick = tick;
        return plans;
    }
}
