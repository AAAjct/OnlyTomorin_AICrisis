Shader "Tomorin/Blade Wake"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" }
        Pass
        {
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }
            ZTest LEqual
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ WAKE_REFRACTION
            #pragma multi_compile_local_fragment _ WAKE_MIST
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes { float4 position:POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 tint:COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.uv=v.uv;
                o.tint=v.tint;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float Noise(float2 p)
            {
                float2 id=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(Hash(id),Hash(id+float2(1,0)),f.x),
                            lerp(Hash(id+float2(0,1)),Hash(id+1),f.x),f.y);
            }

            half4 Frag(Varyings i):SV_Target
            {
                float u=i.uv.x,v=i.uv.y,t=i.tint.a;
                #if defined(WAKE_MIST)
                    // Thin eddies advect away from the leading edge, leaving clear air between them.
                    float2 flow=float2(u*12,v*3-_Time.y*5);
                    float warp=Noise(flow);
                    float wisps=Noise(flow*float2(3.8,1.7)+warp*2.1);
                    float density=smoothstep(.36,.8,warp*.42+wisps*.58)*i.tint.a;
                    float3 vapor=i.tint.rgb*.22*density;
                    #if defined(WAKE_REFRACTION)
                        float2 uv=GetNormalizedScreenSpaceUV(i.position);
                        float2 shift=(float2(warp,wisps)-.5)*9/_ScaledScreenParams.xy;
                        vapor+=SampleSceneColor(saturate(uv+shift))*density*.42;
                    #endif
                    return half4(vapor,density*.66);
                #endif
                float envelope=saturate(4*u*(1-u));
                float life=(1-smoothstep(.12,1,t))*smoothstep(0,.36,envelope);
                // The shear layer rolls inward while the leading pressure front stays coherent.
                float2 p=float2(u*9-t*5,v*4+t*2);
                float curl=Noise(p);
                float shear=Noise(p*float2(1.9,4.6)+curl*2);
                float grain=Noise(p*float2(4,13)+shear*2);
                float d=v-.82+(curl-.5)*(.05+t*.14);
                float aa=max(.008,fwidth(d));
                float edge=1-smoothstep(.003,.012+aa,abs(d));
                float pressure=exp2(-abs(d)*16);
                float mist=smoothstep(.24,.64,.48*curl+.34*shear+.18*grain-t*.25);
                float veil=smoothstep(0,.65,v)*(1-smoothstep(.81,1,v))*mist;
                float streak=pow(saturate(1-abs(shear-.54)*6),3)*veil;
                float3 tint=i.tint.rgb;
                // Intermittent glints along a brushed, moving bevel.
                float glint=smoothstep(.48,.86,Noise(float2(u*6-_Time.y*4,v*2)));
                edge*=.24+glint*1.65;
                float3 light=(float3(1.1,1.18,1.24)+tint*.55)*edge*(1-t)
                            +tint*(pressure*.18+streak*.28)+float3(.56,.74,.92)*veil*.32;
                float opacity=veil*.47+pressure*.14;
                #if defined(WAKE_REFRACTION)
                    float2 screen=GetNormalizedScreenSpaceUV(i.position);
                    float2 normal=float2(ddx(d),ddy(d));
                    normal*=rsqrt(max(1e-8,dot(normal,normal)));
                    float2 offset=normal*(pressure*7+veil*(shear-.5)*14)*life/_ScaledScreenParams.xy;
                    float lens=saturate(pressure*.65+veil*.48);
                    light+=SampleSceneColor(saturate(screen+offset))*lens;
                    opacity+=lens;
                #endif
                return half4(light*life,saturate(opacity)*life);
            }
            ENDHLSL
        }
    }
}
