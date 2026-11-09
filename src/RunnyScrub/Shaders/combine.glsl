#version 450

// "combine" stand-in (T4): outputs the new frame only. The real 8-tap frame-feedback blur of combine.frag:26-77 is T5.
// Previous is alt[1 - i], the last frame's output. Bindings as the yak2d CustomShader sample: texture description n
// is set n, sampler at binding 0, texture at binding 1.

layout(set = 0, binding = 0) uniform sampler Sampler_Source;
layout(set = 0, binding = 1) uniform texture2D Texture_Source;

layout(set = 1, binding = 0) uniform sampler Sampler_Previous;
layout(set = 1, binding = 1) uniform texture2D Texture_Previous;

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

void main()
{
    // yak2d binds CustomShader inputs with a Wrap sampler only; the JS buffers are CLAMP_TO_EDGE.
    vec2 uv = clamp(FTex, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));
    vec4 current = texture(sampler2D(Texture_Source, Sampler_Source), uv);
    // Sampled with weight 0 so the Previous binding stays in use until T5 brings the feedback maths.
    vec4 previous = texture(sampler2D(Texture_Previous, Sampler_Previous), uv);
    fragColor = current + (0.0 * previous);
}
