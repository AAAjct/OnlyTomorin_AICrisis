Shader "Trial/ContactStroke"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 position:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            V Vert(float4 pos:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                V o;
                o.position=TransformObjectToHClip(pos.xyz);
                o.uv=uv;
                o.color=color;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float d=abs(i.uv.y*2-1);
                float aa=max(.045,fwidth(d)*.55);
                half3 tint=i.color.b>i.color.r?half3(.04,.72,1.55):half3(1.65,.42,.035);
                half3 rim=lerp(tint,half3(.045,.019,.053),smoothstep(.58-aa,.68+aa,d));
                half3 rgb=lerp(half3(2,1.95,1.65),rim,smoothstep(.21-aa,.36+aa,d));
                return half4(rgb,i.color.a*(1-smoothstep(.79-aa,1+aa,d)));
            }
            ENDHLSL
        }
    }
}
