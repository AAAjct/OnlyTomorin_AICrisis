using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        sealed class SignatureRibbon
        {
            public LineRenderer core,halo;
            public Color color,coreColor;
            public float until,duration,width;
        }
        readonly SignatureRibbon[] signatureRibbons=new SignatureRibbon[72];
        int nextSignatureRibbon;
        Material signatureMaterial;
        Material bladeGlint;
        internal Material BladeGlintMaterial=>bladeGlint?bladeGlint:bladeGlint=new Material(Resources.Load<Shader>("Trial/VFX/SteelGlint"));
        SignatureRibbon Ribbon(Color tint,float width,float life,int count,bool contact=false)
        {
            int slot=nextSignatureRibbon++%signatureRibbons.Length;var r=signatureRibbons[slot];
            if(r==null)
            {
                r=new SignatureRibbon();signatureRibbons[slot]=r;
                var root=new GameObject("Pooled layered combat ribbon "+slot);root.layer=2;root.transform.SetParent(transform,false);
                r.core=RibbonLine(root.transform,"Pearl core");r.halo=RibbonLine(root.transform,"Soft colored wake");
                r.core.widthCurve=r.halo.widthCurve=new AnimationCurve(new Keyframe(0,.025f),new Keyframe(.22f,.8f),new Keyframe(.55f,1),new Keyframe(1,.025f));
            }
            r.core.sharedMaterial=contact?contactStroke:signatureMaterial;
            r.halo.sharedMaterial=signatureMaterial;
            r.core.enabled=r.halo.enabled=true;r.color=tint;r.duration=life;r.until=Time.time+life;r.width=width;
            r.core.positionCount=r.halo.positionCount=count;r.core.widthMultiplier=width*.22f;r.halo.widthMultiplier=width;
            r.core.startColor=r.core.endColor=r.coreColor=Color.Lerp(tint,Color.white,.65f);tint.a=.36f;r.halo.startColor=r.halo.endColor=tint;return r;
        }
        LineRenderer RibbonLine(Transform parent,string label)
        {
            var go=new GameObject(label);go.layer=2;go.transform.SetParent(parent,false);
            var line=go.AddComponent<LineRenderer>();line.sharedMaterial=signatureMaterial;line.useWorldSpace=true;line.numCapVertices=3;
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;return line;
        }
        static void RibbonPoint(SignatureRibbon r,int i,Vector3 p){r.core.SetPosition(i,p);r.halo.SetPosition(i,p);}

        sealed class QuayTrace
        {
            internal readonly Mesh mesh=new Mesh{name="Quay blade wake"};
            internal readonly MeshRenderer renderer;
            internal float until;
            internal readonly Vector4[] path=new Vector4[24];
            internal int count;

            internal QuayTrace(TrialEffects effects)
            {
                var root=new GameObject(mesh.name){layer=2};
                root.transform.SetParent(effects.transform,false);
                root.AddComponent<MeshFilter>().sharedMesh=mesh;
                renderer=root.AddComponent<MeshRenderer>();
                renderer.enabled=false;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.sharedMaterial=new Material(Resources.Load<Shader>("Trial/VFX/QuayBlade"));
                renderer.sharedMaterial.SetTexture("_Mist",effects.BladeMist);

                // The shader bends one reusable strip and its narrow upright rim into the swing.
                const int segments=112;
                var vertices=new Vector3[(segments+1)*4];
                var indices=new int[segments*12];
                for(int face=0;face<2;face++)
                for(int i=0;i<=segments;i++)
                {
                    int v=2*(face*(segments+1)+i),k=6*(face*segments+i);
                    float t=i/(float)segments;
                    vertices[v]=new Vector3(t,-1,face);
                    vertices[v+1]=new Vector3(t,1,face);
                    if(i==segments)continue;
                    indices[k]=v;indices[k+1]=v+1;indices[k+2]=v+2;
                    indices[k+3]=v+2;indices[k+4]=v+1;indices[k+5]=v+3;
                }
                mesh.vertices=vertices;
                mesh.triangles=indices;
                mesh.bounds=new Bounds(Vector3.zero,Vector3.one*12);
            }
        }

        QuayTrace quayTrace;
        MaterialPropertyBlock knifeStroke;
        internal void KnifeBlast(Vector3 point,float radius)
        {
            StartCoroutine(BlastWave(point+Vector3.up*.085f,radius));
            Burst(point+Vector3.up*.26f,new Color(2.5f,.55f,.08f),36);
            for(int i=0;i<12;i++)
            {
                var direction=Quaternion.Euler(0,i*137.5f,0)*Vector3.forward;
                vapor.Emit(new ParticleSystem.EmitParams{
                    position=point+Vector3.up*.15f+direction*.23f,
                    velocity=direction*(2+i%4)+Vector3.up*(2+i%3),
                    startLifetime=.32f+i%4*.045f,startSize=1.2f+i%3*.31f,
                    startColor=i%3==0?new Color(3,1,.18f,.9f):new Color(1.65f,.05f,.012f,.76f)},1);
            }
            SurfaceSplash(point,Vector3.up,.8f,16);
            Sound("tideImpact",point,.85f);
        }

        System.Collections.IEnumerator BlastWave(Vector3 point,float radius)
        {
            for(float t=0;t<1;t+=Time.deltaTime/.38f)
            {
                KnifeTrace(point,Quaternion.Euler(90,0,0),new Vector4(radius*1.18f,t,0,0),1,5);
                yield return null;
            }
        }

        internal void KnifeGlow(Vector3 point,int kind,float power)
            =>KnifeTrace(point,game.CameraRig.View.transform.rotation,new Vector4(.42f,power,0,0),kind,4);

        internal void KnifeTrail(Vector3 point,Vector3 line,float travel,int kind,float speed)
        {
            float length=Mathf.Min(travel,(InkMainMenu.ReducedMotion?.33f:.64f)*speed);
            KnifeTrace(point-line*.18f,Quaternion.LookRotation(line),new Vector4(length,1,0,Time.time),kind,3);
        }

        void KnifeTrace(Vector3 point,Quaternion rotation,Vector4 arc,int kind,int mode)
        {
            quayTrace??=new QuayTrace(this);
            knifeStroke??=new MaterialPropertyBlock();
            knifeStroke.SetVector("_Arc",arc);
            knifeStroke.SetVector("_Stroke",new Vector4(kind,mode,1,0));
            var draw=new RenderParams(quayTrace.renderer.sharedMaterial){matProps=knifeStroke,worldBounds=new Bounds(point,Vector3.one*(mode==5?2*arc.x:3))};
            Graphics.RenderMesh(draw,quayTrace.mesh,0,Matrix4x4.TRS(point,rotation,Vector3.one));
        }

        internal void TraceQuayPoint(Vector3 tip,Vector3 direction,float extension,bool sword=false)
        {
            if(InkMainMenu.ReducedMotion)return;
            quayTrace??=new QuayTrace(this);
            var renderer=quayTrace.renderer;
            renderer.transform.SetPositionAndRotation(tip,Quaternion.LookRotation(direction));
            float life=sword?.14f:.10f;
            renderer.sharedMaterial.SetVector("_Arc",new Vector4((sword?2.8f:1.7f)*extension,extension,0,Time.time));
            renderer.sharedMaterial.SetVector("_Stroke",new Vector4(1,2,life,sword?1:0));
            quayTrace.until=Time.time+life;
            renderer.enabled=true;
        }

        internal void TraceQuayEdge(Vector3 from,Vector3 edge,Vector3 normal,float turn,float sweep,bool sword,bool heavy,bool thrust)
        {
            if(InkMainMenu.ReducedMotion)return;
            quayTrace??=new QuayTrace(this);
            var trace=quayTrace;
            var path=trace.path;
            if(sweep==0){path[0]=from;trace.count=1;}
            // World samples stay in place under footwork. Trim by angle rather than by frame rate.
            float angle=sweep+turn;
            float span=thrust?106:sword?heavy?184:148:heavy?238:184;
            // Keep the live tip, but do not pack nearly stationary samples into the ribbon.
            if(trace.count>=2)
            {
                var previous=path[trace.count-2];
                var incoming=from-(Vector3)previous;
                var outgoing=edge-from;
                if(Vector3.Dot(incoming.normalized,outgoing.normalized)<-.25f)
                {
                    path[0]=path[trace.count-1];
                    trace.count=1;
                }
                else if(path[trace.count-1].w-previous.w<span/(path.Length-2))trace.count--;
            }
            int first=0;
            while(first+1<trace.count && (path[first].w<angle-span || trace.count-first>=path.Length))first++;
            if(first>0){trace.count-=first;System.Array.Copy(path,first,path,0,trace.count);}
            path[trace.count++]=new Vector4(edge.x,edge.y,edge.z,angle);
            float life=thrust?.10f:sword?heavy?.16f:.12f:heavy?.22f:.17f;
            var renderer=trace.renderer;
            renderer.transform.SetPositionAndRotation(edge,Quaternion.FromToRotation(Vector3.up,normal));
            renderer.sharedMaterial.SetVectorArray("_Path",path);
            renderer.sharedMaterial.SetVector("_Arc",new Vector4(trace.count-1,(angle-path[0].w)*Mathf.Deg2Rad,angle*Mathf.Deg2Rad,Time.time));
            renderer.sharedMaterial.SetVector("_Stroke",new Vector4(sword?1:0,thrust?1:0,life,heavy?1:0));
            trace.until=Time.time+life;
            renderer.enabled=true;
        }

        public void DodgeWake(Vector3 position,Vector3 direction,Color tint)
        {
            direction=TrialChampion.Planar(direction).normalized;if(direction.sqrMagnitude<.1f)direction=Vector3.back;
            Vector3 side=Vector3.Cross(Vector3.up,direction);
            for(int j=0;j<3;j++)
            {
                var r=Ribbon(tint,j==1?.25f:.11f,.34f+j*.06f,25);
                for(int i=0;i<25;i++)
                {
                    float t=i/24f,a=t*Mathf.PI*1.7f+j*2.1f;
                    Vector3 p=position+direction*(t*2.6f-.7f)+side*(Mathf.Sin(a)*(.28f+.30f*t))+Vector3.up*(.25f+j*.3f+Mathf.Cos(a)*.18f);
                    RibbonPoint(r,i,p);
                }
            }
            Burst(position+Vector3.up*.15f,tint,14);
        }
        public void SignatureSlash(Vector3 position,Vector3 forward,ChampionKind kind,float radius,int variant)
        {
            Color tint=TrialChampionCatalog.Color(kind);forward=TrialChampion.Planar(forward).normalized;
            if(forward.sqrMagnitude<.1f)forward=Vector3.forward;
            Vector3 side=Vector3.Cross(Vector3.up,forward);
            int layers=kind==ChampionKind.Anon?2:kind==ChampionKind.YaYa?3:1;
            for(int j=0;j<layers;j++)
            {
                var r=Ribbon(tint,kind==ChampionKind.Penguin?.7f:.25f,.27f+j*.06f,33);
                for(int i=0;i<33;i++)
                {
                    float t=i/32f,a=Mathf.Lerp(-1.4f,1.4f,t)*(variant%2==0?1:-1);
                    Vector3 p;
                    if(kind==ChampionKind.Taffy)p=position+forward*(t*radius)+side*Mathf.Sin(t*18)*.03f;
                    else if(kind==ChampionKind.FeiBi)p=position+forward*(t*radius*.75f)+side*Mathf.Sin(t*Mathf.PI*2)*.2f+Vector3.up*Mathf.Sin(t*Mathf.PI)*.4f;
                    else if(kind==ChampionKind.Penguin)p=position+side*Mathf.Sin(a)*radius+forward*Mathf.Cos(a)*radius*.65f+Vector3.down*(.6f*Mathf.Sin(t*Mathf.PI));
                    else if(kind==ChampionKind.YaYa)p=position+forward*(t*radius)+side*Mathf.Sin(t*9+j*1.4f)*.8f+Vector3.up*Mathf.Cos(t*8+j)*.4f;
                    else p=position+side*Mathf.Sin(a)*radius+forward*Mathf.Cos(a)*radius*.65f+Vector3.up*(Mathf.Sin(a)*(kind==ChampionKind.Anon?(j==0?.45f:-.45f):.25f));
                    RibbonPoint(r,i,p);
                }
            }
        }
        public void SignatureGlyph(Vector3 position,ChampionKind kind,float radius,int variant)
        {
            position=TrialChampion.Planar(position)+Vector3.up*.085f;Color tint=TrialChampionCatalog.Color(kind);
            int count=kind==ChampionKind.Anon?6:kind==ChampionKind.Taffy?9:49;
            var r=Ribbon(tint,.09f,.65f,count);
            for(int i=0;i<count;i++)
            {
                float t=i/(float)(count-1),a=t*Mathf.PI*2;Vector3 p;
                if(kind==ChampionKind.Anon){float star=(i*2%5)*Mathf.PI*2/5;p=new Vector3(Mathf.Sin(star),0,Mathf.Cos(star))*radius;}
                else if(kind==ChampionKind.Taffy){float q=i%4*Mathf.PI*.5f;p=new Vector3(Mathf.Sin(q),0,Mathf.Cos(q))*radius*(i<5?1:.35f);}
                else if(kind==ChampionKind.FeiBi){float petal=radius*(.65f+.35f*Mathf.Cos(a*6));p=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*petal;}
                else if(kind==ChampionKind.NuoNuo){p=new Vector3(Mathf.Sin(a)*(i>24?.48f:1),0,Mathf.Cos(a))*radius;}
                else if(kind==ChampionKind.Penguin){float tooth=radius*(i%4==0?1:.52f);p=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*tooth;}
                else if(kind==ChampionKind.YaYa){float weave=radius*(.6f+.3f*Mathf.Sin(a*8));p=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*weave;}
                else{p=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius*(1-t*.65f);}
                RibbonPoint(r,i,position+p);
            }
        }
        void PolishPlayerArt(TrialCombatEvent cue)
        {
            if(cue.cue!=TrialCombatCue.ThunderDragon && cue.cue!=TrialCombatCue.SpiralSword)return;
            bool thunder=cue.cue==TrialCombatCue.ThunderDragon;
            Color color=thunder?ThunderGold:new Color(.4f,.85f,1);
            if(cue.style>0 && !thunder)color=StyleColor(cue.style);
            Vector3 forward=cue.forward.sqrMagnitude>.1f?cue.forward.normalized:Vector3.forward;
            Vector3 side=Vector3.Cross(Vector3.up,forward).normalized;
            for(int j=0;j<2;j++)
            {
                var r=Ribbon(color,thunder?.24f:.12f,thunder?.55f:.4f,41);
                for(int i=0;i<41;i++)
                {
                    float t=i/40f,a=t*Mathf.PI*4+j*Mathf.PI;
                    float radius=Mathf.Sin(t*Mathf.PI)*(thunder?.8f:.5f);
                    Vector3 p=cue.position+forward*(t*(thunder?3.2f:2.1f))+(side*Mathf.Sin(a)+Vector3.up*Mathf.Cos(a))*radius;
                    RibbonPoint(r,i,p);
                }
            }
            Burst(cue.position,color,thunder?32:18);
        }
        void TickSignatureEffects()
        {
            if(quayTrace!=null && quayTrace.renderer.enabled && Time.time>=quayTrace.until)quayTrace.renderer.enabled=false;
            foreach(var r in signatureRibbons)
            {
                if(r==null || !r.core.enabled)continue;
                float left=r.until-Time.time;if(left<=0){r.core.enabled=r.halo.enabled=false;continue;}
                r.halo.enabled=!TrialGraphicsBudget.Performance;
                float fade=Mathf.Clamp01(left/r.duration);Color c=r.coreColor;c.a=fade;r.core.startColor=r.core.endColor=c;
                c=r.color;c.a=fade*.36f;r.halo.startColor=r.halo.endColor=c;
                r.halo.widthMultiplier=r.width*(1+(1-fade)*.8f);r.core.widthMultiplier=r.width*.22f*fade;
            }
        }
    }
}
