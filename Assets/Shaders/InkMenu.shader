Shader "Tomorin/Ink Menu"
{
    Properties
    {
        _MainTex("Artwork",2D)="white"{}
        _Color("Tint",Color)=(1,1,1,1)
        _Motion("Motion",Float)=1
        _Lettering("Lettering",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline"}
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            sampler2D _MainTex;float4 _Color;float _Motion,_Lettering;
            v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o;}
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y*_Motion;
                float2 uv=i.uv;
                float4 col=tex2D(_MainTex,uv)*i.color;
                if(_Lettering>.5)
                {
                    col.a*=1-smoothstep(.05,.94,col.r);
                    col.rgb=lerp(float3(.92,.65,.31),float3(1,.98,.9),smoothstep(.08,.38,uv.y));
                    return col;
                }
                float band=saturate(sin(uv.x*16+uv.y*28+t*.24)*.5+.5);
                float haze=band*band*smoothstep(.06,.34,uv.y)*(1-smoothstep(.36,.68,uv.y));
                col.rgb+=float3(.012,.017,.019)*haze*_Motion;
                col.rgb*=lerp(.44,1,smoothstep(.10,.48,uv.x));
                return col;
            }
            ENDHLSL
        }
    }
}
