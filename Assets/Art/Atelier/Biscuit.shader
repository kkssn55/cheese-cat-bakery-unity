Shader "CheeseCat/Biscuit"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Painted ("Vertex pigment", Float) = 0
        _Sun ("Window light", 2D) = "black" {}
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
            // Never evaluate the flame, contact shadows or silhouette pass
            // on every cat and furnishing. Runtime materials select one mode.
            #pragma multi_compile_local _ BAKE_FLOOR BAKE_FIRE BAKE_SHADOW
            #pragma multi_compile_local _ BAKE_PLAIN
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Sun;
            half _Painted;
            float4 _Baker, _Customer, _Next, _Last, _Work;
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
                #ifdef BAKE_SHADOW
                    // Project the imported furniture on the shop floor once.
                    UNITY_INITIALIZE_OUTPUT(Surface, o);
                    float2 uv = (w.xz + w.y * float2(-.31, .41)) / float2(10., 5.);
                    #if UNITY_UV_STARTS_AT_TOP
                        uv.y = -uv.y;
                    #endif
                    o.pos = float4(uv, .5, 1.);
                #else
                    #ifdef BAKE_FIRE
                        float h = max(0.0, w.y - .71);
                        w.x += h * .14 * sin(_Work.z * 5.4 + w.x * 17.);
                        w.y += h * .13 * sin(_Work.z * 7.3 + w.x * 20.);
                    #endif
                    o.world = w;
                    o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                    o.normal = UnityObjectToWorldNormal(v.normal);
                    o.pigment = half3(1,1,1);
                    if (_Painted > .5) o.pigment = LinearToGammaSpace(v.color.rgb);
                    o.uv = v.uv;
                #endif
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
                #ifdef BAKE_SHADOW
                    return 1;
                #else
                #ifdef BAKE_PLAIN
                    half3 paint = i.pigment;
                #else
                    half3 paint = tex2Dbias(_MainTex, float4(i.uv,0,-1.65)).rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        paint = LinearToGammaSpace(paint);
                    #endif
                    paint *= i.pigment;
                #endif
                #ifdef BAKE_FIRE
                    half3 col = paint * 1.14 + half3(.14,.028,.01);
                #else
                half3 n = normalize(i.normal);
                half3 v = normalize(UNITY_MATRIX_V[2].xyz);
                half sun = saturate(dot(n, normalize(half3(.52,.78,.50))) * .50 + .48);
                half rim = saturate(dot(n, normalize(half3(-.51,.4,-.7))));
                half3 light = lerp(half3(.72,.57,.60), half3(1.07,1.015,.975), sun);
                light += half3(.075,.067,.038) * saturate(n.y);
                half3 col = paint * light;
                col += half3(.40,.31,.21) * pow(1. - saturate(dot(n,v)),2.5) * rim;
                col += half3(.039,.034,.026) * pow(saturate(dot(normalize(v+half3(.6,.9,.6)),n)),7.);
                float3 fire = i.world - lerp(float3(.243, .98, -1.04), float3(-.28, .98, -1.34), _Work.y);
                float warmth = _Work.x * exp2(-dot(fire,fire)*2.1);
                col += warmth * half3(.64,.246,.048);
                #endif
                #ifdef BAKE_FLOOR
                    half ink = contact(i.world.xz, _Baker) + contact(i.world.xz, _Customer)
                        + contact(i.world.xz, _Next) + contact(i.world.xz, _Last);
                    if (_Work.y > .5)
                    {
                        float2 uv = i.world.xz / float2(20., 10.) + .5;
                        // The soft edge is drawn from the same geometry as the contact shadow.
                        half nearShade = tex2Dlod(_Sun, float4(uv,0,1.25)).r;
                        half wideShade = tex2Dlod(_Sun, float4(uv,0,3.55)).r;
                        half bounce = tex2Dlod(_Sun, float4(uv,0,5.1)).r;
                        ink += .114 * nearShade + .147 * wideShade + .102 * bounce;
                        col *= half3(.945, .968, .993);
                        col = lerp(col, half3(.48,.31,.285), .086);
                    }
                    else
                    {
                        ink += .19 * pool(i.world.xz - float2(3.775,-1.108),float2(2.34,3.39));
                        ink += .16 * pool(i.world.xz - float2(4.46,-.34),float2(1.35,2.07));
                        ink += .18 * pool(i.world.xz - float2(4.38,1.048),float2(2.1,3.5));
                    }
                    col *= 1. - saturate(ink) * half3(.83,1.,1.05);
                #else
                    col *= lerp(.78,1.,smoothstep(.0,.134,i.world.y));
                #endif
                if (_Work.y > .5)
                {
                    // A warm key light with cooler ambient fill. Keep flour, sugar and
                    // the cat's cream fur below clipping and let the garden recede.
                    half outside = smoothstep(5.25,8.60,abs(i.world.x));
                    half3 shoulder = max(0., col - .78);
                    col = min(col,.78) + shoulder/(1. + 2.66*shoulder);
                    half value = dot(col, half3(.299,.587,.114));
                    col = lerp(value.xxx, col, .917-.31*outside);
                    col = lerp(col, half3(.34,.26,.29), .32*outside);
                    col += half3(.029,.021,.027)*saturate(1.-value);
                }
                half2 q = (i.pos.xy / _ScreenParams.xy - .5);
                col *= 1. - .12 * dot(q,q);
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(max(0.,col));
                #endif
                return half4(col, 1);
                #endif
            }
            ENDCG
        }
    }
}
