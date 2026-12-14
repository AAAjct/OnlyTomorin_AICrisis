Shader "Tomorin/Tidal Strokes"
{
    Properties
    {
        _BaseColor("Water",Color)=(.18,.84,1,1)
        _Normals("Surface",2D)="gray"{}
        _Drop("Spray",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Normals); SAMPLER(sampler_Normals);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Drop;
            CBUFFER_END
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
            Varying Vert(float3 positionOS:POSITION,float2 uv:TEXCOORD0)
            {
                Varying o;
                float3 p=TransformObjectToWorld(positionOS);
                if(_Drop<.5)
                {
                    float phase=dot(p.xz,float2(9,6.2))-_Time.y*9;
                    p.y+=uv.y*.055*(sin(phase)+.45*sin(phase*2.2));
                }
                o.world=p;o.pos=TransformWorldToHClip(p);o.uv=uv;
                return o;
            }
            half4 Frag(Varying i):SV_Target
            {
                float2 screen=GetNormalizedScreenSpaceUV(i.pos);
                if(_Drop>.5)
                {
                    float2 q=i.uv*2-1;
                    float d=dot(q,q);
                    clip(.93-d);
                    float glint=pow(saturate(1-length(q+float2(.26,.32))),5);
                    half3 col=SampleSceneColor(screen+.003*q)*.75+half3(.28,.56,.63)*d+glint*4;
                    return half4(col,smoothstep(0,.26,.94-d)*.94);
                }
                float2 coord=i.world.xz*.39+i.world.y*float2(.17,.38);
                float t=_Time.y;
                float2 swell=SAMPLE_TEXTURE2D(_Normals,sampler_Normals,coord+float2(.09,-.37)*t).rg*2-1;
                float2 chop=SAMPLE_TEXTURE2D(_Normals,sampler_Normals,coord.yx*2.8+swell*.10+t*.29).rg*2-1;
                float v=i.uv.y;
                float3 normal=normalize(cross(ddy(i.world),ddx(i.world))+.001*float3(swell.x,1,swell.y));
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float fresnel=pow(1-saturate(abs(dot(view,normal))),3);
                float2 warp=(swell+.34*chop)*.013+normal.xy*.008;
                half3 behind=SampleSceneColor(saturate(screen+warp));
                float rim=smoothstep(.68,.99,v+.16*swell.x);
                float silk=pow(saturate(.54+.46*sin(v*29+chop.x*2+swell.y*6-t*9)),6);
                float foam=smoothstep(.41,.94,.66*rim+.52*chop.x+.32*swell.y+.23*silk);
                half3 tint=_BaseColor.rgb;
                half3 body=behind*half3(.67,.92,.94)+tint*(.08+.27*v+.27*silk);
                body+=half3(.26,.53,.61)*fresnel;
                body=lerp(body,half3(1.1,1.36,1.39),foam);
                body+=half3(1.75,1.35,.83)*smoothstep(.94,1,v)*(.65+.38*chop.y);
                float alpha=saturate(.05+.67*v+.4*foam+.37*fresnel);
                return half4(body,alpha*_BaseColor.a);
            }
            ENDHLSL
        }
    }
}
