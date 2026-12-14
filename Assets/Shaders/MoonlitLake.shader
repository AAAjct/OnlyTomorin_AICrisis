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
            float4 _Surge, _Course, _Ripples[10];
            float4 _TownWeather;
            float _RippleCount, _TownRain, _FishOpacity;
            float4 _FishShadow, _Wake;
            struct Surface {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float2 slope:TEXCOORD1;};
            Surface Vert(float3 position:POSITION)
            {
                Surface o;
                float3 p=TransformObjectToWorld(position);
                float3 kx=float3(.74,-1.35,2.21),kz=float3(1.1,1.8,.58);
                float3 phase=p.x*kx+p.z*kz-_Time.y*float3(1.46,1.83,2.07);
                float3 amplitude=float3(.025,.014,.009);
                p.y+=dot(sin(phase),amplitude);
                float3 gradient=cos(phase)*amplitude;
                o.slope=float2(dot(gradient,kx),dot(gradient,kz));
                if(_Surge.w>0)
                {
                    float2 rel=p.xz-_Surge.xy;
                    float d=length(rel)-_Surge.z;
                    if(_Course.z>0)d=length(rel-_Course.xy*clamp(dot(rel,_Course.xy),0,_Course.z))-_Surge.z;
                    p.y+=.22*_Surge.w*exp2(-d*d*1.8);
                }
                [loop] for(int j=0;j<(int)_RippleCount;j++)
                {
                    float4 wave=_Ripples[j];
                    float d=length(p.xz-wave.xy)-wave.z;
                    p.y+=wave.w*.18*exp2(-d*d*1.9);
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
                if(dist<55)
                {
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
                        float amp=wave.w*exp2(-d*d*lerp(22,3,saturate(wave.w)));
                        slope+=v/r*(.54*amp*sin(d*13));
                        white+=amp*(.82+.7*chop.y);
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
                    if(_Course.z< -1.5)amp*=smoothstep(-.44,-.27,along/reach);
                    if(_Course.z== -1)
                    {
                        float vortex=saturate(1-reach*.12)*_Surge.w;
                        slope+=float2(rel.y,-rel.x)/reach*vortex*.52;
                        white+=vortex*pow(saturate(.5+.5*sin(5*atan2(rel.y,rel.x)+reach*5+t*11+chop.x)),6);
                    }
                    slope+=outflow*(amp*.52*sin(d*7-t*6));
                    white+=amp*(.15+.78*broken);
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
                float spec=saturate(dot(reflected,normalize(float3(.012,.186,1))));
                color+=lerp(half3(1,.63,.29),half3(.18,.29,.46),_TownRain)*(.24*pow(spec,60)+1.95*pow(spec,550)*detail);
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
                color*=lerp(.42,1,key.shadowAttenuation);
                return half4(lerp(color,unity_FogColor.rgb,smoothstep(24,109,dist)*.88),1);
            }
            ENDHLSL
        }
    }
}
