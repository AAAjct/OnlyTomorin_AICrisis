using UnityEngine;
using static TomorinTrial.DeepFishSkill;

namespace TomorinTrial
{
    public sealed partial class TrialBoss
    {
        static readonly float[] triple={.78f,1.26f,2.12f};
        static readonly float[] five={.94f,1.38f,2.38f,2.82f,3.94f};
        static readonly float[] delayedTriple={.78f,1.72f,2.15f};
        static readonly float[] delayedFive={.94f,1.96f,2.4f,3.46f,3.9f};
        static readonly float[] back={1.05f};
        float quayRecovery,ultimateReady,spinReady;
        const int MaxQuayMoves=2;
        bool undertowSweep,pullConnected;
        internal bool SweepingAfterPull=>undertowSweep && Skill==TailSweep;
        const float halfSwing=.14f;
        internal bool TailCombo=>Skill is ReturningTide or DrunkenTide;
        DeepFishSkill TailOpening()=>Enraged && previousChoice!=DrunkenTide?DrunkenTide:ReturningTide;
        internal bool ChainAttack=>TailCombo || Skill==Backwash;
        bool QuayMove=>ChainAttack || Skill is WakeChase or Capsize;
        internal float ParryOpening=>ChainAttack?.86f:.68f;
        float[] Beats=>Skill==Backwash?back:Skill==DrunkenTide?(variant==1?delayedFive:five):(variant==1?delayedTriple:triple);
        internal bool Feinting=>TailCombo && variant==1;
        internal bool LoadedTail(int index)=>game.QuayDuel && TailCombo && index>0 && Beats[index]-Beats[index-1]>.72f;
        internal float MoveAge=>age;
        internal float SpinTurns=>3*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.86f,SkillProgress));
        internal float TailWeight=>Mathf.SmoothStep(0,1,(duration-age)/1.1f);
        internal Vector3 NextMark=>marks[Mathf.Min(2,waves)];
        internal float QuayLeapPose=>game.QuayDuel && game.FishEntering?Mathf.Clamp01(EntryHeight/3):0;
        internal void OpenQuay()
        {
            ResetTactics();usedFlip=false;cooldown=1.35f;ultimateReady=spinReady=0;
            parryTime=-20;peelReady=0;widePeel=false;
        }

        // Keep the extended fluke inside the banks, including during a full turn.
        internal static Vector3 QuayBodyPoint(Vector3 point)
            =>new(Mathf.Clamp(point.x,-21.2f,21.2f),point.y,Mathf.Clamp(point.z,-170.7f,-147.8f));

        Vector3 SafeLanding(Vector3 point)
        {
            point=QuayBodyPoint(ClampArena(point));
            var delta=point-origin;
            if(Physics.SphereCast(origin+Vector3.up,.78f,delta.normalized,out var hit,delta.magnitude,1,QueryTriggerInteraction.Ignore))
                return origin+delta.normalized*Mathf.Max(0,hit.distance-.15f);
            return point;
        }

        void BeginQuayMove(DeepFishSkill move)
        {
            switch(move)
            {
                case ReturningTide:case DrunkenTide:case Backwash:
                    quayRecovery=Beats[^1];duration=quayRecovery+(move==DrunkenTide?1.65f:1.35f);break;
                case TailSpin:spinReady=Time.time+18;duration=3.2f;break;
                case Enrage:duration=3.5f;break;
                case WakeChase:quayRecovery=2.52f;duration=3.3f;break;
                case Capsize:ultimateReady=Time.time+35;quayRecovery=5.4f;duration=8.2f;break;
            }
            if(move is Capsize or Breach or BellySlam or DelayedSlam or Enrage)game.CameraRig.Pulse(8);
            if(move is RushTail or TidalCharge or RiptideRush or WakeChase)game.CameraRig.Pulse(5);
        }

        // The pose and the hit both use the same beat clock, even on a slow frame.
        internal float ChainPose(out int index)
        {
            var beats=Beats;
            index=0;
            while(index<beats.Length-1 && age>beats[index]+halfSwing)index++;
            float wind=index==0?0:beats[index-1]+halfSwing;
            float release=beats[index]-halfSwing;
            return age<release?.5f*Mathf.InverseLerp(wind,release,age):
                .5f+.5f*Mathf.InverseLerp(release,beats[index]+halfSwing,age);
        }

        bool TickQuayMove(float dt)
        {
            if(ChainAttack)
            {
                var beats=Beats;
                if(TailCombo && Recovering && WaterDuel && !duelDeflected)
                    fighter.BossMove((transform.right*orbitSide-transform.forward)*1.35f,dt);
                if(waves<beats.Length && LoadedTail(waves) && age-dt<beats[waves]-.42f && age>=beats[waves]-.42f)
                {
                    game.Effects.Sound("bossTail",transform.position,.74f);
                    game.Effects.SurfaceSplash(transform.position,-transform.forward,.58f,10);
                }
                while(waves<beats.Length && age>=beats[waves]-halfSwing)
                {
                    float hit=beats[waves];
                    bool finisher=TailCombo && waves==beats.Length-1;
                    if(age-dt<hit-halfSwing)
                    {
                        contacted.Clear();
                        game.Effects.Sound("tideCharge",transform.position,finisher?.76f:1.16f);
                    }
                    tailDamage=finisher?24:16;
                    if(age<hit+halfSwing)break;
                    waves++;
                }
            }
            else if(Skill==Capsize)
            {
                if(age<4.4f)aim=SurfaceTarget();
                if(age<5.4f)
                {
                    float depth=Mathf.SmoothStep(0,1,age/.48f)*(1-Mathf.SmoothStep(0,1,(age-4.4f)/.28f));
                    fighter.SwimTo(Vector3.Lerp(origin,aim,Mathf.SmoothStep(0,1,age/4.4f))-Vector3.up*depth*11,false);
                }
                else if(!landed)
                {
                    landed=true;fighter.SwimTo(aim,true);Impact(aim);Area(aim,4.8f,48);
                }
            }
            else
            {
                if(age<.4f)fighter.BossMove(-heading*5,dt);
                if(age>=1.62f && age<2.52f)return Rush(16,105,35,dt);
            }
            return Skill!=None;
        }
    }
}
