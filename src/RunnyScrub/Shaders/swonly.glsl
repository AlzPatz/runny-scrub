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
    // The JS adds in GL's bottom-up texture space: += when the rows are bottom-up (YAK2D_TEXTURE_ROWS_BOTTOM_UP 1),
    // negated when FTex is top-down (0).
#if YAK2D_TEXTURE_ROWS_BOTTOM_UP
    uv.y += ((d.y * 2.0) - 1.0) * 0.01;
#else
    uv.y -= ((d.y * 2.0) - 1.0) * 0.01;
#endif
    // +-0.01 is 8 px past the edge with the Wrap sampler: clamp the displaced uv with the 800x600 half texel.
    uv = clamp(uv, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));
    fragColor = texture(sampler2D(Texture_Source, Sampler_Source), uv);
}
