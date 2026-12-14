Shader "Tomorin/Character Cel"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        [HDR] _EmissionColor("Emission",Color)=(0,0,0,0)
        [HideInInspector] _HitWhite("Hit flash",Float)=0
        [HideInInspector] _TailLight("Tail",Color)=(0,0,0,0)
        [HideInInspector] _Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _EmissionColor, _TailLight;
                half _HitWhite;
            CBUFFER_END
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half2 tailFog:TEXCOORD3;
                half3 localLight:TEXCOORD4;
            };
            Varyings Vert(float3 pos:POSITION,float3 normal:NORMAL,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.uv=TRANSFORM_TEX(uv,_BaseMap);
                o.tailFog=half2(color.a,ComputeFogFactor(o.pos.z));
                o.localLight=VertexLighting(o.world,o.normal);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half facing=dot(n,sun.direction);
                half band=smoothstep(-.12,.015,facing)*sun.shadowAttenuation;
                half3 ambient=max(.065,SampleSH(n))*.64;
                half3 light=ambient+sun.color*lerp(half3(.18,.17,.235),half3(.66,.65,.64),band)+i.localLight;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp=GetAdditionalLight(lightIndex,i.world);
                        light+=lamp.color*lamp.distanceAttenuation*smoothstep(-.12,.12,dot(n,lamp.direction))*.58;
                    LIGHT_LOOP_END
                #endif
                half rim=smoothstep(.68,.94,1-saturate(dot(n,view)));
                half glint=smoothstep(.955,.975,dot(n,SafeNormalize(view+sun.direction)));
                half3 col=albedo*light+sun.color*band*(.085*glint+.105*rim)+_EmissionColor.rgb;
                col+=_TailLight.rgb*i.tailFog.x*(.78+.6*rim);
                return half4(MixFog(lerp(col,half3(1,1,1),_HitWhite),i.tailFog.y),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
