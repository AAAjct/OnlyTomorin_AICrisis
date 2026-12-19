Shader "Trial/QuayBlade"
{
    Properties
    {
        _Arc ("Segments, span, angle, release", Vector) = (1,2,2,0)
        _Mist ("Flow", 2D) = "gray" {}
        _Stroke ("Sword, thrust, lifetime, heavy", Vector) = (0,0,.2,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+19" "RenderType"="Transparent" }
        Pass
        {
            Stencil { Ref 4 ReadMask 4 Comp NotEqual }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Stroke, _Arc;
                float4 _Path[24];
            CBUFFER_END
            TEXTURE2D(_Mist);
            SAMPLER(sampler_Mist);
            struct Varyings { float4 position:SV_POSITION; float4 uv:TEXCOORD0; };
            Varyings Vert(float3 position:POSITION)
            {
                Varyings o;
                float t=position.x;
                if(_Stroke.y>3.5)
                {
                    float2 uv=float2(t*2-1,position.y);
                    o.position=TransformObjectToHClip(float3(uv*_Arc.x*(1-position.z),0));
                    o.uv=float4(uv,0,0);
                    return o;
                }
                if(_Stroke.y>1.5)
                {
                    // The two strips share the point. The outer wake falls behind the edge.
                    float3 axis=TransformObjectToWorldDir(float3(0,0,1));
                    float3 world=TransformObjectToWorld(float3(0,0,(t-1)*_Arc.x));
                    float3 side=cross(axis,GetWorldSpaceNormalizeViewDir(world));
                    float width=lerp(.064,.105,_Stroke.w)*(1-position.z)+position.z*_Stroke.w*.38;
                    if(_Stroke.y>2.5)width=lerp(.043,.016,position.z);
                    world+=side*rsqrt(.004+dot(side,side))*position.y*width*sqrt(saturate(4*t*(1-t)));
                    o.position=TransformWorldToHClip(world);
                    o.uv=float4(t,position.y,1+position.z,1);
                    return o;
                }
                // Uniform cubic B-spline. Extrapolated end samples pin both tips exactly.
                int last=(int)_Arc.x;
                int k=min((int)(t*last),last-1);
                float u=t*last-k;
                float3 b=_Path[k].xyz, c=_Path[k+1].xyz;
                float3 before=k==0?2*b-c:_Path[max(0,k-1)].xyz;
                float3 after=k+1==last?2*c-b:_Path[min(last,k+2)].xyz;
                float3 a=(after-before+3*(b-c))/6;
                float3 h=(before-2*b+c)*.5, lo=(c-before)*.5;
                float3 world=b+h/3+u*(lo+u*(h+u*a));
                float3 velocity=lo+u*(2*h+3*u*a);
                float3 tangent=SafeNormalize(velocity);
                float3 normal=TransformObjectToWorldDir(float3(0,1,0));
                float shape=saturate(4*t*(1-t));
                float width=lerp(.82,.31,_Stroke.x)*(1+.17*_Stroke.w);
                width=lerp(width,.19,_Stroke.y)*smoothstep(0,.85,_Arc.y);
                // Narrow the inside edge on a tight turn before its offset folds over.
                float bend=length(cross(tangent,2*h+6*u*a));
                float radius=dot(velocity,velocity)/max(.0001,bend);
                width=min(width,.78*radius);
                float d=position.y;
                float3 view=GetWorldSpaceNormalizeViewDir(world);
                float3 across=cross(tangent,view);
                float len2=dot(across,across);
                if(position.z<.5)
                {
                    d=lerp(.38+.62*d,d,_Stroke.y);
                    world-=cross(tangent,normal)*(d*width);
                }
                else world+=across*rsqrt(.006+len2)*d*(.046+.071*shape);
                float side=1-smoothstep(.025,.48,abs(dot(view,normal)));
                float facing=smoothstep(.003,.096,len2);
                o.position=TransformWorldToHClip(world);
                o.uv=float4(t,d,position.z,position.z>.5?(.18+.82*side)*facing:1-.88*side);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float t=i.uv.x,sword=_Stroke.x;
                if(_Stroke.y>2.5)
                {
                    half3 tint=sword<.5?half3(.78,.91,1):sword<1.5?half3(.56,.012,.018):half3(.23,.62,1);
                    half3 hot=sword<.5?half3(1.5,1.48,1.4):sword<1.5?half3(1.75,.11,.035):half3(.71,1.4,1.98);
                    if(_Stroke.y>4.5)
                    {
                        float time=_Arc.y;
                        float2 uv=i.uv.xy;
                        float grain=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,.5+uv*.46).a;
                        float radius=.85-.77*pow(1-time,4);
                        float d=length(uv)-radius+.12*(grain-.5);
                        float lip=exp2(-abs(d)*31);
                        float flame=exp2(-abs(d+.1)*7)*smoothstep(.06,.72,grain);
                        float fade=(1-time)*(1-time);
                        return half4(half3(3.3,.6,.06)*lip+half3(2.4,.065,.02)*flame,.72*lip+.65*flame)*fade;
                    }
                    if(_Stroke.y>3.5)
                    {
                        float r=dot(i.uv.xy,i.uv.xy);
                        half glow=(exp2(-r*6)*.48+exp2(-r*52))*_Arc.y;
                        return half4((sword>1.5?half3(.04,.35,1.35):hot)*glow,.35*glow);
                    }
                    float mist=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,float2(t*.76,i.uv.y*.28+.5)).a;
                    float core=i.uv.z-1;
                    float fade=smoothstep(.03,.86,t)*(1-smoothstep(.91,1,t));
                    half a=fade*(.34+.29*core)*(.72+.28*mist)*(1-smoothstep(.08,1,abs(i.uv.y)));
                    return half4(lerp(tint,hot,t*t*(.25+.75*core))*a,a);
                }
                float age=saturate((_Time.y-_Arc.w)/_Stroke.z);
                float d=lerp(i.uv.y,abs(i.uv.y),saturate(_Stroke.y));
                float fade=smoothstep(0,.36,_Arc.y)*smoothstep(0,.32,t)*(1-smoothstep(.96,1,t));
                fade*=i.uv.w*(1-smoothstep(.04,1,age))*smoothstep(age*.7-.12,age*.7+.19,t);
                half3 core=lerp(half3(3.1,1.84,.55),half3(1.42,2.44,3.2),sword);
                half3 body=lerp(half3(1.86,.19,.026),half3(.016,.54,1.12),sword);
                if(i.uv.z>1.5)
                {
                    float wake=abs(d-.65+.45*t);
                    float spray=exp2(-wake*24)+.24*exp2(-wake*6);
                    return half4(.14*core+.72*body,.36)*spray*fade*(1-age);
                }
                if(i.uv.z>.5)
                {
                    float lip=exp2(-36*d*d);
                    return half4(core*lip+body*exp2(-5*abs(d)),.52*lip)*fade;
                }

                d/=.16+.84*saturate(4*t*(1-t));
                float a=_Arc.z+(t-1)*_Arc.y;
                float2 flow=.5+.32*float2(sin(2*a+age),d*2-1+.22*sin(4*a-2*age));
                float mist=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,flow).a;
                float aa=clamp(fwidth(d)*.56,.003,.06);
                float edge=exp2(-abs(d)/(.024+aa));
                float inner=smoothstep(-aa,aa,d);
                float echo,fill,detail;
                if(sword>.5)
                {
                    // A single continuous silver edge, with a tapered wash on the inside only.
                    float softness=max(.048,fwidth(d)*.66);
                    edge=exp2(-d*d/(softness*softness))*min(1,.08/softness);
                    echo=0;
                    detail=.34*exp2(-abs(d-.21)*23);
                    fill=inner*pow(saturate(1-d),3)*(.52+.13*mist);
                }
                else
                {
                    // Break the red interior into swept tongues behind a continuous gold lip.
                    float flicker=sin(13*a+5*d+mist*4-age*6)*.5+.5;
                    float flame=.13+.28*mist+.29*flicker*flicker;
                    echo=exp2(-abs(d+.086+.04*flicker)*47)*mist;
                    detail=exp2(-abs(d-flame)*20)*(.36+.64*flicker);
                    fill=inner*(1-smoothstep(.04,flame+.23,d))*(.54+.46*mist);
                }
                half3 color=core*(edge+.52*echo+.23*detail)+body*(fill+.43*detail);
                fade*=smoothstep(-.23,-.17,d)*(1-smoothstep(.81,1,d));
                return half4(color*(1+.18*_Stroke.w),saturate(.72*edge+.42*fill+.24*detail))*fade;
            }
            ENDHLSL
        }
    }
}
