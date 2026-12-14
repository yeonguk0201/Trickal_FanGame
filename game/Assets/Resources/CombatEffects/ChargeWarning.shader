Shader "TrickalFanGame/Charge Warning"
{
    Properties { [PerRendererData] _MainTex ("Arrow", 2D) = "white" {} }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Attributes { float3 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes v)
            { Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS); o.uv=v.uv; return o; }
            half4 Frag(Varyings i):SV_Target
            {
                // One group of three advances together, followed by a gap before the next group.
                float group=frac((i.uv.x-_Time.y*0.21+0.266667)/1.5)*1.5-0.266667;
                float chevron=group*3+abs(i.uv.y-0.5)*1.6;
                float cycle=frac(chevron);
                half arrow=smoothstep(0.20,0.22,cycle)*(1-smoothstep(0.78,0.80,cycle));
                arrow*=step(0.0,chevron)*step(chevron,3.0);
                float tip=1-saturate((i.uv.x-0.87)/0.13);
                // Distance in from the band's edge, the slanted tip included.
                float edge=min(i.uv.y,1-i.uv.y)-0.5*(1-tip);
                clip(edge);
                // 2026-12-14 (user: "colours too plain"): a band that warms from deep red to orange toward the tip,
                // a hot gold rim with an inner glow, and chevrons with a white-gold core that fade to red at their
                // edges. The front chevron of each group burns brightest and the whole arrow shimmers forward.
                half along=saturate(i.uv.x);
                half rimLine=1-smoothstep(0.03,0.055,edge);
                half rimGlow=exp(-edge*16)*0.4;
                half3 bandColor=lerp(half3(0.5,0.04,0.08),half3(1,0.36,0.06),along);
                bandColor=lerp(bandColor,half3(1,0.78,0.32),saturate(rimLine+rimGlow*0.6));
                half bandAlpha=saturate(lerp(0.16,0.3,along)+rimLine*0.6+rimGlow*0.5);
                half core=saturate(1-abs(cycle-0.5)/0.3);
                core*=core;
                half front=step(2.0,chevron);
                half shimmer=0.82+0.18*sin(_Time.y*14-i.uv.x*7);
                half3 arrowColor=lerp(half3(1,0.08,0.04),half3(1,0.93,0.62),core*lerp(0.55,1,front));
                arrow*=lerp(0.72,0.95,front)*shimmer;
                half alpha=arrow+bandAlpha*(1-arrow);
                half3 color=(arrowColor*arrow+bandColor*bandAlpha*(1-arrow))/max(alpha,0.001);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
