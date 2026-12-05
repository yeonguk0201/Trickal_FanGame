Shader "TrickalFanGame/Crayon Shockwave Light"
{
    Properties { [HideInInspector] _DestinationBlend ("Destination blend", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend One [_DestinationBlend]
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float2 edge : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 edge : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.edge = input.edge;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Fade inside the edge by one pixel without emitting in front of the blade.
                float pixel = max(fwidth(input.edge.x) * 1.25, 0.0001);
                float age = max(0.0, input.edge.y);
                float decay = exp2(-2.8 * age) * (1.0 - smoothstep(0.59, 1.0, age));
                half opacity = input.color.a * saturate(input.edge.x / pixel) * decay;
                return half4(input.color.rgb * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
