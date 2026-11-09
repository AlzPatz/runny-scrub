using RunnyScrub.Audio;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes.Menu;
using static RunnyScrub.Tests.MenuRequests;

namespace RunnyScrub.Tests;

/// <summary>
/// The four toggles (<c>menu_toggle.js</c>, values from <c>director.js:99-110</c>). Only the speaker reacts to a press
/// (a port addition: the JS never reads it); it sets <see cref="SoundManager.Muted"/>.
/// </summary>
public class MenuToggleTests
{
    [Fact]
    public void Speaker_HitTogglesMute()
    {
        var backend = new FakeSoundBackend();
        var sound = new SoundManager(backend);
        var speaker = MenuToggle.Speaker(sound);
        Assert.True(speaker.On);
        Assert.False(sound.Muted);

        Assert.True(speaker.CheckCollision(650, 152));
        Assert.False(speaker.On);
        Assert.True(sound.Muted);
        Assert.Equal(0f, backend.MasterVolume);

        Assert.True(speaker.CheckCollision(650, 152));
        Assert.True(speaker.On);
        Assert.False(sound.Muted);
        Assert.Equal(1f, backend.MasterVolume);
    }

    [Fact]
    public void Speaker_MissOutsideThePicture_ChangesNothing()
    {
        var backend = new FakeSoundBackend();
        var sound = new SoundManager(backend);
        var speaker = MenuToggle.Speaker(sound);

        // The picture is 618..682 × 120..184.
        Assert.False(speaker.CheckCollision(617, 152));
        Assert.False(speaker.CheckCollision(650, 185));
        Assert.True(speaker.On);
        Assert.False(sound.Muted);
        Assert.DoesNotContain("SetMasterVolume", backend.Calls);

        // Inclusive edge.
        Assert.True(speaker.CheckCollision(618, 120));
    }

    [Fact]
    public void DisplayOnlyToggles_NeverReact()
    {
        foreach (var (toggle, x, y) in new[]
                 {
                     (MenuToggle.Barebones(), 190.0, 505.0),
                     (MenuToggle.HalfSparkly(), 395.0, 505.0),
                     (MenuToggle.BellsNWhistles(), 610.0, 505.0),
                 })
        {
            var on = toggle.On;
            Assert.False(toggle.CheckCollision(x, y));
            Assert.Equal(on, toggle.On);
        }

        Assert.False(MenuToggle.Barebones().On);
        Assert.False(MenuToggle.HalfSparkly().On);
        Assert.True(MenuToggle.BellsNWhistles().On);
    }

    [Fact]
    public void DrawIntro_UsesTheStateUvsAndScalesTheColour()
    {
        var speaker = MenuToggle.Speaker(new SoundManager(new FakeSoundBackend()));

        var draw = new StepDrawList();
        speaker.DrawIntro(draw, 1.0);
        Assert.Equal(
            Gui("toggle", 650, 152, 64, 64, 0.65, Grey(0.8), 0.0, 0.0, 0.125, 0.125),
            Assert.IsType<SpriteRequest>(Assert.Single(draw.Requests)));

        speaker.CheckCollision(650, 152);
        draw.Clear();
        speaker.DrawIntro(draw, 1.0);
        Assert.Equal(
            Gui("toggle", 650, 152, 64, 64, 0.65, Grey(0.8), 0.25, 0.0, 0.375, 0.125),
            Assert.IsType<SpriteRequest>(Assert.Single(draw.Requests)));

        draw.Clear();
        speaker.DrawIntro(draw, 0.5);
        var half = Assert.IsType<SpriteRequest>(Assert.Single(draw.Requests));
        Assert.Equal(Gui("toggle", 650, 152, 64, 64, 0.65, Grey(0.8 * 0.5), 0.25, 0.0, 0.375, 0.125), half);
        Assert.Equal((0.4f, 0.4f, 0.4f, 0.4f), (half.R, half.G, half.B, half.A));
    }

    [Fact]
    public void DrawIntro_DisplayToggle_UsesItsOwnRect()
    {
        var draw = new StepDrawList();
        MenuToggle.BellsNWhistles().DrawIntro(draw, 1.0);
        Assert.Equal(
            Gui("toggle", 610, 505, 192, 72, 0.65, Grey(0.8), 0.5, 0.75, 0.875, 0.890625),
            Assert.IsType<SpriteRequest>(Assert.Single(draw.Requests)));
    }
}
