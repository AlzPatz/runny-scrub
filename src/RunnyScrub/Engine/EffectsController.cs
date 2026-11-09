namespace RunnyScrub.Engine;

/// <summary>The effect presets of <c>effectscontroller.js:16-45</c>.</summary>
public enum EffectsPreset
{
    /// <summary>"SplashScreen_Start" (<c>effectscontroller.js:18-25</c>).</summary>
    SplashScreenStart,

    /// <summary>"MainScreen_Start" (<c>effectscontroller.js:26-37</c>).</summary>
    MainScreenStart,

    /// <summary>"Game_Start" (<c>effectscontroller.js:38-41</c>).</summary>
    GameStart,
}

/// <summary>
/// <c>effectsController.trigger</c> (<c>effectscontroller.js:16-45</c>): the effect changes for each game stage, in one
/// place. The <c>environment.dropletsGenerateWarp</c> lines (<c>:35, :40</c>) belong to the environment port, which
/// sets that flag itself.
/// </summary>
public static class EffectsController
{
    public static void Trigger(Effects sfx, EffectsPreset preset)
    {
        switch (preset)
        {
            case EffectsPreset.SplashScreenStart:
                // effectscontroller.js:19-24
                sfx.SetCurrentEffectsState([0.0, 0.0, 0.0, 0.0], [1.0, 1.0, 1.0, 1.0], 0.0, 0.0, 0.0, false);
                sfx.SetShockWaveActive(true);
                sfx.SetShockWaveTargetGameOnly(false);
                sfx.SetCrtActive(false);
                sfx.SetRenderGuiOverEffects(true);
                sfx.SetBlur(0.7);
                break;
            case EffectsPreset.MainScreenStart:
                // effectscontroller.js:28-33
                sfx.SetCurrentEffectsState([1.0, 0.0, 1.0, 1.0], [0.5, 0.9, 0.7, 1.0], 4, 3, 0.9, false);
                sfx.SetAndTriggerEffectsTarget(
                    true, 1.5, [0.0, 1.0, 0.0, 0.0], [1.0, 1.0, 1.0, 1.0], 400, 300, 0.5, false);
                sfx.SetShockWaveActive(true);
                sfx.SetShockWaveTargetGameOnly(false);
                sfx.SetCrtActive(true);
                sfx.SetRenderGuiOverEffects(true);
                // effectscontroller.js:35 environment.dropletsGenerateWarp = false: environment port.
                break;
            case EffectsPreset.GameStart:
                // effectscontroller.js:39
                sfx.SetShockWaveTargetGameOnly(true);
                // effectscontroller.js:40 environment.dropletsGenerateWarp = true: environment port.
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(preset), preset, null);
        }
    }
}
