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
                    Assert.Equal(Marshal.SizeOf<CrtLitUniforms>(), (int)d.SizeInBytes);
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
        var text = ReadShader("crtlit");
        var fields = typeof(CrtLitUniforms).GetFields(BindingFlags.Public | BindingFlags.Instance);
        Assert.Equal(8, fields.Length);
        var last = -1;
        foreach (var field in fields.OrderBy(f => Marshal.OffsetOf<CrtLitUniforms>(f.Name).ToInt32()))
        {
            Assert.Equal(typeof(System.Numerics.Vector4), field.FieldType);
            var at = text.IndexOf($"vec4 {field.Name};", StringComparison.Ordinal);
            Assert.True(at > last, $"vec4 {field.Name} missing or out of order in crtlit.glsl");
            last = at;
        }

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
    public void Csproj_EmbedsTheShaderFolder()
    {
        var csproj = File.ReadAllText(Path.Combine(RepoRoot.Find(), "src", "RunnyScrub", "RunnyScrub.csproj"));
        Assert.Contains("<EmbeddedResource Include=\"Shaders\\**\" />", csproj);
    }
}
