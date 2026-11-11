using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="Character"/> (<c>character.js</c>) on hand-built platforms: the run-up to top speed, the long jump
/// against the tap, landing, the wall hit, death, the UV tables and the draw.
/// </summary>
public class CharacterTests
{
    private static readonly double Dt = FixedStepClock.StepSeconds;

    /// <summary>A character on one long platform (slot 0, top 0, x −100 000..100 000), standing on it at x 0.</summary>
    private static (Character C, PlatformBuilder P, MainWorld W) OnLongPlatform(Tuning? tuning = null)
    {
        var world = new MainWorld { CharacterSpeedTarget = MainWorld.CharacterSpeedBase, Tuning = tuning ?? Tuning.Original };
        var platforms = new PlatformBuilder(world, Directors.Create());
        for (var i = 0; i < MainWorld.PlatformMaxNumber; i++)
        {
            platforms.PlatformActive[i] = -1;
        }

        SetSlot(platforms, 0, -100000f, 100000f, 0f);
        var c = new Character(world, platforms);
        c.Initialise(0.0, 0.5 * MainWorld.CharacterHeight, 0);
        c.Active = true;
        return (c, platforms, world);
    }

    private static void SetSlot(PlatformBuilder p, int slot, float left, float right, float top)
    {
        p.PlatformActive[slot] = 1;
        p.PlatformLeft[slot] = left;
        p.PlatformRight[slot] = right;
        p.PlatformTop[slot] = top;
    }

    [Fact]
    public void Running_ReachesTopSpeed475After24Updates_NotAfter23()
    {
        var (c, _, _) = OnLongPlatform();
        c.State = "running";

        for (var i = 0; i < 23; i++)
        {
            c.Update(false);
        }

        // 23 · 1200 · dt = 460.00002 (dt is the float 1/60 widened to double).
        Assert.True(c.SpeedX < MainWorld.CharacterSpeedBase, $"{c.SpeedX}");
        c.Update(false);
        // 0.4 s at the float step: clamped to the target exactly.
        Assert.Equal(MainWorld.CharacterSpeedBase, c.SpeedX);
        Assert.Equal(475.0, c.SpeedX);
        Assert.Equal("running", c.State);
    }

    [Fact]
    public void Standing_DoesNotMove()
    {
        var (c, _, _) = OnLongPlatform();
        for (var i = 0; i < 30; i++)
        {
            c.Update(true);
        }

        Assert.Equal("standing", c.State);
        Assert.Equal(0.0, c.PositionX);
        Assert.Equal(0.0, c.SpeedX);
    }

    /// <summary>Steps a fresh runner at top speed through one jump; returns the apex height above the start.</summary>
    private static double Apex(Func<int, bool> heldOnStep, Tuning? tuning = null)
    {
        var (c, _, _) = OnLongPlatform(tuning);
        c.State = "running";
        c.SpeedX = MainWorld.CharacterSpeedBase;
        var y0 = c.PositionY;
        var apex = 0.0;
        var step = 0;
        c.Update(heldOnStep(step));
        Assert.Equal("jumping", c.State);
        while (c.State == "jumping")
        {
            step++;
            c.Update(heldOnStep(step));
            apex = Math.Max(apex, c.PositionY - y0);
            Assert.True(step < 1000);
        }

        Assert.Equal("running", c.State);
        return apex;
    }

    /// <summary>
    /// The character.js:349-362 formulas, stepped here independently: speed.y −= 0.3·1400·dt while held and rising
    /// (state_jump starting/upwards, i.e. speed.y not yet below 0 at the step's start), else −= 1400·dt; then
    /// y += speed.y·dt. Held-in-air drops for good once the button is up.
    /// </summary>
    private static double FormulaApex(Func<int, bool> heldOnStep)
    {
        double y = 0.0, vy = 400.0, apex = 0.0;
        var heldInAir = true;
        var rising = true;
        for (var step = 1; step < 1000; step++)
        {
            if (heldInAir)
            {
                heldInAir = heldOnStep(step);
            }

            if (rising && heldInAir)
            {
                vy -= 0.3 * 1400.0 * Dt;
            }
            else
            {
                vy -= 1400.0 * Dt;
            }

            y += vy * Dt;
            apex = Math.Max(apex, y);
            if (vy < 0.0)
            {
                rising = false;
            }

            if (y < 0.0)
            {
                break;
            }
        }

        return apex;
    }

    [Fact]
    public void LongJumpApex_OverTapApex_IsTheRatioOfTheJsFormulas()
    {
        Func<int, bool> longJump = _ => true;
        Func<int, bool> tap = step => step == 0;

        var longApex = Apex(longJump);
        var tapApex = Apex(tap);
        var expected = FormulaApex(longJump) / FormulaApex(tap);

        Assert.True(longApex > tapApex);
        Assert.Equal(expected, longApex / tapApex, 1e-6);
        // Sanity: about 400²/(2·420) ≈ 190 against 400²/(2·1400) ≈ 57.
        Assert.InRange(longApex, 180.0, 200.0);
        Assert.InRange(tapApex, 52.0, 62.0);
    }

    [Fact]
    public void LongJumpApex_FollowsTheTuningsGravityFactor()
    {
        Func<int, bool> longJump = _ => true;

        // A fully held jump peaks near v²/(2·g·factor); the stepped Euler loses about v·dt/2 ≈ 3.3 px.
        var at03 = Apex(longJump);
        var at05 = Apex(longJump, Tuning.Original with { LongJumpGravFactor = 0.5 });
        Assert.Equal(400.0 * 400.0 / (2.0 * 1400.0 * 0.3), 190.476, 3);
        Assert.InRange(at03, 190.476 - 5.0, 190.476 + 5.0);
        Assert.Equal(400.0 * 400.0 / (2.0 * 1400.0 * 0.5), 114.286, 3);
        Assert.InRange(at05, 114.286 - 5.0, 114.286 + 5.0);

        // The default tuning (Original) is the const: the same apex as with an explicit Original.
        Assert.Equal(at03, Apex(longJump, Tuning.Original));
    }

    [Fact]
    public void Jump_Lands_CountsANewPlatformOnly()
    {
        var (c, p, _) = OnLongPlatform();
        // A second platform after a 200 px gap, at the same height.
        p.PlatformRight[0] = 100f;
        SetSlot(p, 1, 300f, 100000f, 0f);
        c.State = "running";
        c.SpeedX = MainWorld.CharacterSpeedBase;

        // A long jump from x 0 (about 900 px): past slot 0's end it finds slot 1 ahead, flies over its edge and lands.
        c.Update(true);
        for (var i = 0; i < 300 && c.State == "jumping"; i++)
        {
            c.Update(true);
        }

        Assert.Equal("running", c.State);
        Assert.Equal(1, c.PlatformCurrent);
        Assert.Equal(1, c.PlatformsLanded);
        Assert.True(c.PositionX > 300.0);
        // :278 moved back onto the top (bottom = top 0).
        Assert.Equal(0.5 * MainWorld.CharacterHeight, c.PositionY, 1e-9);
        Assert.Equal(0.0, c.SpeedY);

        // Another tap on the same platform: not a new one.
        c.Update(true);
        for (var i = 0; i < 200 && c.State == "jumping"; i++)
        {
            c.Update(false);
        }

        Assert.Equal(1, c.PlatformsLanded);
        Assert.Equal(0.0, c.StartX);
    }

    [Fact]
    public void RunOffEdge_IntoAWall_FallsBouncesAndDiesOnTheFloor()
    {
        var (c, p, world) = OnLongPlatform();
        p.PlatformRight[0] = 100f;
        // A tall wall ahead: its top is far above the runner.
        SetSlot(p, 1, 400f, 100000f, 1000f);
        c.State = "running";
        c.SpeedX = MainWorld.CharacterSpeedBase;

        var steps = 0;
        while (c.State != "falling")
        {
            c.Update(false);
            Assert.True(++steps < 500);
        }

        // :295-297 bounce −0.2·vx and pushed back out of the wall.
        Assert.Equal(-0.2 * MainWorld.CharacterSpeedBase, c.SpeedX, 1e-9);
        Assert.Equal(400.0, c.PositionX + (0.5 * MainWorld.CharacterWidth), 1e-9);
        Assert.True(world.JustMissedPlatform);
        Assert.Equal(-1, c.PlatformCurrent);
        Assert.Equal(-1, c.PlatformNext);

        while (c.State != "dead")
        {
            c.Update(false);
            Assert.True(++steps < 2000);
        }

        // :318-323 on the floor: bottom = floor_y + 256.
        Assert.Equal(MainWorld.FloorY + 256.0, c.PositionY - (0.5 * MainWorld.CharacterHeight), 1e-9);
        Assert.Equal(0.0, c.SpeedX);
        Assert.Equal(0.0, c.SpeedY);
        Assert.False(c.IsDead);

        while (!c.IsDead)
        {
            c.Update(false);
            Assert.True(++steps < 3000);
        }

        Assert.Equal(7, c.AnimationFrame);
    }

    [Fact]
    public void UvTables_AreFloat32_AndKeepTheDeadLoopQuirk()
    {
        var (c, _, _) = OnLongPlatform();
        var running = c.Uvs("running");
        Assert.Equal((float)((float)(3 * (1.0 / 16.0)) + 0.002), running.X0[3]);
        Assert.Equal((float)((float)(4 * (1.0 / 16.0)) - 0.002), running.X1[3]);

        // character.js:198-203: the fall tables are softened twice for f < 3, the dead tables never.
        var fall = c.Uvs("fall");
        var once = (float)((float)(13.0 / 16.0) + 0.002);
        Assert.Equal((float)(once + 0.002), fall.X0[0]);
        var dead = c.Uvs("dead");
        Assert.Equal((float)(2.0 * 2 * (1.0 / 16.0)), dead.X0[2]);
        Assert.Equal((float)(2.0 / 8.0), dead.Y0[5]);
    }

    [Fact]
    public void Draw_IsOneWorldSprite_InactiveDrawsNothing()
    {
        var (c, _, _) = OnLongPlatform();
        var list = new StepDrawList();
        c.Draw(list);
        var stand = c.Uvs("stand");
        var r = Assert.IsType<SpriteRequest>(Assert.Single(list.Requests));
        Assert.Equal(
            new SpriteRequest(false, "spritesheet_1", 0f, 64f, 64f, 128f, 0f, (float)MainWorld.DepthCharacter,
                1f, 1f, 1f, 1f, stand.X0[0], stand.Y0[0], stand.X1[0], stand.Y1[0]),
            r);

        c.Active = false;
        list.Clear();
        c.Draw(list);
        Assert.Empty(list.Requests);
        c.Update(true);
        Assert.Equal("standing", c.State);
    }
}
