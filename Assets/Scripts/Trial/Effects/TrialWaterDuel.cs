using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        Mesh foam,breaker;
        Material strokes,droplets;
        TrialLake lake;
        ParticleSystem spray;
        float nextFin;
        readonly Vector3[] sprayOrigins=new Vector3[6];
        readonly (Vector3 point,Vector3 direction,float force,float start)[] sweepFoam=new (Vector3,Vector3,float,float)[24];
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
                float angle=i*2.4f+Time.time;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float lift=speed*Random.Range(.32f,1.1f);
                drop.position=at+radial*Random.Range(.025f,spread)+Vector3.up*.09f;
                drop.velocity=drift+radial*(speed*Random.Range(.24f,.94f))+Vector3.up*lift;
                drop.startLifetime=.125f*lift;drop.startSize=Random.Range(.022f,.086f)*sizeScale;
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
            Spray(point,drops,1.1f+strength*4,drift,.14f);
        }

        internal void SwordWake(Vector3 origin,Vector3 forward,Vector3 across,bool heavy)
        {
            origin.y=game.WaterY;
            float reach=heavy?1.85f:1.48f;
            int drops=TrialGraphicsBudget.Performance?3:heavy?10:7;
            for(int i=-2;i<=2;i++)
            {
                float t=i*.5f;
                var point=origin+reach*(forward*(1-.32f*t*t)+across*(.68f*t));
                if(!OverWater(point))continue;
                var drift=forward*(1.7f-.6f*t)+across*(1.6f+t);
                Spray(point,drops,(heavy?5.5f:4.25f)*(1-.24f*t*t),drift,.19f,1.3f);
                if(i!=0)continue;
                lake.Ripple(point,heavy?.94f:.68f);
                sweepFoam[nextFoam]=(point,(forward+across*.32f).normalized,heavy?.52f:.32f,Time.time);
                nextFoam=(nextFoam+1)%sweepFoam.Length;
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
                if(force>.05f && Time.time>=nextFin)
                {
                    bool rushing=speed>8 && boss.Skill is DeepFishSkill.TidalCharge or DeepFishSkill.RiptideRush or DeepFishSkill.WakeChase;
                    nextFin=Time.time+Mathf.Lerp(.2f,.085f,force);
                    var side=Vector3.Cross(Vector3.up,direction);
                    lake.Ripple(point-direction*.56f,rushing?1.15f:.24f+force*.45f);
                    for(int i=-1;i<=1;i+=2)
                        Spray(point+side*i*(rushing?1.15f:.56f),rushing?13:2+(int)(force*6),rushing?5.7f:1.3f+force*2.4f,
                            (side*i-direction*.6f)*(rushing?4.6f:1+force*2),.23f,rushing?1.4f:1);
                }
                if(boss.WindingUp)
                {
                    power=.3f+boss.WarningProgress*.7f;
                    switch(boss.Skill)
                    {
                        case DeepFishSkill.Breach:
                            if(boss.SkillProgress>=.40f){point=boss.Landing;radius=3.8f;}
                            break;
                        case DeepFishSkill.BellySlam:point=boss.Landing;radius=3.25f;break;
                        case DeepFishSkill.Undertow:radius=4;lane=-1;break;
                        case DeepFishSkill.TidalCharge:case DeepFishSkill.RiptideRush:radius=2.35f;lane=14;break;
                    }
                }
            }
            var dir=boss.Course;
            if(boss.Skill==DeepFishSkill.ReverseTail && boss.SkillProgress>.43f)dir=-dir;
            Vector3 shadow=fish.transform.position,course=fish.transform.forward;
            float opacity=active && boss.Diving?.93f*Mathf.SmoothStep(0,1,(game.WaterY-shadow.y)/2):0;
            if(game.QuayDuel)
            {
                float leave=Time.time-game.DepartureTime;
                if(game.FishEntering)
                {
                    float u=game.ShadowProgress;
                    shadow=point-course*((1-u)*6);
                    opacity=.85f*(1-Mathf.InverseLerp(.80f,1,u));
                    radius=Mathf.Lerp(3.2f,.4f,u);
                    power=opacity;lane=-1;
                    if(u<1 && Time.time>=nextFin)
                    {
                        var wake=point-course*4;
                        lake.Ripple(wake,.32f);Spray(wake,5,2.7f);nextFin=Time.time+.12f;
                    }
                }
                else if(game.FishDefeated)
                {
                    course=Vector3.forward;shadow=game.DeparturePoint+course*(leave*7);
                    opacity=game.DepartureTime<0?0:1-Mathf.InverseLerp(2,4,leave);
                }
                else if(boss.Skill==DeepFishSkill.Enrage)
                {
                    radius=6;lane=-1;power=.9f;
                }
                else if(boss.Skill==DeepFishSkill.Capsize && boss.MoveAge>=4.4f && boss.Diving)
                {point=boss.Landing;radius=4.8f;power=1;}
                else if(boss.Skill==DeepFishSkill.WakeChase && boss.MoveAge<1.62f)
                {lane=14;radius=2.35f;power=.84f;}
                else if(boss.Skill==DeepFishSkill.TideRake && !boss.Recovering)
                {point=boss.NextMark;radius=1.6f;power=.9f;}
            }
            lake.Shadow(shadow,course,opacity);
            lake.Flow(point,dir,radius,power,lane);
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
                    sweepFoam[nextFoam]=(point,direction,force,Time.time);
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
            if(game.Enemies.Count==0)
            {
                lake.Shadow(Vector3.zero,Vector3.forward,0);
                lake.Wake(Vector3.zero,Vector3.zero);
                lake.Flow(Vector3.zero,Vector3.forward,0,0,0);
                return;
            }
            var fish=game.Enemies[0];
            WaterMotion(fish);
            foreach(var crest in sweepFoam)
            {
                float u=(Time.time-crest.start)/.72f;
                if(crest.force<=0 || u>=1)continue;
                float rise=4*u*(1-u)*crest.force;
                var at=crest.point+crest.direction*(u*2.8f);
                Stroke(breaker,at,Quaternion.LookRotation(crest.direction),1.35f+u,2.05f*rise,
                    new Color(.22f,.56f,.61f,crest.force*(1-u*u)));
            }
            if(!fish.Alive || !game.GateOpen || game.FishEntering)return;
            var boss=fish.Boss;
            float p=boss.SkillProgress;
            if(boss.Skill==DeepFishSkill.BellySlam && p>.25f && p<.54f)return;
            bool pull=boss.Skill==DeepFishSkill.Undertow && boss.WindingUp;
            var point=fish.transform.position;point.y=game.WaterY+.02f;
            if(boss.Skill==DeepFishSkill.Capsize && boss.Diving && boss.MoveAge>=4.4f && Time.deltaTime>0)
                Spray(boss.Landing,4,5);
            if(boss.Diving)return;
            if(pull)Stroke(foam,point,Quaternion.Euler(0,-Time.time*115,0),Mathf.Lerp(6,1,boss.WarningProgress),
                .85f,new Color(.09f,.64f,1,.88f));
        }
    }
}
