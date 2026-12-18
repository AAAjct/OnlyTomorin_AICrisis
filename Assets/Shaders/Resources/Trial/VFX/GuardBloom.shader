Shader "Trial/GuardBloom"
{
    Properties { _Pulse ("Age, perfect, energy, player guard", Vector) = (0,0,1,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+24" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Pulse;
            CBUFFER_END
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(float4 pos:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.position=TransformObjectToHClip(pos.xyz);
                // Keep the lens flare visible even when the guard is behind the player's hat.
                if(_Pulse.w>.5)o.position.z=UNITY_NEAR_CLIP_VALUE*o.position.w;
                o.uv=uv*2-1;
                return o;
            }
            // A splinter widens near the fracture, then tapers to its far tip.
            float shard(float2 p,float slope,float bend,float span,float width)
            {
                float x=saturate(p.x/span);
                float d=abs(p.y-p.x*(slope+bend*x));
                float w=width*(1-x)*smoothstep(0,.18,x);
                float aa=max(.002,fwidth(d)*.72);
                return (1-smoothstep(w-aa,w+aa,d))*smoothstep(0,.07,x)*(1-smoothstep(.8,1,x));
            }
            half4 Frag(Varyings i):SV_Target
            {
                float t=_Pulse.x;
                float2 p=i.uv;
                float fade=1-smoothstep(.19,1,t);
                float perfect=_Pulse.y;
                half3 hot=half3(2.5,2.2,1.63);
                if(_Pulse.w>.5)
                {
                    // The flare stays horizontal through recoil. Only a deflect throws a pressure wave.
                    p.x*=lerp(1,3.5,perfect);
                    float r=length(p);
                    float flare=exp2(-abs(p.y)*187-abs(p.x)*lerp(8,.64,perfect));
                    float core=exp2(-r*r*205);
                    float heat=exp2(-r*r*lerp(18,7,perfect));
                    half3 amber=half3(2.04,.45,.06);
                    half3 glow=hot*core*exp2(-lerp(3,9,perfect)*t)*.82+amber*heat*exp2(-4*t)*.73;
                    glow+=amber*flare*exp2(-1.4*t)*1.12;
                    if(perfect>.5)
                    {
                        float2 dir=p/max(r,.001);
                        float rim=saturate(.5+.52*dir.y+.32*dir.x);
                        float outer=.075+1.17*(1-exp2(-3.6*t));
                        float inner=.08+.56*(1-exp2(-5*max(0,t-.14)));
                        float d=r-outer;
                        float echo=r-inner;
                        float wave=exp2(-abs(d)*21)*(.08+rim)*exp2(-3.6*t);
                        wave+=exp2(-abs(echo)*45)*(.07+rim)*smoothstep(.14,.27,t);
                        wave+=exp2(-abs(echo)*10)*.15+(.038+.08*rim)*(1-smoothstep(-.07,.01,echo));
                        glow+=amber*wave*(1-smoothstep(.3,.8,t))*(1-smoothstep(.82,1,r));
                    }
                    return half4(glow*fade*_Pulse.z*(1-smoothstep(.81,1,abs(i.uv.x))),0);
                }
                {
                    float r=length(p);
                    float spread=1-pow(1-t,5);
                    float a=atan2(p.y,p.x);
                    float streak=exp2(-abs(p.y)*136-abs(p.x)*3.2-7*t);
                    float halo=exp2(-r*r*23-8*t);
                    float center=exp2(-r*r*172-12*t);
                    half3 amber=half3(1.7,.51,.065);
                    half3 glow=hot*center+amber*halo*.58;
                    if(perfect<.5)
                    {
                        float2 spray=float2(abs(p.x),p.y-.24*p.x);
                        float sparks=shard(spray,.2,.1,.83,.014)+shard(spray,-.63,.18,.68,.018);
                        glow+=amber*(sparks*2+halo)+hot*(center+streak*.68);
                    }
                    if(perfect>.5)
                    {
                        float wave=.06+.46*(1-pow(1-t,3));
                        float d=abs(r-wave);
                        float edge=1-smoothstep(.002,.008+fwidth(r),d);
                        float broken=.55+.28*sin(7*a+2*t)+.17*sin(17*a-4*t);
                        glow+=amber*(edge+exp2(-d*47)*.38)*broken;
                        glow+=(hot*.66+amber)*streak*(1-smoothstep(.67,1,abs(p.x)));
                        float2 fan=float2(abs(p.x),p.y-.16*p.x);
                        fan.x/=.31+.69*spread;
                        float shards=shard(fan,.27,-.08,.78,.016*fade)
                            +shard(fan,-.55,.15,.62,.012*fade)
                            +shard(fan,.94,-.13,.49,.013*fade);
                        glow+=hot*(center+.36*halo)+amber*shards*(1-smoothstep(.1,.66,t));
                    }
                    return half4(glow*fade*_Pulse.z*.63,0);
                }
            }
            ENDHLSL
        }
    }
}
