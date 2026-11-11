using System.Reflection;
using System.Runtime.InteropServices;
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
        // shockwaveonly.frag:13-17: .bg of the gradient, ±0.01, y negated for the top-down FTex.
        Assert.Contains(").bg", sw);
        Assert.Contains("* 0.01", sw);
        Assert.Contains("uv.x +=", sw);
        Assert.Contains("uv.y -=", sw);
        // The 400x300 gradient is clamped with its own half texel, the displaced uv with the 800x600 one.
        Assert.Contains("vec2(0.5 / 400.0, 0.5 / 300.0)", sw);
        Assert.Contains("uv = clamp(uv, vec2(0.5 / 800.0, 0.5 / 600.0)", sw);
        Assert.Contains("texture(sampler2D(Texture_Source, Sampler_Source), uv)", sw);
        // The T4 stand-in is gone.
        Assert.DoesNotContain("stand-in", sw);
        Assert.DoesNotContain("0.0 * gradient", sw);

        var pp = ReadShader("pp");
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
}
