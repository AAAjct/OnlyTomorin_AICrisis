Shader "Tomorin/Vale/Rainwash"
{
    Properties
    {
        _Surface("Surface",2D)="white"{}
        _Relief("Relief",2D)="gray"{}
        _Scale("Grain size",Float)=.34
        _ReliefStrength("Relief strength",Float)=1
        _Weave("Weave",Float)=0
        _Alloy("Metal",Float)=0
        _Wet("Water film",Float)=.35
        _Light("Radiance",Float)=0
        _Paving("Slate",Float)=0
        _Plaster("Lime plaster",Float)=0
        _Ground("Ground", Float)=0
        _Contact("Street occlusion",2D)="white"{}
        _Age("Verdigris",Float)=0
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Scale,_Alloy,_Wet,_Light,_Age,_Ground,_Paving,_Plaster,_ReliefStrength,_Weave;
            CBUFFER_END
            #define REVEAL_DEPTH
            #define REVEAL_MARKET
            #include "Assets/Shaders/TrialReveal.hlsl"
        ENDHLSL
        Pass
        {
            Tags{"LightMode"="UniversalForwardOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Contact);SAMPLER(sampler_Contact);
            TEXTURE2D(_Surface);SAMPLER(sampler_Surface);
            TEXTURE2D(_Relief);SAMPLER(sampler_Relief);
            int _TownCutCount;
            float _TownRain;
            float4 _TownWeather;
            float4 _TownCuts[8],_TownCutAxes[8],_TownCutNormals[8];
            struct Input {float3 pos:POSITION;float3 normal:NORMAL;half4 tint:COLOR;float3 rib:TEXCOORD0;float3 anchor:TEXCOORD2;};
            struct Varying {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half4 color:TEXCOORD2;float3 rib:TEXCOORD3;};
            Varying Vert(Input v)
            {
                Varying o;
                o.world=GustPosition(v.pos,v.anchor);
                o.clip=MarketClipPosition(o.world,v.tint.rgb);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.rib=v.rib;
                o.color=half4(v.tint.rgb,ComputeFogFactor(o.clip.z));
                return o;
            }
            half3 Illuminate(Light l,half3 n,half3 v,half3 base,half film)
            {
                half nl=saturate(dot(n,l.direction));
                half nh=saturate(dot(n,SafeNormalize(v+l.direction)));
                float rough=lerp(.87,.29,film);
                float a2=rough*rough*rough*rough;
                float d=nh*nh*(a2-1)+1;
                half spec=(.008+.018*film)*a2/(d*d+.0001);
                return (base*nl*(1-.48*_Alloy)+nl*spec*lerp(1,base*2,_Alloy))*l.color*l.distanceAttenuation*l.shadowAttenuation;
            }
            half4 Frag(Varying i):SV_Target
            {
                ClipMarket(i.world,i.clip.xy);
                float3 p=i.world;
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(p);
                n*=dot(n,v)<0?-1:1;
                float2 uv=(abs(n.y)>.58?p.xz:abs(n.x)>.65?p.zy:p.xy)*_Scale;
                half3 grain=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,uv).rgb;
                half2 slope=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,uv).xy*2-1;
            #if defined(SHADER_API_MOBILE)
                half3 stain=grain;
                half detail=0;
                half2 micro=0;
            #else
                half3 stain=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,mul(float2x2(.32,.22,-.22,.32),uv)+.38).rgb;
                // Fade sub-pixel detail before it shimmers along grazing wet surfaces.
                float2 fineUV=uv*5.37+.17;
                half detail=1-smoothstep(.006,.042,max(length(ddx(fineUV)),length(ddy(fineUV))));
                half2 micro=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,fineUV).xy*2-1;
            #endif
                // Reduce normal variation when one pixel spans a large patch of the surface.
                float footprint=max(length(ddx(uv)),length(ddy(uv)));
                half resolved=1-smoothstep(.012,.10,footprint);
                slope=(slope+micro*(.46*detail))*_ReliefStrength*lerp(.24,1,resolved);
                if(_Weave>.5)
                {
                    float2 thread=uv*96;
                    half2 weave=sin(thread*TWO_PI)*(1-smoothstep(.16,.48,fwidth(thread)));
                    slope=.18*weave;
                    grain*=1+.16*weave.x*weave.y;
                }
                half pool=smoothstep(.084,.205,stain.g+.08*slope.y+.21*grain.g);
                half up=saturate(n.y);
                half sky=up*up;
                half film=saturate(_Wet+.27*_TownRain*up)*(.1+.9*pool)*lerp(.38,1,sky);
                film=saturate(film+detail*.12*micro.x*film*_ReliefStrength);
                if(_Paving>.5 && _TownRain>0)
                {
                    // Water collects in the low grain, smoothing the reflected lanterns.
                    half puddle=sky*_TownRain*smoothstep(.42,.91,pool+.17*stain.r-.18*grain.r);
                    film=lerp(film,1,puddle);
                    slope*=1-.74*puddle;
                    half2 drift=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,p.xz*.74-float2(.13,.04)*_Time.y).xy*2-1;
                    slope+=drift*(.13*puddle*resolved);
                }
                half3 pigment=lerp(i.color.rgb,dot(i.color.rgb,half3(.35,.5,.15)).xxx,.26);
                half3 base=pigment*pigment*(.45+grain*2.36+stain*.62);
                base*=.85+.32*smoothstep(.11,.4,stain.g+grain.r*.25);
                base=lerp(base,half3(.024,.177,.14),_Age*smoothstep(.25,.46,grain.r+stain.r*.69));
                // Break up the bare slopes above the waterfront with broad seams and moss.
                if(p.z>-158 && p.y>10 && abs(p.x)>12 && _Light==0 && _Plaster==0 && _Weave==0)
                {
                    half ridge=smoothstep(10,21,p.y)*smoothstep(12,26,abs(p.x))*smoothstep(-158,-145,p.z);
                    float2 rock=float2(p.x+.57*p.z+.23*p.y,p.y*.52)*.057;
                    half seam=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,rock).g;
                    half moss=smoothstep(.15,.72,n.y+seam-.34);
                    base*=lerp(1,lerp(half3(.74,.67,.62),half3(.21,.34,.23),moss)*(.45+seam*2),ridge);
                }
                half damp=1-smoothstep(5.94,7.12,p.y+stain.g*.86);
                half wear=1-smoothstep(.19,.59,grain.g+.12*stain.g);
                base*=1-_Plaster*(.67+.19*wear+.07*damp);
                base*=1-.18*film-damp*.32*(1-_Ground);
                base+=.008*sqrt(saturate(pigment));
                half3 tangent=abs(n.y)<=.58 && abs(n.x)>.65?half3(0,0,1):half3(1,0,0);
                half3 bitangent=abs(n.y)>.58?half3(0,0,1):half3(0,1,0);
                half3 relief=tangent*slope.x+bitangent*slope.y;
                n=normalize(n+(.65-.48*film)*(relief-n*dot(relief,n)));
                half fresnel=pow(1-saturate(dot(n,v)),4);
                Light key=GetMainLight(TransformWorldToShadowCoord(p));
                key.shadowAttenuation=lerp(key.shadowAttenuation,1,GetMainLightShadowFade(p));
                half3 ambient=lerp(half3(.046,.044,.057),half3(.15,.21,.30),saturate(n.y*.5+.5));
                half specFilm=film*lerp(.65,1,resolved);
                half3 col=base*max(SampleSH(n)*.39,ambient)+Illuminate(key,n,v,base,specFilm*(1-.64*_Ground));
                InputData inputData=(InputData)0;
                inputData.positionWS=p;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l=GetAdditionalLight(lightIndex,p);
                    // Soften both the point-source hotspot and the terminator on nearby stone.
                    l.distanceAttenuation/=1+2.15*_TownRain*l.distanceAttenuation;
                    col+=base*l.color*l.distanceAttenuation*.16*_TownRain;
                    col+=Illuminate(l,n,v,base,specFilm)*lerp(1,.66,_Plaster);
                    if(_Paving>.5)
                    {
                        half3 ray=reflect(-v,n);
                        half streak=pow(saturate(dot(ray.xz,l.direction.xz)+ray.y*l.direction.y),44);
                        col+=l.color*l.distanceAttenuation*streak*film*.21;
                    }
                LIGHT_LOOP_END
                if(_Ground>.5)
                {
                    half ao=SAMPLE_TEXTURE2D(_Contact,sampler_Contact,(p.xz+float2(60,275))/float2(120,105)).r;
                    half3 reflected=reflect(-v,n);
                    half openSky=smoothstep(.07,.49,reflected.y+.14*stain.r);
                    half3 overcast=lerp(half3(.28,.32,.35),half3(.78,.86,.95),openSky);
                    col+=_Paving*film*(.038+.36*fresnel)*overcast*sky*lerp(.32,1,key.shadowAttenuation);
                    col*=ao*(.8+.23*pool);
                }
                else
                {
                    half3 reflected=reflect(-v,n);
                    col+=film*(.47*fresnel+.026)*half3(.21,.32,.45)*saturate(reflected.y+.4);
                    col+=_Alloy*base*(.18+1.05*saturate(reflected.y));
                }
                col*=lerp(half3(1,1,1),half3(.92,.63,.49),_TownWeather.x);
                col*=lerp(half3(1,1,1),half3(.33,.46,.72),_TownWeather.y*(1-saturate(_TownWeather.z)));
                col+=half3(.006,.015,.031)*_TownWeather.y*saturate(.35+.65*n.y);
                col+=_Light*(1-.65*_TownRain+.35*_TownWeather.y)*i.color.rgb*i.color.rgb*half3(1,.75,.68)*(.16+grain.g*.57+.64*saturate(dot(n,v)));
                if(_Light>0 && i.rib.y>.5)
                {
                    float h=i.rib.x;
                    float a=i.rib.z;
                    float style=i.rib.y;
                    float phase=h*7;
                    float width=clamp(fwidth(phase),.012,.48);
                    float hoop=1-smoothstep(.032,.032+width,abs(frac(phase+.5)-.5));
                    float rib=a*(style>3.5?4:9);
                    half ribs=smoothstep(.92,.998,cos(rib))*(1-smoothstep(.3,2,fwidth(rib)));
                    half rim=1-smoothstep(.045,.086,min(h,1-h));
                    half3 paper=style<1.5 || (style>2.5 && style<3.5)?half3(1,.036,.022):
                        style<2.5?half3(1,.72,.15):half3(1,.965,.89);
                    half transmission=.32+.68*sin(saturate(h)*PI);
                    half fibers=.91+.15*grain.g+.07*micro.x*detail;
                    col=paper*_Light*transmission*fibers*(1-.28*hoop-.23*ribs)*(1-.8*rim);
                }
                [loop] for(int k=0;k<_TownCutCount;k++)
                {
                    float3 delta=p-_TownCuts[k].xyz;
                    if(dot(delta,delta)>.36)continue;
                    float3 normal=_TownCutNormals[k].xyz;
                    float3 axis=_TownCutAxes[k].xyz;
                    if(abs(dot(i.normal,normal))<.52 || abs(dot(delta,normal))>.38)continue;
                    float u=dot(delta,axis);
                    float vCut=dot(delta,cross(axis,normal))+.009*(grain.r-.5);
                    float width=.015*saturate(1-u*u*10);
                    float groove=1-smoothstep(width*.42,width+.002,abs(vCut));
                    float lip=1-smoothstep(.001,.006,abs(vCut-width));
                    half3 dust=lerp(half3(.52,.47,.39),half3(.63,.32,.12),_TownCuts[k].w);
                    col=col*(1-.84*groove*saturate(width*180))+dust*lip*saturate(width*125)*.65;
                    float heat=saturate(1-(_Time.y-_TownCutNormals[k].w)*4.5);
                    float glint=exp2(-abs(vCut)*68)*(1-smoothstep(.08,.35,abs(u)));
                    col+=lerp(half3(.12,1.05,3),half3(3,.09,.055),_TownCutAxes[k].w)*glint*heat*heat;
                }
                col=lerp(col,dot(col,half3(.28,.58,.14)).xxx,.14);
                half mist=_TownRain*smoothstep(9,48,i.clip.w);
                col=lerp(col,half3(.19,.24,.32)+.36*_TownWeather.z,.28*mist*(1-smoothstep(18,48,i.clip.w)));
                col=ValleyMist(col,p,i.clip.w,_TownRain,_TownWeather.z);
                return half4(MixFog(col,i.color.a),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Tags{"LightMode"="DepthOnly"}
            Cull Off ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RevealVert
            #pragma fragment RevealDepth
            ENDHLSL
        }
        Pass
        {
            Tags{"LightMode"="DepthNormalsOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RevealVert
            #pragma fragment RevealDepth
            ENDHLSL
        }
    }
}
