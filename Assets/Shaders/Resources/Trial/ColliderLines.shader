Shader "Trial/ColliderLines"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "DisableBatching"="True" }
        Pass
        {
            ZTest LEqual ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Pixel {float4 pos:SV_POSITION; half4 color:COLOR;};
            Pixel Vert(float3 pos:POSITION,float4 other:TEXCOORD0,half4 color:COLOR)
            {
                Pixel o;
                float4 a=TransformObjectToHClip(pos);
                float4 b=TransformObjectToHClip(other.xyz);
                float nearPlane=_ProjectionParams.y+.001;
                if(a.w<nearPlane && b.w<nearPlane)
                {
                    o.pos=float4(0,0,0,1);o.color=0;return o;
                }
                if(a.w<nearPlane)a=lerp(a,b,(nearPlane-a.w)/(b.w-a.w));
                if(b.w<nearPlane)b=lerp(b,a,(nearPlane-b.w)/(a.w-b.w));
                float2 dir=(b.xy/b.w-a.xy/a.w)*_ScaledScreenParams.xy;
                float2 normal=float2(-dir.y,dir.x)*rsqrt(max(.00001,dot(dir,dir)));
                bool combat=color.a>.98;
                float width=combat?3.4:color.a>.85?2.6:2.0;
                a.xy+=normal*other.w*width*a.w/_ScaledScreenParams.xy;
                // Keep live combat volumes legible through the character skin.
                if(combat)a.z=UNITY_NEAR_CLIP_VALUE*a.w;
                else
                {
                    #if UNITY_REVERSED_Z
                        a.z+=.00005*a.w;
                    #else
                        a.z-=.00005*a.w;
                    #endif
                }
                o.pos=a;
                o.color=color;
                if(!combat)o.color.a*=1-smoothstep(9,19,a.w);
                return o;
            }
            half4 Frag(Pixel i):SV_Target {return i.color;}
            ENDHLSL
        }
    }
}
