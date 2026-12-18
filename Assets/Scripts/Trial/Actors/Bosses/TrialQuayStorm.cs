using UnityEngine;
using static TomorinTrial.DeepFishSkill;
namespace TomorinTrial
{
    public sealed partial class TrialBoss
    {
        internal float Growth {get;private set;}=1;
        internal float Tempo {get;private set;}=1;
        bool scripted;
        Transform rainDrop;
        internal void TestMove(DeepFishSkill move,int style)
        {
            if(move==Enrage)Enraged=true;
            scripted=true;StartSkill(move);
            if(TailCombo){variant=style;BeginQuayMove(move);}
        }
        internal float SlamReach=>9.6f*Growth;
        void PrepareStorm(DeepFishSkill next)
        {
            Tempo=next==Enrage?1:Frenzied?1.6f:Enraged?1.45f:1.25f;
            if(next is RushTail or TidalCharge or RiptideRush or WakeChase)Tempo=1;
            // ~0.12 s of headbutt recovery plus the forward crossing at 54% of the sweep.
            if(undertowSweep){Tempo=1;duration=1.64f;}
            if(TailCombo)Tempo=1;
            if(next==FlipTide){duration=4.4f;aim=SurfaceTarget();usedFlip=true;}
            if(next==SpinFan)duration=3.6f;
            if(next==RainHunt)duration=3.2f;
            if(next is FlipTide or Breach or Capsize)game.Effects.SurfaceSplash(origin,-heading,1,24);
        }
        void TrackPlayer(float lead)
        {
            var player=game.Player;
            var offset=player.PlanarVelocity*lead;
            aim=QuayBodyPoint(ClampArena(QuayTarget()+offset));
            var d=Vector3.ProjectOnPlane(aim-transform.position,Vector3.up);
            if(d.sqrMagnitude>.01f)heading=d.normalized;
        }
        bool StormTick(float p,float dt)
        {
            if(!scripted && p<ImpactPoint*.57f && Skill is TidalCharge or RushTail or WakeChase or RiptideRush or BubbleBarrage)
                TrackPlayer(duel.Kiting || duel.Circling?.46f:.14f);
            if(Skill==Enrage)
            {
                Growth=Mathf.Lerp(1,1.12f,Mathf.SmoothStep(0,1,(p-.52f)/.32f));fighter.GrowFish(Growth);
                if(age-dt<duration*.55f && p>=.55f)
                {
                    game.Effects.Sound("bossAwaken",transform.position);
                    game.Effects.SurfaceSplash(transform.position,Vector3.zero,1.5f,45);
                }
            }
            if(Skill==FlipTide)
            {
                if(p<.24f)aim=SurfaceTarget();
                if(p>=.35f && p<.48f)
                {
                    var toward=Vector3.ProjectOnPlane(game.CombatTarget.transform.position-aim,Vector3.up);
                    if(toward.sqrMagnitude>.25f)heading=toward.normalized;
                    fighter.BossFace(heading,900,dt/Tempo);
                }
                if(p<.8f)
                {
                    float depth=Mathf.SmoothStep(0,1,p/.12f)*(1-Mathf.SmoothStep(0,1,(p-.26f)/.09f));
                    fighter.SwimTo(Vector3.Lerp(origin,aim,Mathf.SmoothStep(0,1,(p-.10f)/.16f))-Vector3.up*depth*11,false);
                }
                if(p>=.48f)
                    fighter.BossFace(Quaternion.AngleAxis(180*Mathf.SmoothStep(0,1,(p-.48f)/.30f),Vector3.up)*heading,36000,.02f);
                if(waves==0 && p>=.35f)
                {
                    waves=1;Area(aim,3.55f,30);Impact(aim);game.Effects.SurfaceSplash(aim,heading,1.25f,40);
                }
                if(waves==1 && p>=.8f)
                {
                    var strike=aim+heading*SlamReach;
                    waves=2;fighter.SwimTo(aim,true);
                    var slam=game.Strike(fighter).Box((aim+strike)*.5f+Vector3.up*.58f,
                        new Vector3(4.8f*Growth,1.4f,SlamReach+1.6f),Quaternion.LookRotation(heading));
                    HitArea(aim,slam,54);Impact(strike);
                    game.Effects.FishSplash(strike,heading);
                }
            }
            if(Skill==RainHunt)
            {
                if(waves<4)
                {
                    if(markCount==0){TrackPlayer(.27f);marks[0]=aim;markCount=1;}
                    float remain=.24f+.16f*waves-p;
                    var drop=marks[0]+Vector3.up*Mathf.Max(0,remain*33);
                    if(rainDrop){rainDrop.position=drop;rainDrop.gameObject.SetActive(true);}
                    if(remain<=0){if(rainDrop)rainDrop.gameObject.SetActive(false);contacted.Clear();DetonateMark(marks[0],1.95f);game.Effects.SurfaceSplash(marks[0],heading,1,22);waves++;markCount=0;}
                }
                if(p>=.88f){StartSkill(Breach);return false;}
            }
            if(Skill==SpinFan)
            {
                if(waves<3 && p>=.16f+.15f*waves)
                {
                    var original=heading;
                    for(int i=0;i<2;i++){heading=Quaternion.Euler(0,120*waves+60*i,0)*original;ShootFan(0);}
                    heading=original;waves++;game.Effects.Sound("bubbleCast",transform.position);
                }
                if(p<.6f)TrackPlayer(.1f);
                if(p>=.64f && p<.85f)return Rush(18,106,36,dt);
            }
            return true;
        }
    }
}
