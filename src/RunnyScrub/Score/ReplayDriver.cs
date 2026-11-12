using System.Numerics;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Score;

/// <summary>What a replayed run came to: the fields <see cref="GameLogic"/> puts in its own submission.</summary>
public sealed record ReplayResult(int Steps, double Distance, double Seconds, int Platforms, int Score);

/// <summary>
/// T16, the stage-2 anti-cheat seam of <c>docs/online-highscores.md</c>: re-runs a finished run from its
/// <see cref="ScoreSubmission"/> (runSeed, platformSnapshot, the <c>rle-left-held</c> input log; A3) headless, from
/// game_init to death, with the game's own step code at the fixed 1/60 step, and returns steps, d, t, p and score.
/// </summary>
/// <remarks>
/// No window, audio, score board or menu state: the main screen's pieces are built as <see cref="MainScene"/>'s
/// constructor builds them (<c>mainscreen.js:63-68</c>), the director enters its <c>game</c> state directly, the
/// snapshot is restored and <see cref="GameLogic.StartReplay"/> enters game_init with the run seed. Only the run's
/// platform stream (<see cref="Mulberry32"/>(runSeed), made by game_init) is gameplay randomness; every cosmetic draw
/// (rain, lightning, scenery, title text, message box) goes to one throwaway stream, and the global stream is never
/// touched. Same limit as the doc states: the gameplay maths is libm-dependent, so the replay is only trusted on the
/// same build, OS and runtime as the client that made the run.
/// </remarks>
public static class ReplayDriver
{
    /// <summary>
    /// Replays <paramref name="submission"/>. Null when the run was played at the variable step
    /// (<see cref="ScoreSubmission.TimeStep"/> not null: no per-frame dt is logged, so it is not replayed; it is checked
    /// with <see cref="SubmissionCheck"/> instead), the input log is empty, ends before the runner dies, or the game
    /// logic reaches a state a run cannot (the replay never enters the menus).
    /// </summary>
    /// <param name="submission">The run: <see cref="ScoreSubmission.RunSeed"/>, <see cref="ScoreSubmission.PlatformSnapshot"/> and <see cref="ScoreSubmission.InputLog"/>.</param>
    /// <param name="measure">
    /// Measures text: the director's text box and message box (<c>menu_textbox.js</c>, <c>webservices.js</c>) measure
    /// with the real fonts when they are built, as in <see cref="MainScene"/>.
    /// </param>
    /// <exception cref="FormatException">The input log or the snapshot does not decode.</exception>
    /// <exception cref="ArgumentException">The submission has no platform snapshot.</exception>
    public static ReplayResult? Replay(ScoreSubmission submission, SpriteBatch measure)
    {
        if (submission.TimeStep is not null)
        {
            return null;
        }

        var bits = InputLogCodec.Decode(submission.InputLog.Data);
        if (bits.Length == 0)
        {
            return null;
        }

        var snapshot = PlatformSnapshot.FromJson(
            submission.PlatformSnapshot ?? throw new ArgumentException("submission has no platformSnapshot", nameof(submission)));

        // mainscreen.js:63-68, headless. The throwaway stream takes every cosmetic draw; it cannot change a replay.
        var cosmetic = new Mulberry32(0);
        var fx = new Effects();
        // mainscreen.js:157
        var camera = new GameCamera { Zoom = 0.7f };
        // The run's gameplay tuning (a ramp knob it lacks is Original's), else Original. The environment's (cosmetic)
        // lightning tuning stays Original.
        var tuning = submission.GameplayTuning?.ToTuning() ?? Tuning.Original;
        // mainscreen.js:156, 166
        var world = new MainWorld
        {
            CharacterSpeedTarget = MainWorld.CharacterSpeedBase, DifficultyCurrentScalar = 0.3, Tuning = tuning,
        };
        var director = new Director(fx, cosmetic, measure);
        var platforms = new PlatformBuilder(world, director) { Rng = cosmetic };
        platforms.Initialise();
        var scenary = new ScenaryBuilder(director);
        var additional = new AdditionalScenary(scenary, director) { Rng = cosmetic };
        // Character.Seconds stays at FixedStepClock.StepSeconds: the game's fixed 1/60 step.
        var character = new Character(world, platforms);
        var environment = new WorldEnvironment(director, platforms, fx) { Rng = cosmetic };
        var recorder = new InputRecorder();
        var logic = new GameLogic(world, director, platforms, character, director.Server, cosmetic, null, "", recorder);
        director.GameLogic = logic;

        // The director's game state (director.js:1541, as Play does; its GameLogic.Initialise is overridden below).
        director.ChangeStateMenu("game");
        snapshot.Restore(platforms, director);
        // The bounds setUpForIntro reads are the previous step's: focus ± (400, 300) / 0.7.
        director.UpdateCameraBounds(camera);
        logic.StartReplay(submission.RunSeed);

        var draw = new StepDrawList();
        while (logic.LastSubmission is null)
        {
            bool held;
            switch (logic.State)
            {
                case "game_init":
                case "game_end":
                    held = false;
                    break;
                case "game_intro":
                    // The hand-off step logs the bit of the step in progress (InputRecorder remarks); the runner
                    // stands until that step, so the earlier intro steps seeing it has no effect.
                    held = bits[0];
                    break;
                case "game":
                    // Before game step k, GameSteps == k − 1, and bit k − 1 is that step's input.
                    if (logic.GameSteps >= bits.Length)
                    {
                        return null;
                    }

                    held = bits[logic.GameSteps];
                    break;
                default:
                    return null;
            }

            // One step in the main screen's update order (mainscreen.js:172-180, MainScene.Update's update half; the
            // draw half is skipped: no window, and its only stream use is cosmetic).
            var input = new StepInputState(false, false, held, false, false, false, Vector2.Zero);
            recorder.Record(input);
            draw.Clear();
            director.Update(platforms, input, draw);
            character.Update(held);
            scenary.Update();
            additional.Update();
            platforms.Update();
            director.UpdateCameraBounds(camera);
            environment.Update();
        }

        // Built by the game_end update with the game's own BuildSubmission (d, t, p and ScoreFormula.Compute).
        var s = logic.LastSubmission;
        return new ReplayResult(s.Steps, s.Distance, s.Seconds, s.Platforms, s.Score);
    }
}
