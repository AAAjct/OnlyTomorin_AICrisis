Shader "Tomorin/Signature Silk Light"
{
    Properties
    {
        [HideInInspector] _DepthTest("Depth",Float)=4
        [HideInInspector] _StencilMask("Stencil mask",Float)=8
        [HideInInspector] _StencilTest("Stencil",Float)=8
        _BaseColor("Tint",Color)=(1,1,1,1) _BaseMap("Detail",2D)="white"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Stencil { Ref [_StencilMask] ReadMask [_StencilMask] Comp [_StencilTest] }
            ZTest [_DepthTest]
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _BLADE_SPARK
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR; };
            struct V { float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR; };
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            CBUFFER_END
            V Vert(A i){V o;o.vertex=TransformObjectToHClip(i.vertex.xyz);o.uv=i.uv;o.color=i.color*_BaseColor;return o;}
            half4 Frag(V i):SV_Target
            {
                #if defined(_BLADE_SPARK)
                float2 q=i.uv*2-1;
                float r=dot(q,q);
                half glow=exp2(-4*r);
                half core=exp2(-32*q.y*q.y-4*q.x*q.x);
                return half4(i.color.rgb*(glow*1.35+core*3.5)+core*core*.95,i.color.a);
                #else
                float edge=saturate(1-abs(i.uv.y*2-1));
                float flow=.82+.18*sin(i.uv.x*18-_Time.y*7);
                float core=pow(edge,12);
                float glow=pow(edge,1.8)*flow;
                return half4(lerp(i.color.rgb*1.7,float3(1,.94,.98)*2,core*.45),i.color.a*glow);
                #endif
            }
            ENDHLSL
        }
    }
}
