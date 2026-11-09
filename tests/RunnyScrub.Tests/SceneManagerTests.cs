using RunnyScrub.Audio;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

public class SceneManagerTests
{
    private sealed class RecordingScene(string name, List<string> log) : IScene
    {
        public string Name { get; } = name;

        public void Enter() => log.Add($"Enter:{Name}");

        public void Update(StepContext ctx) => log.Add($"Update:{Name}");

        public void Draw(SceneDrawContext ctx) { }

        public void Exit() => log.Add($"Exit:{Name}");
    }

    [Fact]
    public void Start_EntersFirstScene()
    {
        var log = new List<string>();
        var scenes = new SceneManager([new RecordingScene("A", log), new RecordingScene("B", log), new RecordingScene("C", log)]);

        scenes.Start();

        Assert.Equal("A", scenes.Current.Name);
        Assert.Equal(new[] { "Enter:A" }, log);
    }

    [Fact]
    public void ThreeCycles_WrapToFirst_ExitBeforeEnter()
    {
        var log = new List<string>();
        var scenes = new SceneManager([new RecordingScene("A", log), new RecordingScene("B", log), new RecordingScene("C", log)]);
        scenes.Start();

        Assert.Equal("B", scenes.Cycle().Name);
        Assert.Equal("C", scenes.Cycle().Name);
        Assert.Equal("A", scenes.Cycle().Name);

        Assert.Equal("A", scenes.Current.Name);
        Assert.Equal(
            new[] { "Enter:A", "Exit:A", "Enter:B", "Exit:B", "Enter:C", "Exit:C", "Enter:A" },
            log);
    }

    [Fact]
    public void ChangeTo_IsDeferredUntilApplied()
    {
        var log = new List<string>();
        var a = new RecordingScene("A", log);
        var b = new RecordingScene("B", log);
        var c = new RecordingScene("C", log);
        var scenes = new SceneManager([a, b, c]);
        scenes.Start();
        log.Clear();

        Assert.False(scenes.ApplyPendingChange());

        scenes.ChangeTo(b);
        scenes.ChangeTo(c); // replaces the pending B
        Assert.Same(a, scenes.Current);
        Assert.Empty(log);

        Assert.True(scenes.ApplyPendingChange());
        Assert.Same(c, scenes.Current);
        Assert.Equal(new[] { "Exit:A", "Enter:C" }, log);

        Assert.False(scenes.ApplyPendingChange());
        Assert.Throws<ArgumentException>(() => scenes.ChangeTo(new RecordingScene("X", log)));
    }

    [Fact]
    public void AppScenes_WithoutDebug_GameScreens_ClickToPlayCurrentAtStart()
    {
        // Loaded fonts: the director's text box measures "_" in minstrel_36 when the main screen is built.
        var sprites = Directors.Measure();
        var list = RunnyApp.CreateScenes(
            sprites, new Effects(), new GameCamera(), new Mulberry32(12345), includeDebugScenes: false);

        Assert.Equal(new[] { "ClickToPlay", "Splash", "Main" }, list.Select(s => s.Name));
        Assert.DoesNotContain(list, s => s is SmokeScene);
        var clickToPlay = Assert.IsType<ClickToPlayScene>(list[0]);
        Assert.IsType<SplashScene>(list[1]);
        Assert.IsType<MainScene>(list[2]);

        var scenes = new SceneManager(list);
        scenes.Start();
        Assert.Same(clickToPlay, scenes.Current);
    }

    [Fact]
    public void AppScenes_WithDebug_SmokeIsFirstAndCurrentAtStart()
    {
        var sprites = Directors.Measure();
        var list = RunnyApp.CreateScenes(
            sprites, new Effects(), new GameCamera(), new Mulberry32(12345), includeDebugScenes: true);

        var smoke = Assert.IsType<SmokeScene>(list[0]);
        Assert.Equal("Smoke", smoke.Name);
        Assert.Equal(new[] { "Smoke", "ClickToPlay", "Splash", "Main" }, list.Select(s => s.Name));

        var scenes = new SceneManager(list);
        scenes.Start();
        Assert.Same(smoke, scenes.Current);
    }

    [Fact]
    public void HandleDebugKeys_CyclesOnlyWithDebugOn()
    {
        var log = new List<string>();
        var scenes = new SceneManager([new RecordingScene("A", log), new RecordingScene("B", log), new RecordingScene("C", log)]);
        scenes.Start();
        var sound = new SoundManager(new FakeSoundBackend());

        RunnyApp.HandleDebugKeys(debugEnabled: false, tabReleased: true, scenes, sound);
        Assert.Equal("A", scenes.Current.Name);

        RunnyApp.HandleDebugKeys(debugEnabled: true, tabReleased: false, scenes, sound);
        Assert.Equal("A", scenes.Current.Name);

        RunnyApp.HandleDebugKeys(debugEnabled: true, tabReleased: true, scenes, sound);
        Assert.Equal("B", scenes.Current.Name);
    }
}
