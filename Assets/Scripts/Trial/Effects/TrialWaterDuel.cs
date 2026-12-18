using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        Mesh foam,breaker;
        Material strokes,droplets;
        internal Material CreateWaterOrb()
        {
            var orb=new Material(strokes);
            orb.SetFloat("_Drop",2);
            orb.SetFloat("_Cull", (float)CullMode.Back);
            return orb;
        }

        TrialLake lake;
        ParticleSystem spray;
        float nextFin,nextIdleRipple;
        Vector3 wadeVelocity;
        readonly Vector3[] sprayOrigins=new Vector3[6];
        readonly (Vector3 point,Vector3 direction,float force,float start,bool blade)[] sweepFoam=new (Vector3,Vector3,float,float,bool)[24];
        int nextFoam;
        Vector3 lastFin,swimVelocity;

        void PrepareSpray()
        {
            var obj=new GameObject("Breaking spray");
            obj.transform.SetParent(transform,false);
            spray=obj.AddComponent<ParticleSystem>();spray.Stop();
            var main=spray.main;main.maxParticles=720;main.gravityModifier=1.65f;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.playOnAwake=false;
            var size=spray.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.82f),new Keyframe(.24f,1),new Keyframe(1,.14f)));
            var emission=spray.emission;emission.enabled=false;
            var shape=spray.shape;shape.enabled=false;
            var renderer=obj.GetComponent<ParticleSystemRenderer>();
            droplets=new Material(strokes);droplets.SetFloat("_Drop",1);
            renderer.sharedMaterial=droplets;renderer.renderMode=ParticleSystemRenderMode.Stretch;
            renderer.lengthScale=1.25f;renderer.velocityScale=.012f;renderer.shadowCastingMode=ShadowCastingMode.Off;
            spray.Play();
        }

        void Spray(Vector3 at,int count,float speed,Vector3 drift=default,float spread=.62f,float sizeScale=1)
        {
            var drop=new ParticleSystem.EmitParams();
            for(int i=0;i<count;i++)
            {
                float angle=Random.value*Mathf.PI*2;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float lift=speed*Random.Range(.32f,1.1f);
                drop.position=at+radial*Random.Range(.025f,spread)+Vector3.up*.035f;
                drop.velocity=drift+radial*(speed*Random.Range(.24f,.94f))+Vector3.up*lift;
                float size=Random.value;
                drop.startLifetime=.124f*lift+.045f;
                drop.startSize=Mathf.Lerp(.012f,.064f,size*size)*sizeScale;
                spray.Emit(drop,1);
            }
        }

        internal bool NearSurface(Vector3 p,float height)=>Mathf.Abs(p.y-game.WaterY)<height;

        internal bool OverWater(Vector3 p)
        {
            if(!lake || game.Level!=TrialLevel.BigFish)return false;
            if(game.QuayDuel)return game.OnQuayWater(p);
            p.y=0;
            return (p-TrialWorld.BasinCenter).sqrMagnitude<TrialWorld.BasinRadius*TrialWorld.BasinRadius;
        }

        internal void SurfaceSplash(Vector3 point,Vector3 drift,float strength,int drops)
        {
            point.y=game.WaterY;
            lake.Ripple(point,strength);
            Spray(point,drops,1.1f+strength*4,drift,.08f+.21f*strength);
        }

        internal void SplitTide(Vector3 from,Vector3 direction,float length)
        {
            from.y=game.WaterY;
            Vector3 side=Vector3.Cross(Vector3.up,direction);
            int steps=TrialGraphicsBudget.Performance || InkMainMenu.ReducedMotion?9:18;
            for(int i=0;i<=steps;i++)
            {
                float t=i/(float)steps;
                var at=from+direction*(length*t);
                float lift=5+5*Mathf.Sin(t*Mathf.PI);
                for(int s=-1;s<=1;s+=2)Spray(at+side*(s*.16f),6,lift,side*(s*3.3f),.18f,2.7f);
                if(i%4==0)lake.Ripple(at,1.35f);
                if(i>0)InkCut(at+Vector3.up-direction*(length/steps),at+Vector3.up,direction);
            }
        }

        internal void FishSplash(Vector3 point,Vector3 tail=default)
        {
            point.y=game.WaterY;
            bool lash=tail!=Vector3.zero;
            lake.Ripple(point,3.6f);
            for(int i=0;i<8;i++)
            {
                var outward=lash?Vector3.Cross(Vector3.up,tail)*(i%2==0?1:-1):
                    Quaternion.AngleAxis(i*45,Vector3.up)*Vector3.forward;
                var edge=point+outward*(lash?1.15f:2.25f);
                if(lash)edge-=tail*(i/2*2.25f);
                Spray(edge,TrialGraphicsBudget.Performance?14:26,13.5f,outward*4,.95f,3.2f);
                if(lash && i%2==0 && i>0)lake.Ripple(edge-outward*1.15f,2.65f);
            }
        }

        internal void SwordWake(Vector3 from,Vector3 to,float elapsed,bool heavy)
        {
            float height=Mathf.Min(from.y,to.y)-game.WaterY;
            if(height>.95f || Mathf.Max(from.y,to.y)<game.WaterY-.3f)return;
            var travel=Vector3.ProjectOnPlane(to-from,Vector3.up);
            float speed=(to-from).magnitude/elapsed;
            float force=Mathf.InverseLerp(2,12,speed)*(heavy?1.22f:.94f);
            if(force<.08f || travel.sqrMagnitude>9)return;
            var point=Vector3.Lerp(from,to,Mathf.Abs(to.y-from.y)<.1f?.5f:Mathf.InverseLerp(from.y,to.y,game.WaterY));
            if(!OverWater(point))return;
            point.y=game.WaterY;
            float contact=1-Mathf.SmoothStep(0,1,(height-.12f)/.83f);
            lake.Ripple(point,force*(.24f+.72f*contact));
            if(contact<.1f)return;
            var direction=travel.normalized;
            force*=contact;
            int count=Mathf.CeilToInt(force*(TrialGraphicsBudget.Performance?18:32));
            for(int i=0;i<count;i++)
            {
                var at=Vector3.Lerp(from,to,(i+Random.value)/count);
                if(Mathf.Abs(at.y-game.WaterY)>.95f || !OverWater(at))continue;
                at.y=game.WaterY;
                var fan=direction*Random.Range(1.6f,4.5f)+Vector3.Cross(Vector3.up,direction)*Random.Range(-2.8f,2.8f);
                Spray(at,1,1.6f+force*4.3f,fan*force,.09f,1.55f);
            }
            if(direction==Vector3.zero || force<.24f)return;
            sweepFoam[nextFoam]=(point,direction,force,Time.time,true);
            nextFoam=(nextFoam+1)%sweepFoam.Length;
        }

        void Wading()
        {
            var player=game.Player;
            var point=player.transform.position;
            if(!player.Alive || !OverWater(point) || !NearSurface(point,.16f))
            {
                wadeVelocity=Vector3.zero;
                lake.Wader(Vector3.zero,Vector3.zero);
                return;
            }
            wadeVelocity=Vector3.Lerp(wadeVelocity,player.PlanarVelocity,1-Mathf.Exp(-12*Time.deltaTime));
            lake.Wader(point,Vector3.ClampMagnitude(wadeVelocity/7,1));
            if(wadeVelocity.sqrMagnitude<.04f && Time.time>=nextIdleRipple)
            {
                lake.Ripple(point,.115f);
                nextIdleRipple=Time.time+1.15f;
            }
        }

        void WaterMotion(TrialEnemy fish)
        {
            var boss=fish.Boss;
            Vector3 point=fish.transform.position;point.y=game.WaterY;
            float radius=0,power=0,lane=0;
            bool active=game.GateOpen && fish.Alive && !game.FishEntering;
            var travel=point-lastFin;lastFin=point;
            bool swimming=active && !boss.Diving && fish.GetComponent<TrialBossRig>().WaterLift<.35f;
            float dt=Time.deltaTime;
            if(!swimming || travel.sqrMagnitude>4)swimVelocity=Vector3.zero;
            else if(dt>0)swimVelocity=Vector3.Lerp(swimVelocity,travel/dt,1-Mathf.Exp(-14*dt));
            float speed=swimVelocity.magnitude;
            var direction=swimVelocity.normalized;
            float force=Mathf.InverseLerp(.4f,8,speed);
            lake.Wake(point,direction*force);
            if(active)
            {
                bool rushing=swimming && dt>0 && travel.sqrMagnitude<=4 && Vector3.Dot(travel,boss.Course)>8*dt &&
                    boss.Skill is DeepFishSkill.TidalCharge or DeepFishSkill.RiptideRush or DeepFishSkill.WakeChase or DeepFishSkill.RushTail or DeepFishSkill.SpinFan;
                if(rushing){radius=2.35f;lane=14;power=1;}
                if(force>.05f && Time.time>=nextFin)
                {
                    bool spray=rushing || speed>8 && boss.Skill==DeepFishSkill.FlipTide;
                    nextFin=Time.time+Mathf.Lerp(.2f,.085f,force);
                    var side=Vector3.Cross(Vector3.up,direction);
                    lake.Ripple(point-direction*.56f,spray?1.15f:.24f+force*.45f);
                    for(int i=-1;i<=1;i+=2)
                        Spray(point+side*i*(spray?1.15f:.56f)+(spray?direction*.48f:Vector3.zero),spray?13:2+(int)(force*6),spray?5.7f:1.3f+force*2.4f,
                            (side*i-direction*.6f)*(spray?4.6f:1+force*2),spray?.64f:.23f,spray?1.4f:1);
                }
                if(boss.Pulling)
                {
                    point=boss.PullCenter;
                    radius=TrialBoss.UndertowRadius;lane=-.5f;
                    power=Mathf.SmoothStep(0,1,boss.SkillProgress/.04f);
                }
            }
            var dir=boss.Course;
            if(boss.Skill==DeepFishSkill.ReverseTail && boss.SkillProgress>.43f)dir=-dir;
            Vector3 shadow=fish.transform.position,course=fish.transform.forward;
            float opacity=active && boss.Diving?.93f*Mathf.SmoothStep(0,1,(game.WaterY-shadow.y)/2):0;
            if(game.QuayDuel)
            {
                if(game.FishEntering)
                {
                    float u=game.ShadowProgress;
                    shadow=point-course*((1-u)*6);
                    opacity=.85f*(1-Mathf.InverseLerp(.80f,1,u));
                }
                else if(boss.Skill==DeepFishSkill.Enrage)
                {
                    radius=6;lane=-1;power=.9f;
                }
                else if(boss.Skill==DeepFishSkill.TideRake && !boss.Recovering)
                {point=boss.NextMark;radius=1.6f;power=.9f;}
            }
            lake.Shadow(shadow,course,opacity);
            float pool=0;
            if(!fish.Alive && fish.Progress>.46f && fish.Progress<1)
            {
                pool=Mathf.InverseLerp(.46f,1,fish.Progress);
                dir=fish.transform.forward;
                point-=dir*3.16f;
                lane=3.4f;
                radius=1.05f+2.45f*pool;
                power=0;
            }
            lake.Flow(point,dir,radius,power,lane,pool,boss);
        }

        void Stroke(Mesh mesh,Vector3 position,Quaternion rotation,float radius,float height,Color color)
        {
            tideProperties.SetFloat("_Crown",mesh==foam?1:0);
            tideProperties.SetColor("_BaseColor",color);
            var settings=new RenderParams(strokes)
            {
                matProps=tideProperties,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false
            };
            Graphics.RenderMesh(settings,mesh,0,Matrix4x4.TRS(position,rotation,new Vector3(radius,height,mesh==foam?radius:1)));
        }

        internal void SweepWater(Vector3[] previous,Vector3[] current)
        {
            if(Time.deltaTime<=0)return;
            int available=Mathf.Max(0,660-spray.particleCount);
            // Sample the shaft and both flukes, filling gaps between fast frames.
            for(int i=5;i<current.Length;i+=4)
            {
                float depth=Mathf.Min(previous[i].y,current[i].y)-game.WaterY;
                ref var origin=ref sprayOrigins[(i-5)/4];
                float speed=Vector3.Distance(current[i],previous[i])/Time.deltaTime;
                float force=Mathf.InverseLerp(4,20,speed)*(1-Mathf.SmoothStep(0,1,(depth-.35f)/.5f));
                if(force<.12f){origin=current[i];continue;}
                if((origin-previous[i]).sqrMagnitude>1.44f)origin=previous[i];
                var travel=Vector3.ProjectOnPlane(current[i]-origin,Vector3.up);
                if(travel.sqrMagnitude<1.44f)continue;
                int steps=Mathf.Clamp(Mathf.RoundToInt(travel.magnitude/1.2f),1,6);
                var direction=travel.normalized;
                for(int j=1;j<=steps;j++)
                {
                    var point=Vector3.Lerp(origin,current[i],(float)j/steps);
                    point.y=game.WaterY;
                    if(!OverWater(point))continue;
                    sweepFoam[nextFoam]=(point,direction,force,Time.time,false);
                    nextFoam=(nextFoam+1)%sweepFoam.Length;
                    int drops=Mathf.Min(available,Mathf.CeilToInt(force*(TrialGraphicsBudget.Performance?5:9)));
                    available-=drops;
                    Spray(point,drops,4+5.6f*force,direction*(2+3*force),1.1f,2.4f);
                    if(j==steps)lake.Ripple(point,.38f+.52f*force);
                }
                origin=current[i];
            }
        }

        void LateUpdate()
        {
            if(!strokes || game.Level!=TrialLevel.BigFish)return;
            Wading();
            foreach(var crest in sweepFoam)
            {
                float u=(Time.time-crest.start)/(crest.blade?.48f:.72f);
                if(crest.force<=0 || u>=1)continue;
                float rise=4*u*(1-u)*crest.force;
                var at=crest.point+crest.direction*(u*(crest.blade?1.65f:2.8f));
                Stroke(breaker,at,Quaternion.LookRotation(crest.direction),crest.blade?.52f+.7f*u:1.35f+u,(crest.blade?1.08f:2.05f)*rise,
                    crest.blade?new Color(.48f,.85f,.94f,crest.force*(1-u*u)):new Color(.22f,.56f,.61f,crest.force*(1-u*u)));
            }
            if(game.Enemies.Count==0)
            {
                lake.Shadow(Vector3.zero,Vector3.forward,0);
                lake.Wake(Vector3.zero,Vector3.zero);
                lake.Flow(Vector3.zero,Vector3.forward,0,0,0);
                return;
            }
            var fish=game.Enemies[0];
            WaterMotion(fish);
            if(!fish.Alive || !game.GateOpen || game.FishEntering)return;
            var boss=fish.Boss;
            float p=boss.SkillProgress;
            if(boss.Skill==DeepFishSkill.BellySlam && p>.25f && p<.54f)return;
            if(boss.Skill==DeepFishSkill.Capsize && boss.Diving && boss.MoveAge>=4.4f && Time.deltaTime>0)
                Spray(boss.Landing,4,5);
        }
    }
}
