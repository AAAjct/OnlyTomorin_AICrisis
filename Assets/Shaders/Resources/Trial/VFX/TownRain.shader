Shader "Trial/TownRain"
{
    Properties { _Ring("Ring",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _TownWeather;
            CBUFFER_START(UnityPerMaterial)
                float _Ring;
            CBUFFER_END
            struct Pixel {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
            Pixel Vert(float3 pos:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Pixel o;
                float3 p=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(p);
                o.uv=uv*2-1;
                o.color=color;
                half3 view=GetWorldSpaceNormalizeViewDir(p);
                half glint=pow(saturate(dot(-view,_MainLightPosition.xyz)),8);
                half3 light=half3(.43,.52,.66)+_MainLightColor.rgb*(.13+.86*glint)+_TownWeather.z;
                InputData inputData=(InputData)0;
                inputData.positionWS=p;
                inputData.normalizedScreenSpaceUV=ComputeScreenPos(o.pos).xy/max(.01,o.pos.w);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,p);
                    light+=lamp.color*lamp.distanceAttenuation/(1+lamp.distanceAttenuation);
                LIGHT_LOOP_END
                o.color.rgb*=min(light,3);
                o.color.a*=smoothstep(.65,2.7,o.pos.w)*(1-smoothstep(8,26,o.pos.w));
                return o;
            }
            half4 Frag(Pixel i):SV_Target
            {
                half shape;
                if(_Ring>.5)
                {
                    half radius=length(i.uv);
                    half edge=max(.045,fwidth(radius));
                    shape=(1-smoothstep(.01,edge+.03,abs(radius-.82)))*saturate(.14/edge);
                    shape*=.35+.65*abs(i.uv.y);
                }
                else
                {
                    // Integrate a narrow core over the pixel footprint at distance.
                    half width=clamp(.36+.28*fwidth(i.uv.y),.36,1);
                    half y=i.uv.y/width;
                    shape=exp2(-1.8*y*y)*(.42/width)*(1-smoothstep(.38,1,abs(i.uv.x)));
                    shape*=.84-.16*i.uv.x;
                }
                return half4(i.color.rgb,i.color.a*shape);
            }
            ENDHLSL
        }
    }
}
