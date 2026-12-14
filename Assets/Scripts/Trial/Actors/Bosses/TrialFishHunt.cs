using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialBoss
    {
        float diveRest,undertowRest;
        DeepFishSkill lastOpener;
        internal Vector3 Landing=>aim;
        internal Vector3 Course=>heading;

        internal void EscapePressure()
        {
            CancelAttack();
            diveRest=5;lastOpener=DeepFishSkill.Breach;
            StartSkill(DeepFishSkill.Breach);
        }

        // Read sustained commitments. Once the head drops the line is fixed.
        void Hunt(Vector3 delta,float distance,float dt)
        {
            diveRest-=dt;undertowRest-=dt;
            var forward=delta.normalized;
            var side=Vector3.Cross(Vector3.up,forward)*orbitSide;
            var edge=Vector3.ProjectOnPlane(transform.position-(game.QuayDuel?new Vector3(0,game.WaterY,-159):TrialWorld.BasinCenter),Vector3.up);
            bool blocked=Physics.SphereCast(transform.position+Vector3.up,.72f,forward,out var obstacle,distance,1,QueryTriggerInteraction.Ignore);
            pursuitTime=blocked?pursuitTime+dt:0;
            if(game.QuayDuel && AttacksStarted==0 && cooldown>0)
            {
                fighter.BossFace(forward,265,dt);fighter.BossMotion(0);return;
            }
            bool retreat=regroupTime>0;
            regroupTime=Mathf.Max(0,regroupTime-dt);
            if(cooldown<=0 && !retreat)
            {
                var choice=game.QuayDuel?QuayOpening(distance,blocked):ReadOpening(distance,blocked);
                if(choice!=DeepFishSkill.None)
                {
                    if(choice!=DeepFishSkill.Backwash)
                    {
                        fighter.BossFace(forward,265,dt);
                        if(Vector3.Angle(transform.forward,forward)>14)return;
                    }
                    comboDepth=0;lastOpener=choice;
                    if(choice==DeepFishSkill.Breach)diveRest=5;
                    if(choice==DeepFishSkill.Undertow)undertowRest=4;
                    StartSkill(choice);return;
                }
            }
            float advance=distance>7?1.9f:retreat?-.85f:Mathf.Clamp((distance-3.25f)*.72f,-.8f,1);
            var course=forward*advance+side*(distance>9?.38f:1);
            if(blocked && obstacle.distance<3)
            {
                var tangent=Vector3.Cross(Vector3.up,obstacle.normal);
                course=tangent*Mathf.Sign(Vector3.Dot(side,tangent))+.38f*obstacle.normal;
            }
            if(!game.QuayDuel)course-=edge.normalized*Mathf.Max(0,edge.magnitude-17);
            fighter.BossFace(Vector3.Lerp(course.normalized,forward,Mathf.InverseLerp(.48f,0,cooldown)),235,dt);
            fighter.BossMove(course.normalized*(distance>9?5.8f:Enraged?4.35f:3.45f),dt);
            fighter.BossMotion(1);
        }

        DeepFishSkill ReadOpening(float range,bool blocked)
        {
            bool dive=diveRest<=0 && lastOpener!=DeepFishSkill.Breach;
            if(blocked)return dive && pursuitTime>.65f?DeepFishSkill.Breach:DeepFishSkill.None;
            if(range>13)return dive?DeepFishSkill.Breach:DeepFishSkill.None;
            if(range>8)
            {
                if(range<11 && (duel.Healing || duel.Charging))return DeepFishSkill.TidalCharge;
                if(dive && (duel.Kiting || lastOpener==DeepFishSkill.BubbleBarrage))return DeepFishSkill.Breach;
                return lastOpener==DeepFishSkill.BubbleBarrage?DeepFishSkill.None:DeepFishSkill.BubbleBarrage;
            }
            if(range<6 && undertowRest<=0 && (duel.HoldingGuard || duel.RepeatingParry || duel.EarlyDodge))
                return DeepFishSkill.Undertow;
            if(range<4.1f)return TailOpening();
            if(dive && (duel.Kiting || lastOpener==DeepFishSkill.TidalCharge))return DeepFishSkill.Breach;
            if(Enraged && duel.EarlyDodge)return DeepFishSkill.TideRake;
            if(range<6.4f && lastOpener!=DeepFishSkill.BellySlam && (duel.Charging || lastOpener==DeepFishSkill.Breach))
                return DeepFishSkill.BellySlam;
            if(lastOpener==DeepFishSkill.TidalCharge || lastOpener==DeepFishSkill.RiptideRush)
                return range<6.5f?DeepFishSkill.BellySlam:DeepFishSkill.BubbleBarrage;
            return Enraged && range>5?DeepFishSkill.RiptideRush:DeepFishSkill.TidalCharge;
        }

        bool Rush(float speed,float angle,float damage,float dt)
        {
            if(landed)return true;
            float step=speed*dt;
            float reach=WaterDuel?2.28f:1.78f;
            // Sweep to the first body along this step before the controllers can slide past each other.
            foreach(var target in Targets)
            {
                if(!target || !target.Alive || target.Invulnerable || contacted.Contains(target) ||
                    !target.OverlapsAttackHeight(transform.position.y,transform.position.y+TrialFighter.GroundMeleeHeight))continue;
                var delta=target.transform.position-transform.position;delta.y=0;
                float along=Vector3.Dot(delta,heading);
                float chord=reach*reach-(delta-heading*along).sqrMagnitude;
                if(chord<0 || along>step+reach || along<0 && delta.sqrMagnitude>reach*reach ||
                    Vector3.Angle(heading,delta)>angle-4 || Blocked(transform.position,target.transform.position))continue;
                step=Mathf.Min(step,Mathf.Max(0,along-Mathf.Sqrt(chord)));
            }
            var next=transform.position+heading*step;
            bool bank=game.QuayDuel && QuayBodyPoint(next)!=next;
            if(WaterDuel && (Physics.SphereCast(transform.position+Vector3.up,.73f,heading,out var wall,step+.12f,1,QueryTriggerInteraction.Ignore) || bank))
            {
                fighter.BossMove(heading*(wall.collider?Mathf.Max(0,wall.distance-.06f):step),1);
                Impact(transform.position);
                float stun=game.QuayDuel?.45f:1.48f;
                CancelAttack();fighter.BossBegin(FighterAction.Stagger,stun);
                return false;
            }
            fighter.BossMove(heading*step,1);
            Contact(reach,angle,damage,true);
            if(landed && WaterDuel && Skill!=DeepFishSkill.None)Impact(transform.position+heading*1.45f);
            return Skill!=DeepFishSkill.None;
        }
    }
}
