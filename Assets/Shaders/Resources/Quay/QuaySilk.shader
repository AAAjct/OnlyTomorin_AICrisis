Shader "Trial/QuaySilk"
{
    Properties
    {
        _MainTex ("Color", 2D) = "white" {}
        _Color ("Tint",Color) = (1,1,1,1)
        _Gleam ("Eye sheen",Float) = 0
        _Metal ("Metal",Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _Color, _Eye;
            float _Gleam, _Metal;
            CBUFFER_END
            struct V {float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;};
            V Vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0)
            {
                V o;o.w=TransformObjectToWorld(p.xyz);o.p=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(n);o.uv=uv;return o;
            }
            half4 SurfaceColor(V i)
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*_Color;
                clip(c.a-.38);
                return c;
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(V i):SV_Target
            {
                SurfaceColor(i);
                return i.p.z;
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthNormals
            half4 DepthNormals(V i):SV_Target
            {
                SurfaceColor(i);
                return half4(normalize(i.n),0);
            }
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
                half4 c=SurfaceColor(i);
                half3 n=normalize(i.n), v=GetWorldSpaceNormalizeViewDir(i.w);
                Light sun=GetMainLight();
                half diffuse=smoothstep(-.25,.32,dot(n,sun.direction));
                half rim=pow(1-saturate(abs(dot(n,v))),3);
                half3 lit=c.rgb*(half3(.52,.56,.7)+.32*SampleSH(n)+.41*diffuse*sun.color);
                lit+=half3(.23,.56,.95)*rim*(.32+_Metal);
                lit=lerp(lit,c.rgb*(.42+.54*diffuse+.16*n.y)+.35*rim+1.25*pow(saturate(dot(n,normalize(v+sun.direction))),24),_Metal);
                if(_Gleam>0)
                {
                    float3 d=i.w-_Eye.xyz;
                    half iris=saturate((c.b-c.r)*5)*(1-smoothstep(.046,.078,abs(d.y)));
                    float sweep=frac(_Time.y*.65+d.x*3+d.y*6);
                    lit+=iris*half3(.22,1.55,2.3)*pow(saturate(1-abs(sweep-.5)*6),2);
                }
                return half4(lit,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
