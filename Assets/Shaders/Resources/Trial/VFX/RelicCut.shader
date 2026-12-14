Shader "Trial/RelicCut"
{
    Properties
    {
        _Ember ("Ember", Float) = 0
        _Fade ("Fade", Float) = 1
        _Sweep ("Sweep", Float) = 1
        _ContactX ("Contact X", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }
            // Opaque geometry cannot split the arc. Actor stencil still protects the character.
            ZTest Always
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Ember, _Fade, _Sweep, _ContactX;
            CBUFFER_END
            float _TownBladeDim;
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(float4 pos:POSITION)
            {
                Varyings o;
                o.position=TransformObjectToHClip(pos.xyz);
                o.uv=pos.xy;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.uv;
                float t=atan2(max(.001,p.y),lerp(p.x,-p.x,_Ember))/PI;
                t=saturate((t-.055)/.89);
                float taper=saturate(sin(PI*t));
                float d=1.68-length(p);
                float aa=clamp(fwidth(d),.005,.04);
                // The leading edge crosses the swing plane, leaving a narrowing trail.
                float behind=_Sweep*1.19-.035-t;
                float front=smoothstep(-.055,.065,behind);
                float trail=1-smoothstep(.07,1.15,behind);
                float width=(.055+.13*trail)*taper;
                float body=smoothstep(-aa,aa,d)*(1-smoothstep(width*.25,width+aa,d));
                float edge=1-smoothstep(.006,.019+aa,abs(d));
                float fade=_Fade*front*smoothstep(0,.16,taper)*(.48+.52*trail);
                float glint=exp2(-95*(behind-.09)*(behind-.09));
                float filament=exp2(-abs(d-width*.82)*155)*taper*trail;
                half3 tint=lerp(half3(.09,.51,1.32),half3(1.44,.012,.044),_Ember);
                half3 bevel=lerp(half3(.92,1.46,1.94),half3(1.78,.36,.18),_Ember);
                float offset=p.x-_ContactX;
                float contact=exp2(-12*offset*offset-95*(d-.06)*(d-.06));
                half exposure=1+_TownBladeDim*.45;
                half3 arc=tint*(body*.74+exp2(-abs(d)*26)*.32)+bevel*(edge*(.78+glint)+.34*filament);
                return half4(exposure*(arc+half3(2.6,2.05,1.25)*contact)*fade,
                    saturate(body*.9+edge*.5+contact)*fade);
            }
            ENDHLSL
        }
    }
}
