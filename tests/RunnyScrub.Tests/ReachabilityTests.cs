using System.Diagnostics;
using RunnyScrub.Engine;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// Every platform the builder places is reachable at the speed the runner will have there. A
/// <see cref="PlatformBuilder"/> on a seeded <see cref="Mulberry32"/> with the real <see cref="RampPlanner"/> builds
/// ahead of a camera that moves by the ramp's speed every 1/60 step, or every step of an optional dt (a fake run clock,
/// no runner; the checker's counts are then converted to the same times in steps of dt); each new platform is
/// checked against the one before it by <see cref="JumpChecker"/>: from where the runner landed on the previous platform
/// (its leftmost landing), some hold (tap, run off, or 1..60 held steps) must land on it with no wall hit, over a
/// take-off window of at least 2 steps (or the take-off on the first step after the landing, with the button held
/// through it), both at the ramp's speed at the take-off and at the speed 1.5 s later. A skip pair's island is optional:
/// its final counts as reached from the platform before the island or from the island.
/// The checker is calibrated on <see cref="Tuning.Original"/>. Under Original it still flags five finals of skip pairs
/// whose island it also judged unreachable (type 2, island missed); the operator has never met an impossible jump in
/// play, so these are a known checker miss on skip islands (operator, 2026-11-11: "JumpChecker misjudges some jumps
/// onto skip islands; 5 in 15000 under Original"). Original's test pins those five exactly. A ramped sweep fails on
/// any other unreachable platform, and on that class only when it is more than 3 × as common per skip pair as under
/// Original on the same seeds and count (per skip pair, because the skip chance is linear in difficulty: 3 % at 0.3,
/// 8 % at 0.8). Each such final is also put to <see cref="JumpChecker.AnyWay"/> and its result printed, as
/// information only.
/// </summary>
public class ReachabilityTests(ITestOutputHelper output)
{
    // Platforms per seed. The full count is for Original (its pinned cases sit as far in as #3651) and the Default live
    // ramp; the other sweeps take a prefix of the same build (a sweep's first n platforms do not depend on its count),
    // so the check runs inside its time limit (smith, 2026-11-12: the twelve full sweeps took about 13 min locally).
    private const int Platforms = 5000;
    private const int ShortPlatforms = 1000; // frozen t 480 and RampSeconds 60, untagged
    private const int SlowPlatforms = 500; // the Slow-tagged frozen-t and corner theories
    private const int ScanPlatforms = 100; // per seed and ramp length: covers a 60 s ramp and more after its knee
    private static readonly uint[] Seeds = [1, 2, 3];

    // Original at dt 1/144: a prefix suffices, since the test only needs its misses to be a subset of the pinned five
    // (operator scope, 2026-11-12: 3 × 2000 by default, the full 3 × 5000 only if the check-time budget allows).
    private const int At144OriginalPlatforms = 2000;

    // The display-rate steps the reachability is re-run at (a 144 Hz display; a 30 Hz display or the dt cap).
    private const double Dt144 = 1.0 / 144.0;
    private const double Dt30 = 1.0 / 30.0;

    // A sweep's step cap: 5000 platforms are about 4.5·10^5 steps at these speeds; four times that is the cap.
    private const int SweepStepCap = 2_000_000;

    /// <summary>One failed pair.</summary>
    internal sealed record Failure(
        uint Seed, int Index, double T, double SpeedTakeOff, double SpeedLater, bool AtLaterSpeed,
        float PrevLeft, float PrevRight, float PrevTop, float NextLeft, float NextRight, float NextTop,
        sbyte NextJumpType, double LandingX, string? Island = null, bool ProvenImpossible = false)
    {
        public override string ToString() =>
            $"seed {Seed} #{Index} t {T:F2} v {SpeedTakeOff:F1}/{SpeedLater:F1}{(AtLaterSpeed ? " (fails 1.5 s later)" : "")}: " +
            $"prev [{PrevLeft:F1}, {PrevRight:F1}] top {PrevTop:F1} → next [{NextLeft:F1}, {NextRight:F1}] top {NextTop:F1} " +
            $"type {NextJumpType}, from x {LandingX:F1}" +
            (Island is null ? "" : $", island {Island}") +
            (ProvenImpossible ? " [AnyWay: no take-off × hold found from anywhere on prev, directly or via the island]" : "");
    }

    /// <summary>A sweep's result.</summary>
    internal sealed record Report(
        int Checked, List<Failure> Failures, int SmallestWindow, int Steps, int IslandsMissed, int SkipPairs);

    /// <summary>The sweeps of all seeds together.</summary>
    internal sealed record SeedsResult(List<Failure> Failures, int SmallestWindow, int IslandsMissed, int SkipPairs);

    /// <summary>
    /// The known class (operator, 2026-11-11): the final of a skip pair whose island the checker also missed. Not a
    /// failure on its own; Original's are pinned, a ramp's are bounded by rate (<see cref="AssertRampRule"/>).
    /// </summary>
    internal static bool SkipIslandMiss(Failure f) => f.NextJumpType == 2 && f.Island is not null;

    /// <summary>Original's five known skip-island misses (seed, platform index), from the calibrated checker.</summary>
    private static readonly (uint Seed, int Index)[] OriginalKnownSkipIslandMisses =
        [(1, 57), (2, 448), (3, 1761), (3, 2068), (3, 3651)];

    // A ramped sweep may have this many times Original's skip-island misses per skip pair. The operator's bound (3 ×
    // Original's rate). Last check's counts per 3 × 5000: Original 5, Default frozen 480/600 and the 600/0.8 corner 12,
    // Default live 18, 700/0.8 corner 24; the skip chance alone is 8/3 ≈ 2.7 × as high at 0.8 as at 0.3.
    private const double SkipIslandMissRateFactor = 3.0;

    // Original on the three seeds, swept once and shared by its own test and every ramp test's rate bound.
    private static readonly Lazy<SeedsResult> OriginalRun =
        new(() => SweepSeeds("Original", Tuning.Original, true, 0.0, Platforms, null));

    /// <summary>The planner the builder gets: the real one, or a test's.</summary>
    internal delegate IRampPlanner PlannerFactory(DifficultyRamp ramp, Func<double> clock, Func<double> runnerX);

    private static IRampPlanner RealPlanner(DifficultyRamp ramp, Func<double> clock, Func<double> runnerX) =>
        new RampPlanner(ramp, clock, runnerX);

    /// <summary>"Current speed": today's reads, the ramp's values now rather than at the arrival.</summary>
    private sealed class CurrentSpeedPlanner(DifficultyRamp ramp, Func<double> clock) : IRampPlanner
    {
        public (double Speed, double Difficulty) PlanAt(double takeOffX) => (ramp.Speed(clock()), ramp.Difficulty(clock()));
    }

    /// <summary>
    /// Builds <paramref name="count"/> platforms from <paramref name="seed"/> and checks each. The clock starts at
    /// <paramref name="t0"/> and advances by the fixed step per step when <paramref name="live"/>, else stays (a frozen
    /// ramp time). The camera moves by the ramp's speed at the clock; the runner is 400 px behind it (as in a run). A
    /// pair's take-off time is the arrival at the previous platform's right edge from the runner's x now.
    /// <para>
    /// <paramref name="dt"/> (the fixed step by default) is the step of the clock, the camera and the checker's runner;
    /// the step cap scales by (fixed step) / dt and the minimum window is <see cref="JumpChecker.MinWindowSteps"/>.
    /// </para>
    /// </summary>
    internal static Report Sweep(
        Tuning tuning, uint seed, int count, bool live, double t0, PlannerFactory? planner = null,
        double dt = FixedStepClock.StepSeconds)
    {
        var ramp = new DifficultyRamp(tuning);
        var world = new MainWorld
        {
            Tuning = tuning, CharacterSpeedTarget = ramp.Speed(t0), DifficultyCurrentScalar = ramp.Difficulty(t0),
        };
        var director = Directors.Create();
        var builder = new PlatformBuilder(world, director) { Rng = new Mulberry32(seed) };
        builder.Initialise();
        var clock = t0;
        // The runner starts in the middle of the first platform (slot 0, [0, 256]).
        director.CameraFocusX = 128.0 + CoordinateHelper.HalfWidth;
        Func<double> runnerX = () => director.CameraFocusX - CoordinateHelper.HalfWidth;
        builder.Planner = (planner ?? new PlannerFactory(RealPlanner))(ramp, () => clock, runnerX);
        var checker = new JumpChecker(builder, tuning, dt);
        var minWindow = JumpChecker.MinWindowSteps(dt);

        const int max = MainWorld.PlatformMaxNumber;
        var active = new sbyte[max];
        var left = new float[max];
        var right = new float[max];
        var top = new float[max];
        var fresh = new List<int>();

        // Where the runner can be when the next platform comes: running on a slot, from its leftmost landing x. One
        // start, except right after a skip island the runner reached, when the island joins the platform before it.
        var starts = new List<(int Slot, double X)> { (0, 128.0) };
        var checkedCount = 0;
        var islandsMissed = 0;
        var skipPairs = 0;
        var failures = new List<Failure>();
        var smallestWindow = int.MaxValue;
        var h = dt;
        // Exactly SweepStepCap at the fixed step.
        var stepCap = (int)Math.Round(SweepStepCap * ((double)FixedStepClock.StepSeconds / dt));
        var step = 0;
        for (; step < stepCap && checkedCount < count; step++)
        {
            if (live)
            {
                clock = t0 + (step * h);
            }

            director.CameraFocusX += ramp.Speed(clock) * h;
            Array.Copy(builder.PlatformActive, active, max);
            Array.Copy(builder.PlatformLeft, left, max);
            Array.Copy(builder.PlatformRight, right, max);
            Array.Copy(builder.PlatformTop, top, max);
            builder.Update();

            fresh.Clear();
            for (var i = 0; i < max; i++)
            {
                if (builder.PlatformActive[i] == 1 &&
                    (active[i] != 1 || left[i] != builder.PlatformLeft[i] || right[i] != builder.PlatformRight[i] ||
                     top[i] != builder.PlatformTop[i]))
                {
                    fresh.Add(i);
                }
            }

            fresh.Sort((a, b) => builder.PlatformLeft[a].CompareTo(builder.PlatformLeft[b]));

            // A skip pair (two type-2 platforms built in one update): the first is the island in the gap. The builder
            // places the final for a jump straight from the platform before the island (calcEndPossible from
            // platform_furthest_right), so the island is optional: missing it is not a failure, and the final may be
            // reached from either.
            var island = fresh.Count == 2 && builder.PlatformJumptype[fresh[0]] == 2 &&
                         builder.PlatformJumptype[fresh[1]] == 2
                ? fresh[0]
                : -1;
            if (island >= 0 && checkedCount < count)
            {
                skipPairs++;
            }

            var islandMissed = false;
            foreach (var next in fresh)
            {
                if (checkedCount >= count)
                {
                    break;
                }

                var (prev, landingX) = starts[0];
                var tTakeOff = ramp.ArrivalTime(clock, builder.PlatformRight[prev] - runnerX());
                var v1 = ramp.Speed(tTakeOff);
                var v2 = ramp.Speed(tTakeOff + 1.5);
                var laterFailed = false;
                double? bestLanding = null;
                var bestWindow = int.MaxValue;
                foreach (var (slot, x) in starts)
                {
                    var tSlot = ramp.ArrivalTime(clock, builder.PlatformRight[slot] - runnerX());
                    var s1 = ramp.Speed(tSlot);
                    var s2 = ramp.Speed(tSlot + 1.5);
                    var plan = checker.Search(RunnerStart.RunningOn(builder, slot, x, s1), _ => s1, next, minWindow);
                    // At the speed 1.5 s later only whether some hold lands with its window matters, so that search
                    // stops at the first plan (same null-ness as the full search; its window is not counted below).
                    var later = plan is null
                        ? null
                        : checker.Search(RunnerStart.RunningOn(builder, slot, x, s2), _ => s2, next, minWindow,
                            firstPlan: true);
                    if (plan is null || later is null)
                    {
                        laterFailed |= plan is not null;
                        continue;
                    }

                    if (bestLanding is null || plan.LandingX < bestLanding)
                    {
                        bestLanding = plan.LandingX;
                    }

                    if (plan.Window >= 0)
                    {
                        bestWindow = Math.Min(bestWindow, plan.Window);
                    }
                }

                if (next == island)
                {
                    // Optional: reached, it is one more place to jump to the final from; missed, the final is judged
                    // from the platform before it alone.
                    if (bestLanding is { } islandX)
                    {
                        starts.Add((next, islandX));
                        smallestWindow = Math.Min(smallestWindow, bestWindow);
                    }
                    else
                    {
                        islandsMissed++;
                        islandMissed = true;
                    }
                }
                else if (bestLanding is { } nextX)
                {
                    smallestWindow = Math.Min(smallestWindow, bestWindow);
                    starts.Clear();
                    starts.Add((next, nextX));
                }
                else
                {
                    // The final of a skip pair whose island was missed too (the known skip-island class, see the class
                    // summary): also try every take-off from anywhere on the platform before (directly or via the
                    // island, no window) with the real Character, and print what that finds. Information only.
                    string? islandText = null;
                    var proven = false;
                    if (island >= 0 && next != island && islandMissed)
                    {
                        islandText = $"[{builder.PlatformLeft[island]:F1}, {builder.PlatformRight[island]:F1}] top " +
                                     $"{builder.PlatformTop[island]:F1}";
                        proven = !checker.AnyWay(prev, v1, next, island);
                    }

                    failures.Add(new Failure(
                        seed, checkedCount, clock, v1, v2, laterFailed,
                        builder.PlatformLeft[prev], builder.PlatformRight[prev], builder.PlatformTop[prev],
                        builder.PlatformLeft[next], builder.PlatformRight[next], builder.PlatformTop[next],
                        builder.PlatformJumptype[next], landingX, islandText, proven));
                    // Carry on from the failed platform as if the runner were on it.
                    starts.Clear();
                    starts.Add((next, builder.PlatformLeft[next] + (0.5 * MainWorld.CharacterWidth)));
                }

                checkedCount++;
            }
        }

        return new Report(checkedCount, failures, smallestWindow, step, islandsMissed, skipPairs);
    }

    // Sweeps the three seeds and sums them.
    private static SeedsResult SweepSeeds(string name, Tuning tuning, bool live, double t0, int count,
        PlannerFactory? planner, double dt = FixedStepClock.StepSeconds)
    {
        var all = new List<Failure>();
        var smallest = int.MaxValue;
        var islandsMissed = 0;
        var skipPairs = 0;
        foreach (var seed in Seeds)
        {
            var r = Sweep(tuning, seed, count, live, t0, planner, dt);
            Assert.True(r.Checked == count, $"{name} seed {seed}: only {r.Checked} platforms in {r.Steps} steps");
            all.AddRange(r.Failures);
            smallest = Math.Min(smallest, r.SmallestWindow);
            islandsMissed += r.IslandsMissed;
            skipPairs += r.SkipPairs;
        }

        return new SeedsResult(all, smallest, islandsMissed, skipPairs);
    }

    // Prints a result: the counts, up to 20 failures outside the known class, then every skip-island miss.
    private void Print(string name, SeedsResult r, int count)
    {
        var other = r.Failures.Where(f => !SkipIslandMiss(f)).ToList();
        var known = r.Failures.Where(SkipIslandMiss).ToList();
        output.WriteLine(
            $"{name}: {Seeds.Length} seeds × {count} platforms, {other.Count} failures, {known.Count} skip-island misses " +
            $"(type 2, island missed too; {known.Count(f => f.ProvenImpossible)} with no way found by AnyWay) in " +
            $"{r.SkipPairs} skip pairs, smallest take-off window " +
            $"{(r.SmallestWindow == int.MaxValue ? "n/a" : r.SmallestWindow + " steps")} " +
            $"(1 = the held-through-landing take-off), {r.IslandsMissed} optional skip islands not reachable");
        foreach (var f in other.Take(20))
        {
            output.WriteLine("  " + f);
        }

        foreach (var f in known)
        {
            output.WriteLine("  " + f);
        }
    }

    // Runs the sweep on the three seeds, prints the result, and returns it.
    private SeedsResult RunSeeds(string name, Tuning tuning, bool live, double t0, int count = Platforms,
        PlannerFactory? planner = null, double dt = FixedStepClock.StepSeconds)
    {
        var r = SweepSeeds(name, tuning, live, t0, count, planner, dt);
        Print(name, r, count);
        return r;
    }

    // The operator's rule for a ramped sweep (2026-11-11): every failure outside the known skip-island class fails
    // the test; that class fails it only above 3 × Original's rate on the same seeds and platform count, taken per
    // skip pair built (see SkipIslandMissRateFactor). With originalPrefix, Original's baseline is its first
    // originalPrefix platforms per seed at dt 1/60 (see SkipIslandRateRule).
    private void AssertRampRule(string name, SeedsResult r, int count, int? originalPrefix = null)
    {
        var other = r.Failures.Where(f => !SkipIslandMiss(f)).ToList();
        Assert.True(other.Count == 0,
            $"{name}: {other.Count} unreachable platforms; first: " +
            string.Join("; ", other.Take(5).Select(f => f.ToString())));

        var (holds, message) = SkipIslandRateRule(name, r, count, originalPrefix);
        Assert.True(holds, message);
    }

    // The rate half of the ramp rule: prints the line and returns whether the rate is within the bound, with the
    // message a failed assert gives. Against all of OriginalRun, or with originalPrefix against its first
    // originalPrefix platforms per seed: Original's misses there are counted exactly (by index), its skip pairs are
    // OriginalRun's total scaled by originalPrefix / Platforms (the sweep counts skip pairs per seed, not per index;
    // Original's skip chance is constant at difficulty 0.3, so a proportional share is the estimate).
    private (bool Holds, string Message) SkipIslandRateRule(string name, SeedsResult r, int count, int? originalPrefix)
    {
        var original = OriginalRun.Value;
        var misses = r.Failures.Count(SkipIslandMiss);
        var rate = (double)misses / Math.Max(1, r.SkipPairs);
        int originalMisses;
        double originalPairs;
        string originalName;
        string originalPairsText;
        string perPlatform;
        if (originalPrefix is { } prefix)
        {
            originalMisses = original.Failures.Count(f => SkipIslandMiss(f) && f.Index < prefix);
            originalPairs = original.SkipPairs * prefix / (double)Platforms;
            originalName = $"Original's (dt 1/60, first {prefix} platforms per seed)";
            originalPairsText = $"{originalPairs:F1} (scaled from {original.SkipPairs} in {Platforms} per seed)";
            perPlatform = $"per platform {misses} in {count} per seed against 3 × {originalMisses} in {prefix} per " +
                          $"seed, scaled = {3.0 * originalMisses * count / prefix:F1}";
        }
        else
        {
            originalMisses = original.Failures.Count(SkipIslandMiss);
            originalPairs = original.SkipPairs;
            originalName = "Original's";
            originalPairsText = original.SkipPairs.ToString();
            perPlatform = $"per platform {misses} in {count} per seed against 3 × {originalMisses} in {Platforms} per " +
                          $"seed, scaled = {3.0 * originalMisses * count / Platforms:F1}";
        }

        var originalRate = originalMisses / Math.Max(1.0, originalPairs);
        output.WriteLine(
            $"{name}: skip-island misses {misses} in {r.SkipPairs} skip pairs ({rate:P2}) against {originalName} " +
            $"{originalMisses} in {originalPairsText} ({originalRate:P2}); bound {SkipIslandMissRateFactor} × " +
            $"= {SkipIslandMissRateFactor * originalRate:P2}; {perPlatform}");
        return (rate <= SkipIslandMissRateFactor * originalRate,
            $"{name}: skip-island misses {misses} in {r.SkipPairs} skip pairs ({rate:P2}) exceed " +
            $"{SkipIslandMissRateFactor} × {originalName} {originalMisses} in {originalPairsText} ({originalRate:P2})");
    }

    // Report only: prints whether the ramp rule (as Default_At144_RampRule asserts it) would hold.
    private bool RampRuleWouldHold(string name, SeedsResult r, int count, int originalPrefix)
    {
        var other = r.Failures.Count(f => !SkipIslandMiss(f));
        var (rateHolds, _) = SkipIslandRateRule(name, r, count, originalPrefix);
        var holds = other == 0 && rateHolds;
        output.WriteLine(
            $"{name}: the 1/144 ramp rule {(holds ? "would hold" : "would NOT hold")} ({other} failures outside the " +
            $"skip-island class; skip-island rate {(rateHolds ? "within" : "above")} the bound); report only");
        return holds;
    }

    // Report only: prints whether Original's 1/144 rule (as Original_At144_NoNewFailures asserts it) would hold.
    private bool OriginalRuleWouldHold(string name, SeedsResult r)
    {
        var other = r.Failures.Count(f => !SkipIslandMiss(f));
        var unknown = r.Failures.Where(SkipIslandMiss)
            .Where(f => !OriginalKnownSkipIslandMisses.Contains((f.Seed, f.Index))).ToList();
        var holds = other == 0 && unknown.Count == 0;
        output.WriteLine(
            $"{name}: the 1/144 Original rule {(holds ? "would hold" : "would NOT hold")} ({other} failures outside " +
            $"the skip-island class; {unknown.Count} skip-island misses not among the five pinned" +
            (unknown.Count == 0 ? "" : ": " + string.Join(", ", unknown.Select(f => $"seed {f.Seed} #{f.Index}"))) +
            "); report only");
        return holds;
    }

    // Prints Original at dt 1/60 (the shared OriginalRun) on its first `prefix` platforms per seed, for a shorter sweep
    // to be read against.
    private void PrintOriginalPrefix(int prefix)
    {
        var original = OriginalRun.Value;
        var other = original.Failures.Count(f => !SkipIslandMiss(f) && f.Index < prefix);
        var misses = original.Failures.Where(f => SkipIslandMiss(f) && f.Index < prefix).ToList();
        output.WriteLine(
            $"Original at dt 1/60, first {prefix} platforms per seed: {other} failures, {misses.Count} skip-island " +
            $"misses ({string.Join(", ", misses.Select(f => $"seed {f.Seed} #{f.Index}"))}) in about " +
            $"{original.SkipPairs * prefix / (double)Platforms:F1} skip pairs (scaled from {original.SkipPairs} in " +
            $"{Platforms} per seed)");
    }

    // Runs RunSeeds under a stopwatch and prints its time.
    private SeedsResult TimedRunSeeds(string name, Tuning tuning, int count, double dt)
    {
        var watch = Stopwatch.StartNew();
        var r = RunSeeds(name, tuning, true, 0.0, count, dt: dt);
        output.WriteLine($"{name}: {watch.Elapsed.TotalSeconds:F1} s (the sweep alone)");
        return r;
    }

    [Fact]
    public void Original_At144_NoNewFailures()
    {
        const string name = "Original at dt 1/144";
        var r = TimedRunSeeds(name, Tuning.Original, At144OriginalPlatforms, Dt144);
        var other = r.Failures.Where(f => !SkipIslandMiss(f)).ToList();
        Assert.True(other.Count == 0,
            $"{name}: {other.Count} unreachable platforms outside the skip-island class; first: " +
            string.Join("; ", other.Take(5).Select(f => f.ToString())));
        // Fewer than the five pinned is fine (and at 2000 per seed (3, 2068) and (3, 3651) lie beyond the sample).
        Assert.All(r.Failures.Where(SkipIslandMiss),
            f => Assert.True(OriginalKnownSkipIslandMisses.Contains((f.Seed, f.Index)),
                $"{name}: a skip-island miss not among Original's five pinned: {f}"));
    }

    [Fact]
    public void Default_At144_RampRule()
    {
        const string name = "Default live from t 0 at dt 1/144";
        var r = TimedRunSeeds(name, Tuning.Default, ShortPlatforms, Dt144);
        AssertRampRule(name, r, ShortPlatforms, originalPrefix: ShortPlatforms);
    }

    [Fact]
    public void Original_At30_Report()
    {
        // Report only (the ticket: assert only if the 1/144 rules hold; the first check pass shows whether they do).
        const string name = "Original at dt 1/30";
        var r = TimedRunSeeds(name, Tuning.Original, ShortPlatforms, Dt30);
        PrintOriginalPrefix(ShortPlatforms);
        OriginalRuleWouldHold(name, r);
    }

    [Fact]
    public void Default_At30_Report()
    {
        // Report only, as Original_At30_Report.
        const string name = "Default live from t 0 at dt 1/30";
        var r = TimedRunSeeds(name, Tuning.Default, ShortPlatforms, Dt30);
        PrintOriginalPrefix(ShortPlatforms);
        RampRuleWouldHold(name, r, ShortPlatforms, ShortPlatforms);
    }

    [Fact]
    public void Default_LiveFromTimeZero_EveryPlatformReachable()
    {
        AssertRampRule("Default live from t 0", RunSeeds("Default live from t 0", Tuning.Default, true, 0.0), Platforms);
    }

    [Fact]
    public void Default_FrozenAt480_EveryPlatformReachable()
    {
        AssertRampRule("Default frozen at t 480",
            RunSeeds("Default frozen at t 480", Tuning.Default, false, 480.0, ShortPlatforms), ShortPlatforms);
    }

    [Fact]
    public void CompressedRamp60_Live_EveryPlatformReachable()
    {
        var tuning = Tuning.Default with { RampSeconds = 60 };
        AssertRampRule("RampSeconds 60 live", RunSeeds("RampSeconds 60 live", tuning, true, 0.0, ShortPlatforms),
            ShortPlatforms);
    }

    [Theory]
    [Trait("Category", "Slow")]
    [InlineData(30.0)]
    [InlineData(60.0)]
    [InlineData(120.0)]
    [InlineData(240.0)]
    [InlineData(360.0)]
    [InlineData(600.0)]
    public void Default_FrozenAt_EveryPlatformReachable(double t)
    {
        var name = $"Default frozen at t {t}";
        AssertRampRule(name, RunSeeds(name, Tuning.Default, false, t, SlowPlatforms), SlowPlatforms);
    }

    [Theory]
    [Trait("Category", "Slow")]
    // The json corner (the range maxima; difficulty was narrowed from 1.0 to 0.8 after 700 / 1.0 failed 2648 of
    // 3 × 5000, all flat gaps at boost 1.0 beyond the runner's real reach) and the Default's own.
    [InlineData(Tuning.SpeedRangeMax, Tuning.DifficultyRangeMax)]
    [InlineData(600.0, 0.8)]
    public void SteadyCorner_EveryPlatformReachable(double speedMax, double difficultyMax)
    {
        var tuning = Tuning.Default with { SpeedMax = speedMax, DifficultyMax = difficultyMax };
        var name = $"corner speedMax {speedMax}, difficultyMax {difficultyMax} (t ≥ 480)";
        AssertRampRule(name, RunSeeds(name, tuning, false, 480.0, SlowPlatforms), SlowPlatforms);
    }

    [Fact]
    public void CurrentSpeedPlanner_CompressedRampScan_ReportsTheShortestFailingRamp()
    {
        // Run 2's setup with the planner swapped for today's reads (the ramp's values now, not at the arrival), on
        // ramps of 5..60 s; 100 platforms per seed (about 1.5 s each) cover each ramp and more after its knee. The
        // shortest failing value is printed;
        // the real planner's counts on the same ramps are printed beside it for comparison. The checker was
        // recalibrated (optional islands, the held-through-landing take-off), so whether any value fails is not known
        // yet: the ticket asserts nothing if none fails down to 5 s, and pins the shortest failing value otherwise, from
        // the printed numbers. Until a check prints them, this reports only.
        int? shortest = null;
        for (var seconds = 5; seconds <= 60; seconds += 5)
        {
            var tuning = Tuning.Default with { RampSeconds = seconds };
            var current = 0;
            var real = 0;
            foreach (var seed in Seeds)
            {
                // The known skip-island misses (see the class summary) are not the planner's.
                current += Sweep(tuning, seed, ScanPlatforms, true, 0.0,
                    (ramp, clock, _) => new CurrentSpeedPlanner(ramp, clock)).Failures.Count(f => !SkipIslandMiss(f));
                real += Sweep(tuning, seed, ScanPlatforms, true, 0.0).Failures.Count(f => !SkipIslandMiss(f));
            }

            output.WriteLine($"RampSeconds {seconds}: current-speed planner {current} failures, arrival planner {real}");
            if (current > 0)
            {
                shortest ??= seconds;
            }
        }

        output.WriteLine(shortest is { } s
            ? $"shortest RampSeconds with a current-speed failure: {s}"
            : "no current-speed failure for RampSeconds 5..60");
    }

    [Fact]
    public void Original_FailuresAreExactlyTheKnownSkipIslandMisses()
    {
        // The calibration: the original game (no ramp, K2 at 100 %), built with the planner on the Original ramp
        // (475 px/s and 0.3 throughout, the same reads as no planner). Its failures must be exactly the five known
        // ones: finals of skip pairs whose island the checker also missed. That is a known checker miss on skip
        // islands (operator, 2026-11-11): nobody has met an impossible jump in the original game in play.
        var r = OriginalRun.Value;
        Print("Original", r, Platforms);
        var actual = r.Failures.Select(f => (f.Seed, f.Index)).OrderBy(p => p.Seed).ThenBy(p => p.Index).ToArray();
        Assert.True(actual.SequenceEqual(OriginalKnownSkipIslandMisses),
            "Original's failures are " + string.Join(", ", actual.Select(p => $"seed {p.Seed} #{p.Index}")) +
            "; expected the known " +
            string.Join(", ", OriginalKnownSkipIslandMisses.Select(p => $"seed {p.Seed} #{p.Index}")));
        Assert.All(r.Failures, f => Assert.True(SkipIslandMiss(f), "not a skip-island miss: " + f));
    }
}
