#version 450

// "crtlit": the exact crt_blinnphong.frag:32-76 maths (with crt.vert:17-20 and the CRT matrices of
// graphics.js:1042-1046) per texel over the flat image. Each texture coordinate maps to exactly one point of runny's
// CRT mesh, so the JS's varyings are recomputed analytically here; the unlit MeshRender pass then only warps the
// result. The CPU twin is RunnyScrub.Graphics.CrtLighting (Intensity, MaskTexCoord, Shade) with
// RunnyScrub.Graphics.CrtMesh.Surface: same formulas, kept in step by CrtLitUniforms.From.
// Bindings as the yak2d CustomShader resource layout: description n is set n; a texture has the texture at binding 0
// and its sampler at binding 1; the data block is binding 0. std140: eight vec4s, 128 bytes.

layout(set = 0, binding = 0) uniform texture2D Texture_Source;
layout(set = 0, binding = 1) uniform sampler Sampler_Source;

layout(set = 1, binding = 0) uniform texture2D Texture_ShadowMask;
layout(set = 1, binding = 1) uniform sampler Sampler_ShadowMask;

layout(set = 2, binding = 0) uniform CrtLit
{
    vec4 LightPosition;   // xyz: uPointLightPosition (-400, 300, 1000)
    vec4 LightColour;     // rgb: uPointLightColour
    vec4 AmbientColour;   // rgb: uAmbientColour
    vec4 CameraPosition;  // xyz: uCameraPosition (0, 0, 848)
    vec4 Params;          // brightness scalar, shadow mask intensity, 1 / shadow mask size scalar, specular shininess
    vec4 Toggles;         // shadow mask, brightness, lighting (> 0.5 = on), unused
    vec4 Mesh;            // half angular range, angular range, corner radius, depth
    vec4 Scale;           // x scalar, y scalar, canvas width 800, canvas height 600
};

layout(location = 0) in vec2 FTex;
layout(location = 0) out vec4 fragColor;

// crt_blinnphong.frag:8-9
const float tcSmScalar_x = 800.0 / 64.0;
const float tcSmScalar_y = 600.0 / 16.0;

const float HalfPi = 1.5707963267948966;

void main()
{
    // yak2d binds CustomShader inputs with a Wrap sampler only; the JS buffers are CLAMP_TO_EDGE.
    vec2 uv = clamp(FTex, vec2(0.5 / 800.0, 0.5 / 600.0), vec2(1.0 - 0.5 / 800.0, 1.0 - 0.5 / 600.0));

    // frag:33. FTex follows the texture's memory rows: it is top-down (v = 0 is the image's top row, which the JS
    // samples at vTexCoord.y = 1) only when YAK2D_TEXTURE_ROWS_BOTTOM_UP is 0 (Vulkan), and bottom-up when it is 1
    // (OpenGL). The source is a render target stored the same way, so it is sampled at uv from FTex on both.
    vec4 col = texture(sampler2D(Texture_Source, Sampler_Source), uv);

    // The top-down screen v (0 = the top row) on both APIs, for the mask and the lighting below.
    float vDown = FTex.y;
#if YAK2D_TEXTURE_ROWS_BOTTOM_UP
    vDown = 1.0 - FTex.y;
#endif

    // frag:36-38: brighten.
    if (Toggles.y > 0.5)
    {
        col *= Params.x;
    }

    // frag:41-45: shadow mask, at the JS's tiled coordinate (bottom-up vTexCoord.y = 1 - v). The JS uploads the mask
    // with UNPACK_FLIP_Y_WEBGL (graphics.js:357). When YAK2D_TEXTURE_ROWS_BOTTOM_UP is 0 the file-loaded mask is
    // stored top-down, so flip the mask v to hit the same PNG row; when it is 1 (OpenGL) the mask is stored bottom-up
    // too and needs no flip. The mask is 64x16 POT: it tiles (Wrap), so its coordinate is not clamped (Q19 withdrawn).
    if (Toggles.x > 0.5)
    {
        float vGl = 1.0 - vDown;
        vec2 maskTex = Params.z * vec2(FTex.x * tcSmScalar_x, vGl * tcSmScalar_y);
#if !YAK2D_TEXTURE_ROWS_BOTTOM_UP
        maskTex.y = 1.0 - maskTex.y;
#endif
        float neg = 1.0 - Params.y;
        col *= neg;
        col += Params.y * texture(sampler2D(Texture_ShadowMask, Sampler_ShadowMask), maskTex);
    }

    // frag:50-75: per pixel lighting.
    if (Toggles.z > 0.5)
    {
        // The mesh point for this texture coordinate (graphics.js:1970-1986): u is the corner-remapped frac_x.
        float H = -Mesh.x + (FTex.x * Mesh.y);
        float V = HalfPi - Mesh.x + (vDown * Mesh.y);
        float sinV = sin(V);
        vec3 surface = vec3(sinV * sin(H) * Scale.x, cos(V) * Scale.y, sinV * cos(H) * Mesh.w);

        // crt.vert:19: lookAt from (0, 0, 848) to the origin (a translation) times scale(800, 600, 1).
        vec3 vPosition = vec3(Scale.z * surface.x, Scale.w * surface.y, surface.z - CameraPosition.z);

        // crt.vert:18: uN = toInverseMat3(MV) = diag(1/800, 1/600, 1), applied to the normalised vertex normal.
        vec3 N = normalize(vec3(surface.x / Scale.z, surface.y / Scale.w, surface.z));

        // frag:55-69. V uses the camera position against the view-space position (graphics.js:1733): the JS's mixed
        // spaces, copied literally.
        vec3 L = normalize(LightPosition.xyz - vPosition);
        float LdotN = max(dot(L, N), 0.0);
        vec3 Vd = normalize(CameraPosition.xyz - vPosition);
        vec3 Hv = normalize(L + Vd);
        float NdotH = max(dot(N, Hv), 0.0);

        vec3 I = AmbientColour.rgb +
                 (LightColour.rgb * LdotN) +
                 (pow(NdotH, Params.w) * LightColour.rgb);

        // frag:71
        fragColor = vec4(col.rgb * I, col.a);
    }
    else
    {
        fragColor = col;
    }
}
