#ifndef CHEESECAT_PENCIL_INCLUDED
#define CHEESECAT_PENCIL_INCLUDED

// Dry colour on the same stationery as the book illustrations. Do the
// palette work in perceptual space, then return to the project's colour space.
sampler2D _Paper;
// Horizontal displacement of the shade under a point one unit above the
// path. The eaves, paws and painted light bands all share this sun.
static const float2 ShadowRun=float2(-.245,.29);

half3 Pigment(half3 c)
{
    #ifndef UNITY_COLORSPACE_GAMMA
        return LinearToGammaSpace(c);
    #else
        return c;
    #endif
}

half3 Daylight(half3 c)
{
    #ifndef UNITY_COLORSPACE_GAMMA
        return GammaToLinearSpace(saturate(c));
    #else
        return saturate(c);
    #endif
}

half PaperGrain(float2 page)
{
    // Mirror the edges of the 520 x 208 sheet. Anchor the tooth to the world
    // so the pencil marks stay on the same stones during a pan or a pinch.
    float2 uv=abs(frac(page*float2(.049,.1225)) * 2.-1.);
    half tooth=Pigment(tex2D(_Paper,uv).rgb).b;
    return clamp((tooth-.90)*14.,-1.,1.);
}

half3 Wash(half3 paint,half3 n,half facing,half grain,half fur)
{
    const half3 cocoa=half3(.42,.24,.14);
    // Blue tiles and water may also have more green than red. Only mix
    // yellow-green into foliage, keeping the sky bounce on the station.
    half leaf=saturate((paint.g-paint.r)*3.)*smoothstep(.004,.105,paint.g-paint.b);
    half3 colour=lerp(paint,half3(1.,.961,.873),.14);
    colour=lerp(colour,half3(.52,.757,.38),.49*leaf);
    // Broad, broken bands, warm sunlight and a cooler sky bounce. No
    // specular response, reflection probe or hot rim on fur and roof tiles.
    half3 sun=normalize(half3(-ShadowRun.x,1.,-ShadowRun.y));
    half f=dot(n,sun)+grain*(.26-.13*fur);
    half3 shade=half3(.76,.70,.74)+fur*half3(.067,.057,.039);
    half3 light=lerp(shade,half3(.90,.912,.94),smoothstep(-.51,-.28+fur*.046,f));
    light=lerp(light,half3(1.,.994,.969),smoothstep(.13,.39,f));
    half3 lit=colour*light+half3(.066,.034,.024);
    // Keep existing dark markings and dot eyes legible at the map scale.
    half detail=(1.-smoothstep(.16,.45,max(max(paint.r,paint.g),paint.b)))*fur;
    lit=lerp(lit,paint*.72+half3(.127,.052,.026),detail);
    half stroke=saturate((.26-facing)*2.2)*.74;
    return lerp(lit,cocoa,stroke)+grain*(.098-.044*detail);
}

half3 Meadow(half3 c,half grain,half water)
{
    half lawn=smoothstep(-.014,.122,c.g-c.r)*(1.-water);
    // Distinct broad greens, apricot paving and sky blue, even at map size.
    half3 wash=lerp(half3(1.,.947,.881),half3(.705,.913,.56),lawn);
    wash=lerp(wash,half3(.466,.834,1.),water);
    half3 colour=lerp(c,wash,.55+.048*lawn)+grain*.079;
    return colour;
}
#endif
