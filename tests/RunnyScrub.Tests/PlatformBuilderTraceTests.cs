using System.Text.Json;
using RunnyScrub.Engine;
using RunnyScrub.Scenes;

namespace RunnyScrub.Tests;

/// <summary>
/// <see cref="PlatformBuilder"/> replayed against the reference trace (asset a-f1b0c32f32aa0209 v3,
/// <c>trace/trace.jsonl</c>, repo copy <c>reference/p0/trace.jsonl</c>; line f is frame f = port tick f). The trace
/// records per-module draw counts, not values, so the seed-12345 global stream is regenerated here and sliced per
/// frame in the order of one main-screen update (<c>mainscreen.js:172-187</c>): <c>director.update</c> (its menus
/// draw through <c>menu_titletext.js</c>, <c>webservices.js</c>, <c>gamelogic.js</c>), then
/// <c>additionalscenary.js</c> (<c>:177</c>), then <c>platformbuilder.js</c> (<c>:178</c>), then
/// <c>environment.js</c> (<c>:180</c> update and <c>:187</c> draw). The builder gets exactly its slice, the frame's
/// camera focus, and must match every slot the trace lists.
/// </summary>
public class PlatformBuilderTraceTests
{
    private const int FirstFrame = 170;
    private const int FirstMainUpdate = 185;
    private const int LastFrame = 740;

    // The trace rounds floats to 3 decimals (index.md "trace/trace.jsonl"); the platform arrays are Float32 in both.
    // 1e-3 is the ticket's tolerance.
    private const double Tolerance = 1e-3;

    // Modules the director's update draws for, before the additional scenery (mainscreen.js:172).
    private static readonly string[] BeforeAdditionalScenary = ["menu_titletext.js", "webservices.js", "gamelogic.js"];

    private static readonly HashSet<string> KnownModules =
    [
        "menu_titletext.js", "webservices.js", "gamelogic.js", "additionalscenary.js", "platformbuilder.js",
        "environment.js",
    ];

    private static List<string> ReadFrames(int last)
    {
        var path = Path.Combine(RepoRoot.Find(), "reference", "p0", "trace.jsonl");
        return File.ReadLines(path).Take(last).ToList();
    }

    private static int Draws(JsonElement draws, string module) =>
        draws.TryGetProperty(module, out var n) ? n.GetInt32() : 0;

    [Fact]
    public void Frames170To740_SlotsMatchTheTrace()
    {
        var lines = ReadFrames(LastFrame);
        Assert.Equal(LastFrame, lines.Count);

        var global = new Mulberry32(12345);
        long globalCalls = 0;

        // The first main update sets these (mainscreen.js:156, :166).
        var main = new MainWorld { DifficultyCurrentScalar = 0.3, CharacterSpeedTarget = MainWorld.CharacterSpeedBase };
        var director = Directors.Create();
        var builder = new PlatformBuilder(main, director);

        for (var f = FirstFrame; f <= LastFrame; f++)
        {
            using var doc = JsonDocument.Parse(lines[f - 1]);
            var frame = doc.RootElement;
            Assert.Equal(f, frame.GetProperty("f").GetInt32());

            if (f < FirstMainUpdate)
            {
                // The main screen has not run its first update: nothing drawn, nothing initialised.
                Assert.Equal(0, frame.GetProperty("rng").GetProperty("gCalls").GetInt64());
                if (frame.TryGetProperty("plat", out var none))
                {
                    Assert.Equal(0, none.GetArrayLength());
                }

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
                // No "@pb" (platform-builder stream) draws happen before game_init (frame 1118).
                Assert.True(KnownModules.Contains(module.Name), $"f{f}: unexpected draws key {module.Name}");
            }

            var skipBefore = BeforeAdditionalScenary.Sum(m => Draws(draws, m)) + Draws(draws, "additionalscenary.js");
            var pbCount = Draws(draws, "platformbuilder.js");
            var skipAfter = Draws(draws, "environment.js");

            for (var i = 0; i < skipBefore; i++)
            {
                global.NextDouble();
            }

            var scripted = new ScriptedRandomSource();
            for (var i = 0; i < pbCount; i++)
            {
                scripted.Enqueue(global.NextDouble());
            }

            for (var i = 0; i < skipAfter; i++)
            {
                global.NextDouble();
            }

            globalCalls += skipBefore + pbCount + skipAfter;
            var rng = frame.GetProperty("rng");
            Assert.True(rng.GetProperty("g").GetUInt32() == global.State, $"f{f}: global stream state");
            Assert.True(rng.GetProperty("gCalls").GetInt64() == globalCalls, $"f{f}: global draw count");

            // The x (and y) platformBuilder.update reads that frame: director.update has already moved it, and nothing
            // later in the update moves it again.
            var cam = frame.GetProperty("cam");
            director.CameraFocusX = cam[0].GetDouble();
            director.CameraFocusY = cam[1].GetDouble();

            builder.Rng = scripted;
            builder.Update();
            Assert.True(scripted.Remaining == 0, $"f{f}: builder drew {scripted.Drawn} of {pbCount} values");

            // capture.js lists slot i whenever platform_active[i] != 0: after initialise that is all 25 slots,
            // destroyed (-1) ones with their stale values included.
            var listed = new HashSet<int>();
            foreach (var p in frame.GetProperty("plat").EnumerateArray())
            {
                var slot = p[0].GetInt32();
                listed.Add(slot);
                Assert.True(
                    Math.Abs(p[1].GetDouble() - builder.PlatformLeft[slot]) <= Tolerance,
                    $"f{f} slot {slot}: left {builder.PlatformLeft[slot]} vs {p[1].GetDouble()}");
                Assert.True(
                    Math.Abs(p[2].GetDouble() - builder.PlatformRight[slot]) <= Tolerance,
                    $"f{f} slot {slot}: right {builder.PlatformRight[slot]} vs {p[2].GetDouble()}");
                Assert.True(
                    Math.Abs(p[3].GetDouble() - builder.PlatformTop[slot]) <= Tolerance,
                    $"f{f} slot {slot}: top {builder.PlatformTop[slot]} vs {p[3].GetDouble()}");
                Assert.True(
                    p[4].GetInt32() == builder.PlatformVisualtype[slot],
                    $"f{f} slot {slot}: visualtype {builder.PlatformVisualtype[slot]} vs {p[4].GetInt32()}");
                Assert.True(
                    p[5].GetInt32() == builder.PlatformJumptype[slot],
                    $"f{f} slot {slot}: jumptype {builder.PlatformJumptype[slot]} vs {p[5].GetInt32()}");
            }

            var portListed = Enumerable.Range(0, MainWorld.PlatformMaxNumber)
                .Where(i => builder.PlatformActive[i] != 0).ToHashSet();
            Assert.True(listed.SetEquals(portListed), $"f{f}: listed slots differ");

            var furthest = frame.GetProperty("furthest");
            Assert.True(
                Math.Abs(furthest[0].GetDouble() - builder.PlatformFurthestRight) <= Tolerance,
                $"f{f}: furthest right {builder.PlatformFurthestRight} vs {furthest[0].GetDouble()}");
            Assert.True(
                Math.Abs(furthest[1].GetDouble() - builder.PlatformFurthestTop) <= Tolerance,
                $"f{f}: furthest top {builder.PlatformFurthestTop} vs {furthest[1].GetDouble()}");
            Assert.Equal(frame.GetProperty("trend").GetString(), builder.LevelCurrentplatformtrend);
        }
    }

    [Fact]
    public void Frames185And187_PinnedSlots()
    {
        var lines = ReadFrames(187);
        var global = new Mulberry32(12345);
        var main = new MainWorld { DifficultyCurrentScalar = 0.3, CharacterSpeedTarget = MainWorld.CharacterSpeedBase };
        var director = Directors.Create();
        var builder = new PlatformBuilder(main, director);
        builder.Initialise();

        // f185-187: draws additionalscenary 4, platformbuilder 3/3/4, environment 185 per frame; cam x 33/66/99.
        var pbDraws = new[] { 3, 3, 4 };
        for (var k = 0; k < 3; k++)
        {
            using var doc = JsonDocument.Parse(lines[184 + k]);
            var draws = doc.RootElement.GetProperty("draws");
            Assert.Equal(4, draws.GetProperty("additionalscenary.js").GetInt32());
            Assert.Equal(pbDraws[k], draws.GetProperty("platformbuilder.js").GetInt32());
            Assert.Equal(185, draws.GetProperty("environment.js").GetInt32());

            for (var i = 0; i < 4; i++)
            {
                global.NextDouble();
            }

            var scripted = new ScriptedRandomSource(Enumerable.Range(0, pbDraws[k]).Select(_ => global.NextDouble()).ToArray());
            for (var i = 0; i < 185; i++)
            {
                global.NextDouble();
            }

            director.CameraFocusX = 33.0 * (k + 1);
            builder.Rng = scripted;
            builder.Update();
            Assert.Equal(0, scripted.Remaining);

            if (k == 0)
            {
                // f185 slot 1 = [643.795, 769.524, 0, 3, 0] after 3 draws (:460, :533, :718; width < 128 so no :771).
                Assert.Equal(643.795, builder.PlatformLeft[1], 0.001);
                Assert.Equal(769.524, builder.PlatformRight[1], 0.001);
                Assert.Equal(0f, builder.PlatformTop[1]);
                Assert.Equal(3, (int)builder.PlatformVisualtype[1]);
                Assert.Equal(0, (int)builder.PlatformJumptype[1]);
            }
        }

        // f187 slot 3 = [1633.908, 1782.696, 0, 1, 0] after 4 draws (width >= 128, so :771 too).
        Assert.Equal(1633.908, builder.PlatformLeft[3], 0.001);
        Assert.Equal(1782.696, builder.PlatformRight[3], 0.001);
        Assert.Equal(0f, builder.PlatformTop[3]);
        Assert.Equal(1, (int)builder.PlatformVisualtype[3]);
        Assert.Equal(0, (int)builder.PlatformJumptype[3]);
        Assert.Equal(1782.696, builder.PlatformFurthestRight, 0.001);
    }
}
