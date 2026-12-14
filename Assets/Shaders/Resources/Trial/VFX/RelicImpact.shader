Shader "Trial/RelicImpact"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+21" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings Vert(float4 pos:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                Varyings o;
                o.position=TransformObjectToHClip(pos.xyz);
                o.uv=uv*2-1;
                o.color=color;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.uv;
                float r2=dot(p,p);
                half ember=step(i.color.b,i.color.r);
                half3 tint=lerp(half3(.025,.31,1.5),half3(1.65,.018,.032),ember);
                half3 core=lerp(half3(.53,1.15,1.85),half3(1.75,.32,.12),ember);
                // The impact flash uses the same atlas-free material as the fragments.
                if(i.color.g>.5)
                {
                    float rays=exp2(-abs(p.y)*58-abs(p.x)*4)+.44*exp2(-abs(p.x)*74-abs(p.y)*8);
                    return half4((core*rays+tint*exp2(-r2*6)*.68)*i.color.a*saturate(1-r2),0);
                }
                // Curving embers and faceted ice splinters, each with a luminous inner edge.
                float x=p.x-ember*(.36*p.y*p.y-.08);
                float shard=abs(x)*2.85+abs(p.y)*1.12;
                float coal=length(float2(x*3.6,p.y*1.25))+.26*p.y;
                float d=lerp(shard,coal,ember);
                float aa=max(.025,fwidth(d)*.55);
                float body=1-smoothstep(.78-aa,.78+aa,d);
                float facet=lerp(.35+.65*step(0,x+.13*p.y),1,ember);
                half3 light=tint*(body*facet+.42*exp2(-r2*5))+core*exp2(-d*d*6);
                return half4(light*i.color.a*saturate((1-r2)*5),0);
            }
            ENDHLSL
        }
    }
}
