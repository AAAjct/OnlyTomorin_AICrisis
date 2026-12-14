using UnityEngine;
using UnityEngine.Rendering;

namespace TomorinTrial
{
    public sealed partial class TrialEffects
    {
        Mesh foam,jade;
        Material strokes,droplets;
        TrialLake lake;
        ParticleSystem spray;
        float nextFoot,nextFin;
        Vector3 lastFoot,lastFin;

        void PrepareSpray()
        {
            var obj=new GameObject("Breaking spray");
            obj.transform.SetParent(transform,false);
            spray=obj.AddComponent<ParticleSystem>();spray.Stop();
            var main=spray.main;main.maxParticles=720;main.gravityModifier=1.65f;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.playOnAwake=false;
            var emission=spray.emission;emission.enabled=false;
            var shape=spray.shape;shape.enabled=false;
            var renderer=obj.GetComponent<ParticleSystemRenderer>();
            droplets=new Material(strokes);droplets.SetFloat("_Drop",1);
            renderer.sharedMaterial=droplets;renderer.renderMode=ParticleSystemRenderMode.Stretch;
            renderer.lengthScale=1.25f;renderer.velocityScale=.012f;renderer.shadowCastingMode=ShadowCastingMode.Off;
            spray.Play();
        }

        void Spray(Vector3 at,int count,float speed)
        {
            var drop=new ParticleSystem.EmitParams();
            for(int i=0;i<count;i++)
            {
                float angle=i*2.4f+Time.time;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float lift=speed*Random.Range(.32f,1.1f);
                drop.position=at+radial*Random.Range(.08f,.62f)+Vector3.up*.09f;
                drop.velocity=radial*(speed*Random.Range(.24f,.94f))+Vector3.up*lift;
                drop.startLifetime=.125f*lift;drop.startSize=Random.Range(.022f,.086f);
                spray.Emit(drop,1);
            }
        }

        void WaterMotion(TrialEnemy fish)
        {
            var player=game.Player;
            var feet=player.transform.position;
            if(feet.y<.18f && Time.time>=nextFoot && (feet-lastFoot).sqrMagnitude>.12f)
            {
                bool roll=player.Action==FighterAction.Dodge;
                nextFoot=Time.time+(roll?.063f:.135f);lastFoot=feet;
                lake.Ripple(feet,roll?.56f:.24f);Spray(feet,roll?12:5,roll?3.3f:1.85f);
            }
            var boss=fish.Boss;
            Vector3 point=fish.transform.position;point.y=0;
            float radius=0,power=0,lane=0;
            if(game.GateOpen && fish.Alive)
            {
                if(Time.time>=nextFin && (point-lastFin).sqrMagnitude>.12f)
                {
                    bool rush=(point-lastFin).sqrMagnitude>1;
                    nextFin=Time.time+.11f;lastFin=point;
                    lake.Ripple(point,boss.Diving?.46f:rush?.99f:.56f);
                    if(!boss.Diving)Spray(point,rush?16:5,rush?4.9f:2.3f);
                }
                radius=1.15f;power=.19f;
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
                        case DeepFishSkill.TailSweep:case DeepFishSkill.ReverseTail:radius=4.2f;lane=-2;break;
                        case DeepFishSkill.TidalCharge:case DeepFishSkill.RiptideRush:radius=1.85f;lane=14;break;
                    }
                }
            }
            var dir=boss.Course;
            if(boss.Skill==DeepFishSkill.ReverseTail && boss.SkillProgress>.43f)dir=-dir;
            lake.Flow(point,dir,radius,power,lane);
        }

        void Stroke(Mesh mesh,Vector3 position,Quaternion rotation,float radius,float height,Color color)
        {
            tideProperties.SetColor("_BaseColor",color);
            var settings=new RenderParams(strokes)
            {
                matProps=tideProperties,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false
            };
            Graphics.RenderMesh(settings,mesh,0,Matrix4x4.TRS(position,rotation,new Vector3(radius,height,radius)));
        }

        void LateUpdate()
        {
            if(!strokes || game.Level!=TrialLevel.BigFish || game.Enemies.Count==0)return;
            if(TrialNetworkManager.SessionActive)
            {
                foreach(var player in TrialNetworkManager.Current.Players)if(player)PlayerWake(player);
            }
            else PlayerWake(game.Player);
            var fish=game.Enemies[0];
            WaterMotion(fish);
            if(!fish.Alive || !game.GateOpen || game.FishEntering)return;
            var boss=fish.Boss;
            float p=boss.SkillProgress;
            if(boss.Skill==DeepFishSkill.BellySlam && p>.25f && p<.54f)return;
            bool rush=boss.Skill is DeepFishSkill.RiptideRush or DeepFishSkill.TidalCharge && !boss.WindingUp && !boss.Recovering;
            bool pull=boss.Skill==DeepFishSkill.Undertow && boss.WindingUp;
            var point=fish.transform.position;point.y=.02f;
            if(boss.Diving)
            {
                float surge=Mathf.InverseLerp(.56f,.72f,p);
                Stroke(foam,point,Quaternion.Euler(0,-Time.time*90,0),1.6f+surge,.16f+surge*.74f,new Color(.16f,.9f,1,.82f));
                return;
            }
            float radius=pull?Mathf.Lerp(6,1,boss.WarningProgress):1.12f+.11f*Mathf.Sin(Time.time*5);
            Stroke(foam,point,Quaternion.Euler(0,Time.time*(pull?-115:37),0),radius,
                rush?1.5f:pull?.85f:.24f+fish.MoveBlend*.38f,new Color(.09f,.64f,1,.88f));
            if((boss.Skill==DeepFishSkill.TailSweep || boss.Skill==DeepFishSkill.ReverseTail) && !boss.Recovering && !boss.WindingUp)
            {
                bool reverse=boss.Skill==DeepFishSkill.ReverseTail;
                float swing=!reverse?Mathf.InverseLerp(.36f,.64f,p):p<.43f?Mathf.InverseLerp(.30f,.43f,p):Mathf.InverseLerp(.66f,.80f,p);
                var rotation=fish.transform.rotation*Quaternion.Euler(0,180+TrialBoss.TailStrike(swing)*220-110+(reverse && p>.43f?180:0),6);
                Stroke(jade,point+Vector3.up*.74f,rotation,reverse?4.3f:4.1f,1,new Color(.2f,.76f,1,.82f));
                if(Time.deltaTime>0)Spray(point-rotation*Vector3.forward*3.8f,5,4);
            }
        }

        void PlayerWake(TrialPlayer player)
        {
            if(!player.Alive)return;
            var t=player.transform;
            var point=t.position;
            if(point.y<.18f)
            {
                bool step=player.Action==FighterAction.Dodge;
                float phase=Mathf.Repeat(Time.time*(step?4:1.7f),1);
                float speed=step?1:Mathf.Clamp01(player.MoveBlend);
                point.y=.018f;
                Stroke(foam,point-t.forward*(speed*.23f),Quaternion.Euler(0,Time.time*46,0),
                    .29f+phase*(.42f+speed*.56f),.045f+speed*(step?.58f:.22f),new Color(.32f,.95f,.87f,(1-phase)*(.28f+.65f*speed)));
            }
        }
    }
}
