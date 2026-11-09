using System.Reflection;
using Yak2D;
using RunnyScrub.Engine;
using RunnyScrub.Tools;

namespace RunnyScrub.Tests;

/// <summary>
/// The capture wiring at the end of a frame (<see cref="RunnyApp.Present"/>, <see cref="FrameCapture"/>): the read-back
/// stage is 800×600 and capture reads the pipeline's outRT before any window copy, whatever the window size. yak2d is
/// replaced by <see cref="DispatchProxy"/> fakes that record calls; nothing touches a GPU.
/// </summary>
public class CaptureWiringTests
{
    private static readonly string[] WindowSequence = new[] { "ClearColour", "Copy", "SetViewport", "Copy", "RemoveViewport" };

    [Fact]
    public void FrameCapture_RequestsAn800x600ReadBackStage()
    {
        var dir = TempDir();
        try
        {
            var (services, stages) = FakeServices.Create();
            var capture = new FrameCapture(new CaptureSettings
            {
                Enabled = true,
                Directory = dir,
                Ticks = new[] { 1 },
                ExitAfterLast = false,
            });

            capture.CreateResources(services);

            Assert.Single(stages.CopyStageSizes);
            Assert.Equal(((uint)CoordinateHelper.Width, (uint)CoordinateHelper.Height), stages.CopyStageSizes[0]);
            Assert.Equal((800u, 600u), stages.CopyStageSizes[0]);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Present_CaptureReadsOutRT_BeforeTheWindowCopies_WhateverTheLayout()
    {
        var small = RunPresent(800, 600, captureOn: true);
        var large = RunPresent(1920, 1080, captureOn: true);

        foreach (var run in new[] { small, large })
        {
            var names = run.Queue.Calls.Select(c => c.Method).ToArray();
            Assert.Equal(new[] { "CopySurfaceData" }.Concat(WindowSequence).ToArray(), names);

            var calls = run.Queue.Calls;
            Assert.Same(run.Stage, calls[0].Args[0]);
            Assert.Same(run.OutRT, calls[0].Args[1]);
            Assert.Same(run.Window, calls[1].Args[0]);
            Assert.Equal(new Colour(0f, 0f, 0f, 1f), calls[1].Args[1]);
            Assert.Same(run.OutRT, calls[2].Args[0]);
            Assert.Same(run.Prescaled, calls[2].Args[1]);
            Assert.Same(run.Letterbox, calls[3].Args[0]);
            Assert.Same(run.Prescaled, calls[4].Args[0]);
            Assert.Same(run.Window, calls[4].Args[1]);

            // outRT is the only read-back source: never the prescaled target or the window.
            var readBacks = calls.Where(c => c.Method == "CopySurfaceData").ToList();
            Assert.Single(readBacks);
            Assert.All(readBacks, c =>
            {
                Assert.Same(run.OutRT, c.Args[1]);
                Assert.NotSame(run.Prescaled, c.Args[1]);
                Assert.NotSame(run.Window, c.Args[1]);
            });
        }

        // The two frames queue the same calls on the same roles; only the viewport object (and the prescale size it
        // stands for) differs.
        Assert.Equal(Roles(small), Roles(large));
        Assert.NotSame(small.Letterbox, large.Letterbox);
    }

    [Fact]
    public void Present_WithCaptureOff_QueuesNoReadBack()
    {
        var run = RunPresent(1920, 1080, captureOn: false);

        Assert.DoesNotContain(run.Queue.Calls, c => c.Method == "CopySurfaceData");
        Assert.Equal(WindowSequence, run.Queue.Calls.Select(c => c.Method).ToArray());
    }

    private sealed record PresentRun(
        RecordingRenderQueue Queue,
        ISurfaceCopyStage? Stage,
        IRenderTarget OutRT,
        IRenderTarget Prescaled,
        IViewport Letterbox,
        IRenderTarget Window);

    /// <summary>
    /// One frame's <see cref="RunnyApp.Present"/> with fresh fakes. The window size only picks the letterbox layout the
    /// fakes stand for (Present takes no size, so the capture path can't depend on it); with capture on, tick 1 has
    /// completed so the read-back is pending.
    /// </summary>
    private static PresentRun RunPresent(int windowW, int windowH, bool captureOn)
    {
        var layout = WindowLayout.Fit(windowW, windowH);
        Assert.Equal((windowW, windowH), (layout.WindowWidth, layout.WindowHeight));

        var dir = TempDir();
        try
        {
            var (services, stages) = FakeServices.Create();
            var capture = captureOn
                ? new FrameCapture(new CaptureSettings
                {
                    Enabled = true,
                    Directory = dir,
                    Ticks = new[] { 1 },
                    ExitAfterLast = false,
                })
                : new FrameCapture(CaptureSettings.Disabled);
            capture.CreateResources(services);
            capture.OnTick(1);
            Assert.Equal(captureOn, capture.AwaitingRender);

            var queue = RecordingRenderQueue.Create();
            var outRT = PlainProxy.Create<IRenderTarget>();
            var prescaled = PlainProxy.Create<IRenderTarget>();
            var letterbox = PlainProxy.Create<IViewport>();
            var window = PlainProxy.Create<IRenderTarget>();

            RunnyApp.Present((IRenderQueue)(object)queue, capture, outRT, prescaled, letterbox, window);

            Assert.False(capture.AwaitingRender);
            return new PresentRun(queue, stages.Stages.FirstOrDefault(), outRT, prescaled, letterbox, window);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    private static string[] Roles(PresentRun run) =>
        run.Queue.Calls
            .Select(c => c.Method + "(" + string.Join(",", c.Args.Select(a => Role(run, a))) + ")")
            .ToArray();

    private static string Role(PresentRun run, object? arg) =>
        ReferenceEquals(arg, run.OutRT) ? "outRT"
        : ReferenceEquals(arg, run.Prescaled) ? "prescaled"
        : ReferenceEquals(arg, run.Window) ? "window"
        : ReferenceEquals(arg, run.Letterbox) ? "letterbox"
        : ReferenceEquals(arg, run.Stage) ? "stage"
        : arg?.ToString() ?? "null";

    private static string TempDir() =>
        Path.Combine(Path.GetTempPath(), "runny-capture-wiring-" + Guid.NewGuid().ToString("N"));

    private static void Cleanup(string dir)
    {
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, true);
        }
    }
}

/// <summary>An interface fake whose every member returns its type's default.</summary>
public class PlainProxy : DispatchProxy
{
    public static T Create<T>()
        where T : class => DispatchProxy.Create<T, PlainProxy>();

    public static object? Default(MethodInfo method) =>
        method.ReturnType == typeof(void) || !method.ReturnType.IsValueType
            ? null
            : Activator.CreateInstance(method.ReturnType);

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Default(targetMethod!);
}

/// <summary>An <see cref="IRenderQueue"/> fake that records every call's method name and arguments, in order.</summary>
public class RecordingRenderQueue : DispatchProxy
{
    public List<(string Method, object?[] Args)> Calls { get; } = new();

    public static RecordingRenderQueue Create() =>
        (RecordingRenderQueue)(object)DispatchProxy.Create<IRenderQueue, RecordingRenderQueue>();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        Calls.Add((targetMethod!.Name, args ?? Array.Empty<object?>()));
        return PlainProxy.Default(targetMethod);
    }
}

/// <summary>An <see cref="IStages"/> fake that records the size of every surface-copy (read-back) stage asked for.</summary>
public class FakeStages : DispatchProxy
{
    public List<(uint Width, uint Height)> CopyStageSizes { get; } = new();

    public List<ISurfaceCopyStage> Stages { get; } = new();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod!.Name == "CreateSurfaceCopyDataStage")
        {
            CopyStageSizes.Add(((uint)args![0]!, (uint)args[1]!));
            var stage = PlainProxy.Create<ISurfaceCopyStage>();
            Stages.Add(stage);
            return stage;
        }

        return PlainProxy.Default(targetMethod);
    }
}

/// <summary>An <see cref="IServices"/> fake whose <see cref="IServices.Stages"/> is a <see cref="FakeStages"/>.</summary>
public class FakeServices : DispatchProxy
{
    public IStages StagesProxy { get; set; } = null!;

    public static (IServices Services, FakeStages Stages) Create()
    {
        var stagesProxy = DispatchProxy.Create<IStages, FakeStages>();
        var services = DispatchProxy.Create<IServices, FakeServices>();
        ((FakeServices)(object)services).StagesProxy = stagesProxy;
        return (services, (FakeStages)(object)stagesProxy);
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        targetMethod!.Name == "get_Stages" ? StagesProxy : PlainProxy.Default(targetMethod);
}
