Shader "Trial/RelicCut"
{
    Properties
    {
        _Ember ("Ember", Float) = 0
        _Fade ("Fade", Float) = 1
        _Sweep ("Sweep", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }
            ZTest LEqual
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Ember, _Fade, _Sweep;
            CBUFFER_END
            float _TownBladeDim;
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float clearance:TEXCOORD1; };
            Varyings Vert(float4 pos:POSITION,float2 limit:TEXCOORD0)
            {
                Varyings o;
                o.position=TransformObjectToHClip(pos.xyz);
                o.uv=pos.xy;
                o.clearance=limit.x;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.uv;
                float t=atan2(max(.001,p.y),lerp(p.x,-p.x,_Ember))/PI;
                t=saturate((t-.055)/.89);
                float taper=saturate(sin(PI*t));
                // Bend the bright edge along the wall instead of losing it behind the surface.
                float r=length(p);
                float radius=min(1.68,r/max(.001,i.clearance));
                float d=radius-r;
                float aa=clamp(fwidth(d),.005,.04);
                float width=min(.19,.38*radius)*taper;
                float body=smoothstep(-aa,aa,d)*(1-smoothstep(width*.25,width+aa,d));
                float edge=1-smoothstep(.006,.019+aa,abs(d));
                float fade=_Fade*smoothstep(-.035,0,d)*smoothstep(.055,.18,radius)*smoothstep(0,.16,taper)*smoothstep(t,t+.18,_Sweep*1.18);
                half3 tint=lerp(half3(.09,.51,1.32),half3(1.44,.012,.044),_Ember);
                half3 bevel=lerp(half3(.92,1.46,1.94),half3(1.78,.36,.18),_Ember);
                half exposure=1-_TownBladeDim;
                return half4(exposure*(tint*(body*.9+exp2(-abs(d)*26)*.38)+bevel*edge)*fade,
                    saturate(body*.72+edge*.5)*fade);
            }
            ENDHLSL
        }
    }
}
