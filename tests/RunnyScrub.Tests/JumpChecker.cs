using RunnyScrub.Engine;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>A runner's state, enough to restart the real <see cref="Character"/> from it.</summary>
internal readonly record struct RunnerStart(
    double X,
    double Y,
    double SpeedX,
    double SpeedY,
    string State,
    string StateJump,
    int PlatformCurrent,
    int PlatformNext,
    bool JumpHeldInAir,
    int AnimationFrame,
    double AnimationFrametimecount)
{
    /// <summary>Running on <paramref name="platform"/> at <paramref name="x"/>, its box's bottom on the top, at <paramref name="speed"/>.</summary>
    public static RunnerStart RunningOn(PlatformBuilder live, int platform, double x, double speed) =>
        new(x, live.PlatformTop[platform] + (0.5 * MainWorld.CharacterHeight), speed, 0.0, "running", "starting",
            platform, -1, false, 0, 0.0);

    /// <summary>The live runner's state.</summary>
    public static RunnerStart From(Character c) =>
        new(c.PositionX, c.PositionY, c.SpeedX, c.SpeedY, c.State, c.StateJump, c.PlatformCurrent, c.PlatformNext,
            c.JumpHeldInAir, c.AnimationFrame, c.AnimationFrametimecount);
}

/// <summary>A jump that lands on the target: the hold (−1: run off the edge, 0: a tap, h: h + 1 held steps), the
/// earliest take-off step of its window (steps from the start), the window's width in steps (reported up to
/// <see cref="JumpChecker.WindowCap"/>; −1 for a run-off, which has no timing) and the landing x of that earliest
/// take-off (the leftmost landing of the window).</summary>
internal sealed record JumpPlan(int Hold, int Delay, int Window, double LandingX);

/// <summary>
/// Reachability by the runner's own code: a scratch <see cref="Character"/> on a scratch <see cref="MainWorld"/> that
/// shares the live <see cref="PlatformBuilder"/>'s arrays, stepped with <see cref="Character.Update"/> (its 64×128 box,
/// wall hit, landing, <c>UpdateX</c> then <c>UpdateY</c> with long-jump gravity while held and rising) at the step
/// <see cref="Dt"/> (the fixed step by default; <see cref="Character.Seconds"/> is set to it).
/// The world's speed target is set from a per-step speed before every step, as the game logic does. Nothing here
/// writes to the live builder. Every simulation stops at <see cref="Cap"/> steps.
/// <para>
/// Every step count is a count of 1/60 steps at the fixed step (today's literals, unchanged); at another dt it is
/// converted to the same time in steps of dt (the cap, the search's hold grid, AnyJump's holds; see the constructor).
/// </para>
/// </summary>
internal sealed class JumpChecker
{
    /// <summary>The widest window reported (a wider one is reported as this).</summary>
    public const int WindowCap = 8;

    /// <summary>The search's hold candidates at the fixed step: tap, run off, the long holds, then every other hold in
    /// 1..59.</summary>
    public static readonly int[] HoldOrderAtStep = BuildHoldOrder();

    private readonly PlatformBuilder _live;
    private readonly MainWorld _world;
    private readonly Character _runner;
    private readonly List<RunnerStart> _snaps = [];

    // AnyJump's largest hold: 60 at 1/60; scaled at another dt.
    private readonly int _maxHold;

    /// <summary>
    /// A checker stepping at <paramref name="dt"/>. At the fixed step (the default) every count is today's literal:
    /// <see cref="Cap"/> 600, <see cref="HoldOrder"/> = <see cref="HoldOrderAtStep"/>, AnyJump's holds 0..60. At another
    /// dt: Cap = round(10 s / dt); each search hold h ≥ 1 (h + 1 held 1/60 steps) becomes round((h + 1) / 60 / dt) − 1,
    /// with −1 and 0 kept and duplicates dropped in order; AnyJump tries every hold 0..round(61 / 60 / dt) − 1.
    /// </summary>
    public JumpChecker(PlatformBuilder live, Tuning tuning, double dt = FixedStepClock.StepSeconds)
    {
        _live = live;
        _world = new MainWorld { Tuning = tuning, CharacterSpeedTarget = tuning.SpeedStart, DifficultyCurrentScalar = tuning.DifficultyStart };
        _runner = new Character(_world, live) { Active = true };
        _runner.Seconds = dt;
        Dt = dt;
        if (dt == (double)FixedStepClock.StepSeconds)
        {
            Cap = 600;
            HoldOrder = HoldOrderAtStep;
            _maxHold = 60;
        }
        else
        {
            Cap = (int)Math.Round(10.0 / dt, MidpointRounding.AwayFromZero);
            HoldOrder = HoldOrderAtStep
                .Select(h => h < 0 ? -1 : h == 0 ? 0 : Math.Max(0, StepsFor((h + 1) / 60.0, dt) - 1))
                .Distinct()
                .ToArray();
            _maxHold = StepsFor(61.0 / 60.0, dt) - 1;
        }
    }

    /// <summary>The step the scratch runner is stepped at, in seconds.</summary>
    public double Dt { get; }

    /// <summary>The step cap of every simulation (10 s of game time: 600 at 1/60).</summary>
    public int Cap { get; }

    /// <summary>Hold candidates in search order: <see cref="HoldOrderAtStep"/> at 1/60; the same held times at another
    /// dt.</summary>
    public int[] HoldOrder { get; }

    /// <summary>
    /// The minimum take-off window in steps of <paramref name="dt"/>: 2 at the fixed step, else the same time (2 / 60
    /// s) rounded up, ceil((2 / 60) / dt): 5 at 1/144, 1 at 1/30.
    /// </summary>
    public static int MinWindowSteps(double dt) =>
        dt == (double)FixedStepClock.StepSeconds
            ? 2
            // The 1e-9 keeps an exact whole quotient (1 at 1/30) from rounding up on a last-bit error.
            : (int)Math.Ceiling((2.0 / 60.0 / dt) - 1e-9);

    // A time in seconds as whole steps of dt (nearest; a midpoint rounds up).
    private static int StepsFor(double seconds, double dt) =>
        (int)Math.Round(seconds / dt, MidpointRounding.AwayFromZero);

    private enum Outcome
    {
        Landed,
        Short,

        // A wall hit on the target while still rising: the box reached the target before it was high enough. An earlier
        // take-off reaches the target later in the jump, higher, so the scan goes on (unlike Short).
        Early,
        Over,
        Capped,
    }

    /// <summary>
    /// The first hold in <see cref="HoldOrder"/> that lands on <paramref name="target"/> from <paramref name="start"/> (a
    /// running runner) for at least <paramref name="minWindow"/> consecutive take-off steps, all inside the take-off
    /// range (the box still on its platform, from the start on), with no wall hit; a run-off counts when it lands.
    /// Take-off steps are tried from the latest one down; a jump that falls short at a step falls short at every
    /// earlier one too, so the hold is dropped there. The first window found is followed to its earliest take-off,
    /// which is the plan: it lands furthest left on the target, so the next jump has the most of the target to run on.
    /// <paramref name="speedAt"/>(k) is the speed target of step k from the start. Null when nothing lands.
    /// <para>
    /// When <paramref name="heldThroughLanding"/> (the start is the step after a landing), a window that reaches step 0
    /// counts at any width: <see cref="Character.Update"/>'s running case jumps whenever the button is held (it reads
    /// the held bit, not a press edge), so a player who holds the button through the landing takes off on the first
    /// running step with no timing. Holding it while coming down changes nothing in the air (<c>UpdateY</c> only keeps
    /// <c>JumpHeldInAir</c> true while it already is, and long-jump gravity needs it and a rising jump).
    /// </para>
    /// <para>
    /// When <paramref name="firstPlan"/>, the search stops at the first hold that has a plan: for a caller that only
    /// asks whether the target is reachable. Whether the result is null is the same either way (every hold is judged on
    /// its own); only which plan comes back, and so its window and landing x, can differ.
    /// </para>
    /// </summary>
    public JumpPlan? Search(RunnerStart start, Func<int, double> speedAt, int target, int minWindow,
        bool heldThroughLanding = true, bool firstPlan = false)
    {
        // The no-press run: a snapshot before every step on which the runner is still on its platform.
        _snaps.Clear();
        Load(start);
        _snaps.Add(start);
        var runOff = Outcome.Capped;
        var runOffX = double.NaN;
        var leftPlatform = false;
        for (var k = 0; k < Cap; k++)
        {
            _world.CharacterSpeedTarget = speedAt(k);
            _runner.Update(false);
            if (_runner.State == "running")
            {
                _snaps.Add(Capture());
                continue;
            }

            // Left the platform on step k: a press is possible on steps 0..k−1 only.
            leftPlatform = true;
            runOff = Fly(k + 1, speedAt, 0, target, true, out runOffX);
            break;
        }

        // The last step a press is still taken on (snapshot s is the state before step s).
        var last = leftPlatform ? _snaps.Count - 2 : _snaps.Count - 1;

        // A landing this close to the target's left edge (the box just on it, plus three 1/60 steps of run: the same
        // distance at every dt) is taken at once; otherwise the leftmost landing over all holds is the plan.
        var nearLeft = _live.PlatformLeft[target] - (0.5 * MainWorld.CharacterWidth) +
                       (3.0 * speedAt(0) * (double)FixedStepClock.StepSeconds);
        JumpPlan? best = null;
        foreach (var hold in HoldOrder)
        {
            var plan = SearchHold(hold, last, runOff, runOffX, speedAt, target, minWindow, heldThroughLanding);
            if (plan is null)
            {
                continue;
            }

            if (best is null || plan.LandingX < best.LandingX)
            {
                best = plan;
            }

            if (firstPlan || best.LandingX <= nearLeft)
            {
                break;
            }
        }

        return best;
    }

    /// <summary>
    /// The exhaustive question a failure is proved with: can a runner at <paramref name="speed"/> standing anywhere on
    /// <paramref name="from"/> get onto <paramref name="target"/>, directly or by way of <paramref name="via"/> (a skip
    /// island; −1 for none) landed on anywhere and left from anywhere? Every take-off step from the box's first overlap
    /// of <paramref name="from"/>'s left edge to its last step on it, every hold 0..60 at 1/60 (scaled at another dt:
    /// every hold up to the same 61 / 60 s held) and the run-off are flown with the
    /// real <see cref="Character"/>, with no window and no landing point required. That is a superset of what a runner
    /// arriving on the platform can do (it can only be further right, and a landing on the island only further right
    /// too), so false proves the target cannot be reached from <paramref name="from"/> at that speed.
    /// </summary>
    public bool AnyWay(int from, double speed, int target, int via = -1) =>
        AnyJump(from, speed, target) || (via >= 0 && AnyJump(from, speed, via) && AnyJump(via, speed, target));

    // Any take-off step × hold (or the run-off) from the leftmost standing on `from` that lands on `target`.
    private bool AnyJump(int from, double speed, int target)
    {
        // The box's right just inside the platform's left edge, at full speed.
        var x = _live.PlatformLeft[from] - (0.5 * MainWorld.CharacterWidth) + 0.01;
        var start = RunnerStart.RunningOn(_live, from, x, speed);
        Func<int, double> speedAt = _ => speed;
        _snaps.Clear();
        Load(start);
        _snaps.Add(start);
        var leftPlatform = false;
        for (var k = 0; k < Cap; k++)
        {
            _world.CharacterSpeedTarget = speed;
            _runner.Update(false);
            if (_runner.State == "running")
            {
                _snaps.Add(Capture());
                continue;
            }

            leftPlatform = true;
            if (Fly(k + 1, speedAt, 0, target, true, out _) == Outcome.Landed)
            {
                return true;
            }

            break;
        }

        var last = leftPlatform ? _snaps.Count - 2 : _snaps.Count - 1;
        var snaps = _snaps.ToArray();
        for (var s = last; s >= 0; s--)
        {
            for (var hold = 0; hold <= _maxHold; hold++)
            {
                Load(snaps[s]);
                if (Fly(s, speedAt, hold + 1, target, false, out _) == Outcome.Landed)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // One hold's plan (see Search), or null.
    private JumpPlan? SearchHold(int hold, int last, Outcome runOff, double runOffX, Func<int, double> speedAt,
        int target, int minWindow, bool heldThroughLanding)
    {
        if (hold < 0)
        {
            return runOff == Outcome.Landed ? new JumpPlan(-1, 0, -1, runOffX) : null;
        }

        var run = 0;
        var earliest = -1;
        var earliestX = double.NaN;
        for (var s = last; s >= 0; s--)
        {
            Load(_snaps[s]);
            var outcome = Fly(s, speedAt, hold + 1, target, false, out var x);
            if (outcome == Outcome.Landed)
            {
                // Scanning down, each landing take-off is earlier and lands further left than the last.
                run++;
                earliest = s;
                earliestX = x;
                continue;
            }

            if (run >= minWindow)
            {
                break;
            }

            // Over and Early go on to earlier take-offs; Short (and the cap) end the hold.
            run = 0;
            if (outcome is Outcome.Short or Outcome.Capped)
            {
                break;
            }
        }

        // The window's earliest take-off: it lands furthest left, leaving the most of the target to run on before the
        // next take-off (the latest take-off lands at the target's far edge, with no room left). A window that reaches
        // step 0 after a landing is the held-through-landing take-off (see Search) and needs no width.
        var ok = run >= minWindow || (heldThroughLanding && run >= 1 && earliest == 0);
        return ok ? new JumpPlan(hold, earliest, Math.Min(run, WindowCap), earliestX) : null;
    }

    // Steps the scratch runner from absolute step k (its state is the state before step k), holding the button on the
    // first `press` steps, until it lands on a platform, hits a wall, passes the target, dies, or reaches the cap.
    private Outcome Fly(int k, Func<int, double> speedAt, int press, int target, bool airborne, out double landingX)
    {
        landingX = double.NaN;
        var targetLeft = (double)_live.PlatformLeft[target];
        var targetRight = (double)_live.PlatformRight[target];
        for (var i = 0; i < Cap; i++, k++)
        {
            _world.CharacterSpeedTarget = speedAt(k);
            _runner.Update(i < press);
            switch (_runner.State)
            {
                case "running":
                    if (airborne)
                    {
                        if (_runner.PlatformCurrent == target)
                        {
                            landingX = _runner.PositionX;
                            return Outcome.Landed;
                        }

                        return _runner.PositionX < targetLeft ? Outcome.Short : Outcome.Over;
                    }

                    break;
                case "jumping":
                    airborne = true;
                    if (_runner.Left > targetRight)
                    {
                        return Outcome.Over;
                    }

                    break;
                case "falling":
                    // A wall hit: the hit puts the box's right on the wall's left (Right itself is the box before that
                    // correction). On the target (or before it) while still rising is early, while coming down is
                    // short; on a platform past it is over. The hit leaves SpeedY as UpdateY set it.
                    if (_runner.PositionX + (0.5 * MainWorld.CharacterWidth) <= targetLeft + 1.0)
                    {
                        return _runner.SpeedY > 0.0 ? Outcome.Early : Outcome.Short;
                    }

                    return Outcome.Over;
                default:
                    return Outcome.Short;
            }
        }

        return Outcome.Capped;
    }

    private void Load(RunnerStart s)
    {
        _runner.Initialise(s.X, s.Y, s.PlatformCurrent);
        _runner.Active = true;
        _runner.IsDead = false;
        _runner.SpeedX = s.SpeedX;
        _runner.SpeedY = s.SpeedY;
        _runner.State = s.State;
        _runner.StateJump = s.StateJump;
        _runner.PlatformNext = s.PlatformNext;
        _runner.JumpHeldInAir = s.JumpHeldInAir;
        _runner.AnimationFrame = s.AnimationFrame;
        _runner.AnimationFrametimecount = s.AnimationFrametimecount;
    }

    private RunnerStart Capture() => RunnerStart.From(_runner);

    private static int[] BuildHoldOrder()
    {
        var order = new List<int> { 0, -1, 60, 50, 40, 30, 20, 10 };
        for (var h = 1; h <= 59; h++)
        {
            if (!order.Contains(h))
            {
                order.Add(h);
            }
        }

        return order.ToArray();
    }
}
