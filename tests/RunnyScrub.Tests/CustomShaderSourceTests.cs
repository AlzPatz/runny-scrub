using System.Reflection;
using System.Runtime.InteropServices;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;
using Yak2D;

namespace RunnyScrub.Tests;

/// <summary>
/// The CustomShader GLSL sources are embedded resources of the app assembly and declare exactly what their stage's
/// <see cref="ShaderUniformDescription"/> list says, in the yak2d CustomShader sample's layout (description n is
/// set n; a texture has its sampler at binding 0 and the texture at binding 1; a data block is binding 0).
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
                    Assert.Contains($"layout(set = {set}, binding = 0) uniform sampler Sampler_{d.Name};", text);
                    Assert.Contains($"layout(set = {set}, binding = 1) uniform texture2D Texture_{d.Name};", text);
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
        Assert.Equal(96, Marshal.SizeOf<PpUniforms>());
        Assert.Equal(PpUniforms.SizeInBytes, Marshal.SizeOf<PpUniforms>());
        Assert.Equal(0, Marshal.SizeOf<PpUniforms>() % 16);

        var text = ReadShader("pp");
        AssertBlockMatchesStruct<PpUniforms>(text, "pp", 6);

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
        Assert.Equal(new System.Numerics.Vector4(1f, 1f, 1f, 1f), u.BaseColour);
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
        Assert.Equal(new System.Numerics.Vector4(0f, 1f, 0f, 0f), CombineUniforms.From(fx.State).Params);
        fx.Update();
        var u = CombineUniforms.From(fx.State);
        Assert.Equal(0.6f, u.Params.X);
        Assert.Equal((float)fx.State.CombineBlur, u.Params.X);
        Assert.Equal(1f, u.Params.Y);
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
