Shader "Tomorin/Valley Drops"
{
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Blend SrcAlpha OneMinusSrcAlpha
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _ValleyWeather,_ValleySeason;
   struct Vary { float4 clip:SV_POSITION; float2 tex:TEXCOORD0; float alpha:TEXCOORD1; float effect:TEXCOORD2; };
   Vary Vert(float3 p:POSITION,float2 uv:TEXCOORD0,float2 velocityXY:TEXCOORD1,float2 velocityZLife:TEXCOORD2,float2 surface:TEXCOORD3)
   {
    Vary o;
    // Each group shares a ray-cast landing position and one randomized clock.
    float seed=round(frac(uv.x)*4096)/2048;
    float kind=floor(uv.x*.5);
    float2 quad=float2(fmod(floor(uv.x),2),uv.y)-.5;
    float3 world=TransformObjectToWorld(p);
    float3 landing=world;
    float t=_ValleyWeather.x;
    float speed=frac(seed*17.3);
    float rate=1.07+speed*.84;
    float age=frac(t*rate+seed);
    float dist=distance(world,_WorldSpaceCameraPos);
    float drift=.52;
    float power=frac(seed*37.3);
    float alpha=.052+.18*power*power;
    o.effect=0;
    float width=max(.0029,.0015*dist);
    if(kind<.5)
    {
     float y=(1-age)*5.5+uv.y*(.046+speed*.074);
     world+=float3(y*drift+quad.x*width,y,y*.03);
    }
    else if(kind>3.5)
    {
     // A short broken sheet leans downwind at the point of impact.
     float u=saturate(age/(rate*.058));
     float width=(.043+.037*power)*sqrt(u);
     world.x+=quad.x*width-.031*u;
     world.y+=.001+uv.y*(.013+.016*power)*4*u*(1-u);
     alpha=.46*(1-u);
     o.effect=-1;
    }
    else
    {
     // The mesh stores a launch velocity and time to the next surface hit.
     float life=velocityZLife.y;
     float dt=min(life,age/rate);
     float3 velocity=float3(velocityXY,velocityZLife.x);
     world+=velocity*dt;
     world.y-=4.905*dt*dt;
     float2 motion=velocity.xy-float2(0,9.81*dt);
     float2 axis=motion/max(.001,length(motion));
     float2 across=float2(axis.y,-axis.x);
     bool ground=surface.x<.5;
     bool metal=surface.x>15.5;
     float size=(ground?.0085:metal?.007:.008)*(.63+.62*frac(seed*81+kind*.61));
     world.xy+=across*quad.x*size+axis*quad.y*(size+min(.016,length(motion)*.012));
     alpha=(ground?.34+.47*frac(seed*19+kind*.37):metal?.71:.57)*(1-smoothstep(life*.55,max(.001,life),dt));
     if(life<.008)alpha=0;
    }
    o.alpha=alpha*smoothstep(.65,2,dist)*(1-smoothstep(6,13,dist))*_ValleySeason.y;
    if(kind<.5 && power>.967 && _ValleySeason.x>.01)
    {
     float rise=frac(t*.39+seed*13);
     world=landing+float3(-rise+.17*sin(9*rise+seed*42),rise*(.65+seed),0);
     world.xy+=quad*float2(.009,.018);
     o.alpha=smoothstep(.01,.67,_ValleySeason.x)*sin(rise*3.14159)*.41*smoothstep(1.9,3.1,dist);
     o.effect=1;
    }
    o.clip=TransformWorldToHClip(world);
    o.tex=quad*2;
    return o;
   }
   half4 Frag(Vary i):SV_Target
   {
    float mask=saturate(1-dot(i.tex,i.tex));
    if(i.effect<0)
    {
     float x=i.tex.x+.28*i.tex.y;
     float height=.24+.28*abs(x)+.17*sin(17*x)+.13*cos(29*x);
     mask=saturate((height-.5*i.tex.y-.36)*4)*saturate(1-abs(x));
    }
    if(i.effect>0)return half4(1.25,.24,.036,mask*i.alpha);
    return half4(float3(.48,.67,.93)+_ValleyWeather.z,mask*i.alpha);
   }
   ENDHLSL
  }
 }
}
