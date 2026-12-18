Shader "Tomorin/Tidal Strokes"
{
    Properties
    {
        _BaseColor("Water",Color)=(.18,.84,1,1)
        _Normals("Surface",2D)="gray"{}
        _Cull("Cull",Float)=0
        _Drop("Spray",Float)=0
        _Crown("Splash crown",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Cull [_Cull] ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Normals); SAMPLER(sampler_Normals);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Drop, _Crown;
            CBUFFER_END
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float3 radial:TEXCOORD2; };
            Varying Vert(float3 positionOS:POSITION,float2 uv:TEXCOORD0)
            {
                Varying o;
                float3 p=TransformObjectToWorld(positionOS);
                o.radial=p-TransformObjectToWorld(float3(0,0,0));
                if(_Drop>1.5)
                {
                    float phase=dot(o.radial,float3(8,12,6))+_Time.y*5+dot(p.xz,float2(.7,.3));
                    p+=o.radial*(.057*sin(phase)+.032*cos(phase*1.8+o.radial.x*9));
                }
                else if(_Drop<.5)
                {
                    if(_Crown>.5)uv.y=saturate(positionOS.y*1.58);
                    else
                    {
                        float taper=smoothstep(0,.32,min(uv.x,1-uv.x));
                        p.y=lerp(TransformObjectToWorld(float3(0,0,0)).y-.05,p.y,taper);
                    }
                    float phase=dot(p.xz,float2(9,6.2))-_Time.y*9;
                    float breaker=sin(phase)+.45*sin(phase*2.2);
                    p.y+=uv.y*uv.y*(.095*breaker+.06*sin(phase*.43));
                    p.xz+=uv.y*.045*float2(breaker,cos(phase));
                }
                o.world=p;o.pos=TransformWorldToHClip(p);o.uv=uv;
                return o;
            }
            half4 Frag(Varying i):SV_Target
            {
                float2 screen=GetNormalizedScreenSpaceUV(i.pos);
                if(_Drop>1.5)
                {
                    float3 radial=normalize(i.radial);
                    float2 flow=radial.xy*.28+radial.z*.16+_Time.y*float2(.13,-.29)+i.world.xz*.037;
                    float2 ripple=SAMPLE_TEXTURE2D(_Normals,sampler_Normals,flow).rg*2-1;
                    float3 n=normalize(radial+float3(ripple.x,ripple.y,-ripple.x)*.27);
                    float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                    float grazing=1-saturate(dot(n,eye));
                    float rim=grazing*grazing;
                    float2 bend=mul((float3x3)UNITY_MATRIX_V,n).xy*(.025-.013*rim);
                    half3 lake=SampleSceneColor(saturate(screen-bend))*half3(.65,.89,.96);
                    float3 reflected=reflect(-eye,n);
                    half3 sky=lerp(half3(.025,.10,.14),half3(.76,.88,.94),smoothstep(-.18,.42,reflected.y));
                    float highlight=pow(saturate(dot(reflected,GetMainLight().direction)),56);
                    return half4(lerp(lake,sky,.21+.68*rim)+highlight*2+rim*.36,.78+.22*rim);
                }
                if(_Drop>.5)
                {
                    float2 q=i.uv*2-1;
                    float d=dot(q,q);
                    clip(.93-d);
                    float glint=pow(saturate(1-length(q+float2(.26,.32))),5);
                    half3 col=SampleSceneColor(saturate(screen-.003*q))*.8+half3(.42,.55,.6)*d+glint*2.6;
                    return half4(col,smoothstep(0,.26,.94-d)*.86);
                }
                float2 coord=i.world.xz*.39+i.world.y*float2(.17,.38);
                float t=_Time.y;
                float2 swell=SAMPLE_TEXTURE2D(_Normals,sampler_Normals,coord+float2(.09,-.37)*t).rg*2-1;
                float2 chop=SAMPLE_TEXTURE2D(_Normals,sampler_Normals,coord.yx*2.8+swell*.10+t*.29).rg*2-1;
                float v=saturate(i.uv.y);
                float3 normal=normalize(cross(ddy(i.world),ddx(i.world))+float3(0,1e-8,0));
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                normal=faceforward(normal,-view,normal);
                normal=normalize(normal+float3(swell.x,chop.y,swell.y)*.24);
                float fresnel=.02+.98*pow(1-saturate(dot(view,normal)),5);
                float2 warp=mul((float3x3)UNITY_MATRIX_V,normal).xy*.013+.006*chop;
                half3 behind=SampleSceneColor(saturate(screen+warp));
                Light sun=GetMainLight();
                half3 sky=max(SampleSH(reflect(-view,normal)),half3(.18,.24,.29));
                float spec=pow(saturate(dot(reflect(-view,normal),sun.direction)),72);
                float crest=smoothstep(.52,1,v+.19*swell.x);
                float froth=smoothstep(.42,.92,crest*.66+.58*chop.x+.28*swell.y);
                float torn=1-smoothstep(.89,1.13,v+.14*chop.y+.08*swell.x);
                half3 water=behind*half3(.76,.91,.94)+_BaseColor.rgb*.065;
                half3 body=lerp(water,sky,fresnel)+sun.color*spec*.82;
                half3 whitewater=half3(.64,.76,.78)*(.55+sky*.42+sun.color*.24);
                body=lerp(body,whitewater,froth);
                float alpha=saturate(.22+.31*v+.68*froth+.42*fresnel+spec);
                if(_Crown<.5)torn*=smoothstep(0,.23,min(i.uv.x,1-i.uv.x)+.07*chop.y);
                return half4(body,alpha*_BaseColor.a*torn*smoothstep(0,.13,v));
            }
            ENDHLSL
        }
    }
}
