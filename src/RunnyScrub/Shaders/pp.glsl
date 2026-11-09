#version 450

// "pp" stand-in (T4): a pass-through of gameRT into ppRT. The real ppMax subset (colour effects, transition, base
// colour, pixellate, GAMEONLY shockwave) is T5/T7. Bindings as the yak2d CustomShader sample: texture description n
// is set n, sampler at binding 0, texture at binding 1.

layout(set = 0, binding = 0) uniform sampler Sampler_Source;
layout(set = 0, binding = 1) uniform texture2D Texture_Source;

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

void main()
{
    // yak2d binds CustomShader inputs with a Wrap sampler only; the JS buffers are CLAMP_TO_EDGE.
    vec2 uv = clamp(FTex, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));
    fragColor = texture(sampler2D(Texture_Source, Sampler_Source), uv);
}
