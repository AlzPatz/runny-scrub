using System.Text.Json;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="AdditionalScenary"/>, <see cref="PlatformBuilder"/> and <see cref="WorldEnvironment"/> replayed together
/// against the reference trace (asset a-f1b0c32f32aa0209 v3, <c>trace/trace.jsonl</c>, repo copy
/// <c>reference/p0/trace.jsonl</c>; line f is frame f = port tick f), as <see cref="PlatformBuilderTraceTests"/> does
/// for the builder alone. The seed-12345 global stream is regenerated and sliced per frame by the trace's per-module
/// draw counts in the order of one main-screen update (<c>mainscreen.js:172-187</c>): the director's menus
/// (<c>menu_titletext.js</c>, <c>webservices.js</c>, <c>gamelogic.js</c>, skipped here), <c>additionalscenary.js</c>
/// (<c>:177</c>), <c>platformbuilder.js</c> (<c>:178</c>), then <c>environment.js</c> (<c>:180</c> update and
/// <c>:187</c> draw). Each module gets exactly its slice and must draw all of it (a scripted source throws on an
/// over-draw), and the environment's <c>lightningActive</c> must equal the frame's <c>lightning</c> flag.
/// </summary>
public class WorldTraceTests
{
    private const int FirstFrame = 170;
    private const int FirstMainUpdate = 185;
    private const int LastFrame = 740;

    private static readonly string[] BeforeAdditionalScenary = ["menu_titletext.js", "webservices.js", "gamelogic.js"];

    private static readonly HashSet<string> KnownModules =
    [
        "menu_titletext.js", "webservices.js", "gamelogic.js", "additionalscenary.js", "platformbuilder.js",
        "environment.js",
    ];

    private static int Draws(JsonElement draws, string module) =>
        draws.TryGetProperty(module, out var n) ? n.GetInt32() : 0;

    private static bool Lightning(JsonElement frame) =>
        frame.TryGetProperty("lightning", out var l) && l.GetBoolean();

    private static ScriptedRandomSource Slice(Mulberry32 global, int count)
    {
        var scripted = new ScriptedRandomSource();
        for (var i = 0; i < count; i++)
        {
            scripted.Enqueue(global.NextDouble());
        }

        return scripted;
    }

    [Fact]
    public void Frames170To740_DrawCountsAndLightningMatchTheTrace()
    {
        var path = Path.Combine(RepoRoot.Find(), "reference", "p0", "trace.jsonl");
        var lines = File.ReadLines(path).Take(LastFrame).ToList();
        Assert.Equal(LastFrame, lines.Count);

        var global = new Mulberry32(12345);
        long globalCalls = 0;

        // The first main update sets these (mainscreen.js:156, :166).
        var main = new MainWorld { DifficultyCurrentScalar = 0.3, CharacterSpeedTarget = MainWorld.CharacterSpeedBase };
        var director = Directors.Create();
        var builder = new PlatformBuilder(main, director);
        var scenary = new ScenaryBuilder(director);
        var additional = new AdditionalScenary(scenary, director);
        var fx = new Effects();
        fx.SetShockWaveActive(true);
        var environment = new WorldEnvironment(director, builder, fx);
        var camera = new GameCamera { Zoom = 0.7f };

        var lightningFrames = 0;
        for (var f = FirstFrame; f <= LastFrame; f++)
        {
            using var doc = JsonDocument.Parse(lines[f - 1]);
            var frame = doc.RootElement;
            Assert.Equal(f, frame.GetProperty("f").GetInt32());

            if (f < FirstMainUpdate)
            {
                // The main screen has not run its first update: nothing drawn, no bolt, nothing initialised.
                Assert.Equal(0, frame.GetProperty("rng").GetProperty("gCalls").GetInt64());
                Assert.False(Lightning(frame), $"f{f}: lightning before the main screen");
                Assert.All(builder.PlatformActive, a => Assert.Equal(0, (int)a));
                continue;
            }

            if (f == FirstMainUpdate)
            {
                // mainscreen.js:168, the "first_start" case.
                builder.Initialise();
            }

            var draws = frame.GetProperty("draws");
            foreach (var module in draws.EnumerateObject())
            {
                Assert.True(KnownModules.Contains(module.Name), $"f{f}: unexpected draws key {module.Name}");
            }

            // The director's menus (not ported here) draw first.
            var skipBefore = BeforeAdditionalScenary.Sum(m => Draws(draws, m));
            for (var i = 0; i < skipBefore; i++)
            {
                global.NextDouble();
            }

            var asCount = Draws(draws, "additionalscenary.js");
            var pbCount = Draws(draws, "platformbuilder.js");
            var envCount = Draws(draws, "environment.js");
            var asRng = Slice(global, asCount);
            var pbRng = Slice(global, pbCount);
            var envRng = Slice(global, envCount);
            additional.Rng = asRng;
            builder.Rng = pbRng;
            environment.Rng = envRng;

            // director.update has moved the focus; nothing later in the update moves it again.
            var cam = frame.GetProperty("cam");
            director.CameraFocusX = cam[0].GetDouble();
            director.CameraFocusY = cam[1].GetDouble();

            // mainscreen.js:176-187 in order.
            scenary.Update();
            additional.Update();
            builder.Update();
            director.UpdateCameraBounds(camera);
            environment.Update();
            var list = new StepDrawList();
            additional.Draw(list);
            // Q15: the spotlight draw returns at once (additionalscenary.js:180).
            Assert.Empty(list.Requests);
            environment.Draw(list);
            fx.Update();

            Assert.True(asRng.Remaining == 0, $"f{f}: additional scenery drew {asRng.Drawn} of {asCount} values");
            Assert.True(pbRng.Remaining == 0, $"f{f}: builder drew {pbRng.Drawn} of {pbCount} values");
            Assert.True(envRng.Remaining == 0, $"f{f}: environment drew {envRng.Drawn} of {envCount} values");

            globalCalls += skipBefore + asCount + pbCount + envCount;
            var rng = frame.GetProperty("rng");
            Assert.True(rng.GetProperty("g").GetUInt32() == global.State, $"f{f}: global stream state");
            Assert.True(rng.GetProperty("gCalls").GetInt64() == globalCalls, $"f{f}: global draw count");

            var lightning = Lightning(frame);
            Assert.True(
                environment.LightningActive == lightning,
                $"f{f}: lightning {environment.LightningActive} vs {lightning}");
            if (lightning)
            {
                lightningFrames++;
            }
        }

        // The trace has 221 frames with a live bolt in 185..740, so the bolt path (creation, forks, timing) was
        // exercised.
        Assert.Equal(221, lightningFrames);
    }
}
