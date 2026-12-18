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
        float recoveryAge,baitTime;
        bool offerBack;
        bool LateFish=>Enraged || game.QuayDuel && fighter.Health<=9100;
        bool Rage=>Enraged && Frenzied || game.QuayDuel && fighter.Health<=8550;
        float Rest=>Rage?.52f:LateFish?.65f:.82f;
        int Slots=>MaxQuayMoves-(Skill==None?0:comboDepth+1);
        static int Cost(DeepFishSkill move)=>move is RushTail or Undertow?2:1;

        void ResetTactics()
        {
            escapeQueued=false;
            baitTime=0;
        }

        bool BaitPlayer(Vector3 forward,float range,bool blocked,float dt)
        {
            if(baitTime<=0 || blocked || game.Player.Down || duel.LightPressure || duel.Charging || range<4 || range>10)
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
            fighter.Decide(QuayMoment.Opening,range);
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
            else if(range>5 && (duel.Healing || duel.Kiting) && !pathBlocked)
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
