Shader "Tomorin/UI/Ink Verdict"
{
    Properties
    {
        [PerRendererData] _MainTex("Ink artwork",2D)="white"{}
        _Color("Tint",Color)=(1,1,1,1)
        _Reveal("Ink diffusion",Range(0,1))=1
        _Split("Incision",Range(0,1))=0
        _Red("Cinnabar diffusion",Range(0,1))=0
        _Victory("Victory",Float)=0
        _Corner("Fragment corner",Vector)=(-1,1,0,0)
        _Layer("Layer: ink, paper, blade",Float)=0
        _Opacity("Opacity",Range(0,1))=1
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False"}
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            sampler2D _MainTex;
            float4 _Color,_Corner;
            float _Reveal,_Split,_Red,_Layer,_Opacity,_Victory;
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p)
            {
                float2 cell=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
            }
            v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o;}
            float4 frag(v2f i):SV_Target
            {
                float2 uv=i.uv,p=uv-.5;
                float n=noise(uv*29)*.65+noise(uv*83)*.35;
                float2 cuts=float2(p.x+.32*p.y,p.y-.32*p.x);
                float seam=min(abs(cuts.x),abs(cuts.y));
                if(_Layer>.5 && _Layer<1.5)
                {
                    float radius=length(p*float2(1,1.08));
                    float paper=1-smoothstep(.18,.5,radius+(n-.5)*.065);
                    return float4(float3(.93,.90,.83)*i.color.rgb,paper*.86*_Reveal*i.color.a);
                }
                if(_Layer>1.5)
                {
                    float blade=1-smoothstep(.001,.006,seam);
                    float along=abs(cuts.x)<abs(cuts.y)?uv.y:uv.x;
                    float tip=smoothstep(.94-_Reveal*.93,.99-_Reveal*.93,along);
                    float ends=smoothstep(.05,.16,along)*(1-smoothstep(.86,.96,along));
                    return float4(float3(1,.90,.73)*i.color.rgb,blade*tip*ends*_Reveal*_Opacity*i.color.a);
                }
                float2 side=step(0,cuts)*2-1;
                clip(side*_Corner.xy);
                clip(seam-_Split*.001);
                float4 artwork=tex2D(_MainTex,uv);
                float source=artwork.a;
                float wet=tex2D(_MainTex,uv+float2(.003,0)).a+tex2D(_MainTex,uv-float2(.003,0)).a;
                wet+=tex2D(_MainTex,uv+float2(0,.003)).a+tex2D(_MainTex,uv-float2(0,.003)).a;
                float ink=saturate(source+wet*.12*(1-_Reveal));
                float arrival=_Victory>.5 ? uv.x*.62+(1-uv.y)*.17+n*.15 : (1-uv.y)*.70+n*.23;
                float bloom=smoothstep(arrival,arrival+.20,_Reveal*1.15);
                float dye=smoothstep(seam*1.2+n*.15,seam*1.2+n*.15+.30,_Red*1.25)*step(.001,_Red);
                if(_Victory>.5)
                {
                    float wash=saturate(seam*1.65+n*.22);
                    dye=1-smoothstep(wash,wash+.18,(1-_Red)*1.2);
                    float paper=saturate(wet*.48)*(1-source);
                    float3 inkColor=lerp(float3(.012,.012,.012)+artwork.r*.12+paper*.86,float3(.86,.012,.008)*(.74+.42*n),dye);
                    return float4(inkColor*i.color.rgb,max(ink,paper*(1-dye))*bloom*i.color.a);
                }
                float density=lerp(.07,0,source)+artwork.r*.32;
                float3 black=float3(.018,.023,.022)+density;
                float3 red=lerp(float3(.38,.012,.018),float3(.78,.035,.025),n*.6+source*.4);
                return float4(lerp(black,red,dye)*i.color.rgb,ink*bloom*i.color.a);
            }
            ENDHLSL
        }
    }
}
