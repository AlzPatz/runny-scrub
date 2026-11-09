using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="PassPlanner"/> on <see cref="RenderState"/>s built from <see cref="Effects"/> and the
/// <see cref="EffectsController"/> presets, as <c>EffectsTests</c> builds them: the pass lists of effects-fit §0
/// (<c>graphics.js:1103-1329</c>), the ping-pong flip (<c>:1855-1869</c>) and the RUNNY_DEBUG CRT switch.
/// </summary>
public class PipelineOrderTests
{
    private static readonly double[] Zero4 = [0.0, 0.0, 0.0, 0.0];
    private static readonly double[] One4 = [1.0, 1.0, 1.0, 1.0];

    private static RenderState Splash(bool wave)
    {
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.SplashScreenStart);
        if (wave)
        {
            // splashscreen.js:197-206: one screen-space wave.
            fx.TriggerSimpleScreenSpaceShockWave(400, 300, 1600.0, 1.5);
        }

        fx.Update();
        return fx.State;
    }

    private static RenderState Main(bool wave)
    {
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        if (wave)
        {
            // A button press (director.js:350-366): 400 px over 0.5 s.
            fx.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);
        }

        fx.Update();
        return fx.State;
    }

    private static RenderState Game(bool wave)
    {
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        EffectsController.Trigger(fx, EffectsPreset.GameStart);
        if (wave)
        {
            // A rain splash (environment.js:627): 20 → 60 px over 0.4 s.
            fx.TriggerRainDropShockWave(100, -50, 20.0, 60.0, 0.4);
        }

        fx.Update();
        return fx.State;
    }

    private static RenderPass[] Passes(RenderState state, int ping = 0) => PassPlanner.Plan(state, ping).Passes.ToArray();

    [Fact]
    public void Splash_NoCrt_CopyThenGui()
    {
        var state = Splash(wave: false);
        Assert.False(state.CrtOn);
        Assert.True(state.CombineOn);
        Assert.Empty(state.Waves);

        var expected = new RenderPass[]
        {
            new RenderPass.World(),
            new RenderPass.PostProcess(false),
            new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
            new RenderPass.Copy(PassTarget.Alt0, PassTarget.OutRT),
            new RenderPass.Gui(PassTarget.OutRT),
        };
        var passes = Passes(state);
        Assert.Equal(expected, passes);
        Assert.DoesNotContain(passes, p => p is RenderPass.CrtLit or RenderPass.CrtMesh);
    }

    [Fact]
    public void Splash_WithWave_GuiIntoFeedbackThenShockwaveOnly()
    {
        var state = Splash(wave: true);
        Assert.Single(state.Waves);

        var expected = new RenderPass[]
        {
            new RenderPass.ClearGradient(),
            new RenderPass.World(),
            new RenderPass.PostProcess(false),
            new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
            new RenderPass.Gui(PassTarget.Alt0),
            new RenderPass.ShockwaveOnly(PassTarget.Alt0, PassTarget.OutRT),
        };
        Assert.Equal(expected, Passes(state));
    }

    [Fact]
    public void MainAll_WithWave_CrtToSwAdd_GuiThenShockwaveOnly()
    {
        var state = Main(wave: true);
        Assert.True(state.CrtOn);
        Assert.Equal(ShockwaveMode.All, state.Mode);
        Assert.Single(state.Waves);

        var expected = new RenderPass[]
        {
            new RenderPass.ClearGradient(),
            new RenderPass.World(),
            new RenderPass.PostProcess(false),
            new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
            new RenderPass.CrtLit(PassTarget.Alt0),
            new RenderPass.CrtMesh(PassTarget.SwAddRT),
            new RenderPass.Gui(PassTarget.SwAddRT),
            new RenderPass.ShockwaveOnly(PassTarget.SwAddRT, PassTarget.OutRT),
        };
        Assert.Equal(expected, Passes(state));
    }

    [Fact]
    public void MainAll_NoWaves_CrtToOut_ThenGui()
    {
        var state = Main(wave: false);
        Assert.True(state.ShockwaveOn);
        Assert.Empty(state.Waves);

        var expected = new RenderPass[]
        {
            new RenderPass.World(),
            new RenderPass.PostProcess(false),
            new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
            new RenderPass.CrtLit(PassTarget.Alt0),
            new RenderPass.CrtMesh(PassTarget.OutRT),
            new RenderPass.Gui(PassTarget.OutRT),
        };
        Assert.Equal(expected, Passes(state));
    }

    [Fact]
    public void GameOnly_WithWave_WaveInPostProcess_CrtToOut_ThenGui()
    {
        var state = Game(wave: true);
        Assert.Equal(ShockwaveMode.GameOnly, state.Mode);
        Assert.Single(state.Waves);

        var expected = new RenderPass[]
        {
            new RenderPass.ClearGradient(),
            new RenderPass.World(),
            new RenderPass.PostProcess(true),
            new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
            new RenderPass.CrtLit(PassTarget.Alt0),
            new RenderPass.CrtMesh(PassTarget.OutRT),
            new RenderPass.Gui(PassTarget.OutRT),
        };
        Assert.Equal(expected, Passes(state));
    }

    [Fact]
    public void GradientPass_OnlyWhileAWaveIsLive()
    {
        // A button press (director.js:350-366) on the main screen: 400 px over 0.5 s, stepped to expiry. The slot
        // expires on the step whose float count first exceeds 0.5 (effects.js:447).
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        fx.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);

        var liveSteps = 0;
        var expired = false;
        for (var step = 0; step < 40; step++)
        {
            fx.Update();
            var passes = Passes(fx.State);
            if (fx.State.Waves.Count > 0)
            {
                Assert.False(expired, "a wave came back after expiring");
                Assert.True(PassPlanner.WavesLive(fx.State));
                Assert.IsType<RenderPass.ClearGradient>(passes[0]);
                Assert.Single(passes, p => p is RenderPass.ClearGradient);
                liveSteps++;
            }
            else
            {
                expired = true;
                Assert.False(PassPlanner.WavesLive(fx.State));
                Assert.DoesNotContain(passes, p => p is RenderPass.ClearGradient);
                Assert.DoesNotContain(passes, p => p is RenderPass.ShockwaveOnly);
            }
        }

        Assert.True(expired, "the 0.5 s wave did not expire within 40 steps");
        // 29 steps of 1/60 are < 0.5 s whatever the float rounding; whether step 30 still counts depends on it.
        Assert.True(liveSteps >= 29, $"the 0.5 s wave lived only {liveSteps} steps");

        // Shockwaves switched off with a slot still live: no gradient pass (graphics.js:1107).
        var off = new Effects();
        EffectsController.Trigger(off, EffectsPreset.MainScreenStart);
        off.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);
        off.Update();
        off.SetShockWaveActive(false);
        off.Update();
        Assert.False(off.State.ShockwaveOn);
        Assert.NotEmpty(off.State.Waves);
        Assert.False(PassPlanner.WavesLive(off.State));
        var offPasses = Passes(off.State);
        Assert.DoesNotContain(offPasses, p => p is RenderPass.ClearGradient);
        Assert.Contains(new RenderPass.PostProcess(false), offPasses);
    }

    [Fact]
    public void EveryPlan_DrawsTheGuiOnceAfterTheCrt_OnlyShockwaveOnlyFollows()
    {
        var states = new[] { Splash(false), Splash(true), Main(false), Main(true), Game(false), Game(true) };
        foreach (var state in states)
        {
            foreach (var ping in new[] { 0, 1 })
            {
                var passes = Passes(state, ping);
                var gui = Assert.Single(passes.Select((p, i) => (p, i)).Where(x => x.p is RenderPass.Gui)).i;

                var mesh = Array.FindIndex(passes, p => p is RenderPass.CrtMesh);
                if (mesh >= 0)
                {
                    Assert.True(gui > mesh, "the GUI is drawn before the CRT mesh");
                    Assert.True(Array.FindIndex(passes, p => p is RenderPass.CrtLit) == mesh - 1);
                }

                Assert.All(passes.Skip(gui + 1), p => Assert.IsType<RenderPass.ShockwaveOnly>(p));
                Assert.IsType<RenderPass.World>(passes.First(p => p is not RenderPass.ClearGradient));
            }
        }
    }

    [Fact]
    public void RenderGuiOverEffectsFalse_IsNotPorted()
    {
        var fx = new Effects();
        fx.SetRenderGuiOverEffects(false);
        fx.Update();
        Assert.Throws<NotSupportedException>(() => PassPlanner.Plan(fx.State, 0));
    }

    [Fact]
    public void PingPong_FlipsOnlyWhenCombineIsOn()
    {
        var state = Main(wave: false);
        Assert.True(state.CombineOn);

        // Write alt[ping], read alt[1 - ping]; the next frame uses the other buffer.
        var plan0 = PassPlanner.Plan(state, 0);
        Assert.Contains(new RenderPass.Combine(Read: PassTarget.Alt1, Write: PassTarget.Alt0), plan0.Passes);
        Assert.Contains(new RenderPass.CrtLit(PassTarget.Alt0), plan0.Passes);
        Assert.Equal(1, plan0.NextPing);

        var plan1 = PassPlanner.Plan(state, plan0.NextPing);
        Assert.Contains(new RenderPass.Combine(Read: PassTarget.Alt0, Write: PassTarget.Alt1), plan1.Passes);
        Assert.Contains(new RenderPass.CrtLit(PassTarget.Alt1), plan1.Passes);
        Assert.Equal(0, plan1.NextPing);

        // Fed back step after step, as RunnyApp.Rendering does once per completed fixed step through FeedbackClock:
        // 0, 1, 0, 1, ...
        var ping = 0;
        var seen = new List<int>();
        for (var frame = 0; frame < 4; frame++)
        {
            seen.Add(ping);
            ping = PassPlanner.Plan(state, ping).NextPing;
        }

        Assert.Equal(new[] { 0, 1, 0, 1 }, seen.ToArray());

        // Blur 0 turns combine off: no Combine pass, the index stays, and the pp output feeds the rest.
        var fx = new Effects();
        fx.SetCurrentEffectsState(Zero4, One4, 100, 75, 0.0, false);
        fx.Update();
        Assert.False(fx.State.CombineOn);
        foreach (var p in new[] { 0, 1 })
        {
            var plan = PassPlanner.Plan(fx.State, p);
            Assert.DoesNotContain(plan.Passes, x => x is RenderPass.Combine);
            Assert.Equal(p, plan.NextPing);
            Assert.Contains(new RenderPass.Copy(PassTarget.PpRT, PassTarget.OutRT), plan.Passes);
        }
    }

    [Fact]
    public void FeedbackClock_MainCrtOn_AdvancesOncePerStep_NotPerRender()
    {
        // The main screen (CRT on, combine on): the same clock serves splash, main and game in RunnyApp.Rendering.
        var state = Main(wave: false);
        Assert.True(state.CrtOn);
        Assert.True(state.CombineOn);

        var clock = new FeedbackClock();
        Assert.Equal(0, clock.Ping);
        Assert.Equal(0, clock.RenderedTick);

        // k = 0 (no step since the last render): one plan at the same index, the index unchanged.
        var again = clock.PlansForRender(state, 0);
        var only = Assert.Single(again);
        Assert.Contains(new RenderPass.Combine(Read: PassTarget.Alt1, Write: PassTarget.Alt0), only.Passes);
        Assert.Contains(new RenderPass.CrtLit(PassTarget.Alt0), only.Passes);
        Assert.Equal(0, clock.Ping);
        Assert.Equal(0, clock.RenderedTick);

        // k = 3: three plans whose Combine read/write alternate; the index flips three times (0 → 1).
        var three = clock.PlansForRender(state, 3);
        Assert.Equal(3, three.Count);
        var combines = three.Select(p => Assert.Single(p.Passes.OfType<RenderPass.Combine>())).ToArray();
        Assert.Equal(
            new[]
            {
                new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
                new RenderPass.Combine(PassTarget.Alt0, PassTarget.Alt1),
                new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
            },
            combines);
        Assert.Equal(new[] { 1, 0, 1 }, three.Select(p => p.NextPing).ToArray());
        Assert.Equal(1, clock.Ping);
        Assert.Equal(3, clock.RenderedTick);

        // Re-rendering step 3 twice more (k = 0): the last advance's plan again (it reads alt[1], which nothing has
        // written since, and rewrites alt[0] with the same values), index unchanged.
        for (var i = 0; i < 2; i++)
        {
            var same = Assert.Single(clock.PlansForRender(state, 3));
            Assert.Equal(three[2].Passes.ToArray(), same.Passes.ToArray());
            Assert.Contains(new RenderPass.Combine(Read: PassTarget.Alt1, Write: PassTarget.Alt0), same.Passes);
            Assert.Equal(1, clock.Ping);
            Assert.Equal(3, clock.RenderedTick);
        }

        // A tick behind the rendered one counts as 0 steps.
        Assert.Single(clock.PlansForRender(state, 2));
        Assert.Equal(1, clock.Ping);
        Assert.Equal(3, clock.RenderedTick);

        // k above the cap: MaxAdvancesPerRender plans, and the clock catches up to the tick.
        var stalled = clock.PlansForRender(state, 3 + FeedbackClock.MaxAdvancesPerRender + 7);
        Assert.Equal(FeedbackClock.MaxAdvancesPerRender, stalled.Count);
        Assert.Equal(3 + FeedbackClock.MaxAdvancesPerRender + 7, clock.RenderedTick);
        // Every capped advance flips the index: MaxAdvancesPerRender (10, even) flips from 1 leave 1.
        Assert.All(stalled, p => Assert.Single(p.Passes.OfType<RenderPass.Combine>()));
        Assert.Equal(FeedbackClock.MaxAdvancesPerRender % 2 == 0 ? 1 : 0, clock.Ping);
    }

    [Fact]
    public void FeedbackClock_CombineOff_NeverFlips()
    {
        // Blur 0 turns combine off: no Combine pass, so advancing never moves the index.
        var fx = new Effects();
        fx.SetCurrentEffectsState(Zero4, One4, 100, 75, 0.0, false);
        fx.Update();
        Assert.False(fx.State.CombineOn);

        var clock = new FeedbackClock();
        foreach (var tick in new[] { 1, 1, 4, 5, 40 })
        {
            var plans = clock.PlansForRender(fx.State, tick);
            Assert.All(plans, p => Assert.DoesNotContain(p.Passes, x => x is RenderPass.Combine));
            Assert.Equal(0, clock.Ping);
        }

        Assert.Equal(40, clock.RenderedTick);
    }

    [Fact]
    public void DebugEffects_TurnTheCrtOn_SoTheSmokeSceneGoesThroughIt()
    {
        var on = new Effects();
        RunnyApp.ApplyDebugEffects(on, true);
        on.Update();
        Assert.True(on.State.CrtOn);

        // The default state (combine on at blur .6, no shockwaves) with the CRT: world → pp → combine → crtlit →
        // crtMesh → outRT, then the GUI ("Click To Play") last over it.
        var expected = new RenderPass[]
        {
            new RenderPass.World(),
            new RenderPass.PostProcess(false),
            new RenderPass.Combine(PassTarget.Alt1, PassTarget.Alt0),
            new RenderPass.CrtLit(PassTarget.Alt0),
            new RenderPass.CrtMesh(PassTarget.OutRT),
            new RenderPass.Gui(PassTarget.OutRT),
        };
        Assert.Equal(expected, Passes(on.State));

        var off = new Effects();
        RunnyApp.ApplyDebugEffects(off, false);
        off.Update();
        Assert.False(off.State.CrtOn);
    }
}
