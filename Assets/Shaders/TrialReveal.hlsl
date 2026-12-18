float4 _TownPlayer;

half3 ValleyMist(half3 col,float3 world,float depth,half rain,half flash)
{
    half distanceFade=smoothstep(16,108,depth);
    half low=1-smoothstep(8,33,world.y+3*sin(world.x*.21+world.z*.12));
    half density=distanceFade*(.24+.18*rain)+low*smoothstep(14,60,depth)*.24;
    half3 haze=lerp(half3(.18,.119,.121),half3(.19,.18,.22),low)+.36*flash;
    return lerp(col,haze,density);
}

// Open the sightline from the lens to a vertical segment through the player.
// The radius stays wide near the lens so entering a wall doesn't fill the view.
void ClipMarket(float3 world, float2 pixel)
{
#ifdef REVEAL_MARKET
    if (_Ground > .5) return;
#endif
    // Keep supporting surfaces intact through the controller's step height.
    float aboveFeet = world.y - _TownPlayer.y;
    if (_TownPlayer.w == 0 || aboveFeet <= .28) return;
    float3 eye = GetCameraPositionWS();
    float3 axis = _TownPlayer.xyz - eye;
    float3 offset = world - eye;
    float t = dot(offset.xz,axis.xz) / max(dot(axis.xz,axis.xz),.001);
    if (t <= 0 || t >= 1) return;
    float3 delta = offset - axis*t;
    delta.y -= clamp(delta.y,.42*t,1.45*t);
    float visibility = smoothstep(.58*.58,1.02*1.02,dot(delta,delta));
    visibility = max(visibility,smoothstep(.88,1,t));
    visibility = max(visibility,1-smoothstep(.28,.55,aboveFeet));
    float noise = frac(52.9829189*frac(dot(floor(pixel),float2(.06711056,.00583715))));
    clip(visibility-(noise*.998+.001));
}

// Keep the same depth ordering in the primed depth, normals and colour passes.
float4 MarketClipPosition(float3 world, half3 tint)
{
    float4 pos = TransformWorldToHClip(world);
#ifdef REVEAL_MARKET
    // Separate coplanar trim, plaster and differently coloured boards by millimetres.
    float offset = (.002 * dot(tint,float3(.3,.6,.1)) + .002 * saturate(_Light) - .002 * _Plaster);
    pos.z += UNITY_MATRIX_P._m23 * offset / max(pos.w,.1);
#endif
    return pos;
}

#ifdef REVEAL_MARKET
// Only the ground litter renderer supplies gusts. Rotate each leaf around its own centre.
float4 _LeafGust[3],_LeafHeading[3];
float3 GustPosition(float3 pos,float3 anchor)
{
    float3 world=TransformObjectToWorld(pos);
    if (_Time.y>=max(_LeafHeading[0].w,max(_LeafHeading[1].w,_LeafHeading[2].w))) return world;
    float3 center=TransformObjectToWorld(anchor);
    float seed=frac(dot(center.xz,float2(7.37,13.53)));
    float3 shift=0;
    float spin=0;
    [unroll] for(int k=0;k<3;k++)
    {
        float3 delta=center-_LeafGust[k].xyz;
        float2 wind=_LeafHeading[k].xy;
        float2 side=float2(wind.y,-wind.x)*_LeafHeading[k].z;
        float ahead=dot(delta.xz,wind);
        float weight=smoothstep(-.25,.55,ahead)*(1-smoothstep(1,6.25,dot(delta,delta)));
        float age=saturate((_Time.y-_LeafGust[k].w-.055*ahead-.06*seed)/(.66+.36*seed));
        float lift=4*age*(1-age)*weight;
        shift.y+=lift*(.55+.68*seed);
        shift.xz+=lift*(wind*(.9-age)+side*(seed-.2+.46*sin(age*6.28)));
        spin+=lift*(3+seed*8);
    }
    if (spin==0) return world;
    float s,c;
    sincos(spin,s,c);
    world.xy=center.xy+mul(float2x2(c,-s,s,c),world.xy-center.xy);
    return world+shift/max(1,shift.y*.72);
}
#endif

#ifdef REVEAL_DEPTH
struct RevealVaryings {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;};
RevealVaryings RevealVert(float3 pos:POSITION,half3 normal:NORMAL,float2 uv:TEXCOORD0,half4 tint:COLOR,float3 anchor:TEXCOORD2)
{
    RevealVaryings o;
#ifdef REVEAL_MARKET
    o.world=GustPosition(pos,anchor);
#else
    o.world=TransformObjectToWorld(pos);
#endif
    o.clip=MarketClipPosition(o.world,tint.rgb);
    o.normal=TransformObjectToWorldNormal(normal);
    o.uv=uv;
    return o;
}
half4 RevealDepth(RevealVaryings i):SV_Target
{
    ClipMarket(i.world,i.clip.xy);
#ifdef REVEAL_LEAF
    clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a-_Cutoff);
#endif
    return half4(normalize(i.normal),0);
}
#endif
