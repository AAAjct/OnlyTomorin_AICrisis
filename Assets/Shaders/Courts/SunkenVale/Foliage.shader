Shader "Tomorin/Vale/Foliage"
{
    Properties
    {
        _BaseMap("Branches",2D)="white"{}
        _BaseColor("Tint",Color)=(1,1,1,1)
        _Cutoff("Cutoff",Range(0,1))=.42
        _Cull("Cull",Float)=0
        _Pine("Pine",Float)=0
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout"}
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Cutoff,_Pine;
            CBUFFER_END
            #define REVEAL_DEPTH
            #define REVEAL_LEAF
            #include "Assets/Shaders/TrialReveal.hlsl"
        ENDHLSL
        Pass
        {
            Tags{"LightMode"="UniversalForwardOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma shader_feature_local _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _TownRain;
            float4 _TownWeather;
            struct Input {float3 pos:POSITION;half3 normal:NORMAL;float2 uv:TEXCOORD0;half4 tint:COLOR;};
            struct Output {float4 clip:SV_POSITION;float3 world:TEXCOORD0;float2 uv:TEXCOORD1;half3 light:TEXCOORD2;half4 shade:TEXCOORD3;};
            Output Vert(Input i)
            {
                Output o;
                o.world=TransformObjectToWorld(i.pos);
                o.clip=MarketClipPosition(o.world,i.tint.rgb);
                o.uv=i.uv;
                half3 n=TransformObjectToWorldNormal(i.normal);
                half3 sun=GetMainLight().direction;
                half facing=abs(dot(n,sun));
                half crown=saturate((i.pos.y-3)*.115);
                half variation=sin(dot(o.world,float3(1.82,2.63,.79)));
                half3 tint=lerp(half3(.75,.46,.29),half3(1.12,1.31,.94),.5+.5*variation);
                o.shade=half4(lerp(tint*(.32+.68*crown),i.tint.rgb,_Pine),ComputeFogFactor(o.clip.z));
                o.light=half3(lerp(.24+.55*facing,.58,_Pine),saturate(dot(GetWorldSpaceNormalizeViewDir(o.world),-sun)),i.uv.y);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                ClipMarket(i.world,i.clip.xy);
                half4 leaf=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                clip(leaf.a-_Cutoff);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                sun.shadowAttenuation=lerp(sun.shadowAttenuation,1,GetMainLightShadowFade(i.world));
                half3 maple=lerp(leaf.rgb,leaf.rrr,.32)*_BaseColor.rgb;
                half3 base=lerp(maple,leaf.rgb,_Pine)*i.shade.rgb;
                half transmission=pow(i.light.y,4)*(.2+.54*i.light.z)*(1-_Pine);
                half3 col=base*(half3(.26,.31,.36)*(1-.51*_TownRain)+sun.color*(i.light.x+transmission)*lerp(.22,1,sun.shadowAttenuation));
                col*=lerp(1,.78+.42*i.light.z+.18*i.light.y,_Pine);
                col=ValleyMist(col,i.world,i.clip.w,_TownRain,_TownWeather.z);
                return half4(MixFog(col,i.shade.a),1);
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
