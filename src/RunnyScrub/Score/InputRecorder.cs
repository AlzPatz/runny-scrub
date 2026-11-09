using RunnyScrub.Engine;

namespace RunnyScrub.Score;

/// <summary>
/// The <c>rle-left-held</c> source: one left-held bit per fixed step from the first <c>game</c> step to the step that
/// sees the death. <see cref="Record"/> sits on <see cref="GameLoop.OnInput"/>, right after the step's input is
/// consumed and before the scene's Update (survey §7); the game logic calls <see cref="Start"/> on the
/// game_intro → game step and <see cref="Stop"/> on the step that flips to game_end.
/// </summary>
/// <remarks>
/// The transition step (reference frame 1418) already moves the runner with that step's input (the character updates
/// after the game logic in the same step, <c>mainscreen.js:172-173</c>), so <see cref="Start"/> also logs the bit of
/// the step in progress: the one <see cref="Record"/> saw last. Bit i is then the input of the i-th game step.
/// </remarks>
public sealed class InputRecorder
{
    private readonly List<bool> _bits = [];
    private bool _lastLeftHeld;

    /// <summary>True between <see cref="Start"/> and <see cref="Stop"/>.</summary>
    public bool Recording { get; private set; }

    /// <summary>The recorded left-held bits, one per game step.</summary>
    public IReadOnlyList<bool> Bits => _bits;

    /// <summary>The loop's input seam: stores the step's left-held bit, and appends it while recording.</summary>
    public void Record(StepInputState state)
    {
        _lastLeftHeld = state.LeftHeld;
        if (Recording)
        {
            _bits.Add(state.LeftHeld);
        }
    }

    /// <summary>Clears the log, starts recording, and logs the bit of the step in progress (see the remarks).</summary>
    public void Start()
    {
        _bits.Clear();
        Recording = true;
        _bits.Add(_lastLeftHeld);
    }

    /// <summary>Stops recording; the bits stay until the next <see cref="Start"/>.</summary>
    public void Stop()
    {
        Recording = false;
    }

    /// <summary>The bits in the <c>rle-left-held</c> encoding (<see cref="InputLogCodec"/>).</summary>
    public string Encode() => InputLogCodec.Encode(_bits);
}
