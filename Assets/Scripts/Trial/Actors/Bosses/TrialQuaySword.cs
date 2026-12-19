using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialEnemy
    {
        [System.Flags] enum Habit { None=0, Roll=1, Chase=2, Light=4, Guard=8 }
        Habit observedHabits,previousHabits,olderHabits,frequent;
        int nextFeint;
        int swordLimit;
        float commitAt,crossedAt;
        Vector3 crossing,attackLine,swordStep;
        bool committed,blockedCut,split,boundReturn,landingReply;
        const float Takeoff=.39f,LandAt=1.09f;
        int openings;
        float splitReady;
        DuelMove lastOpening,priorOpening,olderOpening,lastFinisher;
        static readonly DuelMove[] closeCuts={DuelMove.Sweep,DuelMove.Rise,DuelMove.Riposte,DuelMove.Drive,
            DuelMove.BackCut,DuelMove.FlankRise,DuelMove.Wheel,DuelMove.Cross,DuelMove.Hook,DuelMove.Kick,DuelMove.Heel};
        float disengageReady,turnReady;
        bool lastStepBack;
        // Lead the return half of the sidestep before the relative bearing reverses.
        internal float LockStepSide=>QuayPhase==3 && exchange==Exchange.Sidestep?
            flank*Mathf.Cos(Mathf.PI*.86f*Mathf.Clamp01(elapsed/interval+.22f)):0;
        bool ChasingLanding=>landingReply && move==DuelMove.Drive;
        float ReleaseTime=>divingThrust?.36f:ChasingLanding?.39f:.30f;
        bool LowSword=>Health<=1500;
        bool SwordInterruptible=>QuayPhase==3 && exchange==Exchange.Strike &&
            ((boundReturn || landingReply) && !committed ||
             move==DuelMove.Drop && elapsed>=.32f && !committed ||
             move==DuelMove.Wheel && swing is >=.20f and <.45f);
        bool PlayerAtEdge=>Mathf.Abs(game.CombatTarget.transform.position.x)>20 ||
            Mathf.Abs(game.CombatTarget.transform.position.z+159)>10;

        void ResetSwordDuel()
        {
            openings=0;splitReady=disengageReady=0;lastOpening=priorOpening=olderOpening=lastFinisher=DuelMove.Low;
            frequent=observedHabits=previousHabits=olderHabits=Habit.None;
            lastStepBack=false;
            nextFeint=3;
            SwordStance();
        }

        void SwordStance()
        {
            // Two of the last three exchanges, regardless of their order.
            frequent=(observedHabits & (previousHabits|olderHabits)) | (previousHabits & olderHabits);
            olderHabits=previousHabits;previousHabits=observedHabits;observedHabits=Habit.None;
            beat=0;flank=-flank;
            contact=deflected=missed=blockedCut=false;
            // A full recovery already gave the player a turn. Carry that step into the next approach.
            bool recovered=exchange==Exchange.Open && interval>=.72f && elapsed>=interval;
            EnterExchange(Exchange.Approach,recovered?Random.Range(.16f,.36f):.78f);
        }

        void OpenSword(float seconds)
        {
            split=false;
            if(!deflected)duelVelocity*=.35f;
            EnterExchange(Exchange.Open,seconds);
        }

        bool TrySwordStep(float distance)
        {
            var player=game.CombatTarget;
            if(Time.time<disengageReady || player.Down || Cornered || PlayerAtEdge || distance>3.25f ||
                Pursuing && !Boss.SwordRead.Charging)return false;
            closeTime=0;
            beat=0;
            disengageReady=Time.time+Random.Range(4.8f,6.8f);
            SwordStep(distance,Decide(QuayMoment.Evade,distance)==DuelMove.StepBack);
            return true;
        }

        void SwordStep(float distance,bool back)
        {
            crossing=game.CombatTarget.transform.position;
            attackLine=Vector3.ProjectOnPlane(crossing-transform.position,Vector3.up).normalized;
            lastStepBack=back;
            if(lastStepBack)
            {
                crossedAt=-1;
                EnterExchange(Exchange.Withdraw,.49f);
                Begin(FighterAction.Dodge,interval);
            }
            else
            {
                // Commit to the original line. A late change of direction can catch the step.
                swordStep=attackLine*Mathf.Max(0,distance-1.45f);
                EnterExchange(Exchange.Sidestep,.54f);
                Begin(FighterAction.Dodge,interval);
            }
            game.Effects.SurfaceSplash(transform.position,attackLine,.48f,9);
        }

        bool RecentOpening(DuelMove cut)=>cut==lastOpening || cut==priorOpening || cut==olderOpening;

        DuelMove ChangeCloseCut(float distance,bool opening)
        {
            int start=Random.Range(0,closeCuts.Length);
            for(int i=0;i<closeCuts.Length;i++)
            {
                var cut=closeCuts[(start+i)%closeCuts.Length];
                if(opening?RecentOpening(cut):cut==move || cut==lastFinisher || cut==lastOpening)continue;
                if(cut is DuelMove.BackCut or DuelMove.FlankRise or DuelMove.Wheel or DuelMove.Cross)
                {
                    if(Cornered || PlayerAtEdge || !opening && cut==DuelMove.Cross)continue;
                }
                if(BodyStrike(cut) && (!opening || !CanUseBody(distance) || cut==lastBody))continue;
                return cut;
            }
            return DuelMove.Sweep;
        }

        void SwordCut(DuelMove next,int limit=0,bool practice=false)
        {
            divingThrust=exchange==Exchange.Throw && next==DuelMove.Drive;
            landingReply=beat>0 && move==DuelMove.Leap && exchange is Exchange.Strike or Exchange.Bind;
            boundReturn=exchange==Exchange.Bind;
            counter=exchange is Exchange.Guard or Exchange.Parry or Exchange.Sidestep or Exchange.Withdraw;
            swing=0;
            // Guard counters, evasions and feints all start here. Follow-ups never evict a real opener.
            if(beat==0)
            {
                float distance=Vector3.Distance(transform.position,game.CombatTarget.transform.position);
                if(!practice && !PunishRetreat && distance<=3.7f && RecentOpening(next))next=ChangeCloseCut(distance,true);
                olderOpening=priorOpening;priorOpening=lastOpening;lastOpening=next;
            }
            split=next==DuelMove.Drop && LowSword && Time.time>=splitReady;
            if(split)splitReady=Time.time+12;
            // A change of line still spends a beat from the original chain.
            swordLimit=PlayerAtEdge || next==DuelMove.Drop?beat+1:limit>0?limit:
                next is DuelMove.Cross or DuelMove.Leap?2:counter?Random.Range(2,4):
                openings==1?3:Random.Range(3,6);
            if(LastBeat)lastFinisher=next;
            move=next;
            committed=contact=missed=deflected=blockedCut=false;
            if(BodyStrike(next)){StartBodyStrike();return;}
            if(next==DuelMove.Cross)
            {
                EnterExchange(Exchange.Strike,1.25f);
                return;
            }
            if(next==DuelMove.Leap)
            {
                EnterExchange(Exchange.Strike,LandAt+.23f);
                return;
            }
            float hitAt=next switch
            {
                DuelMove.Drop=>split?1.26f:.88f,
                DuelMove.Slide=>.74f,
                DuelMove.Riposte=>beat>0?.79f:.68f,
                DuelMove.Drive=>divingThrust?.56f:landingReply?1.02f:.71f,
                DuelMove.Rise=>beat>0?.73f:.65f,
                DuelMove.BackCut=>beat==0?.68f:.74f,
                DuelMove.FlankRise=>.71f,
                DuelMove.Wheel=>.92f,
                DuelMove.ReturnThrust=>.99f,
                _=>.67f
            };
            if(beat==0 && !split)hitAt+=.18f;
            if(beat>0 && next is (DuelMove.Riposte or DuelMove.Rise or DuelMove.Sweep))
                hitAt=beat==1?.54f:.59f;
            commitAt=hitAt-ReleaseTime;
            EnterExchange(Exchange.Strike,hitAt+(LastBeat?.19f:.095f));
        }

        void SwordOpening(float distance)
        {
            openings++;
            var next=Decide(QuayMoment.Opening,distance);
            if(next==DuelMove.Knife){StartThrow();return;}
            if(next==DuelMove.Fake)
            {
                nextFeint=openings+3;
                EnterExchange(Exchange.Feint,.54f);
                return;
            }
            SwordCut(next);
        }

        void EndSwordCut(float distance,float facing)
        {
            var player=game.CombatTarget;
            if(divingThrust)
            {
                if(missed && !deflected && distance<3.45f && CanContinue(player) && !PlayerAtEdge &&
                    !Cornered && Random.value<.72f)
                {
                    beat++;
                    SwordCut(DuelMove.Wheel,beat+1);
                }
                else OpenSword(.92f);
                return;
            }
            if(move==DuelMove.Leap)
            {
                // The landing gets one reply at most. A clean read wins the player's turn.
                var reply=Decide(QuayMoment.Landing,distance);
                if(deflected || LastBeat || reply==DuelMove.Recover || facing<.6f ||
                    (reply!=DuelMove.Drive && (missed || distance>4.45f)) ||
                    Cornered || PlayerAtEdge || !CanContinue(player))
                {
                    OpenSword(1.24f);
                    return;
                }
                beat++;
                SwordCut(reply,beat+1);
                return;
            }
            // Only a close pass behind the first cut invites a turn. It can be interrupted.
            if(missed && !deflected && beat==0 && !LastBeat && facing<-.15f && distance<3.2f &&
                move is (DuelMove.Drive or DuelMove.Sweep or DuelMove.Slide) &&
                Time.time>=turnReady && !PlayerAtEdge && !Cornered && CanContinue(player))
            {
                turnReady=Time.time+6;
                attackLine=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up).normalized;
                EnterExchange(Exchange.TurnBack,.45f);
                game.Effects.SurfaceSplash(transform.position,attackLine,.56f,10);
                return;
            }
            if(deflected || missed || LastBeat || !blockedCut && beat>=2 || PlayerAtEdge || distance>5.2f || facing<.55f || !CanContinue(player))
            {
                bool heavy=move is DuelMove.Leap or DuelMove.Drop or DuelMove.Cross or DuelMove.Wheel;
                OpenSword(landingReply?1.16f:heavy?1.21f:deflected?.86f:missed?1.02f:.72f);
                return;
            }
            beat++;
            // Shorten the pressure after a hit. A block or deflection keeps the original budget.
            if(!blockedCut)swordLimit=Mathf.Min(swordLimit,3);
            DuelMove next;
            if(BodyStrike(move))
            {
                // Recover into a blade line without gaining extra beats or chasing a retreat.
                if(distance>3.5f){OpenSword(.82f);return;}
                next=distance>2.6f?DuelMove.Drive:Random.value<.5f?DuelMove.Rise:DuelMove.Sweep;
            }
            else
            {
                next=Decide(QuayMoment.Follow,distance);
                if(next!=DuelMove.Fake && CanUseBody(distance) && !Cornered)
                {
                    // One roll for the change of style, including when the tree already chose a kick.
                    bool mix=Random.value<.42f;
                    if(!mix && BodyStrike(next))next=move==DuelMove.Rise?DuelMove.Sweep:DuelMove.Rise;
                    else if(mix && !BodyStrike(next))
                    {
                        var close=distance<1.8f;
                        var first=close?DuelMove.Hook:DuelMove.Roundhouse;
                        var second=close?DuelMove.Knee:DuelMove.Kick;
                        next=lastBody==first?second:lastBody==second || Random.value<.5f?first:second;
                    }
                }
            }
            if(next==DuelMove.Fake){EnterExchange(Exchange.Feint,.44f);return;}
            if(LastBeat && next==lastFinisher && distance<=2.85f && !BodyStrike(next) && !BodyStrike(move) &&
                !(next==DuelMove.Drop && LowSword && Time.time>=splitReady))
                next=ChangeCloseCut(distance,false);
            SwordCut(next,swordLimit);
        }

        DuelMove SwordReturn(float distance)
        {
            if(distance>2.55f || move==DuelMove.BackCut)return DuelMove.Drive;
            if(move==DuelMove.Leap)return DuelMove.ReturnThrust;
            if(move==DuelMove.Cross)return DuelMove.Wheel;
            if(LastBeat)
            {
                // Telegraph the last beat with a high guard, a drawn point or a full turn.
                if(Boss.SwordRead.Circling && move!=DuelMove.Wheel)return DuelMove.Wheel;
                if(lastFinisher==DuelMove.Drop)return DuelMove.ReturnThrust;
                if(lastFinisher==DuelMove.ReturnThrust)return DuelMove.Drop;
                return Random.value<.5f?DuelMove.ReturnThrust:DuelMove.Drop;
            }
            if(move==DuelMove.FlankRise)return DuelMove.Riposte;
            if(beat==1)return Decide(QuayMoment.Bind,distance);
            if(Boss.SwordRead.Circling)return DuelMove.FlankRise;
            if(move==DuelMove.Rise)return Random.value<.5f?DuelMove.Riposte:DuelMove.Drive;
            if(move==DuelMove.Drive)return DuelMove.Sweep;
            if(move==DuelMove.Sweep)return DuelMove.Rise;
            return Random.value<.5f?DuelMove.Rise:DuelMove.Sweep;
        }

        void TickSwordDuel(TrialPlayer player,Vector3 dir,float distance,float dt)
        {
            var read=Boss.SwordRead;
            if(read.LightPressure && read.RepeatingLight)observedHabits|=Habit.Light;
            if(read.HoldingGuard)observedHabits|=Habit.Guard;
            bool rolling=read.Ready && read.Action==FighterAction.Dodge;
            if(rolling && (exchange==Exchange.Feint || exchange==Exchange.Strike && elapsed-read.ActionAge<=.23f))
                observedHabits|=Habit.Roll;
            float facing=Vector3.Dot(transform.forward,dir);
            if(exchange is Exchange.TurnBack or Exchange.Bind)
            {
                bool pivot=exchange==Exchange.TurnBack;
                BossFace(pivot?attackLine:dir,pivot?460:225,dt);
                duelVelocity=Vector3.MoveTowards(duelVelocity,Vector3.zero,dt*11);
                MoveFootwork(duelVelocity*dt,dt);
                DuelPose.Pose(MoveBlend,beat,0,false,false,dt,move,recover:true);
                if(elapsed<interval)return;
                if(!CanContinue(player) || PlayerAtEdge || distance>3.4f ||
                    Vector3.Dot(transform.forward,dir)<.72f){OpenSword(.68f);return;}
                beat++;
                var reply=pivot?Decide(QuayMoment.Turn,distance):SwordReturn(distance);
                SwordCut(reply,pivot?3:swordLimit);
                return;
            }
            if(exchange==Exchange.Approach && read.Charging && facing>.65f)TrySwordStep(distance);
            if(exchange==Exchange.Sidestep)
            {
                float t=Mathf.Clamp01(elapsed/interval),prev=Mathf.Clamp01((elapsed-dt)/interval);
                var lateral=Vector3.Cross(Vector3.up,attackLine)*flank;
                MoveDuel(swordStep*(Mathf.SmoothStep(0,1,t)-Mathf.SmoothStep(0,1,prev))+
                    lateral*1.72f*(Mathf.Sin(Mathf.PI*.86f*t)-Mathf.Sin(Mathf.PI*.86f*prev)));
                BossFace(dir,390,dt);
                DuelPose.Sidestep(t,dt);
                if(t>=1)
                {
                    if(player.Down || facing<.68f || distance>3.25f || PlayerAtEdge)OpenSword(.75f);
                    else SwordCut(Decide(QuayMoment.Reply,distance));
                }
                return;
            }
            if(exchange==Exchange.Strike)
            {
                if(!deflected){TickSwordCut(player,dir,distance,dt);return;}
                EndSwordCut(distance,facing);
            }

            float speed=0,side=0,pose=0;
            var stance=exchange==Exchange.Open?move:DuelMove.Sweep;
            if(exchange!=Exchange.Open || elapsed>.16f)BossFace(dir,exchange==Exchange.Open?285:360,dt);
            switch(exchange)
            {
                case Exchange.Approach:
                    bool ready=(elapsed>=interval || Pursuing) && (!showingGuard || PunishRetreat || read.Charging);
                    speed=Mathf.Clamp((distance-(ready?2.38f:2.74f))*1.8f,-1.2f,Pursuing?8:ready?5.6f:2.25f);
                    if(PlayerAtEdge && distance<3.25f && !ready)speed=-1.25f;
                    side=flank*Mathf.SmoothStep(1.55f,.94f,elapsed/interval);
                    if(ready && facing>.86f && distance<=(Pursuing?6.6f:4.85f))
                        SwordOpening(distance);
                    break;
                case Exchange.Guard:
                case Exchange.Parry:
                    if(exchange==Exchange.Guard && !Cornered)
                    {
                        speed=Mathf.Clamp((distance-1.62f)*4,-1,2.2f);
                        side=flank*1.45f;
                    }
                    if(elapsed>=interval)
                    {
                        beat=0;
                        if(player.Down || distance>3.7f || facing<.65f)OpenSword(.5f);
                        else SwordCut(Decide(QuayMoment.Reply,distance));
                    }
                    break;
                case Exchange.Withdraw:
                    stance=DuelMove.Drive;
                    speed=-15*Mathf.Sin(Mathf.PI*Mathf.Clamp01(elapsed/.42f));
                    side=-speed*flank*.4f;
                    if(crossedAt<0 && Vector3.Dot(crossing-player.transform.position,attackLine)>.35f)
                    {crossedAt=elapsed;observedHabits|=Habit.Chase;}
                    if(move==DuelMove.Knife)
                    {
                        if(elapsed<interval)break;
                        if(distance>=KnifeRange && distance<20 && facing>.75f && CanContinue(player))StartThrow(volley+1);
                        else OpenSword(.5f);
                    }
                    else if(crossedAt>=0 && elapsed>=.34f && elapsed-crossedAt>=.18f && distance<4 && facing>.75f && !player.Down)
                        SwordCut(Decide(QuayMoment.Withdraw,distance));
                    else if(elapsed>=interval)
                    {
                        if(!player.Down && !PlayerAtEdge && facing>.8f && distance>2.8f && distance<4.85f)
                            SwordOpening(distance);
                        else EnterExchange(Exchange.Approach,.82f);
                    }
                    break;
                case Exchange.Feint:
                    // Show the horizontal line, then pull the hilt back before changing level.
                    pose=.43f*Mathf.SmoothStep(0,1,elapsed/.25f)-.14f*Mathf.SmoothStep(0,1,(elapsed-.28f)/.2f);
                    speed=1.18f*Mathf.Sin(elapsed/interval*Mathf.PI*2);
                    if(beat>0)
                    {
                        stance=DuelMove.Drop;
                        side=flank*3.6f*Mathf.Sin(elapsed/interval*Mathf.PI);
                    }
                    if(elapsed>=interval)
                    {
                        if(CanContinue(player) && facing>.7f && distance<4.35f)
                        {
                            SwordCut(Decide(QuayMoment.Feint,distance),beat>0?swordLimit:0);
                            return;
                        }
                        else OpenSword(.6f);
                    }
                    break;
                case Exchange.Open:
                    if(PlayerAtEdge && elapsed>.46f && !Cornered)speed=-1.32f;
                    else if(deflected || elapsed>.18f)
                    {
                        // Recover on a shallow arc. Leave the first counter in reach.
                        float recover=deflected?1:Mathf.SmoothStep(0,1,(elapsed-.18f)/.22f);
                        side=flank*(deflected?1.12f:1.18f)*recover;
                        if(deflected && elapsed<.22f && distance<1.75f)speed=-.65f;
                        if(!Cornered && distance<1.92f && elapsed>.48f)
                            speed=-Mathf.Min(1.25f,(1.92f-distance)*3);
                        if(distance>2.35f)speed=Mathf.Min(1.3f,(distance-2.35f)*1.5f)*recover;
                    }
                    break;
            }
            var right=Vector3.Cross(Vector3.up,dir);
            var pos=transform.position;
            var inward=new Vector3(-pos.x,0,-159-pos.z);
            if(side!=0 && (Mathf.Abs(pos.x)>21 || Mathf.Abs(inward.z)>11))
            {
                flank=Vector3.Dot(right,inward)>0?1:-1;
                side=flank*Mathf.Abs(side);
                if(speed<0 && Vector3.Dot(dir,inward)>0)speed=0;
            }
            duelVelocity=Vector3.Lerp(duelVelocity,dir*speed+right*side,1-Mathf.Exp(-16*dt));
            MoveFootwork(duelVelocity*dt,dt);
            DuelPose.Pose(speed<-Mathf.Abs(side)?-MoveBlend:MoveBlend,beat,pose,Guarding || showingGuard,false,dt,stance,
                recover:exchange==Exchange.Open,parry:exchange==Exchange.Parry);
        }

        void CrossingCut(TrialPlayer player,Vector3 dir,float distance,float dt)
        {
            // Telegraph from the flank. Once the feet push off the cut cannot home.
            if(!committed)
            {
                if(player.Down){OpenSword(.6f);return;}
                if(elapsed<.42f)MoveDuel((transform.right*flank-dir*.5f)*(3*dt));
                BossFace(dir,390,dt);
                if(elapsed>=.56f)
                {
                    committed=true;
                    duelVelocity=Vector3.zero;
                    attackLine=transform.forward;
                    swordStep=attackLine*(Mathf.Min(distance,8)+1.65f)+transform.right*1.23f;
                    game.Effects.Sound("bossDash",transform.position,1);
                    game.Effects.SurfaceSplash(transform.position,-attackLine,.88f,19);
                }
            }
            var hand=DuelPose.Handle;var tip=DuelPose.Tip;
            float t=elapsed-.56f;
            if(committed && t<.48f+dt)
            {
                float stride=Mathf.SmoothStep(0,1,t/.48f)-Mathf.SmoothStep(0,1,(t-dt)/.48f);
                var from=transform.position;
                MoveDuel(swordStep*stride);
                game.Effects.SwordWake(from,transform.position,dt,true);
            }
            swing=t<0?.48f*elapsed/.56f:.48f+.52f*Mathf.Clamp01(t/.39f);
            DuelPose.Pose(0,beat,t>.39f?0:swing,false,false,dt,move,recover:t>.39f);
            if(!contact && t>=.13f && t<=.39f && SweptHit(player,hand,tip))
            {
                contact=true;
                missed=player.Invulnerable;
                blockedCut=player.Guarding;
                player.ReceiveHit(this,26,32);
            }
            if(deflected)return;
            // Turn during the braking step, never rotate an active edge into a late dodge.
            if(t<.39f && (!contact || t<.28f))return;
            var offset=player.transform.position-transform.position;
            offset.y=0;
            dir=offset.normalized;
            BossFace(dir,420,dt);
            if(elapsed<interval)return;
            missed|=!contact;
            EndSwordCut(offset.magnitude,Vector3.Dot(transform.forward,dir));
        }

        void AirChase(TrialPlayer player,Vector3 dir,float distance,float dt)
        {
            if(!committed)
            {
                if(player.Down){OpenSword(.74f);return;}
                BossFace(dir,300,dt);
                if(elapsed>=Takeoff)
                {
                    committed=true;attackLine=transform.forward;
                    airTime=0;flight=LandAt-Takeoff;verticalSpeed=12*flight;
                    duelVelocity=Vector3.zero;
                    swordStep=attackLine*Mathf.Clamp(distance-1.32f,0,4);
                    game.Effects.SurfaceSplash(transform.position,-attackLine,.65f,12);
                }
            }
            const float travel=LandAt-Takeoff-.06f;
            if(committed)
                MoveDuel(swordStep*(Mathf.SmoothStep(0,1,(elapsed-Takeoff)/travel)-Mathf.SmoothStep(0,1,(elapsed-dt-Takeoff)/travel)));
            if(elapsed>=LandAt-.18f && elapsed-dt<LandAt-.18f)
                game.Effects.Sound("bossBlade",transform.position,.86f);
            swing=elapsed<LandAt?.76f*elapsed/LandAt:Mathf.Lerp(.76f,.84f,(elapsed-LandAt)/.23f);
            var hand=DuelPose.Handle;var tip=DuelPose.Tip;
            DuelPose.Pose(0,beat,swing,false,false,dt,DuelMove.Leap);
            if(!contact && swing>=.68f && elapsed-dt<LandAt+.1f && SweptHit(player,hand,tip))
            {
                contact=true;
                missed=player.Invulnerable;
                blockedCut=player.Guarding;
                player.ReceiveHit(this,32,38);
            }
            if(elapsed>=LandAt && elapsed-dt<LandAt)
                game.Effects.SurfaceSplash(transform.position,attackLine*3,1.2f,26);
            if(elapsed>=interval && !deflected)
            {
                missed|=!contact;
                EndSwordCut(distance,Vector3.Dot(transform.forward,dir));
            }
        }

        void TickSwordCut(TrialPlayer player,Vector3 dir,float distance,float dt)
        {
            bool chase=ChasingLanding;
            bool returnThrust=move==DuelMove.ReturnThrust;
            bool thrust=returnThrust || move is DuelMove.Drive or DuelMove.Slide,slow=move==DuelMove.Drop;
            if(move==DuelMove.Cross){CrossingCut(player,dir,distance,dt);return;}
            if(move==DuelMove.Leap){AirChase(player,dir,distance,dt);return;}
            if(split && !committed)
            {
                if(elapsed<.21f)MoveDuel(-transform.forward*(3*dt));
                if((int)(elapsed*9)!=(int)((elapsed-dt)*9))
                    game.Effects.SurfaceSplash(DuelPose.Tip,-transform.forward,.23f,4);
            }
            if(!committed)
            {
                if(player.Down){OpenSword(.6f);return;}
                if(move==DuelMove.FlankRise)
                {
                    // Slip across the incoming line before locking the rising cut.
                    float slip=Mathf.SmoothStep(0,1,elapsed/.24f)-Mathf.SmoothStep(0,1,(elapsed-dt)/.24f);
                    MoveDuel(Vector3.Cross(Vector3.up,dir)*(flank*1.55f*slip));
                    dir=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up).normalized;
                }
                if(returnThrust || chase)
                {
                    // Recover the lead foot and show the point before committing to a straight line.
                    float yieldStep=Mathf.SmoothStep(0,1,elapsed/.4f)-Mathf.SmoothStep(0,1,(elapsed-dt)/.4f);
                    MoveDuel(-transform.forward*((chase?.25f:1.32f)*yieldStep));
                }
                // Settle the preceding step into the windup, without tracking a late dodge.
                else if(!split && move!=DuelMove.FlankRise)
                {
                    float pace=Mathf.Clamp((distance-1.78f)*1.55f,-.72f,1.32f);
                    duelVelocity=Vector3.Lerp(duelVelocity,dir*pace,1-Mathf.Exp(-13*dt));
                    MoveDuel(duelVelocity*(dt*(1-Mathf.SmoothStep(0,1,elapsed/commitAt))));
                }
                BossFace(dir,240,dt);
                if(elapsed>=commitAt)
                {
                    committed=true;
                    duelVelocity=Vector3.zero;
                    attackLine=transform.forward;
                    float reach=returnThrust?1.72f:move==DuelMove.Slide?1.32f:1.54f;
                    float lead=PunishRetreat && thrust?Mathf.Clamp(Vector3.Dot(player.PlanarVelocity,attackLine)*.2f,0,1.2f):0;
                    swordStep=split?Vector3.zero:attackLine*Mathf.Clamp(distance+lead-reach,0,divingThrust?8.5f:returnThrust?2.65f:thrust?5.7f:beat==0?3.2f:1.3f);
                    if(divingThrust)swordStep+=transform.right*(flank*.48f);
                    if(move==DuelMove.Slide && !Cornered)swordStep+=transform.right*(flank*.48f);
                    if(move==DuelMove.Rise)swordStep+=transform.right*(flank*.95f);
                    // JianTurn cuts across the left side. Step right to bring the edge through the target.
                    if(move==DuelMove.Wheel && !Cornered)swordStep+=transform.right*.38f;
                    game.Effects.Sound(thrust?"bossDash":"bossBlade",transform.position,slow?.8f:1.08f);
                    if(slow || thrust)game.Effects.SurfaceSplash(transform.position,attackLine,.45f,9);
                }
            }
            // Freeze the step and blade direction together. Late movement can beat either cut.
            float t=elapsed-commitAt;
            float travel=ReleaseTime-.04f;
            float step=Mathf.SmoothStep(0,1,t/travel)-Mathf.SmoothStep(0,1,(t-dt)/travel);
            if(step>0)MoveDuel(swordStep*step);
            if(move==DuelMove.BackCut && t>.34f)
            {
                // Cut at close range, then carry the recovery into a retreat.
                float back=Mathf.SmoothStep(0,1,(t-.34f)/.18f)-Mathf.SmoothStep(0,1,(t-dt-.34f)/.18f);
                MoveDuel(-attackLine*(.93f*back));
            }
            // Keep the windup moving through the plant. Only the charged split delays its release.
            float gather=Mathf.Clamp01(elapsed/commitAt);
            if(split)gather=Mathf.Lerp(0,.82f,gather/.58f)+.18f*Mathf.SmoothStep(0,1,(gather-.58f)/.42f);
            float p=t<0?.44f*gather:
                t<ReleaseTime?Mathf.Lerp(.44f,.76f,t/ReleaseTime):Mathf.Lerp(.76f,1,(t-ReleaseTime)/.19f);
            swing=p;
            Vector3 hand=DuelPose.Handle,tip=DuelPose.Tip;
            // A long landing reply shares the visible low point of the short thrust.
            DuelPose.Pose(0,beat,p,false,false,dt,chase?DuelMove.ReturnThrust:move);
            if(thrust && step>0 && swordStep.sqrMagnitude>2)
                game.Effects.SurfaceSplash(transform.position,-attackLine*2,.23f,3);
            if(!contact && (split?t>=.30f:p>=.68f && t-dt<ReleaseTime+(returnThrust?.04f:.09f)))
            {
                var from=transform.position+Vector3.up;
                bool hit=split?game.Strike(this).Segment(from,from+attackLine*8,.39f).Hits(player) && !player.Down:
                    SweptHit(player,hand,tip);
                if(hit || split)
                {
                    contact=true;
                    missed=!hit || player.Invulnerable;
                    blockedCut=hit && player.Guarding;
                    if(hit)
                    {
                        player.ReceiveHit(this,split?46:LastBeat && !landingReply?31:19,slow?44:20);
                    }
                    if(split)
                    {
                        game.Effects.SplitTide(deflected?BladeContact(player):transform.position,attackLine,deflected?4:8);
                        if(blockedCut && !deflected)player.ApplyCombatImpulse(attackLine*9);
                    }
                    else if(slow && !deflected)game.Effects.SurfaceSplash(DuelPose.Edge,attackLine*2,.62f,14);
                }
            }
            if(elapsed>=interval && !contact)missed=true;
            if(elapsed>=interval && !deflected)EndSwordCut(Vector3.Distance(transform.position,player.transform.position),
                Vector3.Dot(attackLine,dir));
        }
    }
}
