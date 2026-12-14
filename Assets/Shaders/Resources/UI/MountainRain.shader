Shader "Tomorin/Mountain Rain"
{
 Properties { [PerRendererData] _MainTex ("UI",2D)="white"{} }
 SubShader
 {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" }
  Blend SrcAlpha OneMinusSrcAlpha
  ZWrite Off ZTest Always Cull Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 _ValleyWeather,_ValleySeason;
   struct Vary {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   Vary Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
   {
    Vary o;o.p=TransformObjectToHClip(p);o.uv=uv;return o;
   }
   half4 Frag(Vary i):SV_Target
   {
    float2 uv=i.uv;
    float t=_ValleyWeather.x;
    float d=_ValleyWeather.y;
    float f=_ValleyWeather.z;
    float shadow=saturate(.88*(1-smoothstep(.06,.48,uv.x))+.58*pow(length(uv-.5)*1.4,3));
    float2 axis=uv-float2(.54,.96);
    float light=pow(saturate(1-length(axis*float2(1.65,1))),3);
    float s=uv.x-uv.y*.31;
    float rays=saturate(.45+.18*sin(s*32+t*.14)+.13*sin(s*85-t*.09)+.07*sin(s*210));
    float a=light*(.061+.15*d+.35*f)*(.63+.37*rays);
    float alpha=saturate(shadow+a+_ValleyWeather.w);
    float3 color=lerp(float3(.54,.77,1),float3(1,.89,.63),d);
    color=lerp(color,float3(1,.42,.13),_ValleySeason.x);
    return half4((.002+color*a*(1-_ValleyWeather.w))/max(.001,alpha),alpha);
   }
   ENDHLSL
  }
 }
}
