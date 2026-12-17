Shader "CheeseCat/Biscuit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Painted ("Vertex pigment", Float) = 0
        _Flame ("Hearth", Float) = 0
        _Floor ("Receives footsteps", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half _Painted, _Flame, _Floor;
            float4 _Baker, _Customer, _Work;
            float _Clock;
            struct Vertex {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };
            struct Surface {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half3 pigment : TEXCOORD3;
            };
            Surface vert(Vertex v)
            {
                Surface o;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                float h = max(0.0, w.y - .71) * _Flame;
                w.x += h * .14 * sin(_Clock * 5.4 + w.x * 17.);
                w.y += h * .13 * sin(_Clock * 7.3 + w.x * 20.);
                o.world = w;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.pigment = lerp(half3(1,1,1), LinearToGammaSpace(v.color.rgb), _Painted);
                o.uv = v.uv;
                return o;
            }

            half pool(float2 delta, float2 spread)
            {
                float2 d = delta * spread;
                return exp2(-dot(d,d));
            }
            half contact(float2 p, float4 feet)
            {
                float2 d = p - feet.xy;
                return feet.w * (.31 * pool(d, float2(3.45,5.6))
                    + .14 * pool(d - float2(-.18,-.19), float2(1.7,2.6)));
            }
            half4 frag(Surface i) : SV_Target
            {
                half3 paint = tex2Dbias(_MainTex, float4(i.uv,0,-1.65)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                paint = LinearToGammaSpace(paint);
                #endif
                paint *= i.pigment;
                half3 n = normalize(i.normal);
                half3 v = normalize(UNITY_MATRIX_V[2].xyz);
                half sun = saturate(dot(n, normalize(half3(.52,.78,.50))) * .50 + .48);
                half rim = saturate(dot(n, normalize(half3(-.51,.4,-.7))));
                half3 light = lerp(half3(.72,.57,.60), half3(1.07,1.015,.975), sun);
                light += half3(.075,.067,.038) * saturate(n.y);
                half3 col = paint * light;
                col += half3(.40,.31,.21) * pow(1. - saturate(dot(n,v)),2.5) * rim;
                col += half3(.039,.034,.026) * pow(saturate(dot(normalize(v+half3(.6,.9,.6)),n)),7.);
                float3 fire = i.world - float3(.243, .98, -1.04);
                float warmth = (.83+.064*sin(_Clock*6.)+.037*sin(_Clock*9.4)+.26*_Work.x)
                    * exp2(-dot(fire,fire)*2.1);
                col += warmth * half3(.64,.246,.048);
                col = lerp(col, paint * 1.14 + half3(.14,.028,.01), _Flame);
                if (_Floor > .5)
                {
                    half ink = contact(i.world.xz, _Baker) + contact(i.world.xz, _Customer);
                    ink += .19 * pool(i.world.xz - float2(3.775,-1.108),float2(2.34,3.39));
                    ink += .16 * pool(i.world.xz - float2(4.46,-.34),float2(1.35,2.07));
                    ink += .18 * pool(i.world.xz - float2(4.38,1.048),float2(2.1,3.5));
                    col *= 1. - saturate(ink) * half3(.83,1.,1.05);
                }
                else col *= lerp(.78,1.,smoothstep(.0,.134,i.world.y));
                half2 q = (i.pos.xy / _ScreenParams.xy - .5);
                col *= 1. - .12 * dot(q,q);
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(max(0.,col));
                #endif
                return half4(col, 1);
            }
            ENDCG
        }
    }
}
