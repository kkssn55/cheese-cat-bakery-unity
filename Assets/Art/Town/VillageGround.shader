Shader "CheeseCat/VillageGround"
{
    Properties
    {
        _MainTex ("Village square", 2D) = "white" {}
        _Shade ("Trees and eaves", 2D) = "black" {}
        _Moving ("Residents", 2D) = "black" {}
        _Paper ("Coloured pencil", 2D) = "white" {}
        _Clock ("Time on the water", Float) = 0
        _Cast ("Project onto ground", Float) = 0
        [HideInInspector] _Under ("Background blend", Float) = 0
        [HideInInspector] _Overlap ("Layering", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            Blend One [_Under]
            BlendOp [_Overlap]
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ BAKE_GARDEN
            #include "UnityCG.cginc"
            #include "Pencil.cginc"
            sampler2D _MainTex, _Shade, _Moving;
            float4 _Square, _Extent;
            float _Cast, _Clock;

            struct Surface
            {
                float4 pos : SV_POSITION;
                float2 ground : TEXCOORD0;
                float height : TEXCOORD1;
            };
            Surface vert(float4 vertex : POSITION)
            {
                Surface o;
                float3 w=mul(unity_ObjectToWorld,vertex).xyz;
                o.ground=w.xz;
                o.height=w.y;
                o.pos=UnityObjectToClipPos(vertex);
                if (_Cast>.5)
                {
                    float h=max(w.y,0.);
                    if (_Cast>1.5)
                    {
                        // Measure height above the timber, also when projecting
                        // a skinned cat onto the highest part of the arched deck.
                        float along=(w.z-_Extent.y-6.24)/1.715;
                        h=max(0.,h-.41*saturate(1.-along*along));
                        o.height=h;
                    }
                    float2 clip=(w.xz-_Extent.xy+h*ShadowRun)*_Extent.zw*2.;
                    #if UNITY_UV_STARTS_AT_TOP
                        clip.y=-clip.y;
                    #endif
                    o.pos=float4(clip,0,1);
                }
                return o;
            }

            half4 frag(Surface i) : SV_Target
            {
                if (_Cast>.5)
                {
                    // Overlapping silhouettes keep the component nearest the
                    // ground. A paw leaves a denser mark than an ear or a tail.
                    if (_Cast>1.5) return 1.-.48*smoothstep(.025,.59,i.height);
                    // The original tree pedestals sit below the meadow.
                    if (_Extent.z>.03) clip(i.height+.002);
                    return 1;
                }
                float2 local=i.ground-_Extent.xy;
                float2 uv=_Square.xy+local*_Square.zw;
                half3 paint=Pigment(tex2Dbias(_MainTex,float4(uv,0,-.55)).rgb);
                // Use the painted blue wash as a mask. Animate the two existing
                // layers of ripples at slightly different rates along the banks.
                half water=smoothstep(.025,.22,paint.b-paint.r);
                float phase=local.x*.94+local.y*7.-_Clock*1.7;
                float2 drift=float2(.125*sin(phase),.043*cos(phase+_Clock))*_Square.zw;
                half3 foam=Pigment(tex2D(_MainTex,uv+drift).rgb);
                half3 color=Meadow(lerp(paint,foam,.8*water),PaperGrain(local),water);
                color+=water*.052*sin(phase*1.9)*sin(local.x*4.2-_Clock*2.3);

                #ifndef BAKE_GARDEN
                // The broad tree shadow is cached. A second, smaller mask
                // projects the actual moving skins, including ears, paws and tails.
                float2 shade=local*_Extent.zw+.5;
                half ink=.103*tex2Dlod(_Shade,float4(shade,0,1.25)).r
                        +.145*tex2Dlod(_Shade,float4(shade,0,3.1)).r
                        +.080*tex2Dlod(_Shade,float4(shade,0,4.9)).r;
                half paws=tex2Dlod(_Moving,float4(shade,0,.24)).r;
                ink+=.197*paws+.15*smoothstep(.54,.97,paws)
                    +.185*tex2Dlod(_Moving,float4(shade,0,2.05)).r;
                color*=1.-saturate(ink)*half3(.84,1.,.72);
                #endif
                return half4(Daylight(color),1);
            }
            ENDCG
        }
    }
}
