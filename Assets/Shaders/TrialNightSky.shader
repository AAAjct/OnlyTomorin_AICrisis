Shader "Tomorin/Ink Night Sky"
{
    Properties
    {
        _HorizonColor("Horizon",Color)=(.61,.47,.34,1)
        _ZenithColor("Zenith",Color)=(.015,.058,.109,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _HorizonColor;
                half4 _ZenithColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.direction=v.positionOS.xyz;
                return o;
            }
            float noise(float2 p)
            {
                float2 cell=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                float4 h=frac(sin(dot(cell,float2(127.1,311.7))+float4(0,127.1,311.7,438.8))*43758.5453);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 d=normalize(i.direction);
                float t=smoothstep(-.05,.84,d.y);
                half3 color=lerp(_HorizonColor.rgb,_ZenithColor.rgb,t);
                float2 p=d.xz/max(.07,d.y+.16);
                float cloud=.54*noise(p*2)+.27*noise(p*4.2)+.13*noise(p*8.7)+.06*noise(p*18);
                float r=length(d-normalize(_MainLightPosition.xyz));
                half3 ember=half3(1,.54,.19);
                color+=ember*(.12/(.15+6*r)+1.1*exp(-12*r));
                color+=half3(4,2.8,1.6)*(1-smoothstep(.037,.04,r));
                color=lerp(color,_HorizonColor.rgb*.78+ember*.14*exp(-3*r),smoothstep(.42,.78,cloud)*.72);
                color=lerp(unity_FogColor.rgb,color,smoothstep(-.04,.18,d.y));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
