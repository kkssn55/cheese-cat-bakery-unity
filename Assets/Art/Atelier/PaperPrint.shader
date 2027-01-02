Shader "CheeseCat/PaperPrint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Painted sprite", 2D) = "white" {}
        _Fibre ("Stationery", 2D) = "white" {}
        _Mode ("Silhouette / paper / icon / illustration / shadow", Float) = 0
        [HideInInspector] _Illustration ("General, portrait, title, awning or linen", Float) = 0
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
            float _Mode, _Illustration;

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

            // Classify the original brush strokes in perceptual space. Only theme
            // pigments are printed. A narrow coverage band keeps tiny strokes and
            // eyes stable on a fractional canvas scale, including on Metal.
            float3 printInk(float3 source)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                    source = LinearToGammaSpace(source);
                #endif
                float tone = dot(source, float3(.299,.587,.114));
                float w = clamp(fwidth(tone)*.55, .018, .072);
                float warm = source.r - source.b;

                if (_Illustration > 2.5)
                {
                    // Separate the painted stripes from the ivory canvas. The
                    // tray's gingham uses a warmer ground than the shop sign.
                    float linen = step(3.5, _Illustration);
                    float dye = lerp(.168, .317, linen);
                    float3 cloth = lerp(_Light.rgb, _Mid.rgb, smoothstep(dye-.018, dye+.018, warm));
                    float3 seam = lerp(_Ink.rgb, _Toast.rgb, smoothstep(.37-w, .37+w, tone));
                    float hem = lerp(.674, .574, linen);
                    return lerp(seam, cloth, smoothstep(hem-w, hem+w, tone));
                }
                if (_Illustration > 1.5)
                {
                    // The two words in the painted title have distinct fills.
                    float3 lettering = lerp(_Light.rgb,_Dough.rgb,smoothstep(.28,.34,warm));
                    return lerp(_Ink.rgb,lettering,smoothstep(.62-w,.62+w,tone));
                }
                if (_Illustration > .5)
                {
                    float3 fur = lerp(_Crumb.rgb,_Dough.rgb,smoothstep(.34,.405,warm));
                    float3 coat = lerp(_Toast.rgb,fur,smoothstep(.52-w,.52+w,tone));
                    coat = lerp(coat,_Light.rgb,smoothstep(.84-w,.84+w,tone));
                    return lerp(_Ink.rgb,coat,smoothstep(.38-w,.38+w,tone));
                }

                if (_Mode < 2.5)
                {
                    float3 fill = lerp(_Mid.rgb,_Light.rgb,smoothstep(.85-w,.85+w,tone));
                    return lerp(_Ink.rgb,fill,smoothstep(.42-w,.42+w,tone));
                }

                float3 crumb = lerp(_Crumb.rgb,_Dough.rgb,smoothstep(.31,.37,warm));
                float3 mid = lerp(_Mid.rgb,crumb,smoothstep(.57-w,.57+w,tone));
                mid = lerp(mid,_Light.rgb,smoothstep(.84-w,.84+w,tone));
                mid = lerp(mid,_Sky.rgb,smoothstep(.06,.115,source.b-source.r));
                mid = lerp(mid,_Herb.rgb,smoothstep(.025,.06,source.g-source.r));
                float3 deep = lerp(_Ink.rgb,_Toast.rgb,smoothstep(.26-w,.26+w,tone));
                return lerp(deep,mid,smoothstep(.42-w,.42+w,tone));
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
                    float2 dx = float2(_MainTex_TexelSize.x*8,0);
                    float2 dy = float2(0,_MainTex_TexelSize.y*8);
                    alpha = (alpha*4 + tex2D(_MainTex,i.uv+dx).a + tex2D(_MainTex,i.uv-dx).a
                          + tex2D(_MainTex,i.uv+dy).a + tex2D(_MainTex,i.uv-dy).a) * .125;
                }
                else if (_Mode >= 1.5)
                {
                    // Source atlases have no mip chain. Average a subpixel
                    // footprint for the fills, retaining the original alpha edge.
                    float2 uv = min(fwidth(i.uv),_MainTex_TexelSize.xy*6);
                    float2 d = uv*.32;
                    float4 filtered = (source*4 + tex2D(_MainTex,i.uv+d) + tex2D(_MainTex,i.uv-d)
                        + tex2D(_MainTex,i.uv+float2(d.x,-d.y)) + tex2D(_MainTex,i.uv+float2(-d.x,d.y)))*.125;
                    alpha = filtered.a;
                    result.rgb = printInk(filtered.rgb);
                    float2 a = float2(uv.x*1.75,0), b = float2(0,uv.y*1.75);
                    float rim = min(min(tex2D(_MainTex,i.uv-a).a,tex2D(_MainTex,i.uv+a).a),
                                    min(tex2D(_MainTex,i.uv-b).a,tex2D(_MainTex,i.uv+b).a));
                    result.rgb = lerp(_Ink.rgb,result.rgb,smoothstep(.14,.71,rim));
                }
                else
                {
                    // Remove the slight transparency of the painted centre. Keep the
                    // coverage of the brush at the contour and the requested HUD alpha.
                    alpha = smoothstep(.10,.90,alpha);
                    if (_Mode > .5)
                    {
                        float fibre = tex2D(_Fibre,frac(i.pos.xy / float2(520,208))).b;
                        #ifndef UNITY_COLORSPACE_GAMMA
                            fibre = LinearToGammaSpace(float3(fibre,fibre,fibre)).b;
                        #endif
                        // The same fine flecks of cream on every sheet. Leave
                        // coloured selections, toggles and the HUD untouched.
                        float white = step(distance(result.rgb,_Light.rgb),.003);
                        float ivory = step(distance(result.rgb,_Crumb.rgb),.003);
                        float3 paper = lerp(_Light.rgb,_Crumb.rgb,white);
                        result.rgb = lerp(result.rgb,paper,(white+ivory)*step(fibre,.872));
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
