Shader "Tomorin/Steel Glint"
{
    Properties { _Aura("Aura",Float)=0 _BaseColor("Tint",Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }
            ZTest LEqual
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Aura;
            CBUFFER_END
            struct Attributes { float4 position:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float x=i.uv.x;
                float d=abs(i.uv.y*2-1);
                if(_Aura>.5)return half4(i.color.rgb,i.color.a*(1-d)*(1-d))*_BaseColor;
                float steel=1-smoothstep(.12,.38+min(.28,fwidth(d)),d);
                float soft=1-smoothstep(.10,1,d);
                float blade=smoothstep(0,.26,x)*(1-smoothstep(.86,1,x));
                return half4(i.color.rgb+half3(.20,.21,.16)*steel,i.color.a*blade*(.39*soft+.45*steel));
            }
            ENDHLSL
        }
    }
}
