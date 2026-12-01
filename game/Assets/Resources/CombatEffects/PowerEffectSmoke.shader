Shader "TrickalFanGame/Power Effect Smoke"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        // Each pixel is drawn once: the first (topmost) tone wins and the rest are masked, so overlapping
        // puffs keep one even opacity instead of stacking.
        Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp NotEqual Pass Replace }
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; };

            Varyings Vert(Attributes vertex)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(vertex.positionOS);
                output.color = vertex.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return input.color; }
            ENDHLSL
        }
    }
}
