Shader "Trial/RelicCut"
{
    Properties
    {
        [HideInInspector] _ZTest ("Depth Test", Float) = 4
        [HideInInspector] _ActorMask ("Actor Mask", Float) = 8
        [HideInInspector] _PlayerTest ("Player Test", Float) = 1
        _Arc ("Angle, radius, sweep, fade", Vector) = (1.6,1.8,1,1)
        [HideInInspector] _CrossSpan ("Straight cut half length", Float) = 0
        [HideInInspector] _EmberAccent ("Rising and falling flame cuts", Float) = 0
        [HideInInspector] _Jade ("Jade sword", Float) = 0
        _Tint ("Hand, energy, impact, motion", Vector) = (0,1,4,0)
        _Mist ("Flow", 2D) = "gray" {}
        _GroundPlane ("Ground plane", Vector) = (0,1,0,10000)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Arc, _Tint;
                float4 _GroundPlane;
                float _CrossSpan, _EmberAccent, _Jade;
            CBUFFER_END
            TEXTURE2D(_Mist);
            SAMPLER(sampler_Mist);
            float _TownBladeDim;
            struct Varyings { float4 position:SV_POSITION; float4 uv:TEXCOORD0; };
            Varyings Vert(float4 pos:POSITION,float3 thrust:TEXCOORD0)
            {
                Varyings o;
                float t=pos.x,d=pos.y;
                float a=(2*t-1)*_Arc.x;
                float s,c;
                sincos(a,s,c);
                float3 positionOS=float3(s,0,c)*(_Arc.y*(1-d));
                // Keep the inner falloff visible when the cutting plane is nearly edge-on.
                float3 eye=TransformWorldToObjectDir(GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(float3(0,0,0))));
                // Full turns stay in the weapon plane even as the camera crosses it.
                if(pos.z>1.5)positionOS=float3(s,.052*d,c)*_Arc.y;
                else if(pos.z<.5)positionOS.y=-sign(eye.y)*max(0,.33+.37*_EmberAccent-abs(eye.y))*d*_Arc.y;
                if(_Jade>0)positionOS.y=sign(eye.y*eye.z)*max(0,.31-abs(eye.y))*d*_Arc.y;
                if(_CrossSpan>0)
                {
                    // Both edges of the X stay at a constant depth, including the tips.
                    positionOS=float3((2*t-1)*_CrossSpan,-sign(eye.y)*.82*d,_Arc.y*(1-d));
                }
                else if(_Arc.x<0)
                {
                    positionOS=thrust;
                    positionOS.y-=max(0,.30-abs(eye.y))*d;
                }
                else if(_Arc.x==0)
                {
                    // Two streamers converge on the tip, including when seen from behind.
                    d=(d-.2975)*2.424;
                    float2 side=normalize(float2(abs(eye.y)+.15,-eye.x));
                    positionOS=float3(side*d*(.72-.58*t),t*_Arc.y);
                }
                // Bend the bottom of the ribbon continuously toward the surface, preserving the tips.
                float3 world=TransformObjectToWorld(positionOS);
                float low=max(0,.32-dot(float4(world,1),_GroundPlane));
                if(_CrossSpan==0)world.y+=low*low/(.24+low);
                o.position=TransformWorldToHClip(world);
                float sideGlow=1-smoothstep(.08,.42,abs(eye.y));
                o.uv=float4(t,d,pos.z,1-.84*sideGlow);
                if(pos.z>1.5)
                {
                    float3 view=TransformWorldToObjectDir(GetWorldSpaceNormalizeViewDir(world));
                    o.uv.w=sideGlow*smoothstep(.02,.36,abs(dot(float2(s,c),view.xz)));
                }
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float t=i.uv.x,d=i.uv.y;
                float sweep=_Arc.z,fade=_Arc.w;
                if(_Arc.x<0)sweep=1;
                float age=sweep-t;
                float along=saturate(t/max(.01,sweep));
                float shape=saturate(4*along*(1-along));
                float tail=smoothstep(-.015,.06,age)*smoothstep(0,.105,t);
                float aa=clamp(fwidth(d)*.78,.002,.038);
                float fire=_Tint.x;
                if(_Arc.x<0)
                {
                    // Close both flanks at the tips, then carry the joined wave forward.
                    fire=1-smoothstep(.466,.534,t);
                    age=0;
                    tail=smoothstep(0,.075,min(t,1-t))*smoothstep(-.08,.055,abs(t-.5)-.5+.66*_Arc.z);
                }
                half3 hue=lerp(half3(.012,.29,1.64),half3(1.93,.006,.035),fire);
                half3 edge=lerp(half3(.36,1.27,2.18),half3(2.65,.32,.083),fire);
                half3 ice=half3(.055,1.16,1.68);
                half3 fringe=lerp(ice,half3(1.49,.006,.062),fire);
                hue+=half3(.74,.085,.035)*_EmberAccent;
                edge+=half3(.68,.69,.31)*_EmberAccent;
                if(_Jade>0)
                {
                    hue=half3(.014,.44,.32);
                    edge=half3(.85,1.86,1.46);
                    fringe=half3(.12,.93,.68);
                }
                if(_Arc.x==0)
                {
                    float r=abs(d);
                    float needle=exp2(-r*r*105);
                    float wing=exp2(-abs(r-.78+.68*t)*34);
                    float plume=exp2(-r*r*5);
                    return half4((edge*needle+fringe*wing+hue*.62*plume)*tail*fade*_Tint.y,.12*needle*tail*fade);
                }
                float arc=tail*fade*(1-smoothstep(.79,1.32,age*(_Arc.x>3?2.42:1)));
                if(i.uv.z>1.5)
                {
                    float glow=exp2(-6*abs(d)),core=exp2(-54*d*d);
                    return half4((edge*core*.83+hue*glow)*_Tint.y,core*.58)*arc*i.uv.w;
                }
                if(i.uv.z>.5)arc*=i.uv.w*smoothstep(-.115,-.069,d);
                // Flow the mist along the blade, keeping the cutting edge unbroken.
                float2 uv=float2(.26+.59*t-.18*_Tint.w,.41+.44*d+.07*sin(6*t-4*_Tint.w));
                float mist=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,uv).a;
                float vapor=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,uv.yx+float2(.13*d-.11,.12*_Tint.w)).a;
                float plume=smoothstep(.17,.71,mist+.41*(vapor-.43));
                float width=(.056+.63*shape)*(.31+.69*fade)*(.72+.52*plume);
                if(_Jade>0)width*=.52;
                float u=saturate(d/width);
                float inside=smoothstep(-aa,aa,d)*(1-u)*(1-u);
                float wash=inside*fade*(.64+.36*shape);
                float rim=exp2(-1.8*pow(abs(d)/(.007+aa+.009*shape+.009*_EmberAccent),2));
                float bloom=exp2(-abs(d)*21);
                float flash=exp2(-590*(t-_Tint.z)*(t-_Tint.z)-82*d*d);
                float lip=d+.066*shape;
                float slip=u-.59+.37*plume+.14*sin(t*17-_Tint.w*8+5*vapor);
                float heat=exp2(-abs(slip)*29)*smoothstep(.08,.21,u)*(1-smoothstep(.72,.93,u));
                float veil=(.13+.76*plume)*smoothstep(.03,.28,u)*(1-smoothstep(.24,.99,u));
                half3 fog=ice*(.42*veil+.67*heat)+half3(.19,.46,.89)*vapor*veil;
                half3 lava=half3(1.36,.002,.052)*veil+half3(2.6,.26,.034)*heat;
                half3 textureLight=lerp(fog,lava,fire);
                if(_Jade>0)textureLight=hue*veil*.46+fringe*heat*.72;
                float seam=exp2(-abs(lip)*46)*shape;
                half3 rgb=hue*(wash*(.53+.58*vapor)+bloom*.4+flash*.62);
                rgb+=edge*(rim*1.22+flash*1.12);
                rgb+=textureLight*shape*fade;
                rgb+=hue*exp2(-abs(d+.081*shape)*130)*vapor*shape*.64;
                rgb=lerp(rgb,fringe*1.64,seam*lerp(.36,.98,fire));
                rgb+=fringe*seam*.42;
                return half4(rgb*arc*_Tint.y*(1+_TownBladeDim*.24),saturate(wash*.82+rim*.65)*arc*(1-.56*_Jade));
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Stencil { Ref [_ActorMask] ReadMask [_ActorMask] Comp NotEqual }
            ZTest [_ZTest]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Stencil { Ref 4 ReadMask 4 Comp [_PlayerTest] }
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
