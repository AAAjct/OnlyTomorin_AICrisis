using UnityEngine;
using static TomorinTrial.DeepFishSkill;

namespace TomorinTrial
{
    public sealed partial class TrialBoss
    {
        readonly DeepFishSkill[] recentMoves=new DeepFishSkill[3];
        static bool DiveMove(DeepFishSkill move)=>move is Breach or FlipTide or Capsize;

        float parryTime;
        bool usedFlip,linkChecked,escapeQueued;
        float recoveryAge,baitTime,peelTime,peelReady;
        bool widePeel;
        float peelSide;
        internal bool Peeling=>peelTime>0;
        bool offerBack;
        float FishProgress=>Mathf.InverseLerp(fighter.MaxHealth,TrialEnemy.QuayAxeHealth,fighter.Health);
        bool LateFish=>Enraged || game.QuayDuel && FishProgress>=.45f;
        bool Rage=>Enraged && Frenzied || game.QuayDuel && FishProgress>=.725f;
        float Rest=>Rage?.52f:LateFish?.65f:.82f;
        int Slots=>MaxQuayMoves-(Skill==None?0:comboDepth+1);
        static int Cost(DeepFishSkill move)=>move is RushTail or Undertow?2:1;

        void ResetTactics()
        {
            escapeQueued=false;
            peelTime=baitTime=0;
        }

        bool BaitPlayer(Vector3 forward,float range,bool blocked,float dt)
        {
            if(peelTime<=0 && AttacksStarted>0 && !blocked && range<5.6f && Time.time>=peelReady &&
                !game.Player.Down && (duel.RepeatingLight || duel.RepeatingHeavy || duel.HoldingGuard))
            {
                widePeel=!widePeel;
                var inward=new Vector3(-transform.position.x,0,-159-transform.position.z);
                peelSide=Vector3.Dot(inward,Vector3.Cross(Vector3.up,forward))>0?1:-1;
                peelTime=.68f;
                peelReady=Time.time+7;
                baitTime=0;
                game.Effects.SurfaceSplash(transform.position,forward,.8f,15);
            }
            if(peelTime>0)
            {
                peelTime-=dt;
                var side=Vector3.Cross(Vector3.up,forward);
                float pace=Mathf.Sin(Mathf.PI*Mathf.Clamp01(peelTime/.68f));
                var velocity=side*(peelSide*(widePeel?11:4))-forward*Mathf.Clamp((8-range)*6,0,widePeel?9:14);
                fighter.BossFace(forward,420,dt);
                fighter.BossMove(velocity*pace,dt);
                fighter.BossMotion(pace);
                if(peelTime>0)return true;
                if(blocked || game.Player.Down || game.Player.Action==FighterAction.Stagger)return false;
                // Pick the return only after seeing whether the player chased the retreat.
                var reply=range<5.4f?(widePeel?ReverseTail:DelayedSlam):widePeel?RushTail:RiptideRush;
                if(!Legal(reply,range,false,false))reply=range<5.4f?BellySlam:TidalCharge;
                if(!Legal(reply,range,false,false))return false;
                comboDepth=0;lastOpener=reply;
                StartSkill(reply);
                return true;
            }
            if(fighter.PunishRetreat || baitTime<=0 || blocked || game.Player.Down || duel.LightPressure || duel.Charging || range<4 || range>10)
            {baitTime=0;return false;}
            baitTime-=dt;
            if(Vector3.Dot(game.Player.PlanarVelocity,forward)<-2)
            {
                if(range<6.5f){baitTime=0;return false;}
            }
            fighter.BossFace(offerBack?-forward:forward,460,dt);
            fighter.BossMove((offerBack?transform.right*orbitSide:-forward)*3.25f,dt);
            fighter.BossMotion(1);
            return true;
        }

        internal enum DuelResponse { Normal, Rush, Counter, Circle, Heal }

        internal TrialDuelRead SwordRead=>duel;

        internal DuelResponse ReadHumanDuel(float dt)
        {
            duel.Tick(game.CombatTarget,dt,transform);
            if(duel.Healing)return DuelResponse.Heal;
            if(duel.Charging || duel.Kiting)return DuelResponse.Rush;
            if(duel.LightPressure)return DuelResponse.Counter;
            if(duel.Circling)return DuelResponse.Circle;
            return DuelResponse.Normal;
        }

        Vector3 QuayTarget()=>ClampArena(game.CombatTarget.transform.position);

        bool Legal(DeepFishSkill move,float range,bool blocked,bool rear)
        {
            if(move==None || move==previousChoice || Cost(move)>Slots)return false;
            if(move==Breach && blocked && Skill==None)return true;
            if((move==TailSweep || Cost(move)==2) && (recentMoves[0]==TailSweep || Cost(recentMoves[0])==2))return false;
            if(DiveMove(move))
            {
                if(diveRest>0 || DiveMove(previousChoice))return false;
            }
            else foreach(var recent in recentMoves)
                if(move==recent)return false;
            if(move==TailSpin && Time.time<spinReady)return false;
            if(move==Capsize)return Rage && Time.time>=ultimateReady;
            if(move==FlipTide)return !usedFlip;
            if(move==Breach)return true;
            if(blocked)return false;
            return move switch
            {
                Backwash=>rear,
                Undertow=>range<=27 && undertowRest<=0,
                RushTail=>range<=14,
                TidalCharge=>range<=10,
                WakeChase or RiptideRush=>range<=13,
                BellySlam=>range<=9,
                DelayedSlam=>range<=6.5f,
                DrunkenTide=>LateFish && range<=7.5f*Growth,
                TailSweep or TailSpin or ReverseTail or ReturningTide=>range<=7.5f*Growth,
                _=>false
            };
        }

        DeepFishSkill fishOpening;
        bool pathBlocked,nearTail,offerDive;

        DeepFishSkill QuayOpening(float range,bool blocked)
        {
            var player=game.CombatTarget;
            if(player.Down || player.Action==FighterAction.Stagger || Slots<=0)return None;
            pathBlocked=blocked;
            nearTail=game.CameraRig.WaterBoss.NearTail(player);
            offerDive=range>8 && WantsDive(range);
            fishOpening=None;
            if(!blocked && AttacksStarted>0 && range<5.6f && (duel.RepeatingHeavy || duel.RepeatingLight))
            {
                if(Legal(Breach,range,false,nearTail))return Breach;
                if(duel.RepeatingHeavy && Legal(DelayedSlam,range,false,nearTail))return DelayedSlam;
                if(Legal(ReverseTail,range,false,nearTail))return ReverseTail;
            }
            if(fighter.PunishRetreat && !blocked)
            {
                if(range<4)return previousChoice==TailSweep?BellySlam:TailSweep;
                if(range<=10)return previousChoice==TidalCharge?RiptideRush:TidalCharge;
                if(range<=13)return RiptideRush;
                if(Legal(Breach,range,false,false))return Breach;
            }
            fighter.Decide(QuayMoment.Opening,range);
            // The recent-move filter can reject every close attack. Never orbit indefinitely.
            if(fishOpening==None && !blocked && range<5.8f)
                return previousChoice==TailSweep?BellySlam:TailSweep;
            return fishOpening;
        }

        internal bool TryFishMove(QuayRead when,DeepFishSkill next)
        {
            float range=fighter.DecisionRange;
            if(pathBlocked && when!=QuayRead.Blocked)return false;
            if(AttacksStarted==0 && !pathBlocked && when!=QuayRead.First && when!=QuayRead.Heal)return false;
            if(!Legal(next,range,pathBlocked,nearTail))return false;
            if(!LateFish && (next==FlipTide || next==TailSpin && !duel.Circling ||
                next is (Undertow or RushTail or RiptideRush) && !duel.Kiting && range<9))return false;
            if(next==Undertow && range<7 || next==FlipTide && Random.value>=.35f)return false;
            bool allowed=when switch
            {
                QuayRead.First=>AttacksStarted==0 && (range>6)==(next==TidalCharge),
                QuayRead.Blocked=>pathBlocked && pursuitTime>.65f,
                QuayRead.Rear=>nearTail,
                QuayRead.Dive=>offerDive,
                QuayRead.Escape=>escapeQueued,
                QuayRead.Guard=>duel.HoldingGuard && range<6 &&
                    (fighter.Decision!=QuayMoment.Follow || (Skill==TailSweep)==(next==DelayedSlam)),
                QuayRead.Retreat=>duel.Kiting && range>5,
                QuayRead.Any when next==ReturningTide=>!LateFish,
                _=>fighter.Matches(when)
            };
            if(!allowed)return false;
            fishOpening=next;
            return true;
        }

        bool TryQuayLink(float dt)
        {
            if(scripted || fighter.SingleMove || duelDeflected || Slots<=0 || linkChecked ||
                !Recovering || Skill is not (TidalCharge or TailSweep or Backwash))return false;
            recoveryAge+=dt;
            if(recoveryAge<.32f)return false;
            linkChecked=true;
            var player=game.CombatTarget;
            if(!player.Alive || player.Down || player.Action==FighterAction.Stagger)return false;
            var point=player.transform.position;
            float range=Vector3.ProjectOnPlane(point-transform.position,Vector3.up).magnitude;
            pathBlocked=Blocked(transform.position,point);
            nearTail=game.CameraRig.WaterBoss.NearTail(player);
            fishOpening=None;
            if(escapeQueued || range<6 && contacted.Contains(player) && player.Guarding && duel.HoldingGuard)
                fighter.Decide(QuayMoment.Follow,range);
            else if(nearTail && Legal(Backwash,range,pathBlocked,true))
                fishOpening=Backwash;
            else if(range>5 && (duel.Healing || duel.Kiting || fighter.PunishRetreat) && !pathBlocked)
            {
                if(Legal(TidalCharge,range,false,false))fishOpening=TidalCharge;
                else if(Legal(Breach,range,false,false))fishOpening=Breach;
            }
            if(fishOpening==None)return false;
            StartSkill(fishOpening);
            return true;
        }
    }
}
