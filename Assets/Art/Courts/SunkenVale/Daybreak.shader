Shader "Tomorin/Vale/Daybreak"
{
    Properties { _Map("Panorama",2D)="gray"{} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _TownRain;
            TEXTURE2D(_Map);SAMPLER(sampler_Map);
            struct Output {float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
            Output Vert(float3 p:POSITION)
            {
                Output o;o.pos=TransformObjectToHClip(p);o.ray=p;return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float3 d=normalize(i.ray);
                float u=atan2(d.x,d.z)*.15915494+.5;
                float v=.419+asin(clamp(d.y,-1,1))*.37;
                float seam=min(u,1-u);
                float2 uv=float2(lerp(.5,u,smoothstep(0,.12,1-abs(d.y))),saturate(v));
                float2 dx=ddx(uv),dy=ddy(uv);
                dx.x-=round(dx.x);dy.x-=round(dy.x);
                half3 color=SAMPLE_TEXTURE2D_GRAD(_Map,sampler_Map,uv,dx,dy).rgb;
                if(seam<.035)
                {
                    half3 other=SAMPLE_TEXTURE2D_GRAD(_Map,sampler_Map,float2(1-uv.x,v),dx,dy).rgb;
                    color=lerp(other,color,.5+.5*smoothstep(0,.035,seam));
                }
                color*=half3(1.22,1.19,1.12);
                half cloud=dot(color,half3(.27,.58,.15));
                color=lerp(color,half3(.21,.27,.34)+cloud*half3(.82,.87,.91),_TownRain);
                color=lerp(unity_FogColor.rgb,color,smoothstep(-.058,.136,d.y));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}

