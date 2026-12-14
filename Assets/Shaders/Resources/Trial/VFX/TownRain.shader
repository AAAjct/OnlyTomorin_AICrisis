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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Ring;
            CBUFFER_END
            struct Pixel {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
            Pixel Vert(float3 pos:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Pixel o;
                o.pos=TransformObjectToHClip(pos);
                o.uv=uv*2-1;
                o.color=color;
                o.color.a*=smoothstep(.75,2.4,o.pos.w)*(1-smoothstep(7,13,o.pos.w));
                return o;
            }
            half4 Frag(Pixel i):SV_Target
            {
                half radius=length(i.uv);
                half edge=max(.045,fwidth(radius));
                half shape=_Ring>.5 ? (1-smoothstep(.01,edge+.03,abs(radius-.82)))*saturate(.14/edge)
                    : exp2(-3.8*dot(i.uv,i.uv))*saturate(4-4*radius);
                return half4(i.color.rgb,i.color.a*shape);
            }
            ENDHLSL
        }
    }
}
