Shader "CheeseCat/PaperPrint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Painted sprite", 2D) = "white" {}
        _Fibre ("Stationery", 2D) = "white" {}
        _Mode ("Silhouette / paper / icon / illustration / shadow", Float) = 0
        _StencilComp ("Stencil comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil operation", Float) = 0
        _StencilWriteMask ("Stencil write mask", Float) = 255
        _StencilReadMask ("Stencil read mask", Float) = 255
        _ColorMask ("Color mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use alpha clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex, _Fibre;
            float4 _MainTex_TexelSize, _ClipRect;
            float4 _Ink, _Mid, _Light, _Toast, _Dough, _Crumb, _Herb, _Sky;
            float _Mode;

            struct App { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Out
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
            };

            Out vert(App v)
            {
                Out o;
                o.local = v.vertex.xy;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Index original pencil marks, rather than keeping the baked glossy lighting.
            // Uniforms are supplied in the active colour space from BakeryTheme.
            float3 printInk(float3 source)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                    source = LinearToGammaSpace(source);
                #endif
                float tone = dot(source, float3(.299,.587,.114));
                if (_Mode < 2.5)
                    return tone < .42 ? _Ink.rgb : tone < .82 ? _Mid.rgb : _Light.rgb;
                if (tone < .26) return _Ink.rgb;
                if (tone < .42) return _Toast.rgb;
                if (source.b > source.r + .085) return _Sky.rgb;
                if (source.g > source.r + .035) return _Herb.rgb;
                if (tone < .57) return _Mid.rgb;
                if (tone < .71) return source.r-source.b > .31 ? _Dough.rgb : _Crumb.rgb;
                if (tone < .84) return source.r-source.b > .35 ? _Dough.rgb : _Crumb.rgb;
                return _Light.rgb;
            }

            float4 frag(Out i) : SV_Target
            {
                float4 source = tex2D(_MainTex,i.uv);
                float4 result = i.color;
                // Every outline, rounded edge and end cap comes from a cut in the original
                // bakery artwork. No distance functions or procedural corner masks.
                float alpha = source.a;
                if (_Mode > 3.5)
                {
                    float2 dx = float2(_MainTex_TexelSize.x*12,0);
                    float2 dy = float2(0,_MainTex_TexelSize.y*12);
                    alpha = (alpha*4 + tex2D(_MainTex,i.uv+dx).a + tex2D(_MainTex,i.uv-dx).a
                          + tex2D(_MainTex,i.uv+dy).a + tex2D(_MainTex,i.uv-dy).a) * .125;
                }
                else if (_Mode >= 1.5)
                {
                    result.rgb = printInk(source.rgb);
                    float2 stepUV = min(fwidth(i.uv)*1.25, _MainTex_TexelSize.xy*8);
                    float2 a = float2(stepUV.x,0), b = float2(0,stepUV.y);
                    float rim = min(min(tex2D(_MainTex,i.uv-a).a,tex2D(_MainTex,i.uv+a).a),
                                    min(tex2D(_MainTex,i.uv-b).a,tex2D(_MainTex,i.uv+b).a));
                    if (rim < .32 && alpha > .35) result.rgb = _Ink.rgb;
                }
                else
                {
                    // Remove the slight transparency of the painted centre. Keep the
                    // coverage of the brush at the contour and the requested HUD alpha.
                    alpha = smoothstep(.10,.90,alpha);
                    if (_Mode > .5)
                    {
                        float fibre = tex2D(_Fibre,frac(i.pos.xy / float2(520,208))).b;
                        result.rgb = lerp(result.rgb,_Crumb.rgb,saturate((.9-fibre)*.32));
                    }
                }
                result.a *= alpha;
                #ifdef UNITY_UI_CLIP_RECT
                    result.a *= UnityGet2DClipping(i.local,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(result.a - .001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
