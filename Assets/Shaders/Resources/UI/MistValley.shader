Shader "Tomorin/Mist Valley"
{
 Properties
 {
  _Mode("Surface",Float)=0
  _Garden("Garden",Float)=0
  _Sky("Distant peaks",2D)="white"{}
  _Horizon("Valley horizon",2D)="white"{}
  _Boulder("Boulder",2D)="white"{}
  _Stone("Granite",2D)="white"{}
  _Grain("Relief",2D)="bump"{}
  _Wood("Wood",2D)="white"{}
  _Bark("Bark",2D)="white"{}
  _Leaf("Maple",2D)="white"{}
  _West("Cliff",2D)="white"{}
  _East("Forest",2D)="white"{}
 }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  sampler2D _Leaf,_East,_West;
  float2 _ValleyLook;
  float _Mode,_Garden;
  float4 _ValleyWeather,_ValleySeason;
  bool IsMaple(int k){return k==8 || k==11 || k==14 || k==15;}
  // Shared cutout keeps the depth pass in sync with the moving foliage.
  float BurnDistance(float2 lobe,float seed)
  {
   float edge=length((lobe-float2(.5,.26))*float2(1.7,1.1));
   float scars=.093*sin(31*lobe.x+seed*77+sin(lobe.y*13))+.07*cos(41*lobe.y+seed*25);
   return 1.47-edge-scars-.38*seed-.8*_ValleySeason.z;
  }
  float4 LeafSample(float2 uv,float2 st)
  {
   float4 leaf=tex2D(_Leaf,st);
   float density=.58*(1-.47*_ValleySeason.x-.949*_ValleySeason.y);
   float remain=abs(uv.x-8)<.1?smoothstep(-.031,.031,density-frac(uv.y*13.71)):1;
   clip(leaf.a*remain-.32);
   clip(BurnDistance(st,uv.y)+.19);
   return leaf;
  }
  float3 RidgeSample(float k,float2 st)
  {
   clip(.92-st.y);
   if(k<20.5)
   {
    // A nearer saddle overlaps the main summit, with its own silhouette and parallax.
    float2 nearUV=float2(st.x*.88+.105,st.y*1.19+.136)+_ValleyLook*float2(.019,.009);
    float4 nearRidge=tex2D(_West,nearUV);
    float4 peak=tex2D(_West,st);
    clip(max(peak.a,nearRidge.a)-.43);
    float3 tone=lerp(peak.rgb,nearRidge.rgb*.56,smoothstep(.32,.75,nearRidge.a));
    return lerp(tone,dot(tone,float3(.25,.62,.13)).xxx,.62)*1.46;
   }
   float4 ridge=tex2D(_East,st);
   clip(ridge.a-.43);
   return ridge.rgb;
  }
  float3 ValleyPosition(float3 p,float2 uv,float2 lobe,float3 local)
  {
   float3 world=TransformObjectToWorld(p);
   if(_Mode!=0)return world;
   float t=_ValleySeason.w;
   float windStrength=.29+.57*_ValleySeason.x+1.72*_ValleySeason.y;
   float cycle=fmod(t,12.8);
   float gust=smoothstep(.4,2,cycle)*(1-smoothstep(3,6,cycle));
   int k=(int)round(uv.x);
   if(k==1 && _Garden<.5 && world.y>.04)
   {
    // One sloping slab, with a shallow recess at each point of contact.
    float2 q=world.xz-float2(.55,-.06);
    float slab=min(.115+.09*q.x+.026*q.y,.29-abs(q.y-.24*q.x)*.89);
    slab=min(slab,.294-.49*abs(q.x+.28*q.y));
    float2 a=world.xz-float2(.41,-.15);
    float2 b=world.xz-float2(.704,.043);
    float slot=min(length(a*float2(.43,1)),length(b*float2(.43,1)));
    float fault=q.x+.48*q.y-.027*sin(17*q.y);
    slab+=.018*smoothstep(-.035,.011,fault);
    world.y+=max(0,slab)-.046*(1-smoothstep(.009,.049,slot));
   }
   if(k==20 || k==21)
   {
    float2 drift=_ValleyLook*float2(1,.47);
    world.xy-=drift*(k==20?.41:.64);
   }
   if(k==28)
   {
    float sway=sin(world.z*4.3+world.x*2.2+t*2.41)+.37*sin(world.x*7+t*3.9);
    world.x-=pow(saturate(world.y*2.7),2)*windStrength*(.027+.015*sway+.022*gust);
   }
   if(k==8 || k==11)
   {
    float dry=1-_ValleyWeather.y;
    world.y+=lobe.x*lobe.x*(.017*dry+.006*sin(4*t+uv.y*81)*gust);
    if(k==8)world.y+=lobe.x*sin(3.8*t+uv.y*43)*(.008+.025*gust);
   }
   if(k==5 || k==8)
    world.x+=(sin(t*2.2+world.z*3+world.y*4)*(.014+.023*gust)-gust*.042)*saturate(world.y*3)*windStrength;
   if(k==5 || k==6)
    world.x-=windStrength*smoothstep(.4,6,world.y)*(.073+.045*sin(t*1.4+world.z+world.x));
   if(k==11 || k==18 || k==19)
   {
    // Pivot comes from the original branch attachment, shared by the whole leaf.
    float3 origin=TransformObjectToWorld(p)-local;
    float seed=uv.y;
    float phase=frac(t/(k==19?10:8)+seed+.038*sin(seed*51));
    float f=saturate((phase-.27)/.73);
    float release=smoothstep(0,.12,f);
    float catchWind=smoothstep(.12,.48,f);
    float depth=origin.z+3.6;
    float spin=seed*53+f*(18+7*frac(seed*87));
    float tumble=release*(f*(5+8*frac(seed*133))+1.25*sin(spin*.74));
    float sn,cs;
    sincos(tumble,sn,cs);
    local.xy=float2(cs*local.x-sn*local.y,sn*local.x+cs*local.y);
    sincos(release*(f*13+sin(spin)),sn,cs);
    local.yz=float2(cs*local.y-sn*local.z,sn*local.y+cs*local.z);
    origin.y-=depth*(.144*smoothstep(0,.23,f)+.61*f*f*f);
    origin.y+=depth*catchWind*(.095+.042*sin(spin*.61)+.021*sin(spin*.97));
    origin.x-=depth*(f*release*.126+catchWind*(f*(k==18?.59:1.18)+.023*sin(spin)));
    origin.z+=release*.35*sin(spin*.48);
    float density=k==11?.31+.69*_ValleySeason.x:.55+.45*saturate(windStrength*.55);
    origin.y+=.047*depth*sin(3.14159*f)*sin(spin*.51+seed*89);
    origin.x+=.039*depth*sin(3.14159*f)*cos(spin*.36);
    if(k==11)density*=1-.8*_ValleySeason.y;
    local*=smoothstep(0,.04,f)*(1-smoothstep(density-.13,density,frac(seed*17.37)));
    world=origin+local;
    if(f<=0)world.y=-4;
   }
   if(k==14 || k==15)
   {
    // Keep the stem planted. Wet leaves cling to the paving.
    float tip=lobe.y*lobe.y;
    float dry=1-_ValleySeason.y;
    float pulse=cycle-uv.y*2.4;
    float lift=smoothstep(.65,1.65,pulse)*(1-smoothstep(1.65,3.85,pulse));
    float flex=k==14?lift*(.006+.017*frac(uv.y*39))*saturate(windStrength)*dry:0;
    world.y+=.003+tip*(.003*dry+flex);
    world.x-=tip*flex*.28;
   }
   return world;
  }
  ENDHLSL
  Pass
  {
   Name "DepthOnly"
   Tags { "LightMode"="DepthOnly" }
   ZWrite On ColorMask R Cull Off
   HLSLPROGRAM
   #pragma vertex Depth
   #pragma fragment DepthFrag

   struct DepthVary {float4 pos:SV_POSITION;float4 leaf:TEXCOORD0;};
   DepthVary Depth(float3 p:POSITION,float2 uv:TEXCOORD0,float2 lobe:TEXCOORD1,float2 xy:TEXCOORD3,float2 z:TEXCOORD4)
   {
    DepthVary o;
    o.pos=TransformWorldToHClip(ValleyPosition(p,uv,lobe,float3(xy,z.x)));
    o.leaf=float4(uv,lobe);
    return o;
   }
   float DepthFrag(DepthVary i):SV_Target
   {
    if(_Mode==0 && IsMaple((int)round(i.leaf.x)))LeafSample(i.leaf.xy,i.leaf.zw);
    if(_Mode==0 && abs(i.leaf.x-20.5)<.6)RidgeSample(i.leaf.x,i.leaf.zw);
    return i.pos.z;
   }
   ENDHLSL
  }
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma target 3.5

   sampler2D _Boulder,_Stone,_Grain,_Wood,_Sky,_Bark,_Horizon;
   float4 _Horizon_TexelSize;

   struct Vary {float4 clip:SV_POSITION;float3 pos:TEXCOORD0;float3 normal:TEXCOORD1;float2 uv:TEXCOORD2;float2 baked:TEXCOORD3;float2 storm:TEXCOORD4;};
   Vary Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float2 baked:TEXCOORD1,float2 storm:TEXCOORD2,float2 xy:TEXCOORD3,float2 z:TEXCOORD4)
   {
    Vary o;
    o.pos=ValleyPosition(p,uv,baked,float3(xy,z.x));o.storm=storm;
    o.clip=TransformWorldToHClip(o.pos);
    o.normal=TransformObjectToWorldNormal(n);
    o.uv=uv;o.baked=baked;
    return o;
   }
   float castShadow(float2 p,float2 a,float2 b)
   {
    float2 ab=b-a;
    float t=saturate(dot(p-a,ab)/dot(ab,ab));
    return smoothstep(.012,.043+t*.026,length(p-a-t*ab));
   }
   half4 Frag(Vary i):SV_Target
   {
    float time=_ValleyWeather.x;
    float day=lerp(_ValleyWeather.y,.34,_Garden);
    float dusk=_ValleySeason.x*(1-_Garden);
    float flash=_ValleyWeather.z*(1-_Garden);
    float3 p=i.pos+float3(0,0,1200*_Garden);
    float3 eye=_WorldSpaceCameraPos-i.pos;
    float dist=length(eye);
    float3 v=eye/dist;
    float3 sun=normalize(float3(.23,.38,1));
    float3 fog=lerp(float3(.066,.119,.21),float3(.83,.82,.75),day)+flash*.45;
    fog=lerp(fog,float3(.93,.41,.158),dusk);
    float haze=pow(saturate(dot(-v,sun)),12);
    float3 col;
    if(_Mode==1)
    {
     float u=atan2(-v.x,-v.z)/1.38+.5;
     float2 skyUV=float2(abs(frac(u*.5)*2-1),clamp(.39-v.y*1.14,.02,.98));
     float3 sky=tex2D(_Sky,skyUV).rgb;
     if(_Horizon_TexelSize.z>1)
     {
      float2 horizon=float2(.515+atan2(-v.x,-v.z)*.746,.222-v.y*1.25);
      horizon.x=1-abs(frac(horizon.x*.5)*2-1);
      sky=tex2D(_Horizon,clamp(horizon,.002,.998)).rgb;
     }
     float l=dot(sky,float3(.23,.6,.17));
     col=lerp(pow(saturate(l),1.42)*float3(.105,.19,.35),sky*.67,day);
     float2 offset=v.xy+float2(-.087,.218-.12*_ValleySeason.z);
     float sunset=exp(-length(offset)*8);
     float3 amber=lerp(float3(.24,.195,.25),float3(1.01,.53,.25),saturate(.96+v.y*1.65));
     col=lerp(col,lerp(sky*float3(.76,.38,.26),pow(saturate(l),1.17)*amber,.72)+sunset*float3(.65,.21,.032)*(.35+l),dusk);
     col+=flash*(.3+l)*float3(.54,.72,1);
     col+=fog*(.04+.12*haze);
     return half4(col,1);
    }
    float3 n=normalize(i.normal);
    if(dot(v,n)<0)n=-n;
    float3 light=normalize(float3(.58,.87,.55));
    float3 h=normalize(light+v);
    float3 key=lerp(float3(.23,.38,.63),float3(1.13,.93,.66),day);
    float3 fill=lerp(float3(.083,.124,.195),float3(.48,.49,.51),day)+flash*.075;
    key=lerp(key,float3(1.63,.56,.129),dusk);
    fill=lerp(fill,float3(.42,.201,.143),dusk);
    int k=(int)round(i.uv.x);
    if(k==20 || k==21)
    {
     float3 ridge=RidgeSample(k,i.baked);
     float altitude=i.baked.y;
     float vapor=tex2D(_Sky,float2(.42+p.x*.017+sin(.076*_ValleySeason.w+k)*.066,.21+altitude*.48)).r;
     float3 air=lerp(float3(.026,.056,.119),float3(.41,.54,.67),day);
     air=lerp(air,float3(.77,.36,.143),dusk)+flash*.37;
     float mist=(k==20?.19:.061)+(.07+.34*vapor)*(1-smoothstep(.17,.77,altitude));
     if(k==20)
     {
      float bank=altitude-.47-.048*sin(p.x*.6+_ValleySeason.w*.17);
      mist+=.14*exp2(-bank*bank*78)*vapor;
     }
     float3 tone=ridge*(fill+.43*key)+air*.018;
     return half4(lerp(tone,air,mist),1);
    }
    float3 w=pow(abs(n),4);
    w/=max(.001,w.x+w.y+w.z);
    float3 q=p*.86;
    float3 rock=tex2D(_Stone,q.yz).rgb*w.x+tex2D(_Stone,q.xz).rgb*w.y+tex2D(_Stone,q.xy).rgb*w.z;
    float2 tc=abs(n.y)>.68?q.xz:abs(n.x)>.68?q.zy:q.xy;
    float3 grain=UnpackNormal(tex2D(_Grain,tc));
    float grainValue=dot(rock,float3(.28,.56,.16));
    float3 base=rock*.54;
    float wet=.25+.75*_ValleySeason.y;
    float spec=.28;
    float ao=saturate(.44+p.y*1.23);
    float wind=sin(p.z+time*.41)*.055;
    float mottling=tex2D(_Sky,frac((p.xz-p.y*light.xz)*.078+float2(.23+wind,.2))).g;
    float sunspot=.32+.68*smoothstep(.033,.32,mottling);
    if(k==0 || k==9)
    {
     float2 tiles=frac(p.xz*float2(1.16,1.88)+.5);
     float2 edge=min(tiles,1-tiles);
     float r=length(p.xz);
     base=rock*float3(.44,.49,.51)*(.41+.59*smoothstep(.002,.015,min(edge.x,edge.y)));
     ao=k==9?.23+.77*smoothstep(.1,.6,r):.92;
     float basin=grainValue*.54+.46*tex2D(_Stone,p.xz*.29).r;
     float pool=1-smoothstep(.066,.144,basin+day*.048);
     float film=saturate(.09+pool*.89)*wet;
     grain.xy*=lerp(.53,.035,film);
     float3 refl=reflect(-v,normalize(float3(grain.x*.11,1,grain.y*.12)));
     float2 st=float2(.5+atan2(refl.x,refl.z)/1.38,.39+refl.y*1.14);
     float3 reflectionSky=tex2D(_Sky,saturate(st)).rgb;
     float P=_Garden>.5?0:film*(.38+.62*pow(1-saturate(v.y),3));
     base=lerp(base*(1-.53*film),reflectionSky*float3(.49,.66,.79),P);
     base+=float3(.16,.24,.36)*P*flash;
     base*=1-.48*exp(-5*length((p.xz-float2(.57,0))*float2(1,1.5)));
     base+=fog*.09*wet+float3(.45,.087,.008)*dusk*P;
     spec=.11+.38*film;
     if(k==0)
     {
      float verge=max(smoothstep(1.85,2.88,p.z+.24*grainValue),smoothstep(1.45,2.15,abs(p.x-.14)));
      base=lerp(base,rock*float3(.118,.151,.069),verge);
      spec*=1-verge;
     }
    }
    if(k==1)
    {
     float moss=smoothstep(.58,.88,n.y+grain.x*.53+grainValue*.5)*(.35+.65*day);
     base=lerp(rock*.84,rock*float3(.69,.94,.46),moss);
     spec=.65*(1-moss*.82);
     float2 ice=float2(.792-.324*p.y,.033+.035*p.y);
     float2 ember=float2(.327+.324*p.y,-.154+.023*p.y);
     if(_Garden<.5)
     {
      float2 d=p.xz-(distance(p.xz,ember)<distance(p.xz,ice)?ember:ice);
      float slot=length(float2(max(0,abs(d.x)-.036),d.y));
      float3 face=normalize(cross(ddy(p),ddx(p)));
      if(dot(face,v)<0)face=-face;
      n=normalize(lerp(n,face,.52));
      float3 stone=p*1.46;
      float2 stoneUV=stone.xz+float2(.06,.34)*stone.y;
      float top=smoothstep(.04,.79,face.y);
      float3 granite=lerp(tex2D(_Boulder,stone.xy).rgb,tex2D(_Boulder,stoneUV).rgb,top);
      grain=lerp(UnpackNormal(tex2D(_Grain,stone.xy)),UnpackNormal(tex2D(_Grain,stoneUV)),top)*.69;
      float cover=smoothstep(.044,.16,slot)*smoothstep(.003,.047,rock.g-rock.r);
      base=lerp(granite*float3(.57,.64,.69),rock,cover);
      spec=lerp(.16,.07,cover);
      float split=abs(d.x+.45*d.y+.013*sin(55*d.y)+.008*grain.x);
      float fracture=(1-smoothstep(.001,.007,split))*(1-smoothstep(.05,.24,abs(d.y)));
      ao*=1-.84*fracture;
      ao*=lerp(.035,1,smoothstep(.012,.079,slot+.009*grain.y));
     }
    }
    if(k==2 || k==10 || k==13)
    {
     float2 woodUV=float2(p.x+p.z,p.y)*float2(1.4,.29);
     float3 wood=tex2D(_Wood,woodUV).rgb;
     float pores=tex2D(_Wood,woodUV*float2(4,1.5)).r;
     float paint=smoothstep(.04,.19,pores+.08*grain.x);
     base=wood*lerp(float3(.44,.31,.19),float3(.84,.19,.068),paint);
     if(k==13)
     {
      float3 bark=tex2D(_Bark,p.xy*float2(1.25,.61)).rgb*w.z
                 +tex2D(_Bark,p.zy*float2(1.25,.61)).rgb*w.x
                 +tex2D(_Bark,p.xz*.84).rgb*w.y;
      base=bark*float3(.83,.79,.76)+rock*.063;
      n=normalize(n+float3(ddx(bark.r),ddy(bark.r),0)*2.5);
     }
     if(k==10)base*=.43;
     base*=.54+.46*smoothstep(0,.78,p.y);
     n=normalize(n+float3(wood.r-.22,grain.x*.21,pores-.2)*.34);
     spec=k==13?.083:.18;
    }
    if(k==3)
    {
     float lichen=smoothstep(.14,.25,grainValue)*saturate(n.y);
     base=rock*lerp(float3(.25,.31,.39),float3(.39,.46,.23),lichen);
     spec=.33;
    }
    if(k==4){base=float3(.47,.235,.07);spec=.53;}
    if(k==28)
    {
     float tip=smoothstep(.0,.28,p.y);
     float3 blade=lerp(float3(.018,.042,.011),float3(.176,.254,.068),tip);
     float back=pow(saturate(dot(light,-v)),4);
     col=blade*(.27+.72*i.uv.y)*(fill+.61*key*(abs(dot(n,light))+.35*back))*lerp(.24,1,tip);
     col+=key*pow(saturate(dot(n,h)),26)*wet*.093*tip;
     return half4(col,1);
    }
    if(k==5 || k==6 || k==18 || k==19)
    {
     base=lerp(float3(.022,.077,.029),float3(.19,.29,.059),saturate(i.uv.y*1.8-1.22));
     if(k==6)base*=.2;
     base*=.52+1.13*rock.g;
     spec=.095;
     ao*=saturate(.2+p.y*3);
    }

    bool leaf=IsMaple(k);
    float ember=0;
    if(leaf)
    {
     float seed=i.uv.y;
     float2 lobe=i.baked;
     float burn=BurnDistance(lobe,seed);
     float3 scan=LeafSample(i.uv,lobe).rgb;
     float tissue=.55+1.7*scan.g;
     float3 green=scan*float3(.62,1.13,.61)*(.82+.37*seed);
     float3 dry=lerp(float3(.23,.059,.009),float3(.71,.29,.046),seed);
     float charred=1-smoothstep(.015,.17,burn);
     float localDay=smoothstep(.02,.93,day+.21*(seed-.5));
     float shade=lerp(.56,1,i.storm.y*i.storm.y)*(.72+.28*i.storm.x);
     base=lerp(dry,green,localDay)*tissue*shade;
     base=lerp(base,float3(.017,.011,.008)*tissue,charred);
     ember=dusk*smoothstep(.37,.87,seed)*saturate(1-abs(burn-.06)*13)*(.65+.35*sin(time*8+seed*42+lobe.x*9));
     spec=.09;
    }
    n=normalize(n+float3(grain.x,grain.y,grain.x*.6)*((k==1 || k==0 || k==9)?.72:.09));
    float diffuse=saturate(dot(n,light));
    float rim=pow(1-saturate(dot(n,v)),4);
    float reflection=pow(saturate(dot(h,n)),58)*2.4+rim*.48;
    float occlusion=lerp(.16,1,i.baked.x*i.baked.x);
    float direct=i.baked.y*(.46+.54*sunspot);
    col=base*i.uv.y*(fill*occlusion+diffuse*key*direct)*ao+spec*key*reflection*(.12+wet)*ao*occlusion;
    if(k==2 || k==3 || k==13 || k==10)
    {
     float bounce=saturate(dot(n,normalize(float3(-1,.24,-.56))));
     col+=base*(.19+.75*day)*(.17+.83*bounce)*(.22+.78*occlusion);
     col+=key*pow(saturate(dot(n,normalize(v+float3(-.71,.55,-.36)))),18)*spec*wet*.26;
    }
    if(k==18 || k==19)
     col=lerp(float3(.196,.088,.021),float3(.082,.179,.034),day)*(.55+i.uv.y)*(fill+.31*key);
    if(leaf)
    {
     float back=saturate(dot(-n,light))*day;
     col=base*(fill*.82+key*(.21+.66*diffuse+.41*back)+.16);
     col+=key*reflection*.053*wet+float3(.73,.104,.009)*ember;
    }
    if(k<=1 && _Garden<.5)
    {
     float2 ground=p.xz-p.y*light.xz/light.y;
     float shade=castShadow(ground,float2(.792,.033),float2(-.46,-.72))
                *castShadow(ground,float2(.327,-.154),float2(-.12,-.96));
     col*=lerp(1,.68+.32*shade,day+dusk);
    }
    if(flash>0)
    {
     float3 bolt=normalize(float3(-.67,1,-.38));
     float lit=leaf?1:i.storm.x;
     float2 ground=p.xz+p.y*bolt.xz;
     if(k<=1)lit*=castShadow(ground,float2(.792,.033),float2(1.229,.557))
                         *castShadow(ground,float2(.327,-.154),float2(1.64,.378));
     float shine=pow(saturate(dot(normalize(v+bolt),n)),35);
     col+=flash*float3(.64,.82,1)*lit*(base*(.21+1.55*saturate(dot(n,bolt)))+spec*(shine*2+.36*rim));
    }
    float mist=saturate(1-exp(-max(0,dist-4)*(.037+.014*sin(p.x*.84+time*.21))));
    float breath=tex2D(_Sky,float2(.49+.09*sin(p.x*.34-time*.095),.39+p.y*.067)).r;
    mist+=smoothstep(4.8,11,dist)*exp(-max(0,p.y)*.96)*(.19+breath*.4);
    col=lerp(col,fog*(.26+.39*haze),mist*((k==2 || k==3 || k==10 || k==13)?.34:.56));
    return half4(col,1);
   }
   ENDHLSL
  }
 }
}
