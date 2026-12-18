Shader "Trial/QuayDetail"
{
 Properties { _Gold("Gold",Float)=0 }
 SubShader
 {
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 pos:SV_POSITION;float3 local:TEXCOORD0;};
   float _Gold;
   V vert(float3 p:POSITION){V o;o.pos=TransformObjectToHClip(p);o.local=p;return o;}
   half4 frag(V i):SV_Target
   {
    if(_Gold<.5)return half4(.015,.021,.043,1);
    float2 p=i.local.xz;
    float rim=step(.39,length(p));
    float stamp=max(step(abs(p.x),.049)*step(abs(p.y),.24),step(abs(p.x),.2)*step(abs(p.y-.20),.045));
    float shine=pow(saturate(1-abs(p.x+p.y-.55*sin(_Time.y*12))),8);
    return half4(half3(1,.46,.045)*(.84+rim+stamp+shine*3),1);
   }
   ENDHLSL
  }
 }
}
