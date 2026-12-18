Shader "Trial/HammerWake"
{
    Properties
    {
        _Arc ("Motion and fade", Vector) = (0,0,0,1)
        _Mist ("Flow", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Cull Back ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Arc;
            CBUFFER_END
            TEXTURE2D(_Mist);
            SAMPLER(sampler_Mist);
            struct Varyings { float4 position:SV_POSITION; float3 local:TEXCOORD0; float facing:TEXCOORD1; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                float back=saturate(-p.z);
                float3 shell=p*(.39+.17*back);
                shell.z-=.44*back*back;
                float3 world=TransformObjectToWorld(shell);
                o.position=TransformWorldToHClip(world);
                o.local=p;
                o.facing=dot(TransformObjectToWorldNormal(p),GetWorldSpaceNormalizeViewDir(world));
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 p=i.local;
                float2 uv=.5+.31*p.xy+float2(.1,-.14)*(p.z+_Arc.z);
                float mist=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,uv).a;
                float rim=pow(saturate(1-i.facing),3);
                float wave=abs(p.z+.12+.45*_Arc.z-.13*mist);
                float curl=exp2(-wave*32)+.5*exp2(-abs(wave-.26)*38);
                float front=smoothstep(-.86,.28,p.z);
                half3 gold=half3(1.3,.76,.29)*rim*front;
                half3 air=half3(.98,.82,.56)*(curl*.84+rim*.15+.05);
                float wisps=smoothstep(-.9,-.22,p.z+.32*mist);
                return half4((gold+air)*(.12+.82*mist)*wisps*_Arc.w,0);
            }
            ENDHLSL
        }
    }
}
