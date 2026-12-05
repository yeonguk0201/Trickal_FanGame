Shader "TrickalFanGame/Codex Tempest Plasma"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Storm;
            CBUFFER_END
            struct Input { float3 positionOS : POSITION; float3 uv : TEXCOORD0; };
            struct Output { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }
            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(Hash(i), Hash(i+float2(1,0)), f.x),
                    lerp(Hash(i+float2(0,1)), Hash(i+1), f.x), f.y);
            }
            half4 Frag(Output i) : SV_Target
            {
                float t = _Storm.x;
                float2 p = i.uv.xy;
                float3 night = lerp(float3(.009,.018,.15),float3(.20,.067,.005),_Storm.z);
                float3 flame = lerp(float3(.035,.29,1),float3(1,.57,.025),_Storm.z);
                float3 ice = lerp(float3(.42,.92,1),float3(1,.94,.46),_Storm.z);
                float3 col;
                float a;
                if (i.uv.z < .5)
                {
                    float r = length(p);
                    float s, c;
                    sincos(t*1.6 + r*4.5,s,c);
                    float2 q = float2(c*p.x-s*p.y,s*p.x+c*p.y);
                    float n = Noise(q*6.2) * .65 + Noise(q*15.7+t*.6)*.35;
                    float arc = abs(r - .62 + .27*(n-.5));
                    float fire = exp2(-arc*24) * smoothstep(.16,.75,n);
                    float haze = (1-smoothstep(.24,.96,r+.21*(n-.5)));
                    a = haze*.74 + fire*.53;
                    col = lerp(night,flame,n*.60 + fire*.4)*a + ice*(fire*1.35 + .23*haze*n);
                }
                else
                {
                    float h = p.y;
                    float x = p.x;
                    float v = h + .09*sqrt(saturate(1-x*x)) - x*.095;
                    float2 q = float2(x*2.7+t*2.6, v*18-t*3.3);
                    float n = Noise(q)*.60 + Noise(q*2.7)*.26 + Noise(q*6.3)*.14;
                    float f = sin(v*43 + t*5 + n*4 + x*1.6);
                    float crest = smoothstep(.51,.95,f)*smoothstep(.36,.76,n);
                    float edge = 1-smoothstep(.54,1.02,abs(x)+.38*(.48-n));
                    float fade = smoothstep(0,.075,h)*(1-smoothstep(.79,1.0,h));
                    float mask = edge * fade;
                    if (i.uv.z < 1.5)
                    {
                        a = mask * (.66+.31*n);
                        col = lerp(night,flame,n*n)*a + ice*crest*mask*.60;
                    }
                    else
                    {
                        float flash = mask * crest;
                        a = flash*.32;
                        col = (ice*.77 + .36)*flash + flame*mask*.065*n;
                    }
                    // _Storm.w: see-through while the player stands behind the column.
                    col *= _Storm.w;
                    a *= _Storm.w;
                }
                return half4(col,saturate(a))*_Storm.y;
            }
            ENDHLSL
        }
    }
}
