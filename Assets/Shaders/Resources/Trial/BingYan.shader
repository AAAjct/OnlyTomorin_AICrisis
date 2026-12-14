Shader "Tomorin/BingYan"
{
 Properties { _Frost("Patina",2D)="white"{} _Sky("Reflection",2D)="white"{} }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   sampler2D _Frost,_Sky;
   float4 _ValleyWeather,_ValleySeason;
   struct Vary
   {
    float4 pos:SV_POSITION;
    float3 view:TEXCOORD0;
    float3 normal:TEXCOORD1;
    float3 local:TEXCOORD2;
    float2 uv:TEXCOORD3;
    float ao:TEXCOORD4;
   };
   Vary Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float2 baked:TEXCOORD1)
   {
    Vary o;
    float3 world=TransformObjectToWorld(p);
    o.pos=TransformWorldToHClip(world);
    o.view=GetWorldSpaceViewDir(world);
    o.normal=TransformObjectToWorldNormal(n);
    o.local=p;
    o.uv=uv;o.ao=baked.x;
    return o;
   }
   half4 Frag(Vary i):SV_Target
   {
    int id=(int)round(i.uv.x);
    bool fire=id>=10;
    int layer=fire?id-10:id;
    float3 v=normalize(i.view);
    float3 n=normalize(i.normal);
    if(dot(v,n)<0)n=-n;
    float y=i.uv.y;
    float x=i.local.x;
    float u=clamp(x*5.3+.043*sin(y*14)+.027*cos(y*32),-.238,.238);
    float2 uv=float2((fire?.75:.25)+u,y*1.69);
    float3 oxide=tex2D(_Frost,uv).rgb;
    float wear=tex2D(_Frost,float2(.25+clamp(x*4.5+y*.02,-.22,.22),y*6+x*1.9)).g;
    float relief=dot(oxide,float3(.45,.36,.19))+.33*wear;
    float2 slope=clamp(float2(ddx(relief),ddy(relief)),-.23,.23);
    float flash=_ValleyWeather.z;
    float day=_ValleyWeather.y;
    float t=_ValleyWeather.x;
    float wet=_ValleySeason.y;
    float lane=floor(x*128);
    float seed=frac(sin(lane*31.4)*159.1);
    float2 bead=float2(frac(x*128)-.5,frac(y*13+seed*5-t*(.23+.55*seed))-.5);
    float d=length(bead*float2(5.1,19));
    float water=wet*(1-smoothstep(.55,1.15,d))*step(.43,seed);
    n=normalize(n+float3(slope*.36+water*bead*float2(2,12),0));
    float3 r=reflect(-v,n);
    float3 sky=tex2D(_Sky,float2(.5+.46*r.x,.48+.45*r.y+y*.13)).rgb;
    float rim=pow(1-saturate(dot(n,v)),4);
    float3 light=lerp(float3(.53,.69,.91),float3(1,.92,.78),day);
    light=lerp(light,float3(1,.56,.27),_ValleySeason.x);
    float horizon=smoothstep(-.24,.35,r.y-.31*r.x);
    float env=.024+(.11+.89*horizon)*(.13+sky.g*.83);
    float specular=pow(saturate(dot(r,normalize(float3(-.43,.64,-.62)))),23);
    float3 world=_WorldSpaceCameraPos-i.view;
    // Only the valley stage uses this lighting. Wardrobe models are offstage.
    bool valley=day+_ValleySeason.x+wet>.5 && abs(world.z)<1;
    float3 col;
    if(layer==9 || layer==5 || layer==7)
    {
     // Sample the flaking half of the atlas at a second scale across both bevels.
     float offset=.068*sin(y*22)+.038*cos(y*41+x*46);
     float2 chipUV=float2(.75+clamp(x*3.5+offset,-.24,.24),y*3.8-x*2+.09*sin(y*16));
     float3 chips=tex2D(_Frost,chipUV).rgb;
     float flake=smoothstep(.021,.078,chips.g-chips.r*.16);
     float scratch=smoothstep(.32,.56,wear);
     float edge=layer==7?1:layer==5?.46:0;
     float rough=saturate(.13+.68*flake+.35*scratch-.18*edge);
     float shine=env*(1-.66*rough)+specular*(1-rough)+rim*.32;
     float3 steel=light*(.034+shine)*(.62+wear);
     if(valley)
     {
      // Reflect the bright opening between the ridges on the two opposing planes.
      float3 opening=normalize(float3(fire?-.24:.4,fire?.27:.21,-.91));
      float highlight=pow(saturate(dot(r,opening)),lerp(210,52,rough));
      float skyLight=smoothstep(-.13,.31,r.y);
      float3 tint=fire?float3(.54,.038,.016):float3(.018,.24,.47);
      float3 polish=fire?float3(.94,.52,.27):float3(.48,.87,1);
      float grain=fire?oxide.r:oxide.b;
      float3 surface=lerp(tint,polish,saturate(.12*edge+.39*scratch+.23*flake));
      float3 ambient=lerp(float3(.34,.49,.76),float3(.82,.91,1),day);
      ambient=lerp(ambient,float3(1,.58,.37),_ValleySeason.x);
      col=surface*ambient*(.16+.65*skyLight)*(.39+1.32*grain+.46*wear);
      col+=polish*light*(.09*env+highlight*(.42-.34*rough))*(.58+.68*wear);
      // A polished facet reflects the sky above and dark stone below.
      float band=smoothstep(.06,.18,r.y+.06*r.x+.035*wear);
      col=col*(.58+.46*band)+ambient*sky*(.024+.135*band)*(1-.67*rough);
      // Use the red fissures and blue frost in the original patina atlas.
      if(fire)
      {
       float ember=smoothstep(.054,.24,oxide.r-oxide.g);
       col+=float3(.65,.095,.009)*ember*(.36+.64*skyLight);
      }
      else
      {
       float frost=smoothstep(.027,.17,oxide.b-oxide.r);
       col+=float3(.16,.51,.74)*frost*(.29+.41*skyLight);
      }
      // Occlusion under the guard and the front sword's shadow on the rear one.
      col*=lerp(.28,1,smoothstep(.142,.235,y));
      float across=world.x-.324*world.y-.327-.43*(world.z+.154);
      if(!fire)col*=lerp(.34,1,smoothstep(.034,.091,abs(across)));
     }
     else if(fire)
     {
      float stain=smoothstep(.012,.105,oxide.r-oxide.g*.83);
      float3 patina=lerp(float3(.085,.031,.022),float3(.77,.047,.027),stain);
      patina=lerp(patina,float3(.19,.064,.021),flake*.84);
      float exposed=saturate(edge*.86+scratch*.64+smoothstep(.085,.19,chips.g));
      col=steel*lerp(patina,float3(.93,.86,.77),exposed)+oxide*float3(.18,.035,.018);
     }
     else
     {
      // Thicker ice absorbs more red light. Frost scatters light along fractures.
      float frost=smoothstep(.25,.57,oxide.b)*(.54+wear)+.34*flake;
      float thin=saturate(edge*.76+abs(x)*6+.45*frost);
      float3 ice=lerp(float3(.006,.102,.39),float3(.18,.68,.96),thin);
      ice=lerp(ice,float3(.68,.88,.96),saturate(frost*.55+scratch*.35));
      col=ice*(.18+.56*env+.28*oxide.b)*light+steel*(.075+.38*edge+.48*rim);
     }
    }
    else
    {
     float3 alloy=fire?float3(.67,.71,.76):float3(.94,.63,.31);
     float polish=layer==3?1.12:layer==1?.39:.76;
     col=alloy*(.025+env*polish+specular*1.3+rim*.19)*(.41+wear)*(.68+.32*light);
     if(layer==2 || layer==8)col=float3(.009,.012,.016)*(.55+env*1.4+wear+rim*2);
     if(valley)
     {
      float key=saturate(dot(n,normalize(float3(-.57,.77,-.31))));
      float reflectance=layer==2 || layer==8?.08:1;
      col=col*(.55+.78*key)+alloy*light*(.018+.21*key)*reflectance;
     }
     col*=i.ao*i.ao;
    }
    col+=light*water*(.027+.27*specular);
    float3 bolt=normalize(float3(-.67,1,-.38));
    float facet=saturate(dot(n,bolt));
    float spec=pow(saturate(dot(n,normalize(v+bolt))),22);
    float contrast=saturate(.22+relief*2.5+slope.x-slope.y);
    if(valley)
    {
     float height=world.y-(fire?.253:.278);
     col*=lerp(.055,1,smoothstep(-.012,.093,height+.026*wear));
    }
    float depth=max(0,world.z+.154);
    float shadow=fire?1:smoothstep(.015,.059,abs(world.x-.324*world.y-.327-depth*2.47));
    float gleam=(.045+facet*1.31+spec*3.6)*contrast*lerp(.08,1,shadow);
    col+=float3(.64,.81,1)*flash*gleam*(.23+col+water*.35)*i.ao;
    return half4(col,1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
  UsePass "Universal Render Pipeline/Lit/DepthNormals"
 }
}
