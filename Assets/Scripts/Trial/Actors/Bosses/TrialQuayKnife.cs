using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEnemy
    {
        const float KnifeRange=4.5f,BlastRadius=1.85f;
        enum Blade { White, Ember, Frost }
        Blade blade;
        sealed class Knife
        {
            internal SphereCollider trigger;
            internal Blade kind;
            internal Vector3 velocity,turnFrom,feint;
            internal float age,travel,turnAt;
            internal int turns;
        }
        List<Knife> knives;
        Stack<Knife> spareKnives;
        float knifeReady,releaseAt,visibleDraw;
        int volley,knifeCount;
        bool jumpThrow,divingThrust,practiceThrow;
        Mesh knifeMesh;
        Material[] knifeMetals;

        void PrepareKnife()
        {
            knives=new(9);
            spareKnives=new(9);
            knifeMesh=Resources.Load<Mesh>("Quay/TideNeedle");
            knifeMetals=new[]{Resources.Load<Material>("Quay/NeedleSteel"),Resources.Load<Material>("Quay/Brass"),
                Resources.Load<Material>("Quay/Indigo"),Resources.Load<Material>("Quay/Azure")};
        }

        void StartThrow(int wave=1,bool practice=false)
        {
            practiceThrow=practice;
            visibleDraw=0;
            move=DuelMove.Knife;
            volley=wave;
            float choice=Random.value;
            blade=choice<.46f?Blade.White:choice<.73f?Blade.Ember:Blade.Frost;
            knifeCount=blade==Blade.White?Random.Range(1,4):1;
            jumpThrow=!Cornered && Random.value<.43f;
            committed=launched=divingThrust=false;
            releaseAt=wave==1?1.04f:Random.Range(.86f,1.02f);
            knifeReady=Time.time+5.8f;
            duelVelocity=Vector3.zero;
            EnterExchange(Exchange.Throw,releaseAt+(jumpThrow?.68f:.29f));
            game.Effects.Sound("cutDraw",transform.position,.78f);
        }

        bool InView(Vector3 point)
        {
            var screen=game.CameraRig.View.WorldToViewportPoint(point);
            return screen.z>0 && screen.x is >.035f and <.965f && screen.y is >.055f and <.92f;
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
                    var lead=Vector3.ClampMagnitude(player.PlanarVelocity*.18f,1.15f);
                    attackLine=player.transform.position+Vector3.up+Vector3.ProjectOnPlane(lead,Vector3.up);
                    game.Effects.Sound("bladeContact",DuelPose.FreeHand,1.26f);
                    if(jumpThrow)
                    {
                        airTime=0;flight=interval-elapsed;verticalSpeed=12*flight;
                        game.Effects.SurfaceSplash(transform.position,-dir,.6f,12);
                    }
                }
            }
            float range=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up).magnitude;
            if(!launched && t<0 && range<KnifeRange+1 && !Cornered)
                MoveDuel(-dir*Mathf.Min(KnifeRange+1-range,4.6f*dt));
            if(jumpThrow && flight>0)MoveDuel(transform.right*(flank*1.75f*dt));
            var target=committed?attackLine:player.transform.position+Vector3.up;
            DuelPose.Throw(elapsed,releaseAt,dt,jumpThrow && flight>0,target);
            var hand=DuelPose.FreeHand;
            if(!launched)
            {
                // Only release after the player has seen the draw. A rush can still force a melee reply.
                visibleDraw=InView(hand)?visibleDraw+dt:0;
                float handRange=Vector3.ProjectOnPlane(player.transform.position-hand,Vector3.up).magnitude;
                if(t>=0 && (visibleDraw<.32f || !practiceThrow && (range<3.85f || handRange<3.1f)))
                {
                    if(flight>0)OpenSword(flight-airTime+.18f);
                    else if(range<4.5f && CanContinue(player)){beat=0;SwordCut(DuelMove.Drive);}
                    else OpenSword(.46f);
                    return;
                }
                var aim=target-hand;
                if(blade==Blade.Ember)
                {
                    float seconds=Mathf.Max(.78f,aim.magnitude/13);
                    aim.y=game.WaterY-hand.y+6*seconds*seconds;
                    aim/=seconds;
                }
                else if(blade==Blade.Frost)
                {
                    aim=aim.normalized*3+transform.right*(flank*2.6f);
                    aim.y=game.WaterY+3.1f-hand.y;
                }
                // Keep a readable flight time even at the minimum throwing distance.
                float speed=blade==Blade.Ember?aim.magnitude:blade==Blade.Frost?
                    Mathf.Min(8,handRange*1.15f):Mathf.Min(15,handRange/.55f);
                float spread=Mathf.Clamp(72/Mathf.Max(1,aim.magnitude),5,18);
                spread=Mathf.Lerp(24,spread,Mathf.SmoothStep(0,1,1+t/.21f));
                if(aim.sqrMagnitude<.001f)aim=transform.forward;
                for(int i=0;i<knifeCount;i++)
                {
                    // Keep one blade on target. The others cover adjacent lanes.
                    int side=i==0?0:i==1?flank:-flank;
                    var direction=Quaternion.AngleAxis(side*spread,Vector3.up)*aim.normalized;
                    var held=Quaternion.AngleAxis(side*spread,DuelPose.PalmNormal)*DuelPose.ThrowAxis;
                    var line=Vector3.Slerp(held,direction,Mathf.SmoothStep(0,1,1+t/.095f));
                    DrawKnife(hand,line);
                    if(t>=0)LaunchKnife(hand,direction*speed);
                }
                if(t<0)
                {
                    if(t>-.62f)game.Effects.KnifeGlow(hand+DuelPose.ThrowAxis*.28f,(int)blade,.54f+.34f*Mathf.Sin((t+.62f)*5));
                    return;
                }
                launched=true;
                game.Effects.Sound("cutThrust",hand,1.25f);
            }

            if(!practiceThrow && blade==Blade.White && jumpThrow && t>=.1f && t-dt<.1f && range is >3 and <10 && CanContinue(player) &&
                !PlayerAtEdge && Vector3.Dot(dir,transform.forward)>.7f && Random.value<.59f)
            {
                beat=1;
                SwordCut(DuelMove.Drive,3);
                return;
            }
            if(elapsed<interval)return;
            if(!practiceThrow && blade==Blade.White && volley<3 && range<19 && CanContinue(player) && Random.value<(volley==1?.62f:.44f))
            {
                if(range<KnifeRange && !Cornered)
                {
                    crossing=player.transform.position;
                    crossedAt=-1;
                    attackLine=dir;
                    EnterExchange(Exchange.Withdraw,.49f);
                    Begin(FighterAction.Dodge,interval);
                    game.Effects.SurfaceSplash(transform.position,dir,.48f,9);
                    return;
                }
                if(range>=KnifeRange){StartThrow(volley+1);return;}
            }
            OpenSword(.58f);
        }

        void LaunchKnife(Vector3 point,Vector3 velocity)
        {
            Knife k;
            if(spareKnives.Count>0)k=spareKnives.Pop();
            else
            {
                var go=new GameObject("Tide needle"){layer=2};
                go.transform.SetParent(game.Effects.transform,false);
                k=new Knife{trigger=go.AddComponent<SphereCollider>()};
                k.trigger.isTrigger=true;
                k.trigger.radius=.11f;
            }
            k.trigger.transform.position=point;
            k.trigger.enabled=true;
            k.kind=blade;k.velocity=velocity;k.age=k.travel=0;
            k.turnAt=.52f;k.turns=0;
            knives.Add(k);
        }

        void ReturnKnife(int i)
        {
            var k=knives[i];
            k.trigger.enabled=false;
            spareKnives.Push(k);
            knives.RemoveAt(i);
        }

        void ClearKnives()
        {
            while(knives.Count>0)ReturnKnife(knives.Count-1);
        }

        // Sell a sideways break, then lead the runner. Commit before the last quarter-second.
        float SteerKnife(Knife k,Vector3 point,TrialPlayer player,float dt)
        {
            float t=k.age-k.turnAt;
            if(t<-.30f || k.turns>=2)return 1;
            var aim=player.transform.position+Vector3.up-point;
            if(t<0)
            {
                game.Effects.KnifeGlow(point,2,.75f*(1+t/.30f));
                return Mathf.SmoothStep(1,.22f,1+t/.30f);
            }
            var motion=Vector3.ProjectOnPlane(player.PlanarVelocity,Vector3.up);
            if(t<dt)
            {
                k.turnFrom=k.velocity;
                if(k.turns==0)
                {
                    var side=Vector3.Cross(Vector3.up,aim).normalized;
                    float lateral=Vector3.Dot(motion,side);
                    float sign=Mathf.Abs(lateral)>.5f?-Mathf.Sign(lateral):-Mathf.Sign(Vector3.Dot(k.velocity,side));
                    k.feint=aim.normalized*.8f+side*(sign*3);
                    k.feint.y=game.WaterY+2.55f-point.y;
                }
            }
            if(k.turns==0)
            {
                k.velocity=Vector3.Slerp(k.turnFrom,k.feint.normalized*8,Mathf.SmoothStep(0,1,t/.18f));
                if(t>=.18f){k.turns++;k.turnAt+=.60f;}
            }
            else
            {
                float range=aim.magnitude;
                var lead=Vector3.ClampMagnitude(motion*Mathf.Min(range/14,.32f),1.5f);
                float speed=Mathf.Clamp(range/.46f,6,14);
                var heading=(aim+lead).normalized*speed;
                if(t<.18f)k.velocity=Vector3.Slerp(k.turnFrom,heading,Mathf.SmoothStep(0,1,t/.18f));
                else
                {
                    k.velocity=t-dt<.18f?heading:Vector3.RotateTowards(k.velocity,heading,3.6f*dt,16*dt);
                    if(range<=5.2f || t>=.76f || Vector3.Dot(k.velocity,aim)<=0)k.turns++;
                }
            }
            return Mathf.SmoothStep(.22f,1,t/.23f);
        }

        void FlyKnives(TrialPlayer player,float dt)
        {
            for(int i=knives.Count-1;i>=0;i--)
            {
                var k=knives[i];
                var from=k.trigger.transform.position;
                // A manual camera turn must not bring a hidden projectile back into the fight.
                if(!InView(from)){ReturnKnife(i);continue;}
                k.age+=dt;
                float speed=k.kind==Blade.Frost?SteerKnife(k,from,player,dt):1;
                var delta=k.velocity*(dt*speed);
                if(k.kind==Blade.Ember)
                {
                    delta.y-=6*dt*dt;
                    k.velocity.y-=12*dt;
                }
                else if(k.kind==Blade.Frost && k.turns<2 && (k.turns==0 || k.age<k.turnAt))
                {
                    // Keep the feint in front of a rushing player until the final dive.
                    var axis=Vector3.ProjectOnPlane(transform.position-player.transform.position,Vector3.up).normalized;
                    float ahead=Vector3.Dot(from+delta-player.transform.position,axis);
                    delta+=axis*Mathf.Clamp(1.6f-ahead,0,12*dt);
                }
                var point=from+delta;
                var line=delta.normalized;
                k.travel+=delta.magnitude;
                bool wall=Physics.Linecast(from,point,out var hit,1,QueryTriggerInteraction.Ignore);
                if(wall)point=hit.point;
                if(point.y<=game.WaterY || wall)
                {
                    if(point.y<game.WaterY)point=Vector3.Lerp(from,point,Mathf.InverseLerp(from.y,point.y,game.WaterY));
                    if(k.kind==Blade.Ember)
                    {
                        game.Effects.KnifeBlast(point,BlastRadius);
                        if(game.Strike(this).Ball(point,BlastRadius).Hits(player))
                            player.ReceiveHazardHit(this,22,24,false,-line);
                    }
                    else game.Effects.SurfaceSplash(point,line,.33f,5);
                }
                // Sweep between trigger positions so a fast blade cannot skip a frame of contact.
                else if(k.kind!=Blade.Ember && game.Strike(this).Segment(from,point,k.trigger.radius).Hits(player))
                    player.ReceiveHazardHit(this,14,14,false,-line);
                else if(k.age<3.6f && k.travel<32 && (k.kind==Blade.Ember || k.kind==Blade.Frost && k.turns<2 ||
                    Vector3.Dot(player.transform.position+Vector3.up-point,line)>-.6f))
                {
                    k.trigger.transform.position=point;
                    DrawKnife(point,line,k.age);
                    if(k.kind==Blade.Frost)game.Effects.KnifeGlow(point,2,.65f);
                    game.Effects.KnifeTrail(point,line,k.travel,(int)k.kind,speed);
                    continue;
                }
                ReturnKnife(i);
            }
        }

        void DrawKnife(Vector3 point,Vector3 line,float age=0)
        {
            game.CameraRig.FrameKnife(point);
            var scale=Vector3.Lerp(new Vector3(1.65f,1.65f,1.9f),new Vector3(5.3f,4,3.05f),Mathf.SmoothStep(0,1,age/.12f));
            var matrix=Matrix4x4.TRS(point,Quaternion.LookRotation(line,Vector3.up)*Quaternion.Euler(0,0,38),scale);
            for(int i=0;i<knifeMetals.Length;i++)
                Graphics.RenderMesh(new RenderParams(knifeMetals[i]),knifeMesh,i,matrix);
        }
    }
}
