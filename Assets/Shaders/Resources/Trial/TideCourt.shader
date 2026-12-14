Shader "Tomorin/Tide Court"
{
    Properties
    {
        _Grain("Grain",2D)="white" {}
        _Detail("Surface",2D)="white" {}
        _Relief("Normal",2D)="bump" {}
        _Lantern("Lantern",Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Lantern;
            CBUFFER_END
            #define REVEAL_DEPTH
            #include "Assets/Shaders/TrialReveal.hlsl"
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Paint
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            struct Vertex {float3 position:POSITION; float3 normal:NORMAL; half4 color:COLOR;};
            struct Pixel {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half4 tint:COLOR;};
            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.world=TransformObjectToWorld(v.position);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.tint=half4(v.color.rgb,ComputeFogFactor(o.clip.z));
                return o;
            }
            half4 Paint(Pixel i):SV_Target
            {
                ClipMarket(i.world,i.clip.xy);
                half3 base=i.tint.rgb*i.tint.rgb;
                half3 n=normalize(i.normal);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float2 uv=abs(n.y)>.62 ? i.world.xz : (abs(n.z)>.6 ? i.world.xy : i.world.zy);
                uv*=.28;
                half3 pigment=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,uv).rgb;
                half2 bump=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,uv).xy*2-1;
                half patina=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,i.world.xz*.069).r;
                half3 tangent=abs(n.z)>.6 || abs(n.y)>.62 ? half3(1,0,0):half3(0,0,1);
                half3 bitangent=abs(n.y)>.62 ? half3(0,0,1):half3(0,1,0);
                n=normalize(n+.55*(bump.x*tangent+bump.y*bitangent));
                Light key=GetMainLight(TransformWorldToShadowCoord(i.world));
                half lighting=saturate(dot(n,key.direction))*(.12+.88*key.shadowAttenuation);
                half3 sky=max(SampleSH(n),half3(.045,.052,.067));
                half3 diffuse=sky+key.color*lighting;
                half wet=saturate(n.y)*smoothstep(.52,.94,patina+.16-pigment.g);
                half gloss=lerp(24,112,wet);
                half shine=pow(saturate(dot(n,SafeNormalize(view+key.direction))),gloss);
                half3 col=base*diffuse*(.45+2.55*pigment)*(1-.2*wet);
                col+=key.color*shine*(.055+.48*wet)*lighting;
                col+=wet*sky*.65*pow(1-saturate(dot(view,n)),4);
                col+=base*_Lantern;
                return half4(MixFog(col,i.tint.w),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            Cull Off ColorMask 0
            HLSLPROGRAM
            #pragma vertex RevealVert
            #pragma fragment RevealDepth
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex RevealVert
            #pragma fragment RevealDepth
            ENDHLSL
        }
    }
}
