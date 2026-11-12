using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="PlatformBuilder"/> with scripted draws: the Q26 fix (the "random" trend's direction), initialise,
/// setUpForIntro and the draw.
/// </summary>
public class PlatformBuilderTests
{
    private static (PlatformBuilder Builder, Director Director) Create(params double[] draws)
    {
        var main = new MainWorld { DifficultyCurrentScalar = 0.3, CharacterSpeedTarget = MainWorld.CharacterSpeedBase };
        var director = Directors.Create();
        var builder = new PlatformBuilder(main, director) { Rng = new ScriptedRandomSource(draws) };
        builder.Initialise();
        return (builder, director);
    }

    [Fact]
    public void Q26_RandomTrend_RollAboveHalf_BuildsAboveFurthestTop()
    {
        // Draws in JS order: :460 trend-change roll (< 0.3·0.03 = 0.009), :465 in [0.5, 0.75) -> "random",
        // :514 direction roll > 0.5, :552 up height, :533 gap type (>= 0.09 -> endpossible), :718 width, :771 texture.
        var (builder, _) = Create(0.001, 0.6, 0.9, 0.5, 0.5, 0.5, 0.5);
        var rng = (ScriptedRandomSource)builder.Rng;
        var furthestTop = builder.PlatformFurthestTop;

        builder.Update();

        Assert.Equal(0, rng.Remaining);
        Assert.Equal("random", builder.LevelCurrentplatformtrend);
        Assert.Equal(1, builder.WorkingRandDirection);
        // calcExtUp kept the height change positive (~99.51 up), and createPlatform did not lower it (the gap is
        // ~24 px past the long jump's peak, where it still reaches ~188.7). The expected value is the JS formula
        // (:502-504, :550-555, :490-497) evaluated here.
        var t = MainWorld.CharacterJumpSpeed / (MainWorld.Gravity * MainWorld.CharacterLongJumpGravFactor);
        var maxPeakY = (MainWorld.CharacterJumpSpeed * t) - (0.5 * MainWorld.Gravity * MainWorld.CharacterLongJumpGravFactor * t * t);
        var boost = Math.Exp(MainWorld.DifficultyExponentialMin + (0.3 * (MainWorld.DifficultyExponentialMax - MainWorld.DifficultyExponentialMin)));
        var range = 0.9 - 0.25 - 0.25 + (0.25 * boost);
        var expected = Math.Sin(0.5 * (0.25 + range) * Math.PI * 0.5) * maxPeakY;
        Assert.True(builder.WorkingHeightchange > 0.0);
        Assert.Equal(expected, builder.WorkingHeightchange, 1e-9);
        Assert.True(builder.PlatformTop[1] > furthestTop, $"top {builder.PlatformTop[1]}");
        Assert.Equal(expected, builder.PlatformTop[1], 0.001);
        Assert.Equal(builder.PlatformTop[1], builder.PlatformFurthestTop, 0.001);
        Assert.Equal(1, builder.LevelLastPlatformIndex);
    }

    [Fact]
    public void Q26_RandomTrend_RollAtOrBelowHalf_BuildsBelowFurthestTop()
    {
        // :460, :465 -> "random", :514 = 0.5 (not > 0.5: down), :566 down height (-> 100), :533, :718, :771.
        var (builder, _) = Create(0.001, 0.6, 0.5, 0.5, 0.5, 0.5, 0.5);
        var rng = (ScriptedRandomSource)builder.Rng;

        builder.Update();

        Assert.Equal(0, rng.Remaining);
        Assert.Equal("random", builder.LevelCurrentplatformtrend);
        Assert.Equal(-1, builder.WorkingRandDirection);
        Assert.Equal(-100.0, builder.WorkingHeightchange, 1e-9);
        Assert.Equal(-100f, builder.PlatformTop[1]);
    }

    [Fact]
    public void MaxJumpPeak_FollowsTheTuningsGravityFactor()
    {
        // calculateInitJumpPeaks (:490-498) runs at each build; the factor is the tuning's, the one the runner reads.
        var main = new MainWorld
        {
            DifficultyCurrentScalar = 0.3,
            CharacterSpeedTarget = MainWorld.CharacterSpeedBase,
            Tuning = Engine.Tuning.Original with { LongJumpGravFactor = 0.5 },
        };
        // No trend change, endpossible, width roll; spare draws in case the build takes more.
        var builder = new PlatformBuilder(main, Directors.Create())
        {
            Rng = new ScriptedRandomSource([0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5]),
        };
        builder.Initialise();
        builder.Update();

        Assert.Equal(2, builder.NumActivePlatforms);
        Assert.Equal(400.0 * 400.0 / (2.0 * 1400.0 * 0.5), builder.MaxjumpPeakY, 1e-9);

        // Original: the const's peak.
        var (original, _) = Create(0.5, 0.5, 0.5, 0.5);
        original.Update();
        Assert.Equal(400.0 * 400.0 / (2.0 * 1400.0 * MainWorld.CharacterLongJumpGravFactor), original.MaxjumpPeakY, 1e-9);
    }

    [Fact]
    public void FlatTrend_EndPossible_ThreeOrFourDraws()
    {
        // No trend change (:460 >= 0.009): flat, :533 endpossible, :718 width 80 + 0.01·620 = 86.2 < 128 -> no :771.
        var (builder, _) = Create(0.5, 0.5, 0.01);
        builder.Update();
        Assert.Equal(0, ((ScriptedRandomSource)builder.Rng).Remaining);
        Assert.Equal(3, (int)builder.PlatformVisualtype[1]);
        Assert.Equal(0f, builder.PlatformTop[1]);
        Assert.Equal(2, builder.NumActivePlatforms);

        // Width >= 128 takes the :771 texture roll: floor(2.9999 · 0.7) = 2.
        (builder, _) = Create(0.5, 0.5, 0.5, 0.7);
        builder.Update();
        Assert.Equal(0, ((ScriptedRandomSource)builder.Rng).Remaining);
        Assert.Equal(2, (int)builder.PlatformVisualtype[1]);
    }

    [Fact]
    public void Initialise_MatchesTheJs()
    {
        var (builder, _) = Create();

        // platformbuilder.js:391-406
        Assert.Equal(1, (int)builder.PlatformActive[0]);
        Assert.Equal(0, (int)builder.PlatformVisualtype[0]);
        Assert.Equal(0, (int)builder.PlatformJumptype[0]);
        Assert.Equal((0f, 256f, 0f), (builder.PlatformLeft[0], builder.PlatformRight[0], builder.PlatformTop[0]));
        Assert.Equal((128f, -2500f, 256f, 5000f), (builder.PlatformX[0], builder.PlatformY[0], builder.PlatformW[0], builder.PlatformH[0]));
        Assert.Equal((1f, 0f, 1f, 5000f / 256f), (builder.PlatformX0[0], builder.PlatformY0[0], builder.PlatformX1[0], builder.PlatformY1[0]));
        Assert.Equal(1, builder.NumActivePlatforms);
        for (var i = 1; i < MainWorld.PlatformMaxNumber; i++)
        {
            Assert.Equal(-1, (int)builder.PlatformActive[i]);
        }

        Assert.Equal(256.0, builder.PlatformFurthestRight);
        Assert.Equal(0.0, builder.PlatformFurthestTop);
        Assert.Equal(0, builder.LevelLastPlatformIndex);
        Assert.Equal("flat", builder.LevelCurrentplatformtrend);
        Assert.Equal("endpossible", builder.LevelLastplatformtype);
    }

    [Fact]
    public void SetUpForIntro_NoFill_FinalLedgeAtSlotNumActive()
    {
        var (builder, director) = Create();
        director.CameraFocusX = 0.0;
        director.CameraWorldLeft = -571.0;
        director.CameraWorldRight = 571.0;

        // x distance 1000 - 256 = 744 < 1024: target 0 fills, no draw.
        builder.SetUpForIntro(1000.0);

        Assert.Equal(0, ((ScriptedRandomSource)builder.Rng).Remaining);
        // :308-321 at slot numActivePlatforms = 1
        Assert.Equal(1, (int)builder.PlatformActive[1]);
        Assert.Equal(2, (int)builder.PlatformVisualtype[1]);
        Assert.Equal(0, (int)builder.PlatformJumptype[1]);
        Assert.Equal((872f, 1128f, 0f), (builder.PlatformLeft[1], builder.PlatformRight[1], builder.PlatformTop[1]));
        Assert.Equal((1000f, -2500f, 256f, 5000f), (builder.PlatformX[1], builder.PlatformY[1], builder.PlatformW[1], builder.PlatformH[1]));
        // :324-337
        Assert.Equal(1128.0, builder.PlatformFurthestRight);
        Assert.Equal(0.0, builder.PlatformFurthestTop);
        Assert.Equal(1, builder.LevelLastPlatformIndex);
        Assert.Equal("flat", builder.LevelCurrentplatformtrend);
        Assert.Equal("endpossible", builder.LevelLastplatformtype);
        Assert.Equal(2, builder.NumActivePlatforms);
    }

    [Fact]
    public void SetUpForIntro_TwoFillers_ThenLedge_SixDraws()
    {
        // :249, :264, :280 per filler; target floor((3000 - 256) / 1024) = 2.
        var (builder, director) = Create(0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        director.CameraFocusX = 0.0;
        director.CameraWorldLeft = -571.0;
        director.CameraWorldRight = 571.0;

        builder.SetUpForIntro(3000.0);

        Assert.Equal(0, ((ScriptedRandomSource)builder.Rng).Remaining);
        // filler 1: left 256 + 256 + 512 = 1024, width 51.2 + 512 = 563.2; filler 2: left 1587.2 + 512, same width.
        Assert.Equal(1024.0, builder.PlatformLeft[1], 0.001);
        Assert.Equal(1587.2, builder.PlatformRight[1], 0.001);
        Assert.Equal(2099.2, builder.PlatformLeft[2], 0.001);
        Assert.Equal(2662.4, builder.PlatformRight[2], 0.001);
        Assert.Equal(1, (int)builder.PlatformVisualtype[1]);
        Assert.Equal(1, (int)builder.PlatformVisualtype[2]);
        // ledge at slot 3
        Assert.Equal((2872f, 3128f), (builder.PlatformLeft[3], builder.PlatformRight[3]));
        Assert.Equal(2, (int)builder.PlatformVisualtype[3]);
        Assert.Equal(4, builder.NumActivePlatforms);
        Assert.Equal(3, builder.LevelLastPlatformIndex);
    }

    // K2's case (createPlatform :733-739): difficulty 0.8, draws :460 trend change (< 0.024), :465 "increasing",
    // :552 a near-max up height (0.999: a rise of ~181.8 px), :533 endpossible (>= 0.24), :718 width, :771 texture.
    // The endpossible left lands ~23 px past the long jump's peak, where the jump still reaches ~188.8 px, and the rise
    // is above 90 % of that (~169.9), so K2 runs. No planner: the world's speed (475) and difficulty (0.8).
    private static (PlatformBuilder Builder, double Rise, double JumpHeightAtDistance, double Top0) BuildK2Case(
        Engine.Tuning tuning)
    {
        var main = new MainWorld
        {
            DifficultyCurrentScalar = 0.8, CharacterSpeedTarget = MainWorld.CharacterSpeedBase, Tuning = tuning,
        };
        var builder = new PlatformBuilder(main, Directors.Create())
        {
            Rng = new ScriptedRandomSource([0.001, 0.1, 0.999, 0.5, 0.5, 0.5]),
        };
        builder.Initialise();
        var furthestRight = builder.PlatformFurthestRight;
        var furthestTop = builder.PlatformFurthestTop;

        builder.Update();

        Assert.Equal(0, ((ScriptedRandomSource)builder.Rng).Remaining);
        Assert.Equal("increasing", builder.LevelCurrentplatformtrend);
        Assert.Equal("endpossible", builder.WorkingNextPlatformJumpType);
        Assert.Null(builder.Planner);
        // The code's own expression order (createPlatform :733-736).
        var extraDistance = (builder.WorkingLeft0 - furthestRight) - builder.MaxjumpPeakX;
        Assert.True(extraDistance > 0.0, $"not past the peak: {extraDistance}");
        var timeForDistance = extraDistance / MainWorld.CharacterSpeedBase;
        var jumpheightatdistance = builder.MaxjumpPeakY - (0.5 * timeForDistance * timeForDistance * MainWorld.Gravity);
        var top0 = builder.WorkingTop0;
        Assert.True(top0 - furthestTop > 0.9 * jumpheightatdistance, $"rise {top0 - furthestTop}, height {jumpheightatdistance}");
        return (builder, builder.PlatformTop[1] - furthestTop, jumpheightatdistance, top0);
    }

    [Fact]
    public void K2_Default_LowersTheRiseTo90PercentOfTheJumpHeightAtTheDistance()
    {
        var (builder, rise, jumpheightatdistance, _) = BuildK2Case(Engine.Tuning.Default);
        Assert.Equal(0.9 * jumpheightatdistance, rise, 1e-3);
        Assert.Equal(builder.PlatformTop[1], builder.PlatformFurthestTop, 0.001);
    }

    [Fact]
    public void K2_Original_IsExactlyTheJsValue_TheJumpHeightItself()
    {
        var (builder, _, jumpheightatdistance, top0) = BuildK2Case(Engine.Tuning.Original);
        // top -= (top - furthestTop) - jumpheightatdistance, stored as float: equality, no tolerance.
        Assert.Equal((float)(top0 - ((top0 - 0.0) - jumpheightatdistance)), builder.PlatformTop[1]);
    }

    [Fact]
    public void Draw_VisibleActiveSlots_AsPlatformTextures()
    {
        var (builder, director) = Create();
        director.CameraFocusX = 0.0;
        director.CameraFocusY = 0.0;
        director.UpdateCameraBounds(new RunnyScrub.Engine.GameCamera { Zoom = 0.7f });
        // slot 2: off screen to the right; slot 3: on screen, visualtype 3.
        builder.PlatformActive[2] = 1;
        builder.PlatformLeft[2] = 5000f;
        builder.PlatformRight[2] = 5100f;
        builder.PlatformActive[3] = 1;
        builder.PlatformLeft[3] = 300f;
        builder.PlatformRight[3] = 400f;
        builder.PlatformVisualtype[3] = 3;

        var list = new StepDrawList();
        builder.Draw(list);

        var sprites = list.Requests.Cast<SpriteRequest>().ToArray();
        Assert.Equal(2, sprites.Length);
        Assert.Equal(
            new SpriteRequest(false, "platform_1", 128f, -2500f, 256f, 5000f, 0f, 0.6f, 1f, 1f, 1f, 1f, 1f, 0f, 1f, 5000f / 256f),
            sprites[0]);
        Assert.Equal("platform_4", sprites[1].Tex);
    }
}
