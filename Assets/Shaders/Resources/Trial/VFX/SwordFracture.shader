Shader "Trial/Sword Fracture"
{
    Properties
    {
        _Age ("Age", Float) = 0
        _Style ("Frost, ember, twin", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha Offset -1,-1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Age;
                float4 _Style;
            CBUFFER_END
            struct V { float4 position:SV_POSITION; float2 p:TEXCOORD0; };
            V Vert(float4 vertex:POSITION)
            {
                V o;
                o.position=TransformObjectToHClip(vertex.xyz);
                o.p=vertex.xy*2;
                return o;
            }
            float tri(float x){return abs(frac(x)-.5)-.25;}
            half4 Frag(V i):SV_Target
            {
                // Local +x points toward the left hand. Seed fractures beneath each blade.
                float2 p=i.p;
                float fire=lerp(smoothstep(-.055,.055,p.x),1,_Style.y)*(1-_Style.x);
                float2 q=p;
                q.x-=sign(p.x)*.164*_Style.z;
                float r=length(q);
                float angle=atan2(q.y,q.x);
                float t=_Age;
                float front=1-exp2(-16*t);
                float sector=(angle+_Style.y*1.8*r)*1.75+.45;
                float seed=frac(floor(sector)*.61803+.13+fire*.24);
                float extent=.36+.51*seed;
                float along=r/extent;
                float lateral=(frac(sector)-.5)*r;
                float bend=tri(5*along+seed)*.22+tri(13*along+seed)*.11+tri(31*along)*.06;
                float fissure=lateral-r*(bend+.33*(seed-.5));
                float fork=along-(.23+.21*seed);
                float branch=abs(fissure-fork*(.28+seed*.26)+tri(fork*15)*.03);
                float d=min(abs(fissure),branch+max(0,max(-fork,fork-.33)));
                float aa=clamp(fwidth(d),.001,.014);
                float width=.001+.010*saturate(1-along);
                float mask=lerp(1,smoothstep(-.24,.45,q.y/max(.001,r)),_Style.x);
                mask*=1-smoothstep(.79,1,length(p));
                float reveal=(1-smoothstep(front-.12,front,along))*(1-smoothstep(.38,1.1,t))*mask;
                float split=1-smoothstep(width,width+aa,d);
                float seam=1-smoothstep(0,width*.58+aa,d);
                float heat=exp2(-3.8*t);
                half3 tint=lerp(half3(.061,.55,1.9),half3(2.1,.034,.012),fire);
                float grain=tri(q.x*31+tri(q.y*41))+tri(q.y*56+q.x*9);
                float dust=exp2(-d*38)*(.5+grain)*saturate(1-along);
                float core=exp2(-67*r*r-11*t);
                float glow=(seam*1.38+exp2(-99*d)*.51+dust*.83)*heat;
                half3 light=tint*(glow+core*.9)+half3(.41,.68,.83)*dust*(1-fire);
                return half4(light*reveal,saturate(split*.89+dust*.66+core*.35)*reveal);
            }
            ENDHLSL
        }
    }
}
