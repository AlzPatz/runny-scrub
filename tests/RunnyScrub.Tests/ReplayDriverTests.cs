using RunnyScrub.Score;

namespace RunnyScrub.Tests;

/// <summary>
/// T16: <see cref="ReplayDriver"/> against the run the real loop recorded (<see cref="GameRunTraceTests"/>: RUNNY_SEED
/// 12345, the reference manifest inputLog of asset a-f1b0c32f32aa0209 v6 as scripted input, the submission the fake
/// score board received), and the replay's sensitivity to one held frame. T16b: the same against a run recorded at the
/// game's own 1/60 step, where the distance must replay exactly.
/// </summary>
public class ReplayDriverTests
{
    [Fact]
    public void RecordedRun_ReplaysToTheSameDeathStepAndScore()
    {
        var s = GameRunTraceTests.RecordedSubmission;

        var r = ReplayDriver.Replay(s, Directors.Measure());

        Assert.NotNull(r);
        Assert.Equal(s.Steps, r!.Steps);
        Assert.Equal(s.Score, r.Score);
        Assert.Equal(s.Platforms, r.Platforms);
        Assert.Equal(s.Seconds, r.Seconds);
        // The recorded run integrated the reference clock step (16.666748046875 ms, GameRunTraceTests sets
        // Character.Seconds) into x; the replay uses the game's fixed 1/60. That is 8.05e-8 s × 475 px/s ≈ 3.8e-5 px per
        // running step, ≈0.05 px over the ~1290 steps to the wall hit (GameRunTraceTests' own estimate). 0.1 px is
        // provisional (twice that estimate, not measured here); steps, platforms and the rounded score are unaffected.
        // The real guarantee is GameStepRecordedRun_ReplaysExactly below: recorded and replayed at the same 1/60
        // step, the distance is equal with no tolerance.
        Assert.Equal(s.Distance, r.Distance, 0.1);
    }

    [Fact]
    public void GameStepRecordedRun_ReplaysExactly()
    {
        var s = GameRunTraceTests.RecordedSubmissionAtGameStep;

        var r = ReplayDriver.Replay(s, Directors.Measure());

        Assert.NotNull(r);
        Assert.Equal(s.Steps, r!.Steps);
        Assert.Equal(s.Score, r.Score);
        Assert.Equal(s.Platforms, r.Platforms);
        Assert.Equal(s.Seconds, r.Seconds);
        Assert.Equal(s.Distance, r.Distance);
    }

    [Fact]
    public void OriginalRuns_CarryNoGameplayTuning()
    {
        Assert.Null(GameRunTraceTests.RecordedSubmission.GameplayTuning);
        Assert.Null(GameRunTraceTests.RecordedSubmissionAtGameStep.GameplayTuning);
    }

    [Fact]
    public void HalfLongJumpGravRun_ReplaysExactly_WithItsGameplayTuning()
    {
        var s = GameRunTraceTests.RecordedSubmissionAtHalfLongJumpGrav;
        Assert.NotNull(s.GameplayTuning);
        Assert.Equal(0.5, s.GameplayTuning!.LongJumpGravFactor);

        var r = ReplayDriver.Replay(s, Directors.Measure());

        Assert.NotNull(r);
        Assert.Equal(s.Steps, r!.Steps);
        Assert.Equal(s.Score, r.Score);
        Assert.Equal(s.Platforms, r.Platforms);
        Assert.Equal(s.Seconds, r.Seconds);
        Assert.Equal(s.Distance, r.Distance);
    }

    [Fact]
    public void HalfLongJumpGravRun_WithoutItsGameplayTuning_ReplaysDifferently()
    {
        var s = GameRunTraceTests.RecordedSubmissionAtHalfLongJumpGrav;
        var stripped = new ScoreSubmission
        {
            RunSeed = s.RunSeed,
            PlatformSnapshot = s.PlatformSnapshot?.DeepClone(),
            InputLog = new InputLog { Data = s.InputLog.Data },
            GameplayTuning = null,
        };

        var r = ReplayDriver.Replay(stripped, Directors.Measure());

        Assert.True(
            r is null || r.Steps != s.Steps || r.Score != s.Score,
            $"without gameplayTuning the replay still came to {s.Steps} steps, score {s.Score}");
    }

    [Fact]
    public void FlippingOneHeldBit_ChangesTheDeathStepOrTheScore()
    {
        AssertFlippingOneHeldBitChangesTheRun(GameRunTraceTests.RecordedSubmission);
    }

    [Fact]
    public void FlippingOneHeldBit_OnTheGameStepRun_ChangesTheDeathStepOrTheScore()
    {
        AssertFlippingOneHeldBitChangesTheRun(GameRunTraceTests.RecordedSubmissionAtGameStep);
    }

    private static void AssertFlippingOneHeldBitChangesTheRun(ScoreSubmission s)
    {
        var bits = InputLogCodec.Decode(s.InputLog.Data);

        // The longest run of held bits (the first on ties). In the reference run: ticks 1432–1468, bits 14..50.
        int bestStart = -1, bestLength = 0;
        for (var i = 0; i < bits.Length;)
        {
            if (!bits[i])
            {
                i++;
                continue;
            }

            var start = i;
            while (i < bits.Length && bits[i])
            {
                i++;
            }

            if (i - start > bestLength)
            {
                bestStart = start;
                bestLength = i - start;
            }
        }

        Assert.True(bestLength >= 2, "the recorded run has no held run of two steps or more");

        // Release its second step (here tick 1433, bit 15): character.js:350-358 clears jumpHeldInAir on the first
        // released step and it never comes back for that jump, so the run's long jump becomes a one-step tap.
        bits[bestStart + 1] = false;
        var flippedSubmission = new ScoreSubmission
        {
            RunSeed = s.RunSeed,
            PlatformSnapshot = s.PlatformSnapshot?.DeepClone(),
            InputLog = new InputLog { Data = InputLogCodec.Encode(bits) },
        };

        var flipped = ReplayDriver.Replay(flippedSubmission, Directors.Measure());

        Assert.True(
            flipped is null || flipped.Steps != s.Steps || flipped.Score != s.Score,
            $"flipping bit {bestStart + 1} left the run at {s.Steps} steps, score {s.Score}");
    }
}
