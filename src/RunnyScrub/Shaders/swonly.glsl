#version 450

// "swonly" stand-in (T4): outputs Source only. The ALL-mode shockwave displacement of shockwaveonly.frag
// (uv += (gradient.bg * 2 - 1) * 0.01, y negated for the top-down FTex) is T7. Gradient is the 400x300 swGradRT.
// Bindings as the yak2d CustomShader sample: texture description n is set n, sampler at binding 0, texture at
// binding 1.

layout(set = 0, binding = 0) uniform sampler Sampler_Source;
layout(set = 0, binding = 1) uniform texture2D Texture_Source;

layout(set = 1, binding = 0) uniform sampler Sampler_Gradient;
layout(set = 1, binding = 1) uniform texture2D Texture_Gradient;

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

void main()
{
    // yak2d binds CustomShader inputs with a Wrap sampler only; the JS buffers are CLAMP_TO_EDGE.
    vec2 uv = clamp(FTex, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));
    // The gradient buffer is 400x300: clamped with its own size.
    vec2 gradUv = clamp(FTex, vec2(0.5 / 400.0, 0.5 / 300.0), vec2(1.0 - 0.5 / 400.0, 1.0 - 0.5 / 300.0));
    vec4 source = texture(sampler2D(Texture_Source, Sampler_Source), uv);
    // Sampled with weight 0 so the Gradient binding stays in use until T7 brings the displacement.
    vec4 gradient = texture(sampler2D(Texture_Gradient, Sampler_Gradient), gradUv);
    fragColor = source + (0.0 * gradient);
}
