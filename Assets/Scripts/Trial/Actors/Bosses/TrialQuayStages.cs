using UnityEngine;
using DuelResponse=TomorinTrial.TrialBoss.DuelResponse;

namespace TomorinTrial
{
    public sealed partial class TrialEnemy
    {
        internal int QuayPhase {get;private set;}=1;
        internal bool HumanPhase=>QuayPhase>1;
        TrialQuayPose axe,sword;
        TrialQuayPose DuelPose=>QuayPhase==2?axe:sword;
        enum Exchange { Approach, Guard, Parry, Feint, Strike, Open, Withdraw, Reposition, Sidestep, TurnBack, Bind, Throw }
        Exchange exchange;
        float elapsed,interval,delay,closeTime,exitRange;
        DuelResponse response;
        bool showingGuard;
        int flank;
        Vector3 duelVelocity;
        bool launched;
        float flight,airTime;
        float QuayPostureLimit=>QuayPhase==3?855:QuayPhase==2?720:QuayFishPosture;
        const float StageSwap=.68f,StageEnd=1.56f;
        float stageTime=-1;
        internal bool ChangingStage=>stageTime>=0;
        internal float FishSubmerge=>ChangingStage && !HumanPhase?-10*Mathf.SmoothStep(0,1,stageTime/StageSwap):0;

        void BeginStageChange()
        {
            Boss.CancelAttack();
            ClearCombatHold();
            Begin(FighterAction.Free,0);
            flight=verticalSpeed=FlinchRemaining=0;
            stageTime=0;
            game.Effects.Sound("tideCharge",transform.position,.7f);
            game.Effects.FishSplash(transform.position);
        }

        void TickStageChange(float dt)
        {
            if(HumanPhase)TickGravity(dt);
            float before=stageTime;
            stageTime+=dt;
            if(before<StageSwap && stageTime>=StageSwap)
            {
                SetStage(QuayPhase+1);
                game.Effects.FishSplash(transform.position);
            }
            if(HumanPhase)
            {
                bool rising=stageTime>=StageSwap;
                float t=rising?Mathf.InverseLerp(StageSwap,StageEnd,stageTime):stageTime/StageSwap;
                float depth=rising?1-Mathf.SmoothStep(0,1,t/.76f):Mathf.SmoothStep(0,1,t);
                DuelPose.Pose(0,0,0,false,!rising || t<.55f,dt);
                Visual.localPosition=Vector3.down*(3.6f*depth);
            }
            if(stageTime>=StageEnd)stageTime=-1;
        }

        void TickQuayDeath(float dt)
        {
            float before=Progress;
            ActionTime+=dt;
            float t=Progress;
            DuelPose.Pose(0,0,0,false,t>.21f,dt,hit:Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.32f)));
            float sink=Mathf.SmoothStep(0,1,(t-.32f)/.68f);
            float drop=Mathf.Max(0,transform.position.y-game.WaterY);
            Visual.localPosition=new Vector3(0,-.08f-Mathf.Min(drop,12*ActionTime*ActionTime)-3.6f*sink,-.45f*sink);
            Visual.localRotation=Quaternion.Euler(42*sink,0,-14*sink);
            if(before<.52f && t>=.52f)game.Effects.FishSplash(transform.position);
            if(t>=1)gameObject.SetActive(false);
        }

        public enum DuelMove { Sweep, Rise, Drive, Wheel, Drop, Leap, Kick, Low, Slide, Riposte, Cascade, Cross, BackCut, FlankRise, ReturnThrust,
            Elbow, Knee, Uppercut, Reap, Hook, Roundhouse, Heel, Fake, Knife, StepAside, StepBack, Recover }
        DuelMove move;
        int beat,round;
        bool counter,contact,deflected,missed;
        int axeLimit;
        int ChainLength=>QuayPhase==3?swordLimit:axeLimit;
        DuelMove lastAxe;
        internal static bool BodyStrike(DuelMove cut)=>cut is DuelMove.Kick or DuelMove.Knee or DuelMove.Elbow or
            DuelMove.Uppercut or DuelMove.Reap or DuelMove.Hook or DuelMove.Roundhouse or DuelMove.Heel;

        bool closeExchange;
        float respite,restReady;

        // Re-arm only by returning to melee. Running along the boundary cannot stall the fight.
        internal bool GiveSpace(float distance,float dt)
        {
            respite-=dt;
            float near=HumanPhase?3.6f:5.2f;
            if(distance<near)
            {
                closeExchange=true;
                respite=0;
            }
            if(closeExchange && distance>near+2.6f && Time.time>=restReady)
            {
                closeExchange=false;
                respite=QuayPhase==1?.48f:QuayPhase==2?.38f:1.35f;
                restReady=Time.time+6;
            }
            if(respite<=0)return false;
            Posture=Mathf.Max(0,Posture-PostureLimit*.052f*dt);
            return true;
        }

        float bodyReady;
        DuelMove lastBody;
        bool CanUseBody(float distance)=>!PlayerAtEdge && distance<=(QuayPhase==2?1.96f:2.38f) && Time.time>=bodyReady;

        void StartBodyStrike()
        {
            lastBody=move;
            bodyReady=Time.time+(QuayPhase==2?3.6f:3.15f);
            committed=blockedCut=false;
            float hitAt=move switch
            {
                DuelMove.Elbow or DuelMove.Hook=>.69f,
                DuelMove.Knee=>.74f,
                DuelMove.Uppercut=>.81f,
                DuelMove.Reap or DuelMove.Roundhouse=>.88f,
                DuelMove.Heel=>.96f,
                _=>.82f
            };
            // Show the chamber before releasing the limb. Keep the same contact frame.
            hitAt+=QuayPhase==2?.38f:.28f;
            if(beat==0)hitAt+=.06f;
            commitAt=hitAt-.32f;
            game.Effects.Sound("quayChamber",transform.position,move is DuelMove.Elbow or DuelMove.Hook or DuelMove.Uppercut?1.1f:.9f);
            EnterExchange(Exchange.Strike,hitAt+(move is DuelMove.Kick or DuelMove.Roundhouse or DuelMove.Heel?.42f:.32f));
        }

        void TickBodyStrike(TrialPlayer player,Vector3 dir,float distance,float dt)
        {
            bool sword=QuayPhase==3;
            bool shortReach=move is DuelMove.Elbow or DuelMove.Knee or DuelMove.Uppercut or DuelMove.Hook;
            float t=elapsed-commitAt;
            if(!committed)
            {
                if(player.Down){EnterExchange(Exchange.Open,.6f);return;}
                BossFace(dir,260,dt);
                // Transfer weight onto the supporting foot, then commit to one line.
                float load=Mathf.Clamp01(elapsed/commitAt);
                float side=Cornered?0:move is DuelMove.Elbow or DuelMove.Hook or DuelMove.Uppercut?-1.45f:flank*1.05f;
                var pace=dir*Mathf.Clamp((distance-1.4f)*1.8f,-.65f,1.45f)+transform.right*side;
                duelVelocity=Vector3.Lerp(duelVelocity,pace,1-Mathf.Exp(-14*dt));
                MoveDuel(duelVelocity*(dt*(1-load)));
                if(t>=0)
                {
                    committed=true;
                    duelVelocity=Vector3.zero;
                    attackLine=transform.forward;
                    float reach=shortReach?(sword?.92f:.68f):sword?1.25f:.93f;
                    float gap=Vector3.Dot(player.transform.position-transform.position,attackLine);
                    swordStep=attackLine*Mathf.Clamp(gap-reach,0,1.05f);
                    game.Effects.Sound("bossFist",transform.position,shortReach?1.14f:.88f);
                    game.Effects.SurfaceSplash(transform.position,-attackLine,.38f,7);
                }
            }
            float step=Mathf.SmoothStep(0,1,t/.29f)-Mathf.SmoothStep(0,1,(t-dt)/.29f);
            if(step>0)MoveDuel(swordStep*step);

            // Only the forward stroke can hit. Sample the peak even if a slow frame skips it.
            float prev=swing;
            float hitAt=commitAt+.32f;
            swing=t<0?.44f*elapsed/commitAt:t<.32f?.44f+t:Mathf.Lerp(.76f,1,(elapsed-hitAt)/(interval-hitAt));
            Vector3 from=DuelPose.Limb(move);
            bool crossed=prev<.76f && swing>.76f;
            float slice=crossed?dt*(.76f-prev)/(swing-prev):dt;
            DuelPose.Pose(0,beat,crossed?.76f:swing,false,false,slice,move);
            if(!contact && !player.Down && swing>=.70f && prev<.76f &&
                game.Strike(this).Segment(from,DuelPose.Limb(move),.23f).Hits(player))
            {
                contact=true;
                missed=player.Invulnerable;
                blockedCut=player.Guarding;
                bool landed=player.ReceiveHit(this,sword?12:13,sword?20:31);
                if(!deflected && !ReturningBlade && !missed && (blockedCut || landed))
                    player.ApplyCombatImpulse(attackLine*(shortReach?2.4f:sword?5:6));
            }
            if(crossed)DuelPose.Pose(0,beat,swing,false,false,dt-slice,move);
            if(elapsed<interval || deflected || exchange!=Exchange.Strike)return;
            missed|=!contact;
            var offset=player.transform.position-transform.position;
            if(sword)EndSwordCut(offset.magnitude,Vector3.Dot(attackLine,offset.normalized));
            else FinishBeat(offset.magnitude);
        }

        bool AxeOpening=>QuayPhase==2 && exchange==Exchange.Strike && !contact &&
            (move==DuelMove.Cascade && beat==2 || move==DuelMove.Drop && beat>0) && swing<.43f;
        bool LastBeat=>beat==ChainLength-1;
        // A normal hit leaves a short stagger. Allow the next windup only if the
        // player will have recovered well before even the fastest follow-up.
        bool CanContinue(TrialPlayer player)=>!player.Down && player.Alive &&
            (player.Action!=FighterAction.Stagger || player.ActionDuration-player.ActionTime<=.25f);
        bool Pursuing=>response is DuelResponse.Heal or DuelResponse.Rush;
        const float DriveRange=5.6f;

        internal void PrepareStages()
        {
            LoadPhaseTree();
            PrepareKnife();
            axe=new TrialQuayPose(transform,false,game.Effects);
            sword=new TrialQuayPose(transform,true,game.Effects);
        }

        void OnDestroy()
        {
            axe?.Dispose();
            sword?.Dispose();
        }

        internal void TestStage(int stage)
        {
            if(stage==QuayPhase)return;
            stageTime=-1;
            SingleMove=false;
            Health=stage==1?MaxHealth:stage==2?8000:5000;
            if(stage==1)Boss.ResetBoss();
            SetStage(stage);
        }

        void SetStage(int stage)
        {
            if(axe==null)return;
            if(stage==1)stageTime=-1;
            QuayPhase=stage;
            closeExchange=false;
            respite=restReady=0;
            LoadPhaseTree();
            PostureLimit=QuayPostureLimit;
            embedded=hook=split=finishedBreak=contact=deflected=Guarding=false;
            breakVelocity=Vector3.zero;
            swing=0;
            axe.Root.SetActive(stage==2);
            sword.Root.SetActive(stage==3);
            game.CameraRig.WaterBoss.ShowFish(stage==1);
            Visual=stage==1?Boss.Visual:DuelPose.Root.transform;
            renderers=Visual.GetComponentsInChildren<Renderer>(true);
            flank=1;move=DuelMove.Sweep;launched=boundReturn=false;duelVelocity=Vector3.zero;
            flight=airTime=flinchCooldown=turnReady=knifeReady=0;
            knives.Clear();
            round=beat=0;axeLimit=3;bodyReady=cascadeReady=0;lastBody=DuelMove.Sweep;lastAxe=DuelMove.Drop;
            elapsed=closeTime=disengageReady=0;
            exchange=Exchange.Approach;
            if(stage==1 && !Awakened)return;

            if(stage!=1){Boss.CancelAttack();Boss.SwordRead.Reset();}
            Awakened=true;
            game.Player.EndFishOverlap(motor);
            Posture=FlinchRemaining=resolveTime=0;
            resolvePending=false;
            ClearCombatHold();
            Begin(FighterAction.Free,0);
            if(stage==1)return;
            float scale=stage==2?TrialQuayPose.AxeScale:TrialQuayPose.SwordScale;
            motor.radius=(stage==2?.33f:.42f)*scale;
            motor.height=(stage==2?1.28f:1.82f)*scale;
            motor.center=Vector3.up*motor.height*.5f;
            game.Effects.SkillImpact(transform.position,new Color(.25f,.8f,1));
            game.Effects.Sound("tideImpact",transform.position,.63f);
            game.CameraRig.Kick(.32f);
            Visual.localRotation=Quaternion.identity;
            DuelPose.Pose(0,0,0,false,false,1);
            EnterExchange(Exchange.Approach,.92f);
            if(stage==3)ResetSwordDuel();
        }

        void EnterExchange(Exchange next,float seconds)
        {
            if(Action==FighterAction.Dodge)Begin(FighterAction.Free,0);
            exchange=next;elapsed=0;interval=seconds;
            ReturningBlade=next==Exchange.Bind;
            showingGuard=false;
            Guarding=next is Exchange.Guard or Exchange.Parry;
        }

        void StartBeat(float distance)
        {
            contact=deflected=launched=missed=false;
            swing=0;
            var read=Boss.SwordRead;
            bool feint=exchange==Exchange.Feint;
            var moment=feint?QuayMoment.Feint:beat>0?QuayMoment.Follow:counter?QuayMoment.Reply:QuayMoment.Opening;
            var next=Decide(moment,distance);
            if(exchange==Exchange.Sidestep && distance<DriveRange && !PlayerAtEdge && !Cornered)
                next=read.Circling || distance>4.3f?DuelMove.Wheel:read.EarlyDodge?DuelMove.Fake:
                    read.HoldingGuard && Time.time>=cascadeReady?DuelMove.Cascade:DuelMove.Low;
            else if(moment==QuayMoment.Opening && next==DuelMove.Drive && lastAxe==next)
                next=distance>4.4f?DuelMove.Leap:read.Circling?DuelMove.Wheel:DuelMove.Low;
            if(next==DuelMove.Fake){EnterExchange(Exchange.Feint,.52f);return;}
            if(next==DuelMove.Cascade){StartCascade();return;}
            move=next;
            hook=(beat>0 || feint) && move==DuelMove.Rise;
            if(beat==0)
            {
                lastAxe=move;
                axeLimit=PlayerAtEdge?1:read.HoldingGuard || read.RepeatingLight || round%3==0?3:2;
            }
            if(move is DuelMove.Drop or DuelMove.Leap)axeLimit=beat+1;
            if(BodyStrike(move)){StartBodyStrike();return;}
            delay=move==DuelMove.Drop && beat>0?.24f:move==DuelMove.Low && read.EarlyDodge?.16f:0;
            if(beat==0 && !counter)delay+=.14f;
            EnterExchange(Exchange.Strike,move switch
            {
                DuelMove.Wheel=>.98f,
                DuelMove.Low=>.91f,
                DuelMove.Leap=>1.06f,
                DuelMove.Drop=>.96f,
                DuelMove.Drive=>.82f,
                DuelMove.Rise=>hook?.64f:.84f,
                _=>.77f
            });
        }

        float cascadeReady;

        void StartCascade()
        {
            move=lastAxe=DuelMove.Cascade;
            axeLimit=3;
            delay=swing=0;
            contact=deflected=missed=hook=launched=false;
            if(beat==0)cascadeReady=Time.time+10;
            EnterExchange(Exchange.Strike,beat==0?1.06f:beat==1?.68f:1.26f);
        }

        void StartExchange(bool riposte,float distance)
        {
            counter=riposte;flank=-flank;round++;
            beat=0;
            StartBeat(distance);
        }

        void FinishBeat(float distance)
        {
            embedded=missed && !deflected && move is DuelMove.Leap or DuelMove.Drop;
            var player=game.CombatTarget;
            if(missed && !deflected && beat==0 && move==DuelMove.Drive && distance<3.6f &&
                !Cornered && !PlayerAtEdge && CanContinue(player) && (Boss.SwordRead.Circling || Random.value<.42f))
            {
                beat=1;axeLimit=2;
                move=DuelMove.Wheel;
                hook=contact=missed=false;
                swing=delay=0;
                EnterExchange(Exchange.Strike,.98f);
                return;
            }
            if(!LastBeat && !missed && !deflected && !PlayerAtEdge && CanContinue(player) &&
                distance<(move==DuelMove.Cascade?3.55f:DriveRange) && Vector3.Dot(transform.forward,(player.transform.position-transform.position).normalized)>.45f)
            {
                beat++;
                StartBeat(distance);
                return;
            }
            EnterExchange(Exchange.Open,embedded?1.32f:missed?1.08f:deflected?.82f:.72f);
        }

        bool finishedBreak,hook,embedded;
        bool Cornered=>Mathf.Abs(transform.position.x)>21 || Mathf.Abs(transform.position.z+159)>11;
        Vector3 breakVelocity;
        float breakHitAt;
        float swing;
        internal Vector3 BladeContact(TrialPlayer player)
        {
            if(BodyStrike(move) && exchange==Exchange.Strike)return DuelPose.Limb(move);
            return player.GuardContact(DuelPose.Handle,DuelPose.Tip);
        }

        void BreakGuard()
        {
            Posture=FlinchRemaining=0;
            finishedBreak=false;
            embedded=split=false;
            breakHitAt=-1;
            breakVelocity=-transform.forward*3.8f;
            duelVelocity=Vector3.zero;
            game.Effects.SurfaceSplash(transform.position,breakVelocity,.56f,11);
            Begin(FighterAction.Stagger,QuayPhase==3?1.9f:2.1f);
            EnterExchange(Exchange.Open,.16f);
            game.CameraRig.BladeClash();
        }

        // Ground attacks use a low body hitbox so jumps clear them. Compare weapons
        // at hand and shoulder height separately, in the order of the player's sweep.
        static bool CrossesBlade(TrialStrike strike,Vector3 a,Vector3 b,out Vector3 point)
        {
            foreach(var box in strike.boxes)
            {
                var inverse=Quaternion.Inverse(box.rotation);
                Vector3 local=inverse*(a-box.center);
                Vector3 step=inverse*(b-a);
                var half=box.size*.5f;
                float t=Mathf.Abs(step.x)<.0001f?0:Mathf.Clamp01(-local.x/step.x);
                Vector3 hit=local+step*t;
                if(Mathf.Abs(hit.x)>half.x+.17f || Mathf.Abs(hit.z)>half.z+.17f ||
                    hit.y<-.22f || hit.y>1.26f)continue;
                point=Vector3.Lerp(a,b,t);
                return true;
            }
            point=default;
            return false;
        }

        internal bool CrossWeapons(TrialPlayer player,TrialStrike edge)
        {
            if(!game.GateOpen || ChangingStage || Vulnerable || Flinching || exchange!=Exchange.Strike ||
                deflected || contact || swing<.16f || Vector3.Dot(transform.forward,player.transform.position-transform.position)<0)return false;
            if(BodyStrike(move) || swing>.86f)return false;
            bool intercept=player.Action==FighterAction.Heavy && player.Combo==15 && !player.WeakHeavy;
            bool axeHead=QuayPhase==2 && move is DuelMove.Drop or DuelMove.Leap;
            if((axeHead && swing>.55f) || (swing<.48f && !intercept))return false;
            if(!CrossesBlade(edge,DuelPose.Handle,DuelPose.Tip,out var point) &&
                (QuayPhase!=2 || !CrossesBlade(edge,DuelPose.Tip,DuelPose.Edge,out point)))return false;
            game.Effects.QuayClash(point,transform.right,true);
            game.Effects.Sound("bladeContact",point,1);
            // A routine light clash cannot restart the windup of a guard reply.
            if(counter && TrialDuelRead.IsBasicLight(player) && player.Combo!=TrialPlayer.GuardCleave)
            {
                player.TerraceBladeBounced(-player.transform.forward,.14f);
                HoldCombat(.04f);player.HoldCombat(.04f);
                return true;
            }
            contact=true;
            if(intercept || QuayPhase==2 && !axeHead && (player.transform.position-transform.position).sqrMagnitude<1.6f)
            {
                Posture+=50;
                DuelParry(true);
                if(split)game.Effects.SplitTide(transform.position,Quaternion.AngleAxis(42*flank,Vector3.up)*transform.forward,3);
            }
            else
            {
                player.TerraceBladeBounced(-player.transform.forward,.11f);
                Posture+=28;
                if(Posture>=PostureLimit)BreakGuard();
                else
                {
                    if(flight>0)EnterExchange(Exchange.Open,.19f);
                    else EnterExchange(Exchange.Parry,.11f);
                    duelVelocity=-transform.forward*2;
                }
            }
            HoldCombat(.045f);player.HoldCombat(.045f);
            return true;
        }

        // Sweep the moving edge in short segments, including the space between rendered frames.
        bool SweptHit(TrialPlayer player,Vector3 hand,Vector3 tip)
        {
            var strike=game.Strike(this);
            var end=DuelPose.Edge;
            int steps=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(tip,end)/.21f),1,16);
            for(int i=0;i<=steps;i++)
            {
                float u=i/(float)steps;
                var a=Vector3.Lerp(hand,DuelPose.Handle,u);
                var b=Vector3.Lerp(tip,end,u);
                if(QuayPhase==2)a=Vector3.Lerp(a,b,hook?.44f:.69f);
                strike.Segment(a,b,QuayPhase==2?.34f:.21f);
            }
            return strike.Hits(player) && !player.Down;
        }

        bool GuardStrike(TrialFighter attacker)
        {
            if(Flinching || flight>0 || !game.GateOpen || Vulnerable || attacker is not TrialPlayer player ||
                player.Combo==TrialPlayer.GuardCleave || player.Action!=FighterAction.Light || Vector3.Dot(transform.forward,player.transform.position-transform.position)<0)return false;
            if(SwordInterruptible || AxeOpening || exchange is Exchange.Bind or Exchange.TurnBack or Exchange.Parry or Exchange.Reposition or Exchange.Open)return false;
            if(exchange is Exchange.Withdraw or Exchange.Feint or Exchange.Sidestep or Exchange.Throw)return false;
            if(exchange==Exchange.Strike && (counter || beat>0 || deflected || elapsed>Mathf.Min(.18f,interval*.42f) ||
                (QuayPhase==3?committed || split:launched)))return false;
            bool bounce=exchange==Exchange.Guard;
            var point=BladeContact(player);
            game.Effects.QuayClash(point,transform.right,bounce);
            Posture=bounce?Mathf.Max(0,Posture-36):Posture+17;
            game.Effects.Sound(bounce?"bladeContact":"block",point,bounce?1.09f:.82f);
            float pause=bounce?.074f:.033f;
            HoldCombat(pause);player.HoldCombat(pause);
            if(Posture>=PostureLimit){BreakGuard();return true;}
            if(!bounce && !Cornered)MoveDuel(-transform.forward*.14f);
            if(bounce)
            {
                player.TerraceBladeBounced((player.transform.position-transform.position).normalized);
                // Let the player recover from the .24s bounce in time to defend the reply.
                EnterExchange(Exchange.Parry,.22f);
            }
            else EnterExchange(Exchange.Guard,QuayPhase==3?.38f:.4f);
            return true;
        }

        internal bool ReturningBlade {get;private set;}

        void DuelParry(bool intercepted=false)
        {
            if(exchange!=Exchange.Strike || deflected)return;
            deflected=true;

            Posture+=QuayPhase==3 && split?115:LastBeat?85:65;
            if(QuayPhase==3)observedHabits|=Habit.Guard;
            if(Posture>=PostureLimit)
            {
                BreakGuard();
                return;
            }
            // The blade gives way, but footwork and the combat clock keep running.
            flank=Vector3.Dot(DuelPose.Handle-transform.position,transform.right)>0?1:-1;
            DuelPose.Absorb(flank,true,keepStroke:!BodyStrike(move));
            duelVelocity=transform.right*(flank*1.65f)-transform.forward*.85f;
            if(intercepted || LastBeat || PlayerAtEdge || Cornered)return;
            if(QuayPhase==2)
            {
                // Keep contact latched through the follow-through, then start the next windup.
                ReturningBlade=true;
                deflected=false;
            }
            else if(!divingThrust)
                EnterExchange(Exchange.Bind,move==DuelMove.Leap?.34f:.21f);
        }

        void DuelHit(TrialFighter attacker,float posture)
        {
            bool hard=attacker.Action==FighterAction.Heavy || posture>=45;
            if(exchange==Exchange.Open && flinchCooldown>0)
            {
                DuelPose.Absorb(flank,hard);
                return;
            }
            if(MaintainsInitiativeAgainst(attacker) || exchange is Exchange.Guard or Exchange.Parry)return;
            var away=Vector3.ProjectOnPlane(transform.position-attacker.transform.position,Vector3.up).normalized;
            float side=Vector3.Dot(away,transform.right);
            if(Mathf.Abs(side)>.18f)flank=side>0?1:-1;
            flinchCooldown=hard?1.15f:.93f;
            if(AxeOpening || exchange is Exchange.Bind or Exchange.TurnBack or Exchange.Throw)
            {
                EnterExchange(Exchange.Open,.82f);
                game.Effects.SurfaceSplash(transform.position,away,.6f,9);
            }
            else if(QuayPhase==3 && exchange!=Exchange.Open)OpenSword(SwordInterruptible?.74f:hard?.2f:.1f);
            else if(exchange is Exchange.Approach or Exchange.Reposition or Exchange.Feint)EnterExchange(Exchange.Open,hard?.12f:.05f);
            duelVelocity=away*(hard?2.8f:1.6f)+transform.right*(flank*1.45f);
            DuelPose.Absorb(flank,hard);
        }

        protected override void TickGravity(float dt)
        {
            if(!HumanPhase || flight<=0){base.TickGravity(dt);return;}
            // Integrate the parabola on the controller, including its collision volume.
            float step=Mathf.Min(dt,flight-airTime);
            var flags=motor.Move(Vector3.up*(verticalSpeed-12*step)*step);
            verticalSpeed-=24*step;
            airTime+=step;
            if(airTime>=flight || (flags&CollisionFlags.Below)!=0)
            {
                flight=0;verticalSpeed=0;duelVelocity=Vector3.zero;
            }
        }

        void MoveDuel(Vector3 delta)
        {
            var position=transform.position;
            var next=position+delta;
            next.x=Mathf.Clamp(next.x,-23.5f,23.5f);
            next.z=Mathf.Clamp(next.z,-172.6f,-145.5f);
            motor.Move(next-position);
        }

        void Regroup(float distance,bool stoodUp)
        {
            // Keep the punish window intact. Only change lines after recovery.
            var read=Boss.SwordRead;
            bool pivot=!stoodUp && move is DuelMove.Drive or DuelMove.Slide or DuelMove.Leap or DuelMove.Cross;
            bool leave=stoodUp || Cornered || closeTime>1.1f && (QuayPhase==3 || round%3==0) ||
                deflected && read.RepeatingParry && (!pivot || Random.value<.55f);
            bool pressed=distance<3.5f && !game.CombatTarget.Down &&
                (closeTime>1.1f || read.LightPressure || response==DuelResponse.Counter);
            if(pressed && !Pursuing && Time.time>=disengageReady && (QuayPhase==2 || Cornered) &&
                (Cornered || read.RepeatingLight || read.RepeatingParry))
            {
                beat=0;
                disengageReady=Time.time+4.5f;
                closeTime=0;
                flank=-flank;
                exitRange=5.6f;
                EnterExchange(Exchange.Reposition,.57f);
                Begin(FighterAction.Dodge,interval);
                game.Effects.SurfaceSplash(transform.position,-transform.forward,.52f,10);
                return;
            }
            if(QuayPhase==3)
            {
                SwordStance();
                if(!Cornered)
                {
                    // Catch pressure on wake-up before attempting to circle a live blade.
                    if(stoodUp && distance<2.8f && !game.CombatTarget.Down && game.CombatTarget.Action is FighterAction.Light or FighterAction.Heavy)
                        EnterExchange(Exchange.Guard,.25f);
                    else if(pressed || leave || read.LightPressure || response==DuelResponse.Rush)TrySwordStep(distance);
                    return;
                }
            }
            else
            {
                deflected=missed=false;
                EnterExchange(Exchange.Approach,Random.Range(.25f,.49f));
            }
            // A chase that already connected wins the space. Answer in place.
            if(!leave || flinchCooldown>0 || distance>3.6f || game.CombatTarget.Down ||
                Pursuing || response==DuelResponse.Counter)return;

            // A short pivot after a lunging entry keeps the next exchange in reach.
            exitRange=pivot?Random.Range(2.7f,3.45f):Random.Range(4.6f,QuayPhase==2?5.5f:6.1f);
            closeTime=0;
            EnterExchange(Exchange.Reposition,pivot?.38f:Random.Range(.54f,.68f));
        }

        void Reposition(Vector3 dir,float distance,float dt)
        {
            var right=Vector3.Cross(Vector3.up,dir);
            float t=Mathf.Clamp01(elapsed/interval);
            float back=Mathf.Clamp((exitRange-distance)*8,0,Action==FighterAction.Dodge?16:QuayPhase==2?10:12);
            float side=exitRange<4?7:5.5f;
            if(Cornered)
            {
                var pos=transform.position;
                var inward=new Vector3(-pos.x,0,-159-pos.z);
                flank=Vector3.Dot(right,inward)>0?1:-1;
                if(Vector3.Dot(dir,inward)>0){back=0;side=Action==FighterAction.Dodge?13:7;}
            }
            BossFace(dir,540,dt);
            duelVelocity=(right*(flank*side)-dir*back)*Mathf.Sin(Mathf.PI*t);
            MoveDuel(duelVelocity*dt);
            MoveBlend=Mathf.MoveTowards(MoveBlend,Mathf.Clamp01(duelVelocity.magnitude/5),dt*9);
            DuelPose.Pose(-MoveBlend,0,0,false,false,dt);
            if(Action==FighterAction.Dodge)
            {
                if(t<1)return;
                EnterExchange(Exchange.Approach,.24f);
                return;
            }
            // A real chase can cut the step short. The reply still needs its windup.
            var player=game.CombatTarget;
            bool chased=distance<2.5f && Vector3.Dot(player.PlanarVelocity,dir)<-2;
            if(t>=1 || distance>exitRange+.6f || elapsed>.18f &&
                (chased || Pursuing || response==DuelResponse.Counter))
            {
                if(chased && QuayPhase==3)observedHabits|=Habit.Chase;
                EnterExchange(Exchange.Approach,chased?.12f:.32f);
            }
        }

        void TickDuel(float dt)
        {
            var player=game.CombatTarget;
            if(!player.Alive || !Alive)return;
            response=Boss.ReadHumanDuel(dt);
            bool stoodUp=Vulnerable;
            if(stoodUp)
            {
                duelVelocity=Vector3.zero;
                if(breakVelocity.sqrMagnitude>.01f)
                {
                    MoveDuel(breakVelocity*dt);
                    breakVelocity=Vector3.MoveTowards(breakVelocity,Vector3.zero,dt*26);
                }
                DuelPose.Broken(Progress,ActionTime-breakHitAt,finishedBreak,dt);
                if(ActionTime<ActionDuration)return;
                Begin(FighterAction.Free,0);
            }
            elapsed+=dt;
            Vector3 offset=player.transform.position-transform.position;offset.y=0;
            float distance=offset.magnitude;
            Vector3 dir=offset.normalized;
            if(distance<3.6f)closeExchange=true;
            if(distance>3.6f)closeTime=0;
            else if(distance<2.8f && exchange!=Exchange.Reposition)closeTime+=dt;
            if(stoodUp || exchange==Exchange.Open && !embedded && elapsed>=interval)
                Regroup(distance,stoodUp);
            if(exchange==Exchange.Approach && GiveSpace(distance,dt))
            {
                BossFace(dir,240,dt);
                duelVelocity=Vector3.MoveTowards(duelVelocity,transform.right*flank,dt*18);
                MoveDuel(duelVelocity*dt);
                DuelPose.Pose(.22f,0,0,false,false,dt);
                return;
            }
            if(exchange is Exchange.Withdraw or Exchange.Reposition or Exchange.Sidestep ||
                exchange==Exchange.Approach && distance>3.8f && elapsed>.3f)
                Posture=Mathf.Max(0,Posture-PostureLimit*.105f*dt);
            else if(exchange==Exchange.Guard && elapsed>.1f)
                Posture=Mathf.Max(0,Posture-PostureLimit*.065f*dt);
            if(exchange==Exchange.Throw){TickThrow(player,dir,dt);return;}
            if(exchange==Exchange.Reposition){Reposition(dir,distance,dt);return;}
            if(exchange==Exchange.Approach && !player.Down && CanContinue(player) && flight<=0 &&
                Vector3.Dot(transform.forward,dir)>.82f &&
                (Matches(QuayRead.Heal) && distance<=(QuayPhase==2?DriveRange:6.6f) ||
                 QuayPhase==3 && distance>=5.8f && distance<=20 && Time.time>=knifeReady && (Boss.SwordRead.Kiting || distance>=7)))
            {
                if(QuayPhase==2)StartExchange(false,distance);
                else SwordOpening(distance);
                return;
            }
            // Raise the weapon against a visible swing. A whiff can draw the pose, never a clash.
            showingGuard=exchange==Exchange.Approach && distance<3.65f &&
                player.Action is FighterAction.Light or FighterAction.Heavy && player.ActionTime>.06f &&
                player.Progress<.56f && Vector3.Dot(dir,transform.forward)>.4f;
            if(exchange==Exchange.Approach && (player.Down || player.Action==FighterAction.Stagger))
            {
                elapsed=0;BossFace(dir,480,dt);
                if(Cornered)flank=Vector3.Dot(transform.right,new Vector3(0,0,-159)-transform.position)>0?1:-1;
                duelVelocity=transform.right*(flank*3.6f)+dir*Mathf.Clamp((distance-4)*3,-4,8);
                MoveDuel(duelVelocity*dt);
                DuelPose.Pose(distance<4?-.7f:.7f,0,0,false,false,dt);
                return;
            }
            if(exchange==Exchange.Strike && !deflected && BodyStrike(move))
            {
                TickBodyStrike(player,dir,distance,dt);
                return;
            }
            if(QuayPhase==3){TickSwordDuel(player,dir,distance,dt);return;}
            if(exchange==Exchange.Sidestep)
            {
                float t=Mathf.Clamp01(elapsed/interval);
                float step=Mathf.SmoothStep(0,1,t)-Mathf.SmoothStep(0,1,(elapsed-dt)/interval);
                MoveDuel(swordStep*step);
                BossFace(dir,440,dt);
                DuelPose.Pose(1,0,0,false,false,dt);
                if(t>=1)
                {
                    if(distance<DriveRange && CanContinue(player))StartExchange(false,distance);
                    else EnterExchange(Exchange.Approach,.14f);
                }
                return;
            }
            if(exchange==Exchange.Feint)
            {
                // Show the overhead chop, slip off line and come back under the guard.
                float t=Mathf.Clamp01(elapsed/interval);
                BossFace(dir,340,dt);
                MoveDuel((transform.right*flank-dir*.45f)*(3*dt*Mathf.Sin(t*Mathf.PI)));
                DuelPose.Pose(0,0,.41f*Mathf.Sin(t*2.38f),false,false,dt,DuelMove.Drop);
                if(t>=1)
                {
                    if(distance<DriveRange && CanContinue(player) && Vector3.Dot(transform.forward,dir)>.7f)StartBeat(distance);
                    else EnterExchange(Exchange.Open,.55f);
                }
                return;
            }
            // After the recoil, give the next beat its full windup.
            if(exchange==Exchange.Strike && deflected)FinishBeat(distance);
            if(embedded && exchange==Exchange.Open)
            {
                // Pull the embedded head clear without arming another attack during recovery.
                float pull=Mathf.SmoothStep(0,1,(elapsed-.76f)/.54f);
                DuelPose.Pose(0,beat,pull,false,false,dt,DuelMove.Drop,pull:true);
                if(elapsed>=interval){embedded=false;Regroup(distance,false);}
                return;
            }
            bool attacking=exchange==Exchange.Strike;
            int poseBeat=beat;
            var poseMove=attacking?move:DuelMove.Sweep;
            bool leap=attacking && move==DuelMove.Leap;
            bool drive=attacking && move==DuelMove.Drive;
            bool drop=attacking && move==DuelMove.Drop;
            bool cascade=attacking && move==DuelMove.Cascade;
            // Ease through the loaded pose instead of freezing the whole rig for the delay.
            float gather=interval*.43f+delay;
            float p=!attacking?0:elapsed<gather?.43f*elapsed/gather:.43f+(elapsed-gather)/interval;
            bool tracking=!attacking || !launched && p<(drive?.34f:.43f);
            if(tracking)
                BossFace(dir,attacking?310:470,dt);
            if(leap && !launched && p>=.15f && p<.76f)
            {
                launched=true;
                airTime=0;
                flight=gather+interval*.33f-elapsed;
                verticalSpeed=12*flight;
                var lead=Vector3.ClampMagnitude(player.PlanarVelocity*(Boss.SwordRead.Kiting?.55f:.32f),2.6f);
                duelVelocity=Vector3.ClampMagnitude((transform.forward*(distance-1.25f)+lead)/Mathf.Max(.01f,flight),13);
            }
            float speed=0,side=0;
            float previousSwing=swing;
            swing=p;
            const float stop=1.25f;
            if(exchange==Exchange.Approach)
            {
                bool ready=(elapsed>=interval || Pursuing) && (!showingGuard || Boss.SwordRead.Charging);
                speed=Mathf.Clamp((distance-(ready?1.95f:2.45f))*2,-1,distance>6?9.4f:Pursuing?8:ready?6.4f:2.2f);
                side=flank*(ready?1.6f*Mathf.Cos(elapsed*4):1.15f);
                if(ready && flight<=0 && Vector3.Dot(transform.forward,dir)>.85f)
                {
                    if(distance>4.4f && distance<12 && !Cornered && Time.time>=disengageReady &&
                        (lastAxe==DuelMove.Leap || Boss.SwordRead.Circling || Boss.SwordRead.Kiting && lastAxe!=DuelMove.Wheel))
                    {
                        disengageReady=Time.time+3.6f;
                        swordStep=dir*Mathf.Min(distance-2.1f,6.2f)+transform.right*(flank*1.75f);
                        duelVelocity=Vector3.zero;
                        EnterExchange(Exchange.Sidestep,.43f);
                        game.Effects.SurfaceSplash(transform.position,-swordStep.normalized,.54f,10);
                        return;
                    }
                    if(distance<DriveRange || distance<8.6f && (Pursuing || distance>=7))
                        StartExchange(false,distance);
                }
            }
            else if(attacking)
            {
                float stride=Mathf.Sin(Mathf.PI*Mathf.Clamp01(p/.68f));
                if(previousSwing<.45f && p>=.45f && !cascade)
                    game.Effects.Sound("bossBlade",transform.position,.84f);
                if(move==DuelMove.Wheel && !Cornered)
                    side=flank*3.8f*stride;
                else if(cascade)
                {
                    side=flank*(beat==0?3.4f:beat==1?-4.8f:0)*stride;
                    if(beat==0 && p<.32f)speed=-1.4f;
                }
                else if(!leap && !drive && distance<4)
                    side=flank*stride*(move==DuelMove.Low?2.6f:1.4f);
                if(!leap && p<.76f && distance>stop && (!cascade || p>(beat==1?.08f:.32f)))
                {
                    float pace=drive?22:13;
                    speed=Mathf.Min((distance-stop)*14,pace*Mathf.SmoothStep(.45f,1,p/.36f));
                }
            }
            else if(exchange is Exchange.Guard or Exchange.Parry)
            {
                side=flank*1.8f;
                speed=Mathf.Clamp((distance-stop)*5,0,7);
                if(elapsed>=interval)
                {
                    if(player.Down || distance>DriveRange)EnterExchange(Exchange.Approach,.24f);
                    else StartExchange(true,distance);
                }
            }
            else
            {
                // Recover on the move without closing the player's counter window.
                speed=elapsed<.23f && !missed?-.75f:Mathf.Clamp((distance-2.35f)*1.4f,-.65f,1.3f);
                side=flank*(deflected?1.1f:.86f);
            }
            var desired=(attacking?transform.forward:dir)*speed+Vector3.Cross(Vector3.up,dir)*side;
            if(flight<=0)duelVelocity=Vector3.Lerp(duelVelocity,desired,1-Mathf.Exp(-(attacking?32:19)*dt));
            if(duelVelocity.sqrMagnitude>.001f)MoveDuel(duelVelocity*dt);
            MoveBlend=Mathf.MoveTowards(MoveBlend,Mathf.Clamp01(duelVelocity.magnitude/5),dt*7);
            var hand=DuelPose.Handle;
            var tip=DuelPose.Edge;
            // Sample the actual contact pose when a fast sweep crosses it between frames.
            bool crossed=false;
            if(attacking && !contact && previousSwing<.76f && p>.76f)
            {
                float stepTime=dt*(.76f-previousSwing)/(p-previousSwing);
                DuelPose.Pose(0,poseBeat,.76f,false,false,stepTime,poseMove);
                crossed=SweptHit(player,hand,tip);
                hand=DuelPose.Handle;
                tip=DuelPose.Edge;
                dt-=stepTime;
            }
            DuelPose.Pose(speed<0?-MoveBlend:MoveBlend,poseBeat,p,Guarding || showingGuard,false,dt,poseMove,recover:exchange==Exchange.Open);
            if(!attacking)return;
            if(cascade && previousSwing<.76f && p>=.76f)
            {
                game.Effects.Sound(LastBeat?"tideImpact":"bossBlade",transform.position,.83f);
                if(LastBeat)game.Effects.FishSplash(DuelPose.Edge);
                else game.Effects.SurfaceSplash(DuelPose.Edge,transform.right*(beat==0?-3:3),.73f,13);
            }
            if(!contact && previousSwing<.87f && p>=.59f && (move!=DuelMove.Low || player.OverlapsAttackHeight(transform.position.y,transform.position.y+.72f)) &&
                (crossed || SweptHit(player,hand,tip)))
            {
                contact=true;
                missed=player.Invulnerable;
                bool guarded=player.Guarding;
                player.ReceiveHit(this,leap?40:cascade?LastBeat?36:15:23,drop?44:31);
                if(hook && guarded && !deflected && !ReturningBlade && !missed)player.ApplyCombatImpulse(-dir*5);
            }
            if(p>=1 && exchange==Exchange.Strike && !deflected)
            {
                missed|=!contact;
                if(missed)contact=false;
                if(leap || drop)game.Effects.SurfaceSplash(DuelPose.Edge,transform.forward*2,1.05f,24);
                FinishBeat(Vector3.Distance(player.transform.position,transform.position));
            }
        }
    }
}
