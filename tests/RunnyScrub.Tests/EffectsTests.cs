using RunnyScrub.Engine;

namespace RunnyScrub.Tests;

/// <summary>
/// The <see cref="Effects"/> port (effects.js, effectscontroller.js) step by step. Every expectation is computed with
/// the port's own arithmetic: double counters accumulating <see cref="FixedStepClock.StepSeconds"/> (the float widened
/// to double), float shockwave counts as the JS Float32Array (playbook §2); no hand-rounded constants.
/// </summary>
public class EffectsTests
{
    private const double Step = FixedStepClock.StepSeconds;

    private static readonly double[] Zero4 = [0.0, 0.0, 0.0, 0.0];
    private static readonly double[] One4 = [1.0, 1.0, 1.0, 1.0];

    [Fact]
    public void Flicker_UnclampedK()
    {
        var fx = new Effects();
        Assert.Equal(One4, fx.State.BaseColour);

        // Oscillations 4 and intensity 15 as environment.js:89-90 triggers it; T = 0.5 s.
        const double time = 0.5;
        const double oscillations = 4;
        const double intensity = 15;
        fx.TriggerOverExposureFlicker(time, oscillations, intensity);

        var samples = new HashSet<int> { 0, 2, 5, 11, 20 };
        var checkedSamples = 0;
        var c = 0.0;
        for (var n = 0; n <= 20; n++)
        {
            fx.Update();
            if (samples.Contains(n))
            {
                // effects.js:482-490 transcribed: k = (1 - c/T)·intensity·0.5·(sin(2π·osc·c/T) + 1), colour = 1 × k.
                var frac = c / time;
                var angle = 2.0 * Math.PI * oscillations * frac;
                var k = (1.0 - frac) * (intensity * (0.5 * (Math.Sin(angle) + 1.0)));
                foreach (var component in fx.State.BaseColour)
                {
                    Assert.Equal(1.0 * k, component, 1e-12);
                }

                checkedSamples++;
            }

            c += Step;
        }

        Assert.Equal(5, checkedSamples);

        // Update n = 0 has c = 0: k = 15 · 0.5 · (0 + 1) = 7.5, far above 1 and not clamped.
        var first = new Effects();
        first.TriggerOverExposureFlicker(time, oscillations, intensity);
        first.Update();
        Assert.Equal(new[] { 7.5, 7.5, 7.5, 7.5 }, first.State.BaseColour);

        // Keep stepping: the update that sees c > T restores the initial colour and ends the flicker.
        var restored = false;
        for (var i = 0; i < 100 && !restored; i++)
        {
            var before = c;
            fx.Update();
            c += Step;
            if (!fx.IsOverExposureFlickering)
            {
                Assert.True(before > time, $"flicker ended with c = {before} <= T");
                restored = true;
            }
            else
            {
                Assert.True(before <= time, $"flicker still running with c = {before} > T");
            }
        }

        Assert.True(restored);
        Assert.Equal(One4, fx.State.BaseColour);

        // setBasePostProcessColour keeps its 0-1 clamp (effects.js:204-218).
        fx.SetBasePostProcessColour(1.5, -1.0, 0.5, 2.0);
        fx.Update();
        Assert.Equal(new[] { 1.0, 0.0, 0.5, 1.0 }, fx.State.BaseColour);
    }

    [Fact]
    public void Flicker_RestoresTheColourItStartedFrom()
    {
        var fx = new Effects();
        fx.SetBasePostProcessColour(0.5, 0.5, 0.5, 1.0);
        fx.TriggerOverExposureFlicker(0.2, 2, 3);
        fx.Update();
        // A second trigger mid-flicker keeps the first captured colour (effects.js:340-342).
        fx.TriggerOverExposureFlicker(0.2, 2, 3);
        for (var i = 0; i < 30; i++)
        {
            fx.Update();
        }

        Assert.False(fx.IsOverExposureFlickering);
        Assert.Equal(new[] { 0.5, 0.5, 0.5, 1.0 }, fx.State.BaseColour);
    }

    [Fact]
    public void MainScreenStart_Lerp()
    {
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);

        var t = 0.0;
        for (var n = 1; n <= 90; n++)
        {
            fx.Update();
            t += Step;
            var state = fx.State;

            if (n == 5 || n == 45)
            {
                var pct = t / 1.5;
                Assert.True(state.Transitioning);
                Assert.NotNull(state.TransitionPct);
                Assert.Equal(pct, state.TransitionPct!.Value);
                Assert.Equal(pct, state.Blend);
                Assert.Equal(0.9 + (pct * (0.5 - 0.9)), state.BlurAmount);
                Assert.Equal(4.0 + (pct * (400.0 - 4.0)), state.PixellateDivX);
                Assert.Equal(3.0 + (pct * (300.0 - 3.0)), state.PixellateDivY);
                Assert.True(state.CombineOn);
                Assert.True(state.CrtOn);
                Assert.True(state.ShockwaveOn);
                Assert.Equal(ShockwaveMode.All, state.Mode);
                Assert.True(state.RenderGuiOverEffects);
                // The colour states themselves don't move during the transition.
                Assert.Equal(new[] { 1.0, 0.0, 1.0, 1.0 }, state.Current.Effects);
                Assert.Equal(new[] { 0.5, 0.9, 0.7, 1.0 }, state.Current.MixColour);
                Assert.Equal(0.9, state.Current.Blur);
                Assert.Equal(new[] { 0.0, 1.0, 0.0, 0.0 }, state.Target.Effects);
            }

            if (n == 89)
            {
                // 89·s < 1.5 with float step arithmetic: still running.
                Assert.True(t < 1.5);
                Assert.True(state.Transitioning);
            }
        }

        // 90·s >= 1.5: the transition completed on update 90 (effects.js:498-507).
        Assert.True(t >= 1.5);
        var end = fx.State;
        Assert.False(end.Transitioning);
        Assert.Null(end.TransitionPct);
        Assert.Equal(0.0, end.Blend);
        Assert.Equal(new[] { 0.0, 1.0, 0.0, 0.0 }, end.Current.Effects);
        Assert.Equal(One4, end.Current.MixColour);
        Assert.Equal(0.5, end.Current.Blur);
        Assert.Equal(400.0, end.Current.PixDivX);
        Assert.Equal(300.0, end.Current.PixDivY);
        Assert.False(end.Current.OldMovie);
        Assert.Equal(end.Current.Effects, end.Target.Effects);
        Assert.Equal(end.Current.MixColour, end.Target.MixColour);
        Assert.Equal(end.Current.PixDivX, end.Target.PixDivX);
        Assert.Equal(end.Current.PixDivY, end.Target.PixDivY);
        Assert.Equal(end.Current.Blur, end.Target.Blur);
        Assert.Equal(end.Current.OldMovie, end.Target.OldMovie);
    }

    [Fact]
    public void Shockwave_SlotFormulaAndRefusal()
    {
        var fx = new Effects();
        fx.SetShockWaveActive(true);
        fx.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);

        // The JS slot count is a Float32Array: the double sum is stored back as a float every step.
        var count = 0f;
        for (var i = 0; i < 15; i++)
        {
            fx.Update();
            count = (float)(count + Step);
        }

        var wave = Assert.Single(fx.State.Waves);
        var f = count / (double)0.5f;
        Assert.Equal(0, wave.Slot);
        Assert.True(wave.IsScreenSpace);
        Assert.Equal(400f, wave.X);
        Assert.Equal(300f, wave.Y);
        // effects.js:456-459: size = min + f·(max − min), intensity = (1 − f)·intensity0, min 100 (:432).
        Assert.Equal((float)(100f + (f * (400f - (double)100f))), wave.Size);
        Assert.Equal((float)((1.0 - f) * 1f), wave.Intensity);
        Assert.True(Math.Abs(wave.Size - 250.0) < 1e-4, $"size {wave.Size}");
        Assert.True(Math.Abs(wave.Intensity - 0.5) < 1e-4, $"intensity {wave.Intensity}");

        // The wave lives while its float count <= duration and is freed on the update its count exceeds it.
        var expired = false;
        for (var i = 0; i < 60 && !expired; i++)
        {
            fx.Update();
            count = (float)(count + Step);
            if (count > 0.5f)
            {
                Assert.Empty(fx.State.Waves);
                Assert.Equal(0, fx.NumActiveShockWaves);
                expired = true;
            }
            else
            {
                Assert.Single(fx.State.Waves);
            }
        }

        Assert.True(expired);

        // 100 live waves fill every slot; the 101st is refused as in the JS (effects.js:404-407), without throwing.
        var full = new Effects();
        full.SetShockWaveActive(true);
        for (var i = 0; i < Effects.SwavMaxNumber; i++)
        {
            full.TriggerRainDropShockWave(i, -i, 20.0, 60.0, 1.0);
        }

        full.Update();
        Assert.Equal(100, full.State.Waves.Count);
        Assert.Equal(Enumerable.Range(0, 100), full.State.Waves.Select(w => w.Slot));
        Assert.All(full.State.Waves, w => Assert.False(w.IsScreenSpace));

        full.TriggerRainDropShockWave(999, 999, 20.0, 60.0, 1.0);
        full.Update();
        Assert.Equal(100, full.State.Waves.Count);
        Assert.Equal(100, full.NumActiveShockWaves);
        Assert.DoesNotContain(full.State.Waves, w => w.X == 999f);

        // Shockwaves off (the graphics.js:76 default): a trigger adds nothing.
        var off = new Effects();
        Assert.False(off.State.ShockwaveOn);
        off.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);
        off.Update();
        Assert.Empty(off.State.Waves);
        Assert.False(off.State.ShockwaveOn);

        // SetShockWaveActive(true) resets the slots (effects.js:371-375).
        var reset = new Effects();
        reset.SetShockWaveActive(true);
        reset.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);
        reset.Update();
        Assert.Single(reset.State.Waves);
        reset.SetShockWaveActive(true);
        reset.Update();
        Assert.Empty(reset.State.Waves);

        // SetShockWaveActive(false) turns them off; triggers are then ignored.
        reset.SetShockWaveActive(false);
        reset.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);
        reset.Update();
        Assert.Empty(reset.State.Waves);
        Assert.False(reset.State.ShockwaveOn);
    }

    [Fact]
    public void Combine_FirstStepBlurZero()
    {
        // A fresh Effects combines (init blur 0.6), but its first step had no combining step before it.
        var fx = new Effects();
        fx.Update();
        Assert.True(fx.State.CombineOn);
        Assert.Equal(0.6, fx.State.BlurAmount);
        Assert.Equal(0.0, fx.State.CombineBlur);
        fx.Update();
        Assert.Equal(0.6, fx.State.CombineBlur);

        // Blur 0 turns combine off.
        fx.SetCurrentEffectsState(Zero4, One4, 100, 75, 0.0, false);
        fx.Update();
        Assert.False(fx.State.CombineOn);
        Assert.Equal(0.0, fx.State.CombineBlur);

        // Turning it on again: 0 on the first step (graphics.js:1647-1649), the live blur on the next.
        fx.SetBlur(0.7);
        fx.Update();
        Assert.True(fx.State.CombineOn);
        Assert.Equal(0.7, fx.State.BlurAmount);
        Assert.Equal(0.0, fx.State.CombineBlur);
        fx.Update();
        Assert.Equal(0.7, fx.State.CombineBlur);

        // Blur 1.0 is reported as 0.99999 (graphics.js:1645-1646).
        fx.SetBlur(1.0);
        fx.Update();
        Assert.Equal(0.99999, fx.State.CombineBlur);
        fx.Update();
        Assert.Equal(1.0, fx.State.BlurAmount);
        Assert.Equal(0.99999, fx.State.CombineBlur);

        // SetBlur clamps to [0, 1] (effects.js:189-190).
        fx.SetBlur(1.5);
        Assert.Equal(1.0, fx.BlurAmount);
        fx.SetBlur(-0.5);
        Assert.Equal(0.0, fx.BlurAmount);
        Assert.False(fx.CmbActive);
    }

    [Fact]
    public void SetBlur_KeepsStateAndCancelsTransition_Q4()
    {
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        for (var i = 0; i < 10; i++)
        {
            fx.Update();
        }

        Assert.True(fx.State.Transitioning);

        fx.SetBlur(0.3);
        fx.Update();
        var state = fx.State;
        Assert.False(state.Transitioning);
        Assert.Null(state.TransitionPct);
        Assert.Equal(0.0, state.Blend);
        Assert.Equal(new[] { 1.0, 0.0, 1.0, 1.0 }, state.Current.Effects);
        Assert.Equal(new[] { 0.5, 0.9, 0.7, 1.0 }, state.Current.MixColour);
        Assert.Equal(4.0, state.Current.PixDivX);
        Assert.Equal(3.0, state.Current.PixDivY);
        Assert.Equal(0.3, state.Current.Blur);
        Assert.Equal(4.0, state.PixellateDivX);
        Assert.Equal(3.0, state.PixellateDivY);
        Assert.Equal(0.3, state.BlurAmount);

        // Q4 (effects.js:196): setBlur keeps the init state's oldmovie flag instead of the undefined ".movie".
        fx.SetCurrentEffectsState(Zero4, One4, 100, 75, 0.5, true);
        fx.SetBlur(0.2);
        fx.Update();
        Assert.True(fx.State.Current.OldMovie);
        Assert.Equal(0.2, fx.State.Current.Blur);
    }

    [Fact]
    public void Queue_StartsAfterCompletion()
    {
        double[] b = [0.0, 1.0, 0.0, 0.0];
        double[] c = [1.0, 0.0, 0.0, 0.0];
        var fx = new Effects();
        fx.SetCurrentEffectsState(Zero4, One4, 100, 75, 0.2, false);
        fx.SetAndTriggerEffectsTarget(true, 0.5, b, One4, 200, 150, 0.4, false);

        var t = 0.0;
        for (var i = 0; i < 3; i++)
        {
            fx.Update();
            t += Step;
        }

        // Not an interrupt during a transition: queued, the running target is unchanged.
        fx.SetAndTriggerEffectsTarget(false, 2.0, c, One4, 400, 300, 0.8, false);
        Assert.Equal(b, fx.State.Target.Effects);

        var steps = 3;
        while (t < 0.5)
        {
            fx.Update();
            t += Step;
            steps++;
        }

        // The first transition completed this step and the queued one started from it (effects.js:508-518).
        var state = fx.State;
        Assert.Equal(b, state.Current.Effects);
        Assert.Equal(0.4, state.Current.Blur);
        Assert.Equal(200.0, state.Current.PixDivX);
        Assert.True(state.Transitioning);
        Assert.Equal(0.0, state.TransitionPct!.Value);
        Assert.Equal(c, state.Target.Effects);
        Assert.Equal(0.8, state.Target.Blur);

        // Kept literally (effects.js:319): the queued transition reuses the running duration, 0.5 s, not 2.0 s.
        var t2 = 0.0;
        while (true)
        {
            fx.Update();
            t2 += Step;
            steps++;
            if (t2 >= 0.5)
            {
                break;
            }

            Assert.True(fx.State.Transitioning);
            Assert.Equal(t2 / 0.5, fx.State.TransitionPct!.Value);
        }

        Assert.False(fx.State.Transitioning);
        Assert.Equal(c, fx.State.Current.Effects);
        Assert.Equal(0.8, fx.State.Current.Blur);
        Assert.True(steps < 2 * 60, $"queued transition took {steps} steps");

        // With no transition running, a non-interrupt call starts at once.
        fx.SetAndTriggerEffectsTarget(false, 1.0, b, One4, 10, 10, 0.1, false);
        fx.Update();
        Assert.True(fx.State.Transitioning);
        Assert.Equal(b, fx.State.Target.Effects);
    }

    [Fact]
    public void Presets_SplashAndGameStart()
    {
        var fx = new Effects();
        // graphics.js:71-77 defaults: no CRT, no shockwave, mode ALL; GUI over effects (effects.js:48).
        Assert.False(fx.State.CrtOn);
        Assert.False(fx.State.ShockwaveOn);
        Assert.Equal(ShockwaveMode.All, fx.State.Mode);
        Assert.True(fx.State.RenderGuiOverEffects);
        Assert.Equal(100.0, fx.State.PixellateDivX);
        Assert.Equal(75.0, fx.State.PixellateDivY);
        Assert.Equal(0.6, fx.State.Current.Blur);

        fx.SetCrtActive(true);
        fx.SetRenderGuiOverEffects(false);
        EffectsController.Trigger(fx, EffectsPreset.SplashScreenStart);
        fx.Update();
        var splash = fx.State;
        Assert.Equal(Zero4, splash.Current.Effects);
        Assert.Equal(One4, splash.Current.MixColour);
        Assert.Equal(0.0, splash.Current.PixDivX);
        Assert.Equal(0.0, splash.Current.PixDivY);
        Assert.Equal(0.7, splash.Current.Blur);
        Assert.Equal(0.7, splash.BlurAmount);
        Assert.True(splash.CombineOn);
        Assert.False(splash.CrtOn);
        Assert.True(splash.ShockwaveOn);
        Assert.Equal(ShockwaveMode.All, splash.Mode);
        Assert.True(splash.RenderGuiOverEffects);
        Assert.False(splash.Transitioning);

        EffectsController.Trigger(fx, EffectsPreset.GameStart);
        fx.Update();
        Assert.Equal(ShockwaveMode.GameOnly, fx.State.Mode);

        // The CRT constants (effects.js:114-130) and combine constants (:110-112).
        var crt = fx.State.Crt;
        Assert.Equal((-400.0, 300.0, 1000.0), crt.PointLightPosition);
        Assert.Equal((0.8, 0.8, 0.8), crt.PointLightColour);
        Assert.Equal((0.2, 0.2, 0.2), crt.AmbientColour);
        Assert.Equal(200.0, crt.SpecularShininess);
        Assert.True(crt.IsLighting);
        Assert.True(crt.IsBrightnessMultiplier);
        Assert.Equal(1.7, crt.BrightnessScalar);
        Assert.True(crt.IsShadowMask);
        Assert.Equal(0.07, crt.ShadowMaskIntensity);
        Assert.Equal(0.3, crt.ShadowMaskSizeScalar);
        Assert.Equal(0.18, crt.Curvature);
        Assert.Equal(0.28, crt.EdgeCurvature);
        Assert.Equal(100.0, crt.Depth);
        Assert.Equal(100, crt.MeshNumDivs);
        Assert.False(crt.BlurIsTwoStage);
        Assert.Equal(0.65, crt.BlurTwoStageShare);
        Assert.True(crt.BlurIsTint);
    }

    [Fact]
    public void State_IsACopy()
    {
        double[] effects = [1.0, 0.0, 0.0, 0.0];
        var fx = new Effects();
        fx.SetCurrentEffectsState(effects, One4, 100, 75, 0.5, false);
        fx.Update();
        var state = fx.State;

        effects[0] = 0.25;
        state.Current.Effects[1] = 0.75;
        state.BaseColour[0] = 9.0;
        fx.Update();

        Assert.Equal(new[] { 1.0, 0.0, 0.0, 0.0 }, fx.State.Current.Effects);
        Assert.Equal(One4, fx.State.BaseColour);
    }
}
