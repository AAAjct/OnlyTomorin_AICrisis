Shader "Tomorin/Character Cel"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        [HDR] _EmissionColor("Emission",Color)=(0,0,0,0)
        [HideInInspector] _SoftLighting("Soft lighting",Range(0,1))=0
        [HideInInspector] _LakeFade("Lake dissolve",Float)=0
        [HideInInspector] _SwordContact("Sword contact",Vector)=(0,0,0,0)
        [HideInInspector] _HitWhite("Hit flash",Float)=0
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
                float4 _BaseMap_ST, _SwordContact;
                half4 _BaseColor, _EmissionColor;
                half _HitWhite, _LakeFade, _SoftLighting;
            CBUFFER_END
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half fog:TEXCOORD3;
                half3 localLight:TEXCOORD4;
            };
            Varyings Vert(float3 pos:POSITION,float3 normal:NORMAL,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.uv=TRANSFORM_TEX(uv,_BaseMap);
                o.fog=ComputeFogFactor(o.pos.z);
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
                half band=smoothstep(-.12-.36*_SoftLighting,.015+.53*_SoftLighting,facing)
                    *lerp(sun.shadowAttenuation,1,.38*_SoftLighting);
                half3 ambient=max(.065,SampleSH(n))*.64;
                half3 light=ambient+sun.color*lerp(half3(.18,.17,.235),half3(.66,.65,.64),band)+i.localLight;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                    uint count=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light lamp=GetAdditionalLight(lightIndex,i.world);
                        light+=lamp.color*lamp.distanceAttenuation*smoothstep(-.12-.38*_SoftLighting,.12+.45*_SoftLighting,dot(n,lamp.direction))*.58;
                    LIGHT_LOOP_END
                #endif
                half rim=smoothstep(.68,.94,1-saturate(dot(n,view)));
                half glint=smoothstep(.955,.975,dot(n,SafeNormalize(view+sun.direction)));
                half3 col=albedo*light+sun.color*band*(.085*glint*(1-.9*_SoftLighting)+.105*rim)+_EmissionColor.rgb;
                UNITY_BRANCH if(_LakeFade>0)
                {
                    half fresnel=pow(1-saturate(dot(n,view)),4);
                    half3 water=lerp(half3(.012,.068,.086),SampleSH(reflect(-view,n)),.18+.68*fresnel);
                    col=lerp(col,water+sun.color*glint*.25,smoothstep(0,.62,_LakeFade));
                }
                UNITY_BRANCH if(_HitWhite>0)
                {
                    float3 delta=i.world-_SwordContact.xyz;
                    half glow=exp2(-1.65*dot(delta,delta));
                    half3 blade=_SwordContact.w>0?half3(1,.028,.06):half3(.033,.4,1);
                    col+=_HitWhite*(1+blade*26*glow*abs(_SwordContact.w));
                }
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
