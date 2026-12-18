using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEnemy
    {
        List<(Vector3 origin,Vector3 line,float travel)> knives;
        float knifeReady,releaseAt;
        int volley,knifeCount;
        bool jumpThrow,divingThrust;
        Mesh knifeMesh;
        Material[] knifeMetals;

        void PrepareKnife()
        {
            knives=new(9);
            knifeMesh=Resources.Load<Mesh>("Quay/TideNeedle");
            knifeMetals=new[]{Resources.Load<Material>("Quay/NeedleSteel"),Resources.Load<Material>("Quay/Brass"),
                Resources.Load<Material>("Quay/Indigo"),Resources.Load<Material>("Quay/Azure")};
        }

        void StartThrow(int wave=1)
        {
            move=DuelMove.Knife;
            volley=wave;
            knifeCount=Random.Range(1,4);
            jumpThrow=!Cornered && Random.value<.43f;
            committed=launched=divingThrust=false;
            releaseAt=wave==1?1.04f:Random.Range(.72f,.91f);
            knifeReady=Time.time+5.8f;
            duelVelocity=Vector3.zero;
            EnterExchange(Exchange.Throw,releaseAt+(jumpThrow?.68f:.29f));
            game.Effects.Sound("cutDraw",transform.position,.78f);
        }

        void TickThrow(TrialPlayer player,Vector3 dir,float dt)
        {
            float t=elapsed-releaseAt;
            if(!committed)
            {
                BossFace(dir,260,dt);
                if(t>=-.36f)
                {
                    committed=true;
                    attackLine=player.transform.position+Vector3.up;
                    game.Effects.Sound("bladeContact",DuelPose.FreeHand,1.26f);
                    if(jumpThrow)
                    {
                        airTime=0;flight=interval-elapsed;verticalSpeed=12*flight;
                        game.Effects.SurfaceSplash(transform.position,-dir,.6f,12);
                    }
                }
            }
            if(jumpThrow && flight>0)
                MoveDuel(transform.right*(flank*1.75f*dt));
            var target=committed?attackLine:player.transform.position+Vector3.up;
            DuelPose.Throw(elapsed,releaseAt,dt,jumpThrow && flight>0,target);
            var hand=DuelPose.FreeHand;
            if(!launched)
            {
                var aim=target-hand;
                if(!jumpThrow)aim.y=0;
                float spread=Mathf.Clamp(72/Mathf.Max(1,aim.magnitude),5,18);
                spread=Mathf.Lerp(24,spread,Mathf.SmoothStep(0,1,1+t/.21f));
                if(aim.sqrMagnitude<.001f)aim=transform.forward;
                for(int i=0;i<knifeCount;i++)
                {
                    // Keep one blade on target. The others cover adjacent lanes.
                    int side=i==0?0:i==1?flank:-flank;
                    var direction=Quaternion.AngleAxis(side*spread,Vector3.up)*aim.normalized;
                    DrawKnife(hand,direction);
                    if(t>=0)knives.Add((hand,direction,0));
                }
                if(t<0)return;
                launched=true;
                game.Effects.Sound("cutThrust",hand,1.25f);
            }

            float range=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up).magnitude;
            if(jumpThrow && t>=.1f && t-dt<.1f && range is >3 and <10 && CanContinue(player) &&
                !PlayerAtEdge && Vector3.Dot(dir,transform.forward)>.7f && Random.value<.59f)
            {
                beat=1;
                SwordCut(DuelMove.Drive,3);
                return;
            }
            if(elapsed<interval)return;
            if(volley<3 && range<19 && CanContinue(player) && Random.value<(volley==1?.62f:.44f))
            {
                if(range<6.5f && !Cornered && (range<3.8f || Random.value<.55f))
                {
                    crossing=player.transform.position;
                    crossedAt=-1;
                    attackLine=dir;
                    EnterExchange(Exchange.Withdraw,.49f);
                    Begin(FighterAction.Dodge,interval);
                    game.Effects.SurfaceSplash(transform.position,dir,.48f,9);
                    return;
                }
                if(range>3.8f){StartThrow(volley+1);return;}
            }
            OpenSword(.58f);
        }

        void FlyKnives(TrialPlayer player,float dt)
        {
            for(int i=knives.Count-1;i>=0;i--)
            {
                var (origin,line,travel)=knives[i];
                var from=origin+line*travel;
                float step=16*dt;
                travel+=step;
                var point=origin+line*travel;
                if(Physics.Raycast(from,line,step,1,QueryTriggerInteraction.Ignore) || point.y<=game.WaterY)
                    game.Effects.SurfaceSplash(point,line,.33f,5);
                else if(game.Strike(this).Segment(from,point,.10f).Hits(player))
                    player.ReceiveHazardHit(this,14,14,false,-line);
                else if(travel<23)
                {
                    knives[i]=(origin,line,travel);
                    DrawKnife(point,line);
                    game.Effects.KnifeTrail(point,line,travel);
                    continue;
                }
                knives.RemoveAt(i);
            }
        }

        void DrawKnife(Vector3 point,Vector3 line)
        {
            var matrix=Matrix4x4.TRS(point,Quaternion.LookRotation(line,Vector3.up),Vector3.one);
            for(int i=0;i<knifeMetals.Length;i++)
                Graphics.RenderMesh(new RenderParams(knifeMetals[i]),knifeMesh,i,matrix);
        }
    }
}
