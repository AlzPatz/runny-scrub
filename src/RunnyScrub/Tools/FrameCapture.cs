using Yak2D;
using RunnyScrub.Engine;

namespace RunnyScrub.Tools;

/// <summary>
/// Saves the offscreen frame as &lt;dir&gt;/tick_&lt;N&gt;.png at the fixed-step ticks listed in <see cref="CaptureSettings"/>.
/// When capture is off nothing is created and nothing is queued. The read-back callback may run on another
/// thread, so the shared state is locked or volatile.
/// </summary>
public sealed class FrameCapture
{
    private readonly CaptureSettings _settings;
    private readonly CaptureSchedule _schedule;
    private readonly Queue<int[]> _inFlight = new();
    private readonly object _gate = new();
    private ISurfaceCopyStage? _stage;
    private int _written;
    private volatile bool _exitRequested;

    public FrameCapture(CaptureSettings settings)
    {
        _settings = settings;
        // Disabled settings carry no ticks, so this is empty when capture is off.
        _schedule = new CaptureSchedule(settings.Ticks);
    }

    /// <summary>True once the png for every listed tick has been written and RUNNY_SHOT_EXIT=1.</summary>
    public bool ExitRequested => _exitRequested;

    /// <summary>
    /// True while a listed tick has completed but its frame has not had its read-back queued. The step loop runs
    /// no steps while this holds, so tick_N.png is the draw list of step N. Always false when capture is off
    /// (no read-back stage), so timing is then unchanged.
    /// </summary>
    public bool AwaitingRender => _stage != null && _schedule.AwaitingRender;

    /// <summary>
    /// True when capture is on (RUNNY_SHOT_DIR set): the step loop then runs at most one fixed step per rendered
    /// frame, so the frame feedback advances once per step with that step's own state, as the reference capture's one
    /// render per 1/60 s step does. False when capture is off, so normal play is unchanged.
    /// </summary>
    public bool Lockstep => _settings.Enabled;

    public void CreateResources(IServices services)
    {
        if (!_settings.Enabled || _schedule.Count == 0 || _settings.Directory is null)
        {
            return;
        }

        System.IO.Directory.CreateDirectory(_settings.Directory);
        _stage = services.Stages.CreateSurfaceCopyDataStage(
            (uint)CoordinateHelper.Width, (uint)CoordinateHelper.Height, OnSurfaceData);
    }

    /// <summary>Called after each completed fixed step with the number of steps done so far.</summary>
    public void OnTick(int tick) => _schedule.OnTick(tick);

    /// <summary>Queues one read-back of the offscreen target if a listed tick happened since the last frame.</summary>
    public void Rendering(IRenderQueue queue, IRenderTarget offscreen)
    {
        if (_stage == null || !_schedule.AwaitingRender)
        {
            return;
        }

        var ticks = _schedule.TakePending();
        lock (_gate)
        {
            _inFlight.Enqueue(ticks);
        }

        queue.CopySurfaceData(_stage, offscreen);
    }

    private void OnSurfaceData(TextureData data)
    {
        int[] ticks;
        lock (_gate)
        {
            if (_inFlight.Count == 0)
            {
                return;
            }

            ticks = _inFlight.Dequeue();
        }

        try
        {
            var width = (int)data.Width;
            var height = (int)data.Height;
            // Rows are written in the order received (assumed top row first).
            // Opaque: the window copy ignores alpha, and the reference frames are the canvas over the black page
            // (pagestyle.css:1, premultipliedAlpha:true at graphics.js:339), so tick_N.png holds what the window shows.
            // With the pipeline's alpha kept, a dark 0.18-alpha frame reads as light grey over a light background.
            var bytes = PngWriter.ToOpaqueBytes(data.Pixels, width, height);
            foreach (var tick in ticks)
            {
                PngWriter.Write(Path.Combine(_settings.Directory!, $"tick_{tick}.png"), width, height, bytes);
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"frame capture failed for ticks {string.Join(",", ticks)}: {e}");
        }

        lock (_gate)
        {
            // Counted even when the write failed, so a bad directory cannot keep the app running forever.
            _written += ticks.Length;
            if (_settings.ExitAfterLast && _written >= _schedule.Count)
            {
                _exitRequested = true;
            }
        }
    }
}
