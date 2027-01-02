Shader "CheeseCat/VillagePencil"
{
    Properties
    {
        _MainTex ("Drawn colour", 2D) = "white" {}
        _Paper ("Coloured pencil", 2D) = "white" {}
        _Blossom ("Embroidery", 2D) = "white" {}
        _Cherry ("Cherry branches", Float) = 0
        _Moving ("Footfalls", 2D) = "black" {}
        _Clock ("Square clock", Float) = 0
        _Flex ("Branch and flower movement", Float) = 0
        _Water ("Fountain", Float) = 0
        _Roof ("Roof palette, negative before opening", Float) = 0
        _Fur ("Coat", Float) = 0
        _Bridge ("Deck", Float) = 0
        _Mill ("Gingerbread windmill", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Pencil.cginc"
        sampler2D _MainTex, _Moving, _Blossom;
        float4 _Extent;
        float _Clock;
        half _Flex, _Water, _Fur, _Bridge, _Cherry, _Roof, _Mill;

        struct InputVertex
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            half4 colour : COLOR;
        };
        struct Stroke
        {
            float4 pos : SV_POSITION;
            float3 w : TEXCOORD0;
            half3 n : TEXCOORD1;
            float2 uv : TEXCOORD2;
            float2 paper : TEXCOORD3;
            half sail : TEXCOORD4;
        };
        Stroke draw(InputVertex v)
        {
            Stroke o;
            float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;
            float3 local=w-unity_ObjectToWorld._m03_m13_m23;
            o.paper=mul((float3x3)UNITY_MATRIX_V,local).xy*(1.+.72*_Fur);
            if (_Flex>0.)
            {
                // Roots stay planted. Each crown bends along the breeze with
                // a small delay between the trunk and the ends of branches.
                float phase=_Clock*1.55+w.z*.69+w.x*.45;
                float h=max(0.,w.y);
                w.x+=_Flex*h*(.026*sin(phase)+.013*sin(phase*1.78+h));
                w.z+=_Flex*h*.012*cos(phase+h*.7);
            }
            if (_Water>0.)
            {
                float jet=smoothstep(.64,1.34,w.y);
                w.y+=jet*.046*sin(5.2*_Clock+local.x*6.+local.z*3.);
            }
            o.w=w;
            o.pos=mul(UNITY_MATRIX_VP,float4(w,1.));
            o.n=UnityObjectToWorldNormal(v.normal);
            o.uv=v.uv;
            o.sail=v.colour.r;
            return o;
        }

        // Expand along the actual projected normal, in pixels. Width follows
        // the short screen axis so the stroke survives a high-DPI phone.
        Stroke edge(InputVertex v)
        {
            Stroke o=draw(v);
            float2 d=mul((float3x3)UNITY_MATRIX_V,o.n).xy;
            float width=max(1.12,_ScreenParams.y*.0026);
            o.pos.xy+=d/(.19+length(d))*2.*width*o.pos.w/_ScreenParams.xy;
            // Keep the back stroke behind the surface at UV seams, roof
            // creases and the little tufts around the cats' eyes.
            #if defined(UNITY_REVERSED_Z)
                o.pos.z-=.024*_ProjectionParams.w;
            #else
                o.pos.z+=.048*_ProjectionParams.w;
            #endif
            return o;
        }
        half4 outlineInk(Stroke i) : SV_Target
        {
            half3 pigment=Pigment(tex2D(_MainTex,i.uv).rgb);
            half grain=PaperGrain(i.paper);
            half3 ink=lerp(half3(.491,.273,.18),pigment,.26)+grain*.089;
            return half4(Daylight(ink),1.);
        }
        half4 fill(Stroke i) : SV_Target
        {
            half3 n=normalize(i.n);
            half3 paint=Pigment(tex2Dbias(_MainTex,float4(i.uv,0,-.65)).rgb);
            half grain=PaperGrain(i.paper);
            if (_Cherry>.5)
            {
                // Lay the existing pencil flowers over pink foliage only.
                // The print follows each crown before the wind bends it.
                float2 bed=i.paper*1.23+unity_ObjectToWorld._m03_m23;
                bed.x+=.23*sin(bed.y*2.3);
                bed.y+=.21*cos(bed.x*3.5);
                half variation=sin(dot(floor(bed),float2(4.18,8.61)));
                float2 uv=(frac(bed)-.5)*(2.13+variation*.81)+.5;
                half4 flower=tex2D(_Blossom,uv);
                half mask=smoothstep(.1,.24,paint.r-paint.g)*smoothstep(.35,.59,paint.b);
                paint=lerp(paint,Pigment(flower.rgb),flower.a*mask*(.63+.28*variation));
            }
            // Separate the three destinations at phone scale. Use the actual
            // tiles and flower markings as masks, keeping doors and trim intact.
            if (_Roof>.5 && _Roof<1.5)
            {
                half tile=smoothstep(.08,.32,paint.r-paint.g)*smoothstep(1.8,2.9,i.w.y);
                paint=lerp(paint,paint*half3(1.12,.91,.88)+half3(.035,.023,.056),tile);
            }
            if (abs(_Roof)>1.5)
            {
                bool station=abs(_Roof)<2.5;
                half3 tint=station ? half3(.368,.70,.975) : half3(.475,.84,.65);
                half tile=smoothstep(1.72,2.51,i.w.y)*smoothstep(-.095,.045,paint.g-paint.r);
                half value=paint.g+.39;
                if (_Roof<0.)
                {
                    // The cat-eared platform and rose garden precede the two
                    // branches. Match the canopy, leaving timber and brass.
                    tile=station ? smoothstep(2.09,2.38,i.w.y)*smoothstep(.19,.48,paint.g) :
                        smoothstep(1.34,1.62,i.w.y)*smoothstep(.16,.29,paint.r-paint.g);
                    value=dot(paint.rg,half2(.58,.42))+.35;
                }
                paint=lerp(paint,tint*value,tile*.84);
            }
            if (_Mill>.5)
            {
                half3 biscuit=paint*half3(.93,.82,.86);
                half3 icing=paint*.51+half3(.62,.58,.43);
                paint=lerp(biscuit,icing,i.sail);
            }
            half3 col=Wash(paint,n,dot(n,UNITY_MATRIX_V[2].xyz),grain,_Fur);
            if (_Water>0.)
            {
                half water=smoothstep(.038,.17,paint.b-paint.r);
                float phase=dot(i.w.xz,float2(17.,11.))+i.w.y*19.;
                half ripple=sin(phase+_Clock*3.8)*cos(i.w.z*15.-_Clock*2.4);
                col+=water*(half3(-.13,.04,.11)+.17*ripple);
            }
            if (_Bridge>0.)
            {
                float2 uv=(i.w.xz-_Extent.xy)*_Extent.zw+.5;
                col*=1.-.43*tex2Dlod(_Moving,float4(uv,0,.82)).r;
            }
            return half4(Daylight(col),1.);
        }
        ENDCG

        Pass
        {
            Name "Cinnamon"
            Cull Front
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex edge
            #pragma fragment outlineInk
            ENDCG
        }
        Pass
        {
            Name "Pigment"
            Cull Back
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex draw
            #pragma fragment fill
            ENDCG
        }
    }
}
