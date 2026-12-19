Shader "Hidden/CheeseCat/TownHaze"
{
    Properties
    {
        _MainTex ("Scene", 2D) = "white" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    struct Corner {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
        float2 wide : TEXCOORD1;
    };
    Corner vert(appdata_img v)
    {
        Corner o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        o.wide = v.texcoord;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) o.wide.y = 1 - o.wide.y;
        #endif
        return o;
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // 0. Shrink: four taps, each the mean of four texels.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Corner i) : SV_Target
            {
                float4 o = _MainTex_TexelSize.xyxy * float4(-1, -1, 1, 1);
                half4 sum = tex2D(_MainTex, i.uv + o.xy) + tex2D(_MainTex, i.uv + o.zy)
                    + tex2D(_MainTex, i.uv + o.xw) + tex2D(_MainTex, i.uv + o.zw);
                return sum * .25;
            }
            ENDCG
        }

        // 1. Grow: a tent over nine taps, so that the enlarged picture has no facets.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Corner i) : SV_Target
            {
                float4 o = _MainTex_TexelSize.xyxy * float4(1, 1, -1, 0);
                half4 sum = tex2D(_MainTex, i.uv - o.xy) + tex2D(_MainTex, i.uv - o.zy)
                    + tex2D(_MainTex, i.uv + o.zy) + tex2D(_MainTex, i.uv + o.xy);
                sum += 2 * (tex2D(_MainTex, i.uv - o.wy) + tex2D(_MainTex, i.uv + o.zw)
                    + tex2D(_MainTex, i.uv + o.xw) + tex2D(_MainTex, i.uv + o.wy));
                sum += 4 * tex2D(_MainTex, i.uv);
                return sum * .0625;
            }
            ENDCG
        }

        // 2. Mix. The scene's alpha says where the picture stays sharp (TownPaint). Away from the
        // island the scene first blurs, then gives way to the approved town picture, blurred to a wash.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _TownBlur, _TownMistDay, _TownMistNight;
            half4 _TownMist;   // fog colour in the working colour space, and how much of it tints the wash
            half _TownDusk;    // night 0..1

            half4 frag(Corner i) : SV_Target
            {
                half4 scene = tex2D(_MainTex, i.uv);
                half3 soft = tex2D(_TownBlur, i.wide).rgb;
                half3 wash = lerp(tex2D(_TownMistDay, i.wide).rgb, tex2D(_TownMistNight, i.wide).rgb, _TownDusk);
                wash = lerp(wash, _TownMist.rgb, _TownMist.a);
                // Where the picture is clear the scene passes through untouched, bit for bit.
                half away = 1 - scene.a;
                half3 col = lerp(scene.rgb, soft, away);
                col = lerp(col, wash, away * away * (3 - 2 * away));
                // Half a level of noise where the fog shows keeps the long ramp from stepping.
                float grain = frac(52.9829189 * frac(dot(i.pos.xy, float2(.06711056, .00583715))));
                col = max(0, col + (grain - .5) * away / 255.);
                return half4(col, 1);
            }
            ENDCG
        }
    }
}
