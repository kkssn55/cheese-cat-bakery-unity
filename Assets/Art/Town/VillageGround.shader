Shader "CheeseCat/VillageGround"
{
    Properties
    {
        _MainTex ("Village square", 2D) = "white" {}
        _Shade ("Trees and eaves", 2D) = "black" {}
        _Clock ("Time on the water", Float) = 0
        _Cast ("Project onto ground", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Shade;
            float4 _Square, _Extent, _Cat0, _Cat1, _Cat2;
            float _Cast, _Clock;

            struct Surface
            {
                float4 pos : SV_POSITION;
                float2 ground : TEXCOORD0;
            };
            Surface vert(float4 vertex : POSITION)
            {
                Surface o;
                float3 w=mul(unity_ObjectToWorld,vertex).xyz;
                o.ground=w.xz;
                o.pos=UnityObjectToClipPos(vertex);
                if (_Cast>.5)
                {
                    float2 clip=(w.xz-_Extent.xy+max(w.y,0.)*float2(-.32,.38))*_Extent.zw*2.;
                    #if UNITY_UV_STARTS_AT_TOP
                        clip.y=-clip.y;
                    #endif
                    o.pos=float4(clip,0,1);
                }
                return o;
            }

            half feet(float2 p, float4 cat)
            {
                float2 d=(p-cat.xy)*float2(2.65,3.4);
                return cat.w*exp2(-dot(d,d));
            }
            half4 frag(Surface i) : SV_Target
            {
                if (_Cast>.5) return 1;
                float2 uv=_Square.xy+(i.ground-_Extent.xy)*_Square.zw;
                half3 color=tex2Dbias(_MainTex,float4(uv,0,-.55)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    color=LinearToGammaSpace(color);
                #endif
                // Only the painted stream catches moving light. Keep its banks
                // and stepping stones still, also when motion is reduced.
                half water=smoothstep(.02,.23,color.b-color.r);
                color+=water*.037*sin(dot(uv,float2(113,174))+_Clock*2.1)
                    *sin(dot(uv,float2(68,-138))-_Clock);
                half grass=saturate(3.*(color.g-color.r));
                color*=lerp(half3(1.,.97,.966),half3(.91,.94,1.12),grass*(1.-water));
                float2 shade=(i.ground-_Extent.xy)*_Extent.zw+.5;
                half ink=.12*tex2Dlod(_Shade,float4(shade,0,1.25)).r
                        +.22*tex2Dlod(_Shade,float4(shade,0,3.1)).r
                        +.13*tex2Dlod(_Shade,float4(shade,0,4.9)).r;
                ink+=.46*(feet(i.ground,_Cat0)+feet(i.ground,_Cat1)+feet(i.ground,_Cat2));
                color*=1.-saturate(ink)*half3(.88,1.,.8);
                #ifndef UNITY_COLORSPACE_GAMMA
                    color=GammaToLinearSpace(color);
                #endif
                return half4(color,1);
            }
            ENDCG
        }
    }
}
