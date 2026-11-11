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
