float4 _TownPlayer;

// Open the sightline from the lens to a vertical segment through the player.
// The radius stays wide near the lens so entering a wall doesn't fill the view.
void ClipMarket(float3 world, float2 pixel)
{
#ifndef REVEAL_LEAF
    if (_Ground > .5) return;
#endif
    if (_TownPlayer.w == 0 || world.y <= _TownPlayer.y + .025) return;
    float3 eye = GetCameraPositionWS();
    float3 axis = _TownPlayer.xyz - eye;
    float3 offset = world - eye;
    float t = dot(offset.xz,axis.xz) / max(dot(axis.xz,axis.xz),.001);
    if (t >= 1) return;
    float3 delta = offset - axis*t;
    delta.y -= clamp(delta.y,.42*t,1.45*t);
    float visibility = smoothstep(.58*.58,1.02*1.02,dot(delta,delta));
    visibility = max(visibility,smoothstep(.88,1,t));
    float noise = frac(52.9829189*frac(dot(floor(pixel),float2(.06711056,.00583715))));
    clip(visibility-(noise*.998+.001));
}

// Keep the same depth ordering in the primed depth, normals and colour passes.
float4 MarketClipPosition(float3 world, half3 tint)
{
    float4 pos = TransformWorldToHClip(world);
#ifndef REVEAL_LEAF
    // Separate coplanar trim, plaster and differently coloured boards by millimetres.
    float offset = (.002 * dot(tint,float3(.3,.6,.1)) + .002 * saturate(_Light) - .002 * _Plaster);
    pos.z += UNITY_MATRIX_P._m23 * offset / max(pos.w,.1);
#endif
    return pos;
}

#ifdef REVEAL_DEPTH
struct RevealVaryings {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;};
RevealVaryings RevealVert(float3 pos:POSITION,half3 normal:NORMAL,float2 uv:TEXCOORD0,half4 tint:COLOR)
{
    RevealVaryings o;
    o.world=TransformObjectToWorld(pos);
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
