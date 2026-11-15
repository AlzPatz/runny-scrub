using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using Yak2D;

namespace RunnyScrub.Tests;

/// <summary>
/// The CustomShader GLSL sources are embedded resources of the app assembly and declare exactly what their stage's
/// <see cref="ShaderUniformDescription"/> list says, in yak2d's CustomShader resource layout (description n is
/// set n; a texture has the texture at binding 0 and its sampler at binding 1; a data block is binding 0).
/// </summary>
public class CustomShaderSourceTests
{
    private static string ReadShader(string name)
    {
        var assembly = typeof(RunnyApp).Assembly;
        var resource = Assert.Single(
            assembly.GetManifestResourceNames(),
            n => n.EndsWith(".Shaders." + name + ".glsl", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [Fact]
    public void Shaders_AreTheFourStages()
    {
        Assert.Equal(new[] { "pp", "combine", "swonly", "crtlit" }, RenderPipeline.Shaders.Select(s => s.Name).ToArray());
    }

    [Fact]
    public void EveryShader_IsEmbedded_AndDeclaresItsUniforms()
    {
        foreach (var (name, uniforms) in RenderPipeline.Shaders)
        {
            var text = ReadShader(name);

            Assert.Contains("#version 450", text);
            Assert.Contains("layout(location = 0) in vec2 FTex", text);
            Assert.Contains("layout(location = 0) out vec4 fragColor", text);
            // yak2d binds CustomShader inputs with a Wrap sampler only: every shader clamps its UVs.
            Assert.Contains("clamp(", text);
            Assert.Contains("vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0)", text);

            for (var set = 0; set < uniforms.Length; set++)
            {
                var d = uniforms[set];
                if (d.UniformType == ShaderUniformType.Texture)
                {
                    Assert.Contains($"Texture_{d.Name}", text);
                    Assert.Contains($"Sampler_{d.Name}", text);
                    Assert.Contains($"layout(set = {set}, binding = 0) uniform texture2D Texture_{d.Name};", text);
                    Assert.Contains($"layout(set = {set}, binding = 1) uniform sampler Sampler_{d.Name};", text);
                    Assert.DoesNotContain($"binding = 0) uniform sampler Sampler_{d.Name};", text);
                    Assert.DoesNotContain($"binding = 1) uniform texture2D Texture_{d.Name};", text);
                    Assert.Equal(0, (int)d.SizeInBytes);
                }
                else
                {
                    Assert.Equal(ShaderUniformType.Data, d.UniformType);
                    Assert.Contains($"uniform {d.Name}", text);
                    Assert.Contains($"layout(set = {set}, binding = 0) uniform {d.Name}", text);
                    // The block's size comes from the struct its name belongs to.
                    int structSize;
                    switch (d.Name)
                    {
                        case "CrtLit":
                            structSize = Marshal.SizeOf<CrtLitUniforms>();
                            break;
                        case "Pp":
                            structSize = Marshal.SizeOf<PpUniforms>();
                            break;
                        case "Combine":
                            structSize = Marshal.SizeOf<CombineUniforms>();
                            break;
                        default:
                            Assert.Fail($"no struct is known for the data block {d.Name}");
                            return;
                    }

                    Assert.Equal(structSize, (int)d.SizeInBytes);
                    Assert.Equal(0, (int)d.SizeInBytes % 16);
                }
            }
        }
    }

    [Fact]
    public void CrtLitBlock_MatchesTheStruct()
    {
        Assert.Equal(128, Marshal.SizeOf<CrtLitUniforms>());
        Assert.Equal(CrtLitUniforms.SizeInBytes, Marshal.SizeOf<CrtLitUniforms>());

        // Every field is a vec4 of the GLSL block, declared in the struct's order (std140: 16 bytes each).
        AssertBlockMatchesStruct<CrtLitUniforms>(ReadShader("crtlit"), "crtlit", 8);

        // The values come from the shared constants (CrtMesh, CrtLighting), so shader and CPU twin agree.
        var p = CrtParameters.Default;
        var u = CrtLitUniforms.From(p);
        var c = CrtMesh.ConstantsFor(p);
        Assert.Equal(new System.Numerics.Vector4(-400f, 300f, 1000f, 0f), u.LightPosition);
        Assert.Equal(848f, u.CameraPosition.Z);
        Assert.Equal((float)(1.0 / 0.3), u.Params.Z);
        Assert.Equal(1.7f, u.Params.X);
        Assert.Equal(0.07f, u.Params.Y);
        Assert.Equal(200f, u.Params.W);
        Assert.Equal(new System.Numerics.Vector4(1f, 1f, 1f, 0f), u.Toggles);
        Assert.Equal((float)c.HalfAngularRange, u.Mesh.X);
        Assert.Equal((float)c.AngularRange, u.Mesh.Y);
        Assert.Equal(0.14f, u.Mesh.Z);
        Assert.Equal(100f, u.Mesh.W);
        Assert.Equal(new System.Numerics.Vector4((float)c.XScalar, (float)c.YScalar, 800f, 600f), u.Scale);
    }

    [Fact]
    public void PpBlock_MatchesTheStruct()
    {
        Assert.Equal(112, Marshal.SizeOf<PpUniforms>());
        Assert.Equal(PpUniforms.SizeInBytes, Marshal.SizeOf<PpUniforms>());
        Assert.Equal(0, Marshal.SizeOf<PpUniforms>() % 16);

        var text = ReadShader("pp");
        AssertBlockMatchesStruct<PpUniforms>(text, "pp", 7);

        Assert.Contains("layout(set = 2, binding = 0) uniform Pp", text);
        Assert.Contains("Texture_Wave", text);
        Assert.Contains("0.59", text);
        Assert.Contains("0.11", text);
        Assert.Contains("mix(", text);
        // The pixellate grid is anchored bottom-left: the snap runs on the flipped v.
        Assert.Contains("float vGl = 1.0 - uv.y;", text);

        // From on the real MainScreenStart state (effectscontroller.js:28-33) after one step.
        var fx = new Effects();
        EffectsController.Trigger(fx, EffectsPreset.MainScreenStart);
        fx.Update();
        var u = PpUniforms.From(fx.State);
        Assert.Equal(new System.Numerics.Vector4(1f, 0f, 1f, 1f), u.EffectsCurrent);
        Assert.Equal(new System.Numerics.Vector4(0f, 1f, 0f, 0f), u.EffectsNext);
        Assert.Equal(new System.Numerics.Vector4(0.5f, 0.9f, 0.7f, 1f), u.MixColourCurrent);
        Assert.Equal(new System.Numerics.Vector4(1f, 1f, 1f, 1f), u.MixColourNext);
        Assert.Equal((float)fx.State.Blend, u.Params.X);
        Assert.Equal((float)fx.State.PixellateDivX, u.Params.Y);
        Assert.Equal((float)fx.State.PixellateDivY, u.Params.Z);
        Assert.Equal(0f, u.Params.W);
        // FadeLook: base colour 1 mid-transition is dipped on rgb by the blend; alpha (Fade(1) = 1) is untouched.
        Assert.True(fx.State.Blend > 0.0 && FadeLook.Dip(fx.State.Blend) < 1.0, $"blend {fx.State.Blend}");
        var dip = (float)FadeLook.Dip(fx.State.Blend);
        Assert.Equal(new System.Numerics.Vector4(dip, dip, dip, 1f), u.BaseColour);

        // At rest (base 1, blend 0) the block is the raw base colour.
        var rest = new Effects();
        rest.Update();
        Assert.Equal(new System.Numerics.Vector4(1f, 1f, 1f, 1f), PpUniforms.From(rest.State).BaseColour);
    }

    [Fact]
    public void PpBlock_GrayscaleAmount_IsTheSeventhField()
    {
        Assert.Equal(112, PpUniforms.SizeInBytes);
        Assert.Equal(PpUniforms.SizeInBytes, Marshal.SizeOf<PpUniforms>());

        var text = ReadShader("pp");
        Assert.Contains("vec4 Grayscale;", text);
        // Grayscale follows Params in the block.
        Assert.True(
            text.IndexOf("vec4 Grayscale;", StringComparison.Ordinal)
                > text.IndexOf("vec4 Params;", StringComparison.Ordinal),
            "vec4 Grayscale must follow vec4 Params");
        Assert.Equal(96, Marshal.OffsetOf<PpUniforms>(nameof(PpUniforms.Grayscale)).ToInt32());
        // The full replacement runs at amount >= 1, the mix below it.
        Assert.Contains("if (Grayscale.x >= 1.0)", text);
        Assert.Contains("mix(col.rgb, vec3(gray), Grayscale.x)", text);

        // Default (1.0): today's look.
        var fx = new Effects();
        fx.Update();
        Assert.Equal(1.0, fx.State.GrayscaleAmount);
        var u = PpUniforms.From(fx.State);
        Assert.Equal((float)fx.State.GrayscaleAmount, u.Grayscale.X);
        Assert.Equal(new System.Numerics.Vector4(1f, 0f, 0f, 0f), u.Grayscale);

        // A partial amount reaches the block.
        var partial = new Effects { GrayscaleAmount = 0.25 };
        partial.Update();
        Assert.Equal(0.25, partial.State.GrayscaleAmount);
        Assert.Equal((float)partial.State.GrayscaleAmount, PpUniforms.From(partial.State).Grayscale.X);
        Assert.Equal(new System.Numerics.Vector4(0.25f, 0f, 0f, 0f), PpUniforms.From(partial.State).Grayscale);
    }

    [Fact]
    public void CombineBlock_MatchesTheStruct()
    {
        Assert.Equal(16, Marshal.SizeOf<CombineUniforms>());
        Assert.Equal(CombineUniforms.SizeInBytes, Marshal.SizeOf<CombineUniforms>());
        Assert.Equal(0, Marshal.SizeOf<CombineUniforms>() % 16);

        var text = ReadShader("combine");
        AssertBlockMatchesStruct<CombineUniforms>(text, "combine", 1);

        Assert.Contains("layout(set = 2, binding = 0) uniform Combine", text);
        Assert.Contains("Texture_Previous", text);
        Assert.Contains("vec4(1.05, 0.95, 0.85, 1.0)", text);
        Assert.Contains("1.0 / 8.0", text);
        Assert.Contains("neg * current", text);
        // The FadeLook feedback gain scales the tap weight, right after combine.frag:28.
        Assert.Contains("multi *= Params.z;", text);
        Assert.True(
            text.IndexOf("multi *= Params.z;", StringComparison.Ordinal)
                > text.IndexOf("float multi = multi_one * blur;", StringComparison.Ordinal),
            "multi *= Params.z must follow float multi = multi_one * blur;");
        // The eight taps of combine.frag:37-44, in the JS order.
        var last = -1;
        foreach (var tap in new[]
                 {
                     "old(FTex + divx);", "old(FTex - divx);", "old(FTex + divy);", "old(FTex - divy);",
                     "old(FTex + divx + divy);", "old(FTex + divx - divy);", "old(FTex - divx + divy);",
                     "old(FTex - divx - divy);",
                 })
        {
            var at = text.IndexOf(tap, StringComparison.Ordinal);
            Assert.True(at > last, $"tap {tap} missing or out of order in combine.glsl");
            last = at;
        }

        // The T4 stand-in is gone.
        Assert.DoesNotContain("stand-in", text);
        Assert.DoesNotContain("0.0 * previous", text);

        // From on a real state: the first combining step has blur 0 (graphics.js:1647-1649), the next the live 0.6.
        var fx = new Effects();
        fx.Update();
        // At rest the FadeLook feedback gain .z is 1.
        Assert.Equal(new System.Numerics.Vector4(0f, 1f, 1f, 0f), CombineUniforms.From(fx.State).Params);
        Assert.False(fx.State.Flickering);
        fx.Update();
        var u = CombineUniforms.From(fx.State);
        Assert.Equal(0.6f, u.Params.X);
        Assert.Equal((float)fx.State.CombineBlur, u.Params.X);
        Assert.Equal(1f, u.Params.Y);
        Assert.Equal(1f, u.Params.Z);

        // A faded base alpha 0.5 (no flicker, no NEG): k³ on the raw alpha.
        var faded = new Effects();
        faded.SetBasePostProcessColour(0.5, 0.5, 0.5, 0.5);
        faded.Update();
        Assert.False(faded.State.Flickering);
        Assert.Equal(0.125f, CombineUniforms.From(faded.State).Params.Z);

        // MainScreenStart: NEG in the current state, base 1 → the negative gain alone.
        var neg = new Effects();
        EffectsController.Trigger(neg, EffectsPreset.MainScreenStart);
        neg.Update();
        Assert.Equal(0.95f, CombineUniforms.From(neg.State).Params.Z);
    }

    [Fact]
    public void SwOnly_IsTheRealDisplacement()
    {
        var sw = ReadShader("swonly");
        // shockwaveonly.frag:13-17: .bg of the gradient, ±0.01. The y line is the JS's += under
        // YAK2D_TEXTURE_ROWS_BOTTOM_UP (bottom-up rows, OpenGL) and -= otherwise (top-down FTex, Vulkan).
        Assert.Contains(").bg", sw);
        Assert.Contains("* 0.01", sw);
        Assert.Contains("uv.x +=", sw);
        Assert.Contains("#if YAK2D_TEXTURE_ROWS_BOTTOM_UP", sw);
        Assert.Contains("uv.y +=", sw);
        Assert.Contains("uv.y -=", sw);
        Assert.Contains("uv.y +=", Preprocess(sw, 1));
        Assert.DoesNotContain("uv.y -=", Preprocess(sw, 1));
        Assert.Contains("uv.y -=", Preprocess(sw, 0));
        Assert.DoesNotContain("uv.y +=", Preprocess(sw, 0));
        // The 400x300 gradient is clamped with its own half texel, the displaced uv with the 800x600 one.
        Assert.Contains("vec2(0.5 / 400.0, 0.5 / 300.0)", sw);
        Assert.Contains("uv = clamp(uv, vec2(0.5 / 800.0, 0.5 / 600.0)", sw);
        Assert.Contains("texture(sampler2D(Texture_Source, Sampler_Source), uv)", sw);
        // The T4 stand-in is gone.
        Assert.DoesNotContain("stand-in", sw);
        Assert.DoesNotContain("0.0 * gradient", sw);

        var pp = ReadShader("pp");
        Assert.Contains("uv.y +=", pp);
        Assert.Contains("uv.y -=", pp);
        Assert.Contains("vec2(0.5 / 400.0, 0.5 / 300.0)", pp);
    }

    [Fact]
    public void PpBlock_WaveFlag_FollowsGameOnlyLiveWaves()
    {
        // Game (GAMEONLY) with a rain-drop wave (environment.js:627): uShockWave on.
        var game = new Effects();
        EffectsController.Trigger(game, EffectsPreset.MainScreenStart);
        EffectsController.Trigger(game, EffectsPreset.GameStart);
        game.TriggerRainDropShockWave(100, -50, 20.0, 60.0, 0.4);
        game.Update();
        Assert.Equal(ShockwaveMode.GameOnly, game.State.Mode);
        Assert.True(PassPlanner.GameOnlyWave(game.State));
        Assert.Equal(1f, PpUniforms.From(game.State).Params.W);

        // Game without a wave: off.
        var idle = new Effects();
        EffectsController.Trigger(idle, EffectsPreset.MainScreenStart);
        EffectsController.Trigger(idle, EffectsPreset.GameStart);
        idle.Update();
        Assert.False(PassPlanner.GameOnlyWave(idle.State));
        Assert.Equal(0f, PpUniforms.From(idle.State).Params.W);

        // Main (ALL) with a button wave: the wave goes to swonly, not pp.
        var main = new Effects();
        EffectsController.Trigger(main, EffectsPreset.MainScreenStart);
        main.TriggerSimpleScreenSpaceShockWave(400, 300, 400.0, 0.5);
        main.Update();
        Assert.Equal(ShockwaveMode.All, main.State.Mode);
        Assert.True(PassPlanner.WavesLive(main.State));
        Assert.False(PassPlanner.GameOnlyWave(main.State));
        Assert.Equal(0f, PpUniforms.From(main.State).Params.W);
    }

    // Every public field of T is a Vector4 and appears in the shader as "vec4 <Name>;" in offset order.
    private static void AssertBlockMatchesStruct<T>(string text, string shader, int fieldCount)
        where T : struct
    {
        var fields = typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance);
        Assert.Equal(fieldCount, fields.Length);
        var last = -1;
        foreach (var field in fields.OrderBy(f => Marshal.OffsetOf<T>(f.Name).ToInt32()))
        {
            Assert.Equal(typeof(System.Numerics.Vector4), field.FieldType);
            var at = text.IndexOf($"vec4 {field.Name};", StringComparison.Ordinal);
            Assert.True(at > last, $"vec4 {field.Name} missing or out of order in {shader}.glsl");
            last = at;
        }
    }

    [Fact]
    public void Csproj_EmbedsTheShaderFolder()
    {
        var csproj = File.ReadAllText(Path.Combine(RepoRoot.Find(), "src", "RunnyScrub", "RunnyScrub.csproj"));
        Assert.Contains("<EmbeddedResource Include=\"Shaders\\**\" />", csproj);
    }

    // Yak2D 1.3.0 defines YAK2D_TEXTURE_ROWS_BOTTOM_UP as 1 on OpenGL (FTex.y = 0 is the bottom row) and 0 on Vulkan
    // (the top row). crtlit uses a top-down vDown for its screen position, flipped under the define.
    [Fact]
    public void CrtLit_ScreenV_FollowsTheRowOrder()
    {
        var text = ReadShader("crtlit");
        Assert.Contains("#if YAK2D_TEXTURE_ROWS_BOTTOM_UP", text);
        Assert.Contains("float vDown = FTex.y;", text);
        Assert.Contains("vDown = 1.0 - FTex.y", text);
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var lighting = Assert.Single(lines, l => l.Contains("float V = ", StringComparison.Ordinal));
        Assert.Contains("vDown * Mesh.y", lighting);
        Assert.Contains("float vGl = 1.0 - vDown;", text);
        Assert.Contains("#if !YAK2D_TEXTURE_ROWS_BOTTOM_UP", text);

        // With comments stripped, FTex.y is only on the two lines that compute vDown.
        var code = StripComments(text);
        Assert.Equal(2, Regex.Matches(code, Regex.Escape("FTex.y")).Count);
        var hits = code.Split('\n').Where(l => l.Contains("FTex.y", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, hits.Count);
        Assert.All(hits, l => Assert.Contains("vDown", l));

        // The mask flip (top-down file-loaded mask) runs only when the rows are top-down.
        Assert.Contains("maskTex.y = 1.0 - maskTex.y;", Preprocess(text, 0));
        Assert.DoesNotContain("maskTex.y = 1.0 - maskTex.y;", Preprocess(text, 1));
        Assert.Contains("vDown = 1.0 - FTex.y", Preprocess(text, 1));
        Assert.DoesNotContain("vDown = 1.0 - FTex.y", Preprocess(text, 0));
    }

    // The shockwave y: the JS's += in the true branch of #if YAK2D_TEXTURE_ROWS_BOTTOM_UP, -= in its #else.
    [Fact]
    public void Wave_YSign_FollowsTheRowOrder()
    {
        foreach (var name in new[] { "swonly", "pp" })
        {
            var text = ReadShader(name);
            Assert.Contains("#if YAK2D_TEXTURE_ROWS_BOTTOM_UP", text);

            var plus = text.IndexOf("uv.y +=", StringComparison.Ordinal);
            Assert.True(plus >= 0, $"{name}: no uv.y +=");
            var ifAt = text.LastIndexOf("#if YAK2D_TEXTURE_ROWS_BOTTOM_UP", plus, StringComparison.Ordinal);
            var elseAt = text.IndexOf("#else", plus, StringComparison.Ordinal);
            var minus = text.IndexOf("uv.y -=", plus, StringComparison.Ordinal);
            var endif = text.IndexOf("#endif", plus, StringComparison.Ordinal);
            Assert.True(ifAt >= 0, $"{name}: uv.y += is not under #if YAK2D_TEXTURE_ROWS_BOTTOM_UP");
            // No #else/#endif between the #if and the += line, so += is in that #if's true branch.
            Assert.True(text.IndexOf("#e", ifAt, StringComparison.Ordinal) > plus, $"{name}: += is not in the true branch");
            Assert.True(elseAt > plus && minus > elseAt && endif > minus, $"{name}: uv.y -= is not in the #else branch");

            Assert.Contains("uv.y +=", Preprocess(text, 1));
            Assert.DoesNotContain("uv.y -=", Preprocess(text, 1));
            Assert.Contains("uv.y -=", Preprocess(text, 0));
            Assert.DoesNotContain("uv.y +=", Preprocess(text, 0));
        }
    }

    // The pixellate grid is anchored bottom-left: snap on v when the rows are bottom-up, on 1 - v (and flip back)
    // when they are top-down.
    [Fact]
    public void PpPixellate_SnapFollowsTheRowOrder()
    {
        var pp = ReadShader("pp");
        Assert.Contains("float vGl = uv.y;", pp);
        Assert.Contains("float vGl = 1.0 - uv.y;", pp);

        var up = Preprocess(pp, 1);
        Assert.Contains("float vGl = uv.y;", up);
        Assert.DoesNotContain("float vGl = 1.0 - uv.y;", up);
        Assert.Contains("uv = vec2(float(sx) * dx, float(sy) * dy);", up);
        Assert.DoesNotContain("1.0 - float(sy) * dy", up);

        var down = Preprocess(pp, 0);
        Assert.Contains("float vGl = 1.0 - uv.y;", down);
        Assert.DoesNotContain("float vGl = uv.y;", down);
        Assert.Contains("uv = vec2(float(sx) * dx, 1.0 - float(sy) * dy);", down);
        Assert.DoesNotContain("uv = vec2(float(sx) * dx, float(sy) * dy);", down);

        // The half-texel clamp still follows the snap.
        Assert.True(
            pp.IndexOf("uv = clamp(uv, vec2(0.5 / 800.0, 0.5 / 600.0)", StringComparison.Ordinal)
                > pp.LastIndexOf("float(sy) * dy", StringComparison.Ordinal),
            "the clamp must follow the pixellate snap");
    }

    // With the define at 0 (Vulkan) every shader is the shader as it was before YAK2D_TEXTURE_ROWS_BOTTOM_UP was used
    // (comments and whitespace ignored), so Vulkan output does not move. crtlit introduced the top-down vDown, which
    // is FTex.y at 0: the comparison first inlines it back (drops "float vDown = FTex.y;" and writes FTex.y for
    // vDown). With the define at 1 (OpenGL) no #if is left.
    [Fact]
    public void EveryShader_Preprocessed_AtZeroIsThePreviousShader_AtOneHasNoIf()
    {
        var before = new Dictionary<string, string>
        {
            ["pp"] = PpBefore,
            ["combine"] = CombineBefore,
            ["swonly"] = SwOnlyBefore,
            ["crtlit"] = CrtLitBefore,
        };

        foreach (var (name, _) in RenderPipeline.Shaders)
        {
            var text = ReadShader(name);
            // Comments are ASCII only, and are line comments (StripComments handles only //).
            Assert.True(text.All(c => c <= 0x7F), $"{name}.glsl has a non-ASCII character");
            Assert.DoesNotContain("/*", text);

            var bottomUp = Preprocess(text, 1);
            Assert.DoesNotContain("#if", bottomUp);
            Assert.DoesNotContain("#else", bottomUp);
            Assert.DoesNotContain("#endif", bottomUp);

            var topDown = Preprocess(text, 0);
            Assert.DoesNotContain("#if", topDown);
            var code = StripComments(topDown);
            if (name == "crtlit")
            {
                Assert.Contains("float vDown = FTex.y;", code);
                code = code.Replace("float vDown = FTex.y;", string.Empty, StringComparison.Ordinal)
                    .Replace("vDown", "FTex.y", StringComparison.Ordinal);
            }

            Assert.Equal(Normalise(before[name]), Normalise(code));
        }
    }

    [Fact]
    public void Preprocess_EvaluatesIfNotIfElseEndif()
    {
        const string text = "#version 450\na\n#if YAK2D_TEXTURE_ROWS_BOTTOM_UP\nb\n#if !YAK2D_TEXTURE_ROWS_BOTTOM_UP\nc\n#else\nd\n#endif\n#else\ne\n#endif\nf";
        Assert.Equal("#version 450\na\nb\nd\nf\n", Preprocess(text, 1));
        Assert.Equal("#version 450\na\ne\nf\n", Preprocess(text, 0));
    }

    // A small preprocessor: exactly #if NAME, #if !NAME, #else and #endif (nested by a stack), each at column 0; any
    // other directive but #version fails. YAK2D_TEXTURE_ROWS_BOTTOM_UP is the only macro (yak2d 1.3.0 always defines
    // it). Kept lines are returned with their own text, '\n' separated.
    private static string Preprocess(string text, int rowsBottomUp)
    {
        var defines = new Dictionary<string, bool> { ["YAK2D_TEXTURE_ROWS_BOTTOM_UP"] = rowsBottomUp != 0 };
        var stack = new Stack<(bool Parent, bool Condition, bool InElse)>();
        var active = true;
        var output = new StringBuilder();
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('#') && !line.StartsWith("#version", StringComparison.Ordinal))
            {
                Assert.True(raw.StartsWith('#'), $"directive not at column 0: '{raw}'");
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                switch (parts[0])
                {
                    case "#if":
                        Assert.Equal(2, parts.Length);
                        var negate = parts[1].StartsWith('!');
                        var macro = negate ? parts[1][1..] : parts[1];
                        Assert.True(defines.TryGetValue(macro, out var value), $"unknown macro in '{line}'");
                        var condition = value != negate;
                        stack.Push((active, condition, false));
                        active = active && condition;
                        break;
                    case "#else":
                    {
                        Assert.Single(parts);
                        Assert.NotEmpty(stack);
                        var top = stack.Pop();
                        Assert.False(top.InElse, "a second #else");
                        stack.Push((top.Parent, top.Condition, true));
                        active = top.Parent && !top.Condition;
                        break;
                    }
                    case "#endif":
                        Assert.Single(parts);
                        Assert.NotEmpty(stack);
                        active = stack.Pop().Parent;
                        break;
                    default:
                        Assert.Fail($"unsupported directive '{line}'");
                        break;
                }

                continue;
            }

            if (active)
            {
                output.Append(raw).Append('\n');
            }
        }

        Assert.Empty(stack);
        return output.ToString();
    }

    // Drops every // comment to the end of its line; lines are kept ('\n' separated).
    private static string StripComments(string text) =>
        string.Join('\n', text.Replace("\r\n", "\n").Split('\n').Select(l =>
        {
            var at = l.IndexOf("//", StringComparison.Ordinal);
            return at < 0 ? l : l[..at];
        }));

    // Comments stripped, every whitespace run collapsed to one space.
    private static string Normalise(string text) => Regex.Replace(StripComments(text), "\\s+", " ").Trim();

    // The four shaders as they were before YAK2D_TEXTURE_ROWS_BOTTOM_UP was used (Yak2D 1.2.3), verbatim.
    private const string PpBefore = """
#version 450

// "pp": the live subset of ppMax.frag:58-243 (old-movie dropped). The formula is written once in the class doc of its
// CPU twin RunnyScrub.Graphics.PpMath: per state pixellate -> colourise -> negative -> grayscale, a lerp between the
// two states, then x BaseColour. Bindings as yak2d's CustomShader resource layout (CustomShaderStageModel): description
// n is set n; a texture has the texture at binding 0 and its sampler at binding 1; the data block is binding 0.

layout(set = 0, binding = 0) uniform texture2D Texture_Source;
layout(set = 0, binding = 1) uniform sampler Sampler_Source;

// The GAMEONLY shockwave gradient (ppMax.frag:21, 83-87): the 400x300 swGradRT while a GAMEONLY wave is live, a white
// 1x1 otherwise.
layout(set = 1, binding = 0) uniform texture2D Texture_Wave;
layout(set = 1, binding = 1) uniform sampler Sampler_Wave;

// std140; field names and order as the C# struct RunnyScrub.PpUniforms (112 bytes).
layout(set = 2, binding = 0) uniform Pp
{
    vec4 BaseColour;        // basic.uBaseColour, unclamped (the flicker goes up to ~14)
    vec4 MixColourCurrent;  // basic.uMixColourCurrent
    vec4 MixColourNext;     // basic.uMixColourNext
    vec4 EffectsCurrent;    // basic.uEffectsCurrent (NEG, GRAY, COL, PIX): bvec4 -> float, > 0.5 = on
    vec4 EffectsNext;       // basic.uEffectsNext, as above
    vec4 Params;            // (uEffectsBlend, uPixellateDivisionsX, uPixellateDivisionsY, uShockWave flag)
    vec4 Grayscale;         // (GrayscaleAmount, 0, 0, 0): 1 = full grayscale (the original), 0 = none
};

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

// One state's colour: ppMax.frag:104-151 (and :176-223 for the next state).
vec4 shade(vec2 uv, vec4 effects, vec4 mixColour)
{
    // Pixellate (ppMax.frag:104-111). The GL grid is anchored bottom-left and FTex is top-down: snap on 1 - v and
    // flip back. dx, dy only inside the branch (Splash passes divisions 0 with pixellate off).
    if (effects.w > 0.5)
    {
        float dx = 1.0 / Params.y;
        float dy = 1.0 / Params.z;
        float vGl = 1.0 - uv.y;
        int sx = int(uv.x / dx);
        int sy = int(vGl / dy);
        uv = vec2(float(sx) * dx, 1.0 - float(sy) * dy);
    }

    // yak2d binds CustomShader inputs with a Wrap sampler only; the JS buffers are CLAMP_TO_EDGE. After the snap, so a
    // snapped v of exactly 1.0 can't wrap to the top row.
    uv = clamp(uv, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));
    vec4 col = texture(sampler2D(Texture_Source, Sampler_Source), uv);

    // Colourise (ppMax.frag:115-117): all four channels.
    if (effects.z > 0.5)
    {
        col *= mixColour;
    }

    // Negative (ppMax.frag:120-122): alpha kept.
    if (effects.x > 0.5)
    {
        col = vec4(1.0 - col.r, 1.0 - col.g, 1.0 - col.b, col.a);
    }

    // Grayscale (ppMax.frag:148-151): alpha kept, mixed toward the luma by Grayscale.x. At 1 (or above) the original
    // assignment runs: mix may compile to an fma, which is not guaranteed exact at 1.
    if (effects.y > 0.5)
    {
        float gray = (0.3 * col.r) + (0.59 * col.g) + (0.11 * col.b);
        if (Grayscale.x >= 1.0)
        {
            col = vec4(gray, gray, gray, col.a);
        }
        else
        {
            col = vec4(mix(col.rgb, vec3(gray), Grayscale.x), col.a);
        }
    }

    return col;
}

void main()
{
    vec2 uv = FTex;

    // GAMEONLY shockwave (ppMax.frag:83-87), Params.w = uShockWave (ppMax.frag:52), 1 while a GAMEONLY wave is live.
    // y negated for the top-down FTex (effects-fit section 1). CPU twin: RunnyScrub.Graphics.ShockwaveMath. The
    // displaced uv is clamped inside shade, after the pixellate snap.
    if (Params.w > 0.5)
    {
        // The gradient buffer is 400x300: clamped with its own half texel.
        vec2 clamped = clamp(FTex, vec2(0.5 / 400.0, 0.5 / 300.0), vec2(1.0 - 0.5 / 400.0, 1.0 - 0.5 / 300.0));
        vec2 d = texture(sampler2D(Texture_Wave, Sampler_Wave), clamped).bg;
        uv.x += ((d.x * 2.0) - 1.0) * 0.01;
        uv.y -= ((d.y * 2.0) - 1.0) * 0.01;
    }

    // AlphaModel.Correct: rgb is not re-multiplied by alpha. No clamp: the UNORM target clamps on write.
    vec4 cur = shade(uv, EffectsCurrent, MixColourCurrent);
    if (Params.x == 0.0)
    {
        // ppMax.frag:161-163
        fragColor = cur * BaseColour;
    }
    else
    {
        // A lerp (Q28, A5), not the b^2 alpha-over of ppMax.frag:232-241. The next state restarts from the unwarped
        // texture coordinate, as ppMax.frag:167 does (tex = vTexCoord).
        fragColor = mix(cur, shade(FTex, EffectsNext, MixColourNext), Params.x) * BaseColour;
    }
}
""";

    private const string CombineBefore = """
#version 450

// "combine": combine.frag:26-77, the frame-feedback blur. The formula is written once in the class doc of its CPU twin
// RunnyScrub.Graphics.CombineMath. Source = the new frame (ppRT, uSamplerNew), Previous = alt[1 - i] (uSamplerOld), the
// last output. The two-stage branch (combine.frag:30-32, 48-68) is off (effects.js:110) and not ported. Bindings as the
// yak2d CustomShader resource layout: description n is set n; a texture has the texture at binding 0 and its sampler
// at binding 1; the data block is binding 0.

layout(set = 0, binding = 0) uniform texture2D Texture_Source;
layout(set = 0, binding = 1) uniform sampler Sampler_Source;

layout(set = 1, binding = 0) uniform texture2D Texture_Previous;
layout(set = 1, binding = 1) uniform sampler Sampler_Previous;

// std140; field names and order as the C# struct RunnyScrub.CombineUniforms (16 bytes).
layout(set = 2, binding = 0) uniform Combine
{
    vec4 Params;  // (blur: RenderState.CombineBlur, already < 0.99999 and 0 on the first combining frame; tint flag > 0.5 = on; FadeLook feedback gain, 1 at rest; 0)
};

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

// combine.frag:9-15
const vec2 divx = vec2(1.0 / 800.0, 0.0);
const vec2 divy = vec2(0.0, 1.0 / 600.0);
const float multi_one = 1.0 / 8.0;
const vec4 tint = vec4(1.05, 0.95, 0.85, 1.0);

// yak2d binds CustomShader inputs with a Wrap sampler only; the JS buffers are CLAMP_TO_EDGE. Every tap is clamped
// after its offset, so an edge texel's outer tap reads the edge texel itself and never the far edge (which would
// compound every frame).
vec4 old(vec2 uv)
{
    return texture(sampler2D(Texture_Previous, Sampler_Previous),
        clamp(uv, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0)));
}

void main()
{
    float blur = Params.x;
    float neg = 1.0 - blur;                 // combine.frag:27
    float multi = multi_one * blur;         // :28
    multi *= Params.z;                      // FadeLook feedback gain (CombineMath)

    vec4 col = vec4(0.0, 0.0, 0.0, 0.0);    // :34-44, the JS tap order
    col += old(FTex + divx);
    col += old(FTex - divx);
    col += old(FTex + divy);
    col += old(FTex - divy);
    col += old(FTex + divx + divy);
    col += old(FTex + divx - divy);
    col += old(FTex - divx + divy);
    col += old(FTex - divx - divy);
    col *= multi;                           // :45

    if (Params.y > 0.5)                     // :71-73
    {
        col *= tint;
    }

    vec2 uv = clamp(FTex, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));
    vec4 current = texture(sampler2D(Texture_Source, Sampler_Source), uv);
    // AlphaModel.Correct: rgb is not re-multiplied by alpha. No clamp: the UNORM target clamps on write. :76
    fragColor = col + (neg * current);
}
""";

    private const string SwOnlyBefore = """
#version 450

// "swonly": shockwaveonly.frag:13-17, the ALL-mode shockwave over CRT + GUI. CPU twin: RunnyScrub.Graphics.ShockwaveMath.
// Gradient is the 400x300 swGradRT (grey .5 = no shift). Bindings as the yak2d CustomShader resource layout: texture
// description n is set n, texture at binding 0, sampler at binding 1.

layout(set = 0, binding = 0) uniform texture2D Texture_Source;
layout(set = 0, binding = 1) uniform sampler Sampler_Source;

layout(set = 1, binding = 0) uniform texture2D Texture_Gradient;
layout(set = 1, binding = 1) uniform sampler Sampler_Gradient;

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

void main()
{
    // The 400x300 gradient buffer, clamped with its own half texel (yak2d binds a Wrap sampler; the JS is CLAMP_TO_EDGE).
    vec2 gradUv = clamp(FTex, vec2(0.5 / 400.0, 0.5 / 300.0), vec2(1.0 - 0.5 / 400.0, 1.0 - 0.5 / 300.0));
    vec2 d = texture(sampler2D(Texture_Gradient, Sampler_Gradient), gradUv).bg;
    vec2 uv = FTex;
    uv.x += ((d.x * 2.0) - 1.0) * 0.01;
    // y negated: the JS adds in GL's bottom-up texture space, FTex is top-down.
    uv.y -= ((d.y * 2.0) - 1.0) * 0.01;
    // +-0.01 is 8 px past the edge with the Wrap sampler: clamp the displaced uv with the 800x600 half texel.
    uv = clamp(uv, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));
    fragColor = texture(sampler2D(Texture_Source, Sampler_Source), uv);
}
""";

    private const string CrtLitBefore = """
#version 450

// "crtlit": the exact crt_blinnphong.frag:32-76 maths (with crt.vert:17-20 and the CRT matrices of
// graphics.js:1042-1046) per texel over the flat image. Each texture coordinate maps to exactly one point of runny's
// CRT mesh, so the JS's varyings are recomputed analytically here; the unlit MeshRender pass then only warps the
// result. The CPU twin is RunnyScrub.Graphics.CrtLighting (Intensity, MaskTexCoord, Shade) with
// RunnyScrub.Graphics.CrtMesh.Surface: same formulas, kept in step by CrtLitUniforms.From.
// Bindings as the yak2d CustomShader resource layout: description n is set n; a texture has the texture at binding 0
// and its sampler at binding 1; the data block is binding 0. std140: eight vec4s, 128 bytes.

layout(set = 0, binding = 0) uniform texture2D Texture_Source;
layout(set = 0, binding = 1) uniform sampler Sampler_Source;

layout(set = 1, binding = 0) uniform texture2D Texture_ShadowMask;
layout(set = 1, binding = 1) uniform sampler Sampler_ShadowMask;

layout(set = 2, binding = 0) uniform CrtLit
{
    vec4 LightPosition;   // xyz: uPointLightPosition (-400, 300, 1000)
    vec4 LightColour;     // rgb: uPointLightColour
    vec4 AmbientColour;   // rgb: uAmbientColour
    vec4 CameraPosition;  // xyz: uCameraPosition (0, 0, 848)
    vec4 Params;          // brightness scalar, shadow mask intensity, 1 / shadow mask size scalar, specular shininess
    vec4 Toggles;         // shadow mask, brightness, lighting (> 0.5 = on), unused
    vec4 Mesh;            // half angular range, angular range, corner radius, depth
    vec4 Scale;           // x scalar, y scalar, canvas width 800, canvas height 600
};

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

// crt_blinnphong.frag:8-9
const float tcSmScalar_x = 800.0 / 64.0;
const float tcSmScalar_y = 600.0 / 16.0;

const float HalfPi = 1.5707963267948966;

void main()
{
    // yak2d binds CustomShader inputs with a Wrap sampler only; the JS buffers are CLAMP_TO_EDGE.
    vec2 uv = clamp(FTex, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));

    // frag:33. FTex is top-down: v = 0 is the image's top row, which the JS samples at vTexCoord.y = 1.
    vec4 col = texture(sampler2D(Texture_Source, Sampler_Source), uv);

    // frag:36-38: brighten.
    if (Toggles.y > 0.5)
    {
        col *= Params.x;
    }

    // frag:41-45: shadow mask, at the JS's tiled coordinate (bottom-up vTexCoord.y = 1 - v). The JS uploads the mask
    // with UNPACK_FLIP_Y_WEBGL (graphics.js:357) and yak2d loads it top-down, so flip the mask v to hit the same PNG
    // row. The mask is 64x16 POT: it tiles (Wrap), so its coordinate is not clamped (Q19 withdrawn).
    if (Toggles.x > 0.5)
    {
        float vGl = 1.0 - FTex.y;
        vec2 maskTex = Params.z * vec2(FTex.x * tcSmScalar_x, vGl * tcSmScalar_y);
        maskTex.y = 1.0 - maskTex.y;
        float neg = 1.0 - Params.y;
        col *= neg;
        col += Params.y * texture(sampler2D(Texture_ShadowMask, Sampler_ShadowMask), maskTex);
    }

    // frag:50-75: per pixel lighting.
    if (Toggles.z > 0.5)
    {
        // The mesh point for this texture coordinate (graphics.js:1970-1986): u is the corner-remapped frac_x.
        float H = -Mesh.x + (FTex.x * Mesh.y);
        float V = HalfPi - Mesh.x + (FTex.y * Mesh.y);
        float sinV = sin(V);
        vec3 surface = vec3(sinV * sin(H) * Scale.x, cos(V) * Scale.y, sinV * cos(H) * Mesh.w);

        // crt.vert:19: lookAt from (0, 0, 848) to the origin (a translation) times scale(800, 600, 1).
        vec3 vPosition = vec3(Scale.z * surface.x, Scale.w * surface.y, surface.z - CameraPosition.z);

        // crt.vert:18: uN = toInverseMat3(MV) = diag(1/800, 1/600, 1), applied to the normalised vertex normal.
        vec3 N = normalize(vec3(surface.x / Scale.z, surface.y / Scale.w, surface.z));

        // frag:55-69. V uses the camera position against the view-space position (graphics.js:1733): the JS's mixed
        // spaces, copied literally.
        vec3 L = normalize(LightPosition.xyz - vPosition);
        float LdotN = max(dot(L, N), 0.0);
        vec3 Vd = normalize(CameraPosition.xyz - vPosition);
        vec3 Hv = normalize(L + Vd);
        float NdotH = max(dot(N, Hv), 0.0);

        vec3 I = AmbientColour.rgb +
                 (LightColour.rgb * LdotN) +
                 (pow(NdotH, Params.w) * LightColour.rgb);

        // frag:71
        fragColor = vec4(col.rgb * I, col.a);
    }
    else
    {
        fragColor = col;
    }
}
""";
}
