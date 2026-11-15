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
    // Pixellate (ppMax.frag:104-111). The GL grid is anchored bottom-left. When YAK2D_TEXTURE_ROWS_BOTTOM_UP is 1 the
    // uv is already bottom-up: snap on v. When it is 0 FTex is top-down: snap on 1 - v and flip back. dx, dy only
    // inside the branch (Splash passes divisions 0 with pixellate off).
    if (effects.w > 0.5)
    {
        float dx = 1.0 / Params.y;
        float dy = 1.0 / Params.z;
#if YAK2D_TEXTURE_ROWS_BOTTOM_UP
        float vGl = uv.y;
#else
        float vGl = 1.0 - uv.y;
#endif
        int sx = int(uv.x / dx);
        int sy = int(vGl / dy);
#if YAK2D_TEXTURE_ROWS_BOTTOM_UP
        uv = vec2(float(sx) * dx, float(sy) * dy);
#else
        uv = vec2(float(sx) * dx, 1.0 - float(sy) * dy);
#endif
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
    // The JS adds y in bottom-up texture space: += when the rows are bottom-up (YAK2D_TEXTURE_ROWS_BOTTOM_UP 1), negated
    // when FTex is top-down (0; effects-fit section 1). CPU twin (top-down): RunnyScrub.Graphics.ShockwaveMath. The
    // displaced uv is clamped inside shade, after the pixellate snap.
    if (Params.w > 0.5)
    {
        // The gradient buffer is 400x300: clamped with its own half texel.
        vec2 clamped = clamp(FTex, vec2(0.5 / 400.0, 0.5 / 300.0), vec2(1.0 - 0.5 / 400.0, 1.0 - 0.5 / 300.0));
        vec2 d = texture(sampler2D(Texture_Wave, Sampler_Wave), clamped).bg;
        uv.x += ((d.x * 2.0) - 1.0) * 0.01;
#if YAK2D_TEXTURE_ROWS_BOTTOM_UP
        uv.y += ((d.y * 2.0) - 1.0) * 0.01;
#else
        uv.y -= ((d.y * 2.0) - 1.0) * 0.01;
#endif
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
