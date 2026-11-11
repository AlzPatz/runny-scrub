using System.Numerics;
using System.Runtime.InteropServices;
using Yak2D;
using RunnyScrub.Engine;
using RunnyScrub.Graphics;

namespace RunnyScrub;

/// <summary>
/// The crtlit shader's uniform block <c>CrtLit</c> (<c>Shaders/crtlit.glsl</c>): eight vec4s, std140, 128 bytes (every
/// field is a whole 16-byte vec4, so no member straddles a boundary and the size is a multiple of 16).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct CrtLitUniforms
{
    /// <summary>The block's size in bytes; <c>CustomShaderSourceTests</c> checks it against Marshal.SizeOf.</summary>
    public const int SizeInBytes = 128;

    /// <summary>xyz: <c>uPointLightPosition</c>.</summary>
    public Vector4 LightPosition;

    /// <summary>rgb: <c>uPointLightColour</c>.</summary>
    public Vector4 LightColour;

    /// <summary>rgb: <c>uAmbientColour</c>.</summary>
    public Vector4 AmbientColour;

    /// <summary>xyz: <c>uCameraPosition</c> (0, 0, 848), also the view translation.</summary>
    public Vector4 CameraPosition;

    /// <summary>(brightness scalar, shadow mask intensity, 1 / shadow mask size scalar, specular shininess).</summary>
    public Vector4 Params;

    /// <summary>(shadow mask, brightness, lighting, 0): 1 = on (<c>uCrtToggles</c>, bool → float).</summary>
    public Vector4 Toggles;

    /// <summary>(half angular range, angular range, corner radius, depth).</summary>
    public Vector4 Mesh;

    /// <summary>(x scalar, y scalar, canvas width, canvas height).</summary>
    public Vector4 Scale;

    /// <summary>
    /// The block for <paramref name="p"/>: the mesh constants come from <see cref="CrtMesh.ConstantsFor"/> and the
    /// camera from <see cref="CrtLighting.CameraZ"/>, so the shader and its CPU twin can't drift apart.
    /// <c>uShadowMaskSizeScalar</c> is 1 / the parameter (<c>graphics.js:1717</c>).
    /// </summary>
    public static CrtLitUniforms From(CrtParameters p)
    {
        var c = CrtMesh.ConstantsFor(p);
        return new CrtLitUniforms
        {
            LightPosition = new Vector4(
                (float)p.PointLightPosition.X, (float)p.PointLightPosition.Y, (float)p.PointLightPosition.Z, 0f),
            LightColour = new Vector4(
                (float)p.PointLightColour.R, (float)p.PointLightColour.G, (float)p.PointLightColour.B, 0f),
            AmbientColour = new Vector4(
                (float)p.AmbientColour.R, (float)p.AmbientColour.G, (float)p.AmbientColour.B, 0f),
            CameraPosition = new Vector4(0f, 0f, (float)CrtLighting.CameraZ, 0f),
            Params = new Vector4(
                (float)p.BrightnessScalar,
                (float)p.ShadowMaskIntensity,
                (float)(1.0 / p.ShadowMaskSizeScalar),
                (float)p.SpecularShininess),
            Toggles = new Vector4(
                p.IsShadowMask ? 1f : 0f, p.IsBrightnessMultiplier ? 1f : 0f, p.IsLighting ? 1f : 0f, 0f),
            Mesh = new Vector4((float)c.HalfAngularRange, (float)c.AngularRange, (float)c.CornerRadius, (float)p.Depth),
            Scale = new Vector4(
                (float)c.XScalar, (float)c.YScalar, (float)CrtMesh.ScreenWidth, (float)CrtMesh.ScreenHeight),
        };
    }
}

/// <summary>
/// The pp shader's uniform block <c>Pp</c> (<c>Shaders/pp.glsl</c>, the ppMax <c>basic</c> struct of
/// <c>ppMax.frag:24-34</c>) plus the grayscale amount: seven vec4s, std140, 112 bytes (every field a whole 16-byte
/// vec4, so the size is a multiple of 16). The formula that reads it is documented once in <see cref="PpMath"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct PpUniforms
{
    /// <summary>The block's size in bytes; <c>CustomShaderSourceTests</c> checks it against Marshal.SizeOf.</summary>
    public const int SizeInBytes = 112;

    /// <summary>
    /// <c>uBaseColour</c> r g b a, unclamped (the lightning flicker goes up to ~14), shaped by <see cref="FadeLook"/>:
    /// rgb = Fade(k)·Dip(blend), a = Fade(k_a). At rest (base 1, blend 0) it is the raw base colour.
    /// </summary>
    public Vector4 BaseColour;

    /// <summary><c>uMixColourCurrent</c>: the current state's colourise colour.</summary>
    public Vector4 MixColourCurrent;

    /// <summary><c>uMixColourNext</c>: the target state's colourise colour.</summary>
    public Vector4 MixColourNext;

    /// <summary><c>uEffectsCurrent</c> (NEG, GRAY, COL, PIX): the JS bvec4 as floats, &gt; 0.5 = on.</summary>
    public Vector4 EffectsCurrent;

    /// <summary><c>uEffectsNext</c> (NEG, GRAY, COL, PIX), as <see cref="EffectsCurrent"/>.</summary>
    public Vector4 EffectsNext;

    /// <summary>
    /// (blend, pixellate divisions X, pixellate divisions Y, <c>uShockWave</c>: 1 = a GAMEONLY wave is live,
    /// <see cref="PassPlanner.GameOnlyWave"/>).
    /// </summary>
    public Vector4 Params;

    /// <summary>
    /// <c>.X</c> = <see cref="RenderState.GrayscaleAmount"/> (1 = full grayscale, the original; 0 = none); the rest 0.
    /// </summary>
    public Vector4 Grayscale;

    /// <summary>
    /// The block for the step's <paramref name="s"/>; nothing is clamped; the base colour's rgb and a are shaped by
    /// <see cref="FadeLook"/> (<see cref="FadeLook.Fade"/> on each component, rgb also × <see cref="FadeLook.Dip"/> of
    /// the blend).
    /// </summary>
    public static PpUniforms From(RenderState s) => new()
    {
        BaseColour = new Vector4(
            (float)(FadeLook.Fade(s.BaseColour[0]) * FadeLook.Dip(s.Blend)),
            (float)(FadeLook.Fade(s.BaseColour[1]) * FadeLook.Dip(s.Blend)),
            (float)(FadeLook.Fade(s.BaseColour[2]) * FadeLook.Dip(s.Blend)),
            (float)FadeLook.Fade(s.BaseColour[3])),
        MixColourCurrent = ToVector(s.Current.MixColour),
        MixColourNext = ToVector(s.Target.MixColour),
        EffectsCurrent = ToVector(s.Current.Effects),
        EffectsNext = ToVector(s.Target.Effects),
        // .W is uShockWave (ppMax.frag:52): 1 exactly when a GAMEONLY wave is live, as the PostProcess pass's WithWave.
        Params = new Vector4(
            (float)s.Blend, (float)s.PixellateDivX, (float)s.PixellateDivY, PassPlanner.GameOnlyWave(s) ? 1f : 0f),
        Grayscale = new Vector4((float)s.GrayscaleAmount, 0f, 0f, 0f),
    };

    private static Vector4 ToVector(double[] v) => new((float)v[0], (float)v[1], (float)v[2], (float)v[3]);
}

/// <summary>
/// The combine shader's uniform block <c>Combine</c> (<c>Shaders/combine.glsl</c>): one vec4, std140, 16 bytes. The
/// formula that reads it is documented once in <see cref="CombineMath"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct CombineUniforms
{
    /// <summary>The block's size in bytes; <c>CustomShaderSourceTests</c> checks it against Marshal.SizeOf.</summary>
    public const int SizeInBytes = 16;

    /// <summary>
    /// (blur = <see cref="RenderState.CombineBlur"/> (<c>graphics.js:1641-1649</c>, clamped and first-frame 0 by
    /// Effects), tint flag 1 = on (<c>uBlurToggles[1]</c>, <c>effects.js:112</c>), the <see cref="FadeLook"/> feedback
    /// gain on the tap term (<see cref="FadeLook.FeedbackGain"/>, 1 at rest), 0).
    /// </summary>
    public Vector4 Params;

    /// <summary>
    /// The block for the step's <paramref name="s"/>. The feedback gain is negative when the current or the target
    /// colour state has NEG on, and reads the state's raw (unshaped) base alpha and its flicker flag.
    /// </summary>
    public static CombineUniforms From(RenderState s)
    {
        var negative = s.Current.Effects[EffectsState.Negative] > 0.5 || s.Target.Effects[EffectsState.Negative] > 0.5;
        return new CombineUniforms
        {
            Params = new Vector4(
                (float)s.CombineBlur,
                s.Crt.BlurIsTint ? 1f : 0f,
                (float)FadeLook.FeedbackGain(negative, s.BaseColour[3], s.Flickering),
                0f),
        };
    }
}

/// <summary>
/// The yak2d side of the effects pipeline (effects-fit §2): the eight render targets, the four CustomShader stages
/// (pp: the ppMax colour effects, transition, base colour and pixellate; combine: the real frame-feedback blur, CPU twin
/// <see cref="CombineMath"/>; swonly: the real ALL-mode shockwave displacement, CPU twin <see cref="ShockwaveMath"/>; crtlit: the real CRT lighting), the unlit MeshRender
/// stage with runny's curved mesh and its Camera3D, and the executor of a <see cref="PassPlan"/>. Lives beside
/// <see cref="RunnyApp"/>, so <see cref="Yak2DSpriteRenderer"/> stays the only yak2d file in Graphics/.
/// </summary>
public sealed class RenderPipeline
{
    /// <summary>
    /// The CRT camera's field of view, from <c>mat4.perspective(45, 800/600, 0.1, 1000)</c> (<c>graphics.js:1045</c>,
    /// vertical in gl-matrix). yak2d documents CreateCamera3D's angle as horizontal; only a GPU frame settles it, so
    /// the value lives here, once.
    /// </summary>
    public const float CrtCameraFovDegrees = 45f;

    /// <summary>
    /// The one directional light's direction, chosen so N·L &lt; 0 on the mesh (normals face +z, towards the camera) and
    /// MeshRender's diffuse drops out; the zero specular colour drops its specular whatever the sign. With
    /// AmbientCoefficient 1 and colour 1 the stage then only warps the lit crtlit image (effects-fit §1, CRT row).
    /// </summary>
    public static readonly Vector3 UnlitLightDirection = new(0f, 0f, 1f);

    private static readonly Colour Black = new(0f, 0f, 0f, 1f);

    // graphics.js:131, 1698-1699: clearColour_CRT.
    private static readonly Colour CrtBorder = new(0.05f, 0.05f, 0.05f, 1f);

    // graphics.js:1381-1415: the gradient buffer starts at grey .5 (no displacement).
    private static readonly Colour GradientGrey = new(0.5f, 0.5f, 0.5f, 1f);

    /// <summary>
    /// The "pp" stage's inputs: gameRT, the GAMEONLY wave gradient (swGradRT while a GAMEONLY wave is live, a white 1×1
    /// otherwise) and the
    /// <see cref="PpUniforms"/> block.
    /// </summary>
    public static readonly ShaderUniformDescription[] PpUniformDescriptions =
    {
        new ShaderUniformDescription { Name = "Source", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
        new ShaderUniformDescription { Name = "Wave", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
        new ShaderUniformDescription
        {
            Name = PpBlockName,
            UniformType = ShaderUniformType.Data,
            SizeInBytes = PpUniforms.SizeInBytes,
        },
    };

    /// <summary>
    /// The "combine" stage's inputs: the new frame (ppRT), the last output (alt[1 − i]) and the
    /// <see cref="CombineUniforms"/> block.
    /// </summary>
    public static readonly ShaderUniformDescription[] CombineUniformDescriptions =
    {
        new ShaderUniformDescription { Name = "Source", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
        new ShaderUniformDescription { Name = "Previous", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
        new ShaderUniformDescription
        {
            Name = CombineBlockName,
            UniformType = ShaderUniformType.Data,
            SizeInBytes = CombineUniforms.SizeInBytes,
        },
    };

    /// <summary>The "swonly" stage's inputs: the image and the 400×300 gradient buffer.</summary>
    public static readonly ShaderUniformDescription[] SwOnlyUniforms =
    {
        new ShaderUniformDescription { Name = "Source", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
        new ShaderUniformDescription { Name = "Gradient", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
    };

    /// <summary>The "crtlit" stage's inputs: the image, the shadow mask and the <see cref="CrtLitUniforms"/> block.</summary>
    public static readonly ShaderUniformDescription[] CrtLitUniformDescriptions =
    {
        new ShaderUniformDescription { Name = "Source", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
        new ShaderUniformDescription { Name = "ShadowMask", UniformType = ShaderUniformType.Texture, SizeInBytes = 0 },
        new ShaderUniformDescription
        {
            Name = CrtLitBlockName,
            UniformType = ShaderUniformType.Data,
            SizeInBytes = CrtLitUniforms.SizeInBytes,
        },
    };

    /// <summary>
    /// Every CustomShader stage: the embedded <c>Shaders/&lt;Name&gt;.glsl</c> and its uniform descriptions, in
    /// set order.
    /// </summary>
    public static readonly (string Name, ShaderUniformDescription[] Uniforms)[] Shaders =
    {
        ("pp", PpUniformDescriptions),
        ("combine", CombineUniformDescriptions),
        ("swonly", SwOnlyUniforms),
        ("crtlit", CrtLitUniformDescriptions),
    };

    private const string CrtLitBlockName = "CrtLit";

    private const string PpBlockName = "Pp";

    private const string CombineBlockName = "Combine";

    private IRenderTarget _gameRT = null!;
    private IRenderTarget _ppRT = null!;
    private IRenderTarget[] _alt = null!;
    private IRenderTarget _crtLitRT = null!;
    private IRenderTarget _swAddRT = null!;
    private IRenderTarget _swGradRT = null!;
    private IRenderTarget _outRT = null!;

    private ICustomShaderStage _pp = null!;
    private ICustomShaderStage _combine = null!;
    private ICustomShaderStage _swOnly = null!;
    private ICustomShaderStage _crtLit = null!;
    private IMeshRenderStage _crtMesh = null!;
    private ICamera3D _cam3D = null!;
    private ITexture _shadowMask = null!;

    // The GAMEONLY wave input while idle: the white 1×1 (core.js:124-150).
    private ITexture _whitePixel = null!;

    /// <summary>The final 800×600 image: capture reads it and it is copied to the window.</summary>
    public IRenderTarget OutRT => _outRT;

    /// <summary>
    /// Creates the targets, stages, mesh and camera once. All targets are 800×600, Point sampler, one mip level,
    /// except swGradRT (400×300); alt[0] and alt[1] keep their contents between frames (frame feedback).
    /// <paramref name="shadowMask"/> is the already-loaded "shadowmask" texture (64×16 POT: Linear + mipmaps, Wrap).
    /// <paramref name="whitePixel"/> is the "whitepixel" 1×1 (<c>core.js:124-150</c>), the pp stage's GAMEONLY wave
    /// input while idle.
    /// </summary>
    public void CreateResources(IServices services, ITexture shadowMask, ITexture whitePixel)
    {
        var surfaces = services.Surfaces;
        var w = (uint)CoordinateHelper.Width;
        var h = (uint)CoordinateHelper.Height;

        _gameRT = surfaces.CreateRenderTarget(w, h, true, SamplerType.Point, 1);
        _ppRT = surfaces.CreateRenderTarget(w, h, true, SamplerType.Point, 1);
        _alt = new[]
        {
            surfaces.CreateRenderTarget(w, h, false, SamplerType.Point, 1),
            surfaces.CreateRenderTarget(w, h, false, SamplerType.Point, 1),
        };
        _crtLitRT = surfaces.CreateRenderTarget(w, h, true, SamplerType.Point, 1);
        _swAddRT = surfaces.CreateRenderTarget(w, h, true, SamplerType.Point, 1);
        _outRT = surfaces.CreateRenderTarget(w, h, true, SamplerType.Point, 1);
        _swGradRT = surfaces.CreateRenderTarget(400, 300, true, SamplerType.Point, 1);

        _shadowMask = shadowMask;
        _whitePixel = whitePixel;

        var stages = services.Stages;
        _pp = CreateShader(stages, "pp");
        _combine = CreateShader(stages, "combine");
        _swOnly = CreateShader(stages, "swonly");
        _crtLit = CreateShader(stages, "crtlit");

        _crtMesh = stages.CreateMeshRenderStage();
        stages.SetMeshRenderMesh(
            _crtMesh,
            CrtMesh.Build(CrtParameters.Default)
                .Select(v => new Vertex3D { Position = v.Position, Normal = v.Normal, TexCoord = v.TexCoord })
                .ToArray());
        stages.SetMeshRenderLightingProperties(
            _crtMesh,
            new MeshRenderLightingPropertiesConfiguration
            {
                NumberOfActiveLights = 1,
                Shininess = 1f,
                SpecularColour = Vector3.Zero,
            },
            0f);
        stages.SetMeshRenderLights(
            _crtMesh,
            new[]
            {
                new MeshRenderLightConfiguration
                {
                    LightType = LightType.Directional,
                    Position = UnlitLightDirection,
                    Colour = new Vector3(1f, 1f, 1f),
                    AmbientCoefficient = 1f,
                    Attenuation = 0f,
                    ConeAngle = 0f,
                    ConeDirection = Vector3.Zero,
                },
            },
            0f);

        // graphics.js:1042-1045: lookAt (0, 0, 848) → origin, up Y; perspective 45°, 800/600, 0.1 to 1000.
        _cam3D = services.Cameras.CreateCamera3D(
            new Vector3(0f, 0f, (float)CrtLighting.CameraZ),
            Vector3.Zero,
            Vector3.UnitY,
            CrtCameraFovDegrees,
            800f / 600f,
            0.1f,
            1000f);
    }

    /// <summary>
    /// Sets the crtlit uniform block from the step's CRT parameters and the pp block from the step's colour effects,
    /// blend and base colour, and the combine block from the step's feedback blur and tint toggle.
    /// </summary>
    public void PreDrawing(IServices services, RenderState state)
    {
        services.Stages.SetCustomShaderUniformValues(_crtLit, CrtLitBlockName, CrtLitUniforms.From(state.Crt));
        services.Stages.SetCustomShaderUniformValues(_pp, PpBlockName, PpUniforms.From(state));
        services.Stages.SetCustomShaderUniformValues(_combine, CombineBlockName, CombineUniforms.From(state));
    }

    /// <summary>
    /// Queues every pass of <paramref name="plan"/> in order. <paramref name="waves"/> is the swDraw stage holding the
    /// <see cref="ShockwaveQuads"/>, drawn with the same world <paramref name="camera"/> as the world pass.
    /// </summary>
    public void Render(
        IRenderQueue q, PassPlan plan, IDrawStage world, IDrawStage gui, IDrawStage waves, ICamera2D camera)
    {
        foreach (var pass in plan.Passes)
        {
            switch (pass)
            {
                case RenderPass.ClearGradient _:
                    // graphics.js:1381-1415: grey .5, then the wave quads under the world camera (zoom included) into
                    // the 400×300 buffer.
                    q.ClearColour(_swGradRT, GradientGrey);
                    q.ClearDepth(_swGradRT);
                    q.Draw(waves, camera, _swGradRT);
                    break;
                case RenderPass.World _:
                    // graphics.js:130: OFF1 cleared black, a = 1.
                    q.ClearColour(_gameRT, Black);
                    q.ClearDepth(_gameRT);
                    q.Draw(world, camera, _gameRT);
                    break;
                case RenderPass.PostProcess pp:
                    // ppMax.frag:83-87: the gradient while a GAMEONLY wave is live (Params.w = 1); the white 1×1 stays
                    // the idle input (Params.w = 0 then).
                    q.CustomShader(_pp, _gameRT, pp.WithWave ? _swGradRT : _whitePixel, null, null, _ppRT);
                    break;
                case RenderPass.Combine combine:
                    // graphics.js:1654-1655 clears the alt framebuffer's colour and depth before the combine draw. The
                    // alt targets are created with autoClear false and nothing else clears their depth, so it is
                    // cleared here; colour is not (the full-screen combine overwrites every texel).
                    q.ClearDepth(Resolve(combine.Write));
                    q.CustomShader(_combine, _ppRT, Resolve(combine.Read), null, null, Resolve(combine.Write));
                    break;
                case RenderPass.CrtLit crtLit:
                    q.CustomShader(_crtLit, Resolve(crtLit.Source), _shadowMask, null, null, _crtLitRT);
                    break;
                case RenderPass.CrtMesh crtMesh:
                {
                    // graphics.js:1698-1699: the CRT target is cleared to (.05, .05, .05) first.
                    var target = Resolve(crtMesh.Target);
                    q.ClearColour(target, CrtBorder);
                    q.ClearDepth(target);
                    q.MeshRender(_crtMesh, _cam3D, _crtLitRT, target);
                    break;
                }

                case RenderPass.Gui guiPass:
                {
                    // graphics.js:1601: a depth clear, then the GUI over whatever is there.
                    var target = Resolve(guiPass.Target);
                    q.ClearDepth(target);
                    q.Draw(gui, camera, target);
                    break;
                }

                case RenderPass.ShockwaveOnly shockwave:
                    q.CustomShader(_swOnly, Resolve(shockwave.Source), _swGradRT, null, null, Resolve(shockwave.Target));
                    break;
                case RenderPass.Copy copy:
                    q.Copy(Resolve(copy.Source), Resolve(copy.Target));
                    break;
                default:
                    throw new NotSupportedException($"render pass {pass} is not handled");
            }
        }
    }

    private static ICustomShaderStage CreateShader(IStages stages, string name)
    {
        var uniforms = Shaders.Single(s => s.Name == name).Uniforms;
        return stages.CreateCustomShaderStage(name, AssetSourceEnum.Embedded, uniforms, BlendState.Override, true);
    }

    private IRenderTarget Resolve(PassTarget target) => target switch
    {
        PassTarget.GameRT => _gameRT,
        PassTarget.PpRT => _ppRT,
        PassTarget.Alt0 => _alt[0],
        PassTarget.Alt1 => _alt[1],
        PassTarget.CrtLitRT => _crtLitRT,
        PassTarget.SwAddRT => _swAddRT,
        PassTarget.SwGradRT => _swGradRT,
        PassTarget.OutRT => _outRT,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
    };
}
