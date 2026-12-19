Shader "Tomorin/Moonlit Lake"
{
    Properties
    {
        [NoScaleOffset] _Mirror("Reflection",2D)="black"{}
        [NoScaleOffset] _Normals("Wave slopes",2D)="gray"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" "RenderType"="Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Mirror); SAMPLER(sampler_Mirror);
            TEXTURE2D(_Normals); SAMPLER(sampler_Normals);
            TEXTURE2D(_RainImpacts); SAMPLER(sampler_RainImpacts);
            float4 _Surge, _Course, _Ripples[10];
            float4 _TownWeather, _BladeGlow;
            float _RippleCount, _TownRain, _FishOpacity;
            float4 _FishShadow, _Wake, _Wader;
            struct Surface {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 slope:TEXCOORD1;};
            Surface Vert(float3 position:POSITION)
            {
                Surface o;
                float3 p=TransformObjectToWorld(position);
                // Concentrate the reservoir's dense middle rows at the quay, keeping both banks fixed.
                if(_TownWeather.w>.5)
                {
                    float z=p.z+69;
                    float outside=max(abs(z)-35,0)/96;
                    p.z=-159+clamp(z,-35,35)*.52+outside*(z<0?-22.8:50+152.8*outside);
                }
                float3 kx=float3(.74,-1.35,2.21),kz=float3(1.1,1.8,.58);
                float3 phase=p.x*kx+p.z*kz-_Time.y*float3(1.46,1.83,2.07);
                float3 amplitude=float3(.038,.021,.012);
                p.y+=dot(sin(phase),amplitude);
                float3 gradient=cos(phase)*amplitude;
                o.slope=float2(dot(gradient,kx),dot(gradient,kz));
                float2 foot=p.xz-_Wader.xy;
                float motion=length(_Wader.zw);
                if(motion>.01 && dot(foot,foot)<20)
                {
                    float2 axis=_Wader.zw/motion;
                    float back=.26-dot(foot,axis);
                    float side=dot(foot,float2(-axis.y,axis.x));
                    float edge=abs(side)-.16-back*.36;
                    float wake=motion*smoothstep(0,.46,back)*(1-smoothstep(.5,3.6,back));
                    p.y+=wake*(.105*exp2(-edge*edge*10)-.044*exp2(-side*side*5));
                }
                if(_Surge.w>0)
                {
                    float2 rel=p.xz-_Surge.xy;
                    float lift=_Surge.w;
                    if(_Course.z>0)
                    {
                        float along=dot(rel,_Course.xy);
                        rel-=_Course.xy*clamp(along,0,_Course.z);
                        lift*=smoothstep(-.5,1,along)*(1-smoothstep(.76,1,along/_Course.z))*(.62+gradient.x*13);
                    }
                    float d=length(rel)-_Surge.z;
                    float surge=.26*lift*exp2(-d*d*1.8);
                    p.y+=surge;
                    o.slope-=rel/max(length(rel),.01)*(2.5*d*surge);
                    if(_Course.z==-1 || _Course.z==-.5)p.y-=.21*lift*exp2(-dot(rel,rel)*.19);
                }
                [loop] for(int j=0;j<(int)_RippleCount;j++)
                {
                    float4 wave=_Ripples[j];
                    float d=length(p.xz-wave.xy)-wave.z;
                    float width=lerp(2.9,1.24,saturate(wave.w));
                    float x=d*width;
                    [branch] if(abs(x)>4)continue;
                    p.y+=wave.w*.15*(1-2*x*x)*exp2(-1.44*x*x);
                }
                o.world=p;o.pos=TransformWorldToHClip(p);
                return o;
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(Surface i):SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(Surface i):SV_Target { return half4(normalize(float3(-i.slope.x,1,-i.slope.y)),0); }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            float2 Wind(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_Normals,sampler_Normals,uv).rg*2-1;
            }
            half4 Frag(Surface i):SV_Target
            {
                float2 p=i.world.xz;
                float t=_Time.y;
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float dist=distance(_WorldSpaceCameraPos,i.world);
                float2 longWave=Wind(p*.068+float2(.006,-.023)*t);
                float2 crossWave=Wind(mul(float2x2(.81,.58,-.58,.81),p)*.119+float2(-.016,.029)*t+longWave*.037);
                float2 chop=Wind(p*.407+float2(.051,-.04)*t+crossWave*.055);
                float footprint=max(length(ddx(p)),length(ddy(p)));
                float detail=1-smoothstep(.035,.32,footprint);
                float2 slope=i.slope+.107*longWave+.078*crossWave;
                slope=slope*lerp(.32,1,detail)+.051*chop*detail;
                float white=0;
                if(_TownRain>0 && dist<20)
                {
                    float2 cell=floor(p*2-.5);
                    float width=max(.009,footprint*.65);
                    [unroll] for(int n=0;n<4;n++)
                    {
                        float2 uv=(cell+float2(n%2,n/2)+.5)/64;
                        float4 hit=SAMPLE_TEXTURE2D_LOD(_RainImpacts,sampler_RainImpacts,frac(uv),0);
                        float age=t-hit.z;
                        UNITY_BRANCH if(hit.w==0 || age>=.5)continue;
                        float2 delta=p-hit.xy;
                        float r=length(delta)+.0001;
                        // A short impact dimple gives way to a spreading capillary wave.
                        float d=(r-(.36+.12*hit.w)*age)/width;
                        float crest=exp2(-d*d);
                        float trough=exp2(-(d+1.65)*(d+1.65));
                        float echo=exp2(-(d+3.3)*(d+3.3));
                        float fade=hit.w*saturate(1-age*2)*detail*saturate(.013/width);
                        float dent=exp2(-r*r*1800)*saturate(1-age*12);
                        slope+=delta/r*((.48*dent+.25*crest-.21*trough+.085*echo)*fade);
                        white+=(.46*dent+.09*crest)*fade;
                    }
                }
                if(dist<55)
                {
                    float2 foot=p-_Wader.xy;
                    float motion=length(_Wader.zw);
                    if(motion>.01 && dot(foot,foot)<20)
                    {
                        float2 axis=_Wader.zw/motion;
                        float2 across=float2(-axis.y,axis.x);
                        float back=.26-dot(foot,axis);
                        float side=dot(foot,across);
                        float edge=abs(side)-.16-back*.36+.06*chop.x;
                        float trail=motion*smoothstep(0,.46,back)*(1-smoothstep(.5,3.6,back));
                        float lip=trail*exp2(-edge*edge*16);
                        slope-=(across*sign(side)+axis*.36)*lip*edge*3.6;
                        white+=lip*(.62+.5*chop.y);
                    }
                    float2 wake=p-_Wake.xy;
                    float strength=length(_Wake.zw);
                    if(strength>.01 && dot(wake,wake)<64)
                    {
                        float2 axis=_Wake.zw/strength;
                        float2 across=float2(-axis.y,axis.x);
                        float back=.68-dot(wake,axis);
                        float side=dot(wake,across);
                        float edge=abs(side)-.26-back*.43+chop.x*.15;
                        float trail=strength*smoothstep(0,.6,back)*(1-smoothstep(1,3+4*strength,back));
                        float crest=trail*exp2(-edge*edge*9);
                        slope+=(across*sign(side)+axis*.43)*crest*sin(edge*9)*.48;
                        white+=crest*(.9+chop.y)+trail*saturate(1-abs(side))*.42;
                    }
                    [loop] for(int j=0;j<(int)_RippleCount;j++)
                    {
                        float4 wave=_Ripples[j];
                        float2 v=p-wave.xy;
                        float r=length(v)+.001;
                        float d=r-wave.z+chop.x*.09;
                        float width=lerp(2.9,1.24,saturate(wave.w));
                        float x=d*width;
                        [branch] if(abs(x)>4)continue;
                        float amp=wave.w*exp2(-1.44*x*x);
                        slope+=v/r*(.3*width*amp*x*(2*x*x-3));
                        white+=amp*saturate(1-2*x*x)*(.54+.65*chop.y);
                    }
                }
                if(dist<55 && _Surge.w>0)
                {
                    float2 rel=p-_Surge.xy;
                    float along=dot(rel,_Course.xy);
                    if(_Course.z>0)rel-=_Course.xy*clamp(along,0,_Course.z);
                    float reach=length(rel)+.001;
                    float2 outflow=rel/reach;
                    float d=reach-_Surge.z+.16*crossWave.y+.07*chop.x;
                    float amp=_Surge.w*exp2(-d*d*8);
                    float broken=saturate(.52+.55*crossWave.x+.72*chop.y+.23*longWave.y);
                    if(_Course.z>0)
                    {
                        float progress=saturate(along/_Course.z);
                        amp*=smoothstep(-.5,1,along)*(1-smoothstep(.76,1,progress))*(.24+.76*broken);
                    }
                    if(_Course.z< -1.5)amp*=smoothstep(-.44,-.27,along/reach);
                    if(_Course.z==-.5)
                    {
                        float flow=_Surge.w*smoothstep(.6,2.4,reach)*(1-smoothstep(6,_Surge.z,reach));
                        float phase=reach*.88+t*5.6+2*atan2(rel.y,rel.x)+.24*crossWave.x;
                        float crest=smoothstep(.78,1,sin(phase));
                        slope+=(outflow*(.09+.16*cos(phase))+.07*float2(outflow.y,-outflow.x))*flow;
                        white+=flow*crest*(.16+.55*broken);
                        amp*=.12;
                    }
                    else if(_Course.z==-1)
                    {
                        float vortex=saturate(1-reach*.12)*_Surge.w;
                        slope+=float2(rel.y,-rel.x)/reach*vortex*.52;
                        white+=vortex*pow(saturate(.5+.5*sin(5*atan2(rel.y,rel.x)+reach*5+t*11+chop.x)),6);
                    }
                    slope+=outflow*(amp*.52*sin(d*7-t*6));
                    white+=amp*(.15+.78*broken);
                }
                // A shallow sheet spreads out from the fallen body, smoothing the wind chop inside its rim.
                float pool=0;
                UNITY_BRANCH if(_Course.w>0)
                {
                    float2 rel=p-_Surge.xy;
                    rel-=_Course.xy*clamp(dot(rel,_Course.xy),0,_Course.z);
                    float reach=length(rel)+.001;
                    float shore=reach-_Surge.z+.55*longWave.x+.28*crossWave.y+.09*chop.x;
                    float strength=smoothstep(0,.34,_Course.w)*(1-smoothstep(.56,1,_Course.w));
                    pool=strength*(1-smoothstep(-.25,.09,shore));
                    float lip=strength*exp2(-shore*shore*21);
                    slope=lerp(slope,.026*longWave,pool)+rel/reach*(lip*.24);
                    white+=lip*(.27+.25*chop.y);
                }
                float3 normal=normalize(float3(-slope.x,1,-slope.y));
                float3 reflected=reflect(-view,normal);
                float2 uv=GetNormalizedScreenSpaceUV(i.pos);
                uv.x=1-uv.x;
                float2 bend=mul((float3x3)UNITY_MATRIX_V,float3(slope.x,0,slope.y)).xy;
                float2 offset=float2(bend.x*.21,dot(view.xz,slope)*.63);
                #if !UNITY_UV_STARTS_AT_TOP
                    offset.y=-offset.y;
                #endif
                float2 edge=min(uv,1-uv);
                uv+=offset*saturate(min(edge.x,edge.y)*14)*lerp(1,.38,smoothstep(18,80,dist));
                half3 reflection=SAMPLE_TEXTURE2D_LOD(_Mirror,sampler_Mirror,uv,.52+.3*(1-detail)).rgb;
                half fresnel=.036+.964*pow(1-saturate(dot(view,normal)),5);
                half3 deep=lerp(half3(.005,.032,.039),half3(.012,.083,.087),saturate(.53+.31*longWave.x+2.6*(i.world.y+.032)));
                half3 color=lerp(deep,reflection*half3(.78,.89,.98),.23+.75*fresnel);
                // Feather moonlight across the court and the town quay, following the existing waves.
                float2 basin=float2(p.x,p.y-lerp(35.5,-159,_TownWeather.w))/lerp(float2(19,19),float2(24,15),_TownWeather.w);
                half moonPool=1-smoothstep(.35,1.65,dot(basin,basin));
                half shimmer=saturate(.48+.38*crossWave.y+.26*longWave.x+.24*chop.x*detail);
                color+=half3(.036,.104,.16)*moonPool*(.38+shimmer*shimmer)*(1-.72*fresnel);
                color=lerp(color,color*.54+reflection*.36+half3(.012,.048,.056),pool);
                if(_FishOpacity>0)
                {
                    float2 r=(p-_FishShadow.xy)*.76;
                    float2 axis=_FishShadow.zw;
                    float u=dot(r,axis);
                    float v=dot(r,float2(-axis.y,axis.x))+.16*chop.x+.65*sin(_Time.y*4+u*.66)*saturate(-u*.2);
                    float body=length(float2(u*.19,v*.58));
                    float fins=length(float2((u+.85*abs(v))*.7,v*.34));
                    float tail=length(float2((u+5.1+.62*abs(v))*.94,v*.49));
                    float silhouette=1-smoothstep(.71,1.12,min(body,min(fins,tail)));
                    color=lerp(color,half3(.002,.012,.02)+color*.045,_FishOpacity*silhouette);
                }
                float2 delta=p-float2(0,35.5);
                float rim=length(delta)-20.15+.055*chop.x;
                float glint=smoothstep(-.5,.6,longWave.x+.3*crossWave.y);
                float width=max(.018,fwidth(rim));
                float foam=1-smoothstep(.0,width*1.7,abs(rim));
                float echo=1-smoothstep(.0,width,abs(rim+.18+.04*longWave.y));
                color+=half3(.57,.84,.77)*(.25+.75*glint)*(foam+.44*echo)*saturate(.05/width);
                float lace=smoothstep(.24,.85,white+.33*chop.x+.21*crossWave.y);
                color=lerp(color,half3(.57,.84,.86)+.33*chop.y,lace*saturate(white));
                Light key=GetMainLight(TransformWorldToShadowCoord(i.world));
                half visibility=lerp(key.shadowAttenuation,1,GetMainLightShadowFade(i.world));
                color*=lerp(.22,1,visibility);
                float spec=saturate(dot(reflected,key.direction));
                color+=key.color*visibility*(.18*pow(spec,32)+1.35*pow(spec,280)*detail);
                UNITY_BRANCH if(abs(_BladeGlow.w)>.001)
                {
                    float3 toBlade=_BladeGlow.xyz-i.world;
                    float distanceSq=dot(toBlade,toBlade);
                    float specBlade=saturate(dot(reflected,toBlade*rsqrt(distanceSq+.001)));
                    half3 hue=_BladeGlow.w>0?half3(1,.036,.065):half3(.04,.43,1);
                    color+=hue*abs(_BladeGlow.w)*(.24+1.55*pow(specBlade,26))*exp2(-.68*distanceSq);
                }
                return half4(lerp(color,unity_FogColor.rgb,smoothstep(24,109,dist)*.88),1);
            }
            ENDHLSL
        }
    }
}
