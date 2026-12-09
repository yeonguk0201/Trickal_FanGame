Shader "Trickal/Luck Room Atmosphere"
{
    Properties
    {
        [PerRendererData] _MainTex ("Closed", 2D) = "white" {}
        _OpenMap ("Open", 2D) = "white" {}
        _WallMask ("South wall mask", 2D) = "white" {}
        _Doors ("Left Right Up Down", Vector) = (0,0,0,0)
        _Pond ("Pond", Float) = 0
        _Air ("Overlay", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _OpenMap, _WallMask;
            float4 _Doors;
            float _Air, _Pond;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            float hash21(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float mist(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash21(i), hash21(i+float2(1,0)), f.x),
                    lerp(hash21(i+float2(0,1)), hash21(i+1), f.x), f.y);
            }
            float motes(float2 p, float t, float radius)
            {
                float2 cell = floor(p);
                float seed = hash21(cell);
                float2 center = .17 + .66 * float2(seed, hash21(cell+17));
                center.x += .08 * sin(t + seed*40);
                float d = length(frac(p)-center);
                return (1-smoothstep(0,radius,d)) * (.55+.45*sin(t*1.3+seed*60));
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv, p = uv-.5;
                // Door atlas regions follow RoomDoorDirection (left, right, up, down).
                float side = (1-smoothstep(.14,.17,abs(p.y))) * smoothstep(.32,.35,abs(p.x));
                float endWall = (1-smoothstep(.09,.11,abs(p.x))) * smoothstep(.27,.31,abs(p.y));
                float mask = side * (p.x<0 ? _Doors.x : _Doors.y)
                           + endWall * (p.y>0 ? _Doors.z : _Doors.w);
                half4 art = lerp(tex2D(_MainTex,uv),tex2D(_OpenMap,uv),mask);
                float t = _Time.y;
                float2 world = p * float2(16,9);
                float edge = smoothstep(.1,.57,length(p*float2(1.15,1)));
                float pool = 1-smoothstep(.35,1.75,length(world*float2(.62,1.25)));
                // Follow the entire painted foreground, including the closed door.
                float front = 0;
                if (_Air > .5 && uv.y < .27)
                {
                    float y = (1-uv.y) * lerp(941,942,_Pond);
                    float4 coverage = tex2D(_WallMask, float2(uv.x,(y-690)/160));
                    float2 pair = lerp(coverage.rg,coverage.ba,_Pond);
                    float dx = abs(p.x * 1670);
                    float lintel = 827 + .012 * dx * dx;
                    float tunnel = _Doors.w * smoothstep(lintel-1,lintel+1,y);
                    front = lerp(pair.x,pair.y,mask) * (1-tunnel);
                }
                if (_Air < .5 || front > 0)
                {
                    if (_Pond > .5)
                        art.rgb *= 1 - edge * float3(.43,.34,.27) + pool * (.12+.025*sin(t*1.4));
                    else
                    {
                        float falloff = smoothstep(.4,5.6,length(world*float2(.88,1.25)));
                        art.rgb *= lerp(float3(.96,.92,.88),float3(.25,.25,.31),falloff)
                                 + pool*.09;
                    }
                    if (_Air < .5) return art;
                }
                float h = saturate(p.y*2);
                float width = lerp(1.62,.32,h);
                float x = world.x + .045*sin(t*.54+h*2);
                float cone = (1-smoothstep(.38,1.1,abs(x)/width)) *
                    smoothstep(-.065,.035,p.y) * (1-smoothstep(.41,.5,p.y));
                float rays = .85+.15*sin(9*x/width+t*.43);
                float alpha;
                half3 tint;
                if (_Pond > .5)
                {
                    float dust = motes(world*3-float2(.035,.26)*t,t,.054);
                    alpha = cone*rays*(.14+.11*h) + pool*.065 + dust*saturate(cone+pool)*.85;
                    tint = half3(1,.99,.77);
                }
                else
                {
                    float2 flow = world*float2(.29,1.75)-float2(.32,.045)*t;
                    flow.y += .48*sin(flow.x*1.7+t*.31);
                    float veil = mist(flow)*.68 + mist(flow*2.3+t*.06)*.32;
                    float dust = motes(world*3.7-float2(2.3,.16)*t,t,.036);
                    alpha = (.085*smoothstep(.34,.88,veil)+.28*dust)*(1-edge*.75)
                          + cone*rays*(.085+.045*h) + pool*(.04+.008*sin(t*.83));
                    tint = half3(1,.83,.56);
                }
                float fog = saturate(alpha) * art.a;
                float cover = front * art.a * (1-fog);
                float opacity = fog + cover;
                return half4((tint*fog + art.rgb*cover) / max(opacity, .00001), opacity);
            }
            ENDCG
        }
    }
}
