Shader "CheeseCat/TownPaint"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _Lanes ("Island paths", 2D) = "white" {}
        _Shade ("Eaves", 2D) = "black" {}
        _Clay ("Clay colour (sRGB)", Vector) = (1,1,1,1)
        _Ground ("Laid flat as the ground", Float) = 0
        _Cull ("Faces hidden (0 none, 2 back)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull [_Cull]
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Lanes, _Shade;
            float4 _Paving, _Extent;
            float4 _MainTex_TexelSize;
            half4 _Clay;
            half _Ground;
            // Set once by TownStage from the Core plan: the island outline is not repeated here.
            float4 _TownIsle;    // centre x z (scene axes), 1/radius across the screen, 1/radius along its depth
            float4 _TownAxes;    // scene xz of the screen's right, scene xz of the screen's depth
            float4 _TownFog;     // thickest this far outside, clear this far inside, night 0..1
            float4 _TownGround;  // ground units per repeat of the ground paint, mip level
            half4 _TownNight;    // night over day

            struct Vertex {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Surface {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };
            Surface vert(Vertex v)
            {
                Surface o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1));
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                return o;
            }

            half3 Spread(float2 v, float2 turn, float2 shift, float stretch)
            {
                float2 r = float2(v.x * turn.x - v.y * turn.y, v.x * turn.y + v.y * turn.x) + shift;
                float2 t = 1. - abs(frac(r / (_TownGround.x * stretch) * .5) * 2. - 1.);
                // Stay half a texel of that mip inside the paint: the repeat never reads across its edge.
                float edge = .5 * exp2(_TownGround.y) * _MainTex_TexelSize.x;
                return tex2Dlod(_MainTex, float4(lerp(edge, 1. - edge, t), 0, _TownGround.y)).rgb;
            }

            half4 frag(Surface i, fixed facing : VFACE) : SV_Target
            {
                float2 d = i.world.xz - _TownIsle.xy;
                float2 v = float2(dot(d, _TownAxes.xy), dot(d, _TownAxes.zw));
                // Read outside the branch: the picture's own mip choice needs every pixel of a quad.
                half3 paint = tex2Dbias(_MainTex, float4(i.uv, 0, -.6)).rgb;
                half ink = 0;
                half3 n = normalize(i.normal) * (facing > 0 ? 1. : -1.);
                if (_Ground > .5)
                {
                    // Let the lanes fade into the original hillside towards the
                    // island rim. The pavement is fixed in the world as we zoom.
                    float2 lanes = _Paving.xy + (i.world.xz + float2(12.5,7.5))*_Paving.zw;
                    float2 edge = min(lanes,1.-lanes);
                    half cover = smoothstep(.003,.078,min(edge.x,edge.y));
                    half3 hillside = (Spread(v, float2(.8910, .4540), float2(0, 0), 1.23)
                        + Spread(v, float2(.7880, -.6157), float2(13.7, -8.3), .77)
                        + Spread(v, float2(.2756, .9613), float2(-5.1, 21.3), .97)) / 3.;
                    paint = lerp(hillside,tex2Dbias(_Lanes,float4(lanes,0,-.45)).rgb,cover);
                    float2 p = (i.world.xz-_Extent.xy)*_Extent.zw+.5;
                    ink = .15*tex2Dlod(_Shade,float4(p,0,.4)).r + .19*tex2Dlod(_Shade,float4(p,0,2)).r
                          + .12*tex2Dlod(_Shade,float4(p,0,3.6)).r;
                    n = half3(0, 1, 0);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                paint = LinearToGammaSpace(paint);
                #endif
                paint *= _Clay.rgb;
                half sun = saturate(dot(n, normalize(half3(.107, .8, .6))) * .5 + .5);
                half3 light = lerp(half3(.70, .66, .74), half3(1.08, 1.04, .97), sun);
                half3 col = paint * light;
                if (_Ground > .5) col *= half3(.952,.927,1.) - ink * half3(.78,.88,.75);
                col *= lerp(half3(1, 1, 1), _TownNight.rgb, _TownFog.z);

                // How far inside the island outline this point of the ground is (TownMap.Depth), as
                // 1 where the picture stays sharp and 0 where the fog is thickest (TownMap.Clear).
                float2 g = v * _TownIsle.zw;
                float q = length(g);
                float depth = q < 1e-3 ? 1e3 : (1. - q) * q / max(length(g * _TownIsle.zw), 1e-6);
                float clear = saturate((depth + _TownFog.x) / (_TownFog.x + _TownFog.y));
                clear = clear * clear * (3. - 2. * clear);
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(max(0., col));
                #endif
                return half4(col, clear);
            }
            ENDCG
        }
    }
}
