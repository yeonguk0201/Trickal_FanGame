Shader "TrickalFanGame/Connected Room"
{
    Properties
    {
        _StoneTurn ("Painted stone turn", 2D) = "white" {}
        [PerRendererData] _MainTex ("Room master", 2D) = "white" {}
        [PerRendererData] _PatchRegion ("Registered atlas region", Vector) = (0,0,1,1)
        [PerRendererData] _TextureRepeat ("Native texture scale and edge blend", Vector) = (1,1,0.02,0.02)
        [PerRendererData] _ForegroundCutoff ("Foreground upper edge", Float) = 1
        [PerRendererData] _ForegroundMask ("Transparent wall silhouette", 2D) = "white" {}
        [PerRendererData] _UseForegroundMask ("Use wall silhouette", Float) = 0
        [PerRendererData] _DoorBaseTex ("Original door surroundings", 2D) = "white" {}
        [PerRendererData] _UseDoorBase ("Blend special doorway joints", Float) = 0
        [PerRendererData] _TileOffset ("Continuous tiling phase (xy) and on (z)", Vector) = (0,0,0,0)
        [PerRendererData] _SourceRegion ("Continuous tiling source region", Vector) = (0,0,1,1)
        [PerRendererData] _EdgeFade ("Fade (or, negative, cut) widths at left, bottom, right, top", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            TEXTURE2D(_StoneTurn);
            SAMPLER(sampler_StoneTurn);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_ForegroundMask);
            SAMPLER(sampler_ForegroundMask);
            TEXTURE2D(_DoorBaseTex);
            SAMPLER(sampler_DoorBaseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _PatchRegion;
                float4 _TextureRepeat;
                float _ForegroundCutoff;
                float _UseForegroundMask;
                float _UseDoorBase;
                float4 _TileOffset;
                float4 _SourceRegion;
                float4 _EdgeFade;
            CBUFFER_END
            float2 Mirror(float2 t) { return 1 - abs(frac(t * 0.5) * 2 - 1); }
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input) {
                Varyings output; output.positionCS = TransformObjectToHClip(input.positionOS); output.uv = input.uv; return output; }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 local = saturate((input.uv - _PatchRegion.xy) / _PatchRegion.zw);
                // Measure both elbow orientations from the horizontal join in master pixels.
                if (_TileOffset.z > 1.5) {
                    bool upper = _TileOffset.y > 0.5;
                    float x = (_TileOffset.x > 0.5 ? 1 - local.x : local.x) * 170;
                    float y = (1 - local.y) * (upper ? 190 : 221) - (upper ? 26 : 64);
                    bool rightUpright = upper && _TileOffset.x < 0.5;
                    if (rightUpright)
                        x -= 2.4 * smoothstep(62, 110, x) * (1 - smoothstep(12, 67, y));
                    float2 corner = float2((upper ? 128 : 132) - x, upper ? 126 - y : y);
                    float radius = 32;
                    float rim = radius - length(max(radius - corner, 0));
                    if (upper) {
                        // Painted 352 px corner tile. Feather the two joins into the original wall strips.
                        float2 uv = float2(336 - 2.37 * x, 337 - 2.37 * y) / 352;
                        if (rightUpright && uv.y > 0.99) uv.y = 1.98 - uv.y;
                        half4 painted = SAMPLE_TEXTURE2D(_StoneTurn, sampler_StoneTurn, saturate(uv));
                        float joinWeight = smoothstep(-24, 0, y) * smoothstep(0, 16, x);
                        if (rightUpright) {
                            // The crop stops just above the bend. Keep the upright's own
                            // leaves and shading until the painted pixels are in bounds.
                            float masonry = smoothstep(82, 101, x);
                            joinWeight = smoothstep(lerp(-25, -5, masonry), lerp(-14, 40, masonry), y) * smoothstep(0, 16, x);
                            joinWeight *= lerp(smoothstep(11, 18, x), 1, smoothstep(-1, 4, y));
                        }
                        float shade = 0.51 * (1 - smoothstep(0, 36, -rim));
                        float coverage = smoothstep(-9, -2, rim);
                        painted.rgb = lerp(half3(0.018, 0.075, 0.012), painted.rgb, coverage);
                        painted.a = joinWeight * lerp(shade, 1, coverage);
                        return painted;
                    }
                    // Lower turn, sampled from its own 416 px painting. The foreground
                    // follows the hedge around the corner without painting grass over actors.
                    float2 turnUV = float2(12 + 2.37 * x, 396 - 2.37 * y) / 416;
                    if (_TileOffset.x > 0.5) {
                        // Left-hand return has its own pale masonry and a continuous daisy at the foot.
                        float inset = 14 * smoothstep(56, 126, x) * (1 - smoothstep(71, 132, y));
                        turnUV = float2(356 - 2.37 * x - inset, 393 - 2.37 * y) / 416;
                    }
                    half4 elbow = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(turnUV));
                    if (_TileOffset.z > 2.5) {
                        elbow.a = smoothstep(0, 2, rim) * smoothstep(0, lerp(22, 12, smoothstep(55, 80, y)), x) * (1 - smoothstep(128, 150, y + 32 * smoothstep(47, 59, x)));
                        return elbow;
                    }
                    elbow.a = smoothstep(-6, -1, rim) * smoothstep(0, 22, x) * (1 - smoothstep(95, 119, y));
                    // Painted contact shade on the grass. Crossfade where the straight walls
                    // already supply their own shadows, keeping the empty quadrant clear.
                    float shade = (1 - smoothstep(0, 36, -rim)) * 0.47
                        + (1 - smoothstep(0, 8, -rim)) * 0.17;
                    shade *= smoothstep(30, 79, x) * (1 - smoothstep(45, 105, y));
                    float under = shade * (1 - elbow.a);
                    elbow.rgb = (elbow.rgb * elbow.a + half3(0.018, 0.075, 0.012) * under) / max(0.0001, elbow.a + under);
                    elbow.a += under;
                    return elbow;
                }
                if (_TileOffset.z > 0.5) {
                    // Continuous tiling (multi-cell floors): neighbouring quads share one mirrored pattern, phased
                    // by their offset, with no stretched joint blend at the quad edges.
                    // A second, rescaled phase covers the first one's mirror axes so no symmetric seam shows.
                    float2 t = _TileOffset.xy + local * _TextureRepeat.xy;
                    half4 first = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, _SourceRegion.xy + Mirror(t) * _SourceRegion.zw);
                    half4 second = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex,
                        _SourceRegion.xy + Mirror(t * 0.83 + float2(0.37, 0.61)) * _SourceRegion.zw);
                    float2 axis = 1 - abs(frac(t) - 0.5) * 2;
                    half4 floorPixel = lerp(first, second, smoothstep(0.55, 0.95, max(axis.x, axis.y)));
                    floorPixel.a = 1;
                    return floorPixel;
                }
                clip(_ForegroundCutoff - local.y);
                float2 reflected = 1 - abs(frac(local * _TextureRepeat.xy * 0.5) * 2 - 1);
                float2 edge = min(local, 1 - local);
                float2 blend = smoothstep(0, _TextureRepeat.zw / _TextureRepeat.xy, edge);
                // Blend sampled colors, not distant UV coordinates: UV interpolation creates
                // a compressed streak across the atlas near the registered joints.
                half4 original = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 repeated = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, _PatchRegion.xy + reflected * _PatchRegion.zw);
                half4 pixel = lerp(original, repeated, min(blend.x, blend.y));
                if (_UseDoorBase > 0.5) {
                    // Generated variants can slightly change surrounding grass/stone colors.
                    // Register their perimeter to the original patch, leaving the gate center intact.
                    // Use a narrow exterior blend so projecting crowns/horns stay fully visible.
                    float xBand = _PatchRegion.x < 0.2 ? (local.x < 0.5 ? 2 : 32) :
                        _PatchRegion.x > 0.8 ? (local.x > 0.5 ? 2 : 32) : 12;
                    float yBand = _PatchRegion.y < 0.05 ? (local.y < 0.5 ? 2 : 12) :
                        _PatchRegion.y > 0.75 ? (local.y > 0.5 ? 2 : 12) : 12;
                    float2 joint = smoothstep(0, float2(xBand, yBand) / (_PatchRegion.zw * float2(1672, 941)), edge);
                    half4 basePixel = SAMPLE_TEXTURE2D(_DoorBaseTex, sampler_DoorBaseTex, input.uv);
                    pixel = lerp(basePixel, pixel, min(joint.x, joint.y));
                }
                if (_UseForegroundMask > 0.5) {
                    half maskOriginal = SAMPLE_TEXTURE2D(_ForegroundMask, sampler_ForegroundMask, input.uv).a;
                    half maskRepeated = SAMPLE_TEXTURE2D(_ForegroundMask, sampler_ForegroundMask,
                        _PatchRegion.xy + reflected * _PatchRegion.zw).a;
                    pixel.a *= lerp(maskOriginal, maskRepeated, min(blend.x, blend.y));
                }
                // Suppress low-alpha masking remnants and saturated key-color speckles.
                clip(pixel.a - 0.25h);
                if (pixel.g > 0.85h && pixel.r < 0.35h && pixel.b < 0.25h) discard;
                // Keep shaded ruby-red treasure gems; reject only near-pure red key-color remnants.
                if (pixel.r > 0.97h && pixel.g < 0.05h && pixel.b < 0.05h) discard;
                float2 fadeLow = smoothstep(0, max(_EdgeFade.xy, 1e-5), local);
                float2 fadeHigh = smoothstep(0, max(_EdgeFade.zw, 1e-5), 1 - local);
                float2 fade = lerp(1, fadeLow, step(1e-5, _EdgeFade.xy)) *
                    lerp(1, fadeHigh, step(1e-5, _EdgeFade.zw));
                // A convex corner meets two walls. Only the grass between them may dissolve.
                bool cornerPatch = _PatchRegion.z < 0.15 && (_PatchRegion.y < 0.05 || _PatchRegion.y > 0.75);
                pixel.a *= cornerPatch && any(_EdgeFade.xz > 0) && any(_EdgeFade.yw > 0) ? max(fade.x, fade.y) : fade.x * fade.y;
                return pixel;
            }
            ENDHLSL
        }
    }
}
