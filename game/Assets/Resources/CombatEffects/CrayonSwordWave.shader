Shader "TrickalFanGame/Crayon Sword Wave"
{
    // Boss-Pattern-1 sword wave (CrayonSwordWaveEffect). A sprite that hides only the part of itself that has gone
    // into a wall. The runtime casts parallel rays across the wave's width at launch; _WallDistance holds how far each
    // lane runs before a wall, measured from the wave's origin along its flight. Pixels past their lane's wall fade out
    // over a short edge, so the crescent breaks up against the wall instead of vanishing at once.
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #define WALL_LANES 17
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            // xy origin, zw unit flight direction.
            float4 _WaveFrame;
            // x across-offset of lane 0, y spacing between lanes, z softness of the cut edge.
            float4 _WaveLanes;
            float _WallDistance[WALL_LANES];
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; float2 world:TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                SetUpSpriteInstanceProperties();
                v.positionOS=UnityFlipSprite(v.positionOS,unity_SpriteProps.xy);
                Varyings o; float3 world=TransformObjectToWorld(v.positionOS);
                o.positionCS=TransformWorldToHClip(world); o.world=world.xy; o.uv=v.uv; o.color=v.color; return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half4 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*i.color;
                float2 offset=i.world-_WaveFrame.xy;
                float2 forward=_WaveFrame.zw;
                float along=dot(offset,forward);
                float across=dot(offset,float2(-forward.y,forward.x));
                float lane=clamp((across-_WaveLanes.x)/max(_WaveLanes.y,0.0001),0,WALL_LANES-1);
                int low=min((int)floor(lane),WALL_LANES-2);
                float allowed=lerp(_WallDistance[low],_WallDistance[low+1],lane-low);
                color.a*=saturate((allowed-along)/max(_WaveLanes.z,0.0001));
                clip(color.a-0.002);
                return color;
            }
            ENDHLSL
        }
    }
}
