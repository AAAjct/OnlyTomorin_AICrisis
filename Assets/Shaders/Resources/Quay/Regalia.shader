Shader "Trial/Regalia"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 tint:COLOR;
                float along:TEXCOORD2;
            };
            V Vert(float3 p:POSITION, float3 n:NORMAL, half4 tint:COLOR)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                o.tint=half4(SRGBToLinear(tint.rgb),tint.a);
                o.along=p.y+.46*p.x;
                return o;
            }
        ENDHLSL
        // The lock camera primes depth. Use the same transformed vertices in all passes.
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(V i):SV_Target { return i.pos.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normals
            half4 Normals(V i):SV_Target { return half4(normalize(i.normal),0); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(V i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 r=reflect(-view,n);
                half light=smoothstep(-.16,.18,dot(n,GetMainLight().direction));
                half bevel=pow(1-saturate(dot(view,n)),4);
                float stripe=abs(r.y+.31*r.x+i.along*.82-.34);
                half shine=1-smoothstep(.035,.094,stripe);
                half3 base=i.tint.rgb;
                float band=abs(frac(i.along*4.3+r.y*.16)-.5);
                half flash=(1-smoothstep(.025,.083,band))+.34*(1-smoothstep(.12,.24,band));
                half3 metal=base*(.56+.46*light+.18*r.y+shine*.61);
                metal+=flash*sqrt(base)*half3(.64,.6,.55);
                metal+=sqrt(base)*(.32*shine+.53*bevel);
                half3 enamel=base*(.85+.28*light+.12*bevel);
                return half4(lerp(metal,enamel,i.tint.a),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}