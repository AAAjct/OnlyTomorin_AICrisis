using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialPlayer
    {
        bool chainHeavy,airborneCombo,swordLanded;
        bool swordGroundContact,landingSakuraFlow,replicaVolleyDescending;
        float swordLandingAge,landingForwardSpeed;
        public static bool IsAirVolleyFinisher(int move)=>move==AirFan || move==AerialCascade || move==AirBladeThird;
        static bool IsSwordLandingSource(int move)=>IsDive(move) || IsAirVolleyFinisher(move);
        bool AirVolleyComplete=>IsAirVolleyFinisher(Combo) && (Combo==AirBladeThird?swordEmissions>0:comboBladeEmissions>=3);
        public bool AirVolleyDescending=>airborneCombo && AirVolleyComplete && (Action==FighterAction.Free || Progress>=.66f)
            || replicaVolleyDescending && TrialNetworkManager.SessionActive && !Mirror.NetworkServer.active;
        public float SwordLandingBlend=>swordLanded?Mathf.SmoothStep(0,1,swordLandingAge/.14f):0;
        public bool LandingSakuraFlow=>landingSakuraFlow;
        float launchFloor,launchHeight=2.15f;
        Vector3 reboundDirection,jumpVelocity,climbStart,climbEnd;
        internal bool Climbing {get;private set;}
        internal bool SwordClimb {get;private set;}
        internal Vector3 ClimbSupport=>climbEnd-Vector3.up*.08f;
        internal Vector3 JumpLandingOffset=>Jumping?jumpVelocity*((verticalSpeed+
            Mathf.Sqrt(verticalSpeed*verticalSpeed+56*Mathf.Max(0,transform.position.y-game.WaterY)))/28):Vector3.zero;
        bool Jumping=>airborneCombo && Action==FighterAction.Light && Combo is AirStep or AirCross or AirWheel or AirPierce;
        const float ThrustDriveEnd=.18f;
        internal const float AirThrustDistance=3.85f;
        int NextAirCut=>Combo switch {AirStep=>AirCross,AirCross=>AirWheel,AirWheel=>AirPierce,_=>-1};
        int swordEmissions;
        Vector3 swordStart;
        Vector3 swordHeading;
        float swordMotionProgress;
        byte swordMotionCues;
        byte comboBladeEmissions;
        int swordMoveId;
        bool lightImpactPlayed;
        bool guardFinishPaused;
        const float BlinkSlashDriveEnd=.34f;
        float nextDashMist;
        void TraceSakura(Vector3 before)
        {
            Vector3 travel=transform.position-before;
            if(travel.sqrMagnitude<.0001f || Time.time<nextDashMist)return;
            nextDashMist=Time.time+.028f;
            game.Effects.DashMist(before,travel.normalized);
        }
        bool IsSakuraThrust=>Combo==5 || Combo==SakuraFollowup;
        int CurrentLightMove=>Action==FighterAction.Light?swordMoveId:0;
        readonly List<SwordFlight> swordFlights=new List<SwordFlight>();
        sealed class SwordFlight
        {
            public Vector3 point,direction;
            public float remaining,damage,posture;
            public TrialCombatCue cue;
            public int lightMove;
            public readonly HashSet<TrialFighter> hits=new HashSet<TrialFighter>();
        }

        public static bool IsAerialMove(int move)=>IsLowAirMove(move) || move==3 || IsAirBlade(move) || IsDive(move);
        static float LightLinkProgress(int move)=>move==ParryMirror?.76f:move==AerialCascade?.80f:move==FallingDraw?.72f:move==ScissorKick || move==CloudRake?.66f:move==AirFan?.78f:move==DoubleFang?.74f:move==WheelFinish?.66f:move==ParryTriple?.70f:move==BlinkHorizontalSlash?.54f:move==3 || move==AirStep?.43f:IsAirBlade(move)?.60f:move==AirSandDive?.75f:.55f;
        bool TryClimb(TrialInput input)
        {
            var direction=MoveDirection(input);
            if(direction.sqrMagnitude<.01f)direction=transform.forward;
            var feet=transform.position;
            if(!Physics.Raycast(feet+Vector3.up*.16f,direction,out var wall,motor.radius+.6f,1,QueryTriggerInteraction.Ignore)
                || Mathf.Abs(wall.normal.y)>.35f)return false;
            var inward=Vector3.ProjectOnPlane(-wall.normal,Vector3.up).normalized;
            var probe=wall.point+inward*(motor.radius+.13f)+Vector3.up*1.55f;
            if(!Physics.Raycast(probe,Vector3.down,out var top,1.54f,1,QueryTriggerInteraction.Ignore) || top.normal.y<.84f)return false;
            var end=top.point+Vector3.up*.08f;
            float radius=motor.radius-.025f;
            var low=end+Vector3.up*motor.radius;
            var high=end+Vector3.up*(motor.height-motor.radius);
            if(Physics.CheckCapsule(low,high,radius,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore)
                || Physics.SphereCast(feet+Vector3.up*(motor.height-motor.radius),radius,Vector3.up,out _,end.y-feet.y,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore))return false;
            Climbing=true;climbStart=feet;climbEnd=end;
            SwordClimb=animationRig && animationRig.SwordInHand;
            bufferedJump=-10;ClearAttackInputs();verticalSpeed=0;
            Turn(inward,36000,.02f);
            Combo=AirStep;Begin(FighterAction.Light,SwordClimb?.62f:.44f);
            return true;
        }

        bool TryJump(TrialInput input)
        {
            if(Jumping && !groundedAfterGravity)return TryClimb(input);
            if(Time.time-bufferedDodge<InputBuffer || airborneCombo || !groundedAfterGravity)return false;
            bool attacking=Action==FighterAction.Light || Action==FighterAction.Heavy;
            bool canCancel=attacking && ActionTime>(Action==FighterAction.Light?.055f:.075f) && (!IsDive(Combo) || swordLanded) && !AwaitingDragonLanding;
            if(Action!=FighterAction.Free && !(Action==FighterAction.Dodge && ActionTime>=.10f) && !canCancel)return false;
            int jump=BasicAttacksOnly?AirStep:Action==FighterAction.Dodge || input.Guard || weavePending?LowVault:
                attacking || Time.time<chainUntil?(Action==FighterAction.Heavy || Action==FighterAction.Free && chainHeavy?CloudRake:LoftingDraw):AirStep;
            if(!Spend(SwordStaminaCost(false,jump)))return false;
            var movement=MoveDirection(input);
            var direction=Locked?LockTarget.transform.position-transform.position:movement;
            if(direction.sqrMagnitude>.01f)Turn(direction,36000,.02f);
            bufferedJump=bufferedHeal=-10;protectedUntil=0;weaveUntil=0;weavePending=false;chainUntil=0;chainCount=0;
            PlanarVelocity=Vector3.zero;Sprinting=false;struck.Clear();attackAccent=false;
            chaseTarget=null;chaseRemaining=0;Combo=jump;attackConnected=false;
            attackGuardLatch=input.Guard;
            BeginSwordArt();
            game.Effects.Sound("jump",transform.position);
            if(jump==AirStep)
            {
                Climbing=false;
                verticalSpeed=9.2f;
                jumpVelocity=movement*((input.Sprint?8:5)*RunMovementScale);
            }
            if(IsMartialMove(jump))BeginMartialArt();
            Begin(FighterAction.Light,jump==AirStep?.66f:MartialDuration(jump));
            return true;
        }
        void BeginSwordArt()
        {
            ClearDodgeLink();
            swordMoveId++;
            lightImpactPlayed=false;
            guardFinishPaused=false;
            swordStart=transform.position;swordHeading=transform.forward;swordMotionProgress=0;swordEmissions=0;swordLanded=false;swordMotionCues=0;comboBladeEmissions=0;
            swordGroundContact=false;swordLandingAge=0;landingForwardSpeed=0;landingSakuraFlow=false;
            if(Combo==AirStep)airborneCombo=true;
            if(IsPlunge(Combo) || Combo==AirPierce)verticalSpeed=0;
            if(Combo==AirPierce)
            {
                swordHeading=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
                jumpVelocity=swordHeading*3.6f;
            }
            if(Combo==3){launchFloor=transform.position.y;launchHeight=2.15f;airborneCombo=true;}
            if(Combo==AerialCascade && !airborneCombo){launchFloor=transform.position.y;launchHeight=1.25f;airborneCombo=true;}
            if(Combo==AirPierce && transform.position.y>launchFloor+.35f)airborneCombo=true;
            if(Combo==WallRebound)
            {
                reboundDirection=-swordHeading;
                // Kick off nearby solid walls; the same input is an air backstep in open space.
                if(Physics.SphereCast(transform.position+Vector3.up*.8f,.22f,swordHeading,out var wall,1.7f,TrialWorld.WorldCollisionMask,QueryTriggerInteraction.Ignore))
                    reboundDirection=Vector3.ProjectOnPlane(wall.normal,Vector3.up).normalized;
            }
        }
        void ResetSwordArts()
        {Climbing=false;awaitingWaterLanding=false;airborneCombo=false;swordLanded=false;swordGroundContact=false;swordLandingAge=0;landingForwardSpeed=0;landingSakuraFlow=false;replicaVolleyDescending=false;swordEmissions=0;swordFlights.Clear();}

        protected override void TickGravity(float dt)
        {
            if(!Jumping)Climbing=false;
            if(rushVelocity!=Vector3.zero){TickRushFlight(dt);return;}
            if(Climbing)
            {
                float climb=SwordClimb?Mathf.InverseLerp(.24f,1,Progress):Progress;
                var target=Vector3.Lerp(climbStart,climbEnd,Mathf.SmoothStep(0,1,(climb-.55f)/.45f));
                target.y=Mathf.Lerp(climbStart.y,climbEnd.y,Mathf.SmoothStep(0,1,climb/.55f));
                motor.Move(target-transform.position);
                if(Progress>=1)
                {
                    Climbing=airborneCombo=false;
                    motor.Move(Vector3.down*.14f);
                    Begin(FighterAction.Free,0);
                }
                return;
            }
            if(Jumping)
            {
                float gravity=28;
                if(Combo==AirPierce)
                {
                    // Level only through extension. Ease into gravity afterward.
                    dt=Mathf.Clamp(ActionTime-ThrustDriveEnd,0,dt);
                    if(dt==0)return;
                    gravity=Mathf.SmoothStep(6,28,Mathf.InverseLerp(.49f,.84f,ActionTime));
                }
                else if(Combo!=AirStep)
                {
                    float hover=Combo==AirWheel?.38f:.34f;
                    float fall=Mathf.Clamp(ActionTime-hover,0,dt);
                    float rise=Mathf.Min((dt-fall)*.28f,Mathf.Max(0,verticalSpeed/28));
                    dt=rise+fall;
                    if(dt==0)return;
                }
                var flags=motor.Move(Vector3.up*((verticalSpeed-.5f*gravity*dt)*dt));
                verticalSpeed-=gravity*dt;
                if((flags&CollisionFlags.Above)!=0)verticalSpeed=Mathf.Min(verticalSpeed,0);
                if((flags&CollisionFlags.Below)!=0 && verticalSpeed<0)
                {
                    airborneCombo=false;verticalSpeed=-2;
                    if(Combo==AirStep)Begin(FighterAction.Free,0);
                    if(Combo==AirPierce)PlanarVelocity=jumpVelocity;
                }
                return;
            }
            if(swordLanded)swordLandingAge+=dt;
            if(TickMartialGravity())return;
            if(Action==FighterAction.Heavy && Combo==DodgeDragon && !dodgeDragonLanded)
            {
                verticalSpeed-=24*dt;
                var contact=motor.Move(Vector3.up*(verticalSpeed*dt));
                if((contact&CollisionFlags.Above)!=0)verticalSpeed=Mathf.Min(0,verticalSpeed);
                if((contact&CollisionFlags.Below)!=0 && verticalSpeed<0)
                {dodgeDragonLanded=true;verticalSpeed=-2;ActionTime=Mathf.Min(ActionTime,.80f);}
                return;
            }
            bool attacking=Action==FighterAction.Light || Action==FighterAction.Heavy;
            if(airborneCombo && (attacking && IsDive(Combo) || AirVolleyDescending))
            {
                if(IsPlunge(Combo) && ActionTime<.105f)return;
                // Start lowering during the last cast's follow-through; a queued dive
                // inherits that descent instead of inserting another suspended windup.
                float target=IsDive(Combo)?Combo==AirSandDive?-13:-26:-10;
                verticalSpeed=Mathf.MoveTowards(verticalSpeed,target,(IsPlunge(Combo)?130:80)*dt);
                landingForwardSpeed=Combo==AirSandDive?23*Mathf.Clamp01(-verticalSpeed/13):0;
                var contact=motor.Move((Vector3.up*verticalSpeed+swordHeading*landingForwardSpeed)*dt);
                if((contact&CollisionFlags.Above)!=0)verticalSpeed=Mathf.Min(0,verticalSpeed);
                swordGroundContact=(contact&CollisionFlags.Below)!=0;
                if(swordGroundContact && !IsDive(Combo))
                {
                    ConfirmSwordLanding();
                    EmitSwordCue(TrialCombatCue.SwordLanding,transform.position,swordHeading,transform.position,1);
                    if(Action==FighterAction.Free){chainCount=Combo;chainHeavy=false;chainUntil=Time.time+LandingSakuraGrace;attackInputAge=0;}
                }
                return;
            }
            bool hold=airborneCombo && (weavePending && weaveAge<GuardComboWindup || attacking && (Combo==3 || IsAirBlade(Combo) || IsLowAirMove(Combo)) || Action==FighterAction.Free && Time.time<chainUntil);
            if(hold)
            {
                float rise=(Combo==SwordRecallRise || Combo==ParryAscend || Combo==LoftingDraw || Combo==LowVault || Combo==CloudRake || Combo==3) && attacking?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.50f,Progress)):1;
                float targetY=launchFloor+launchHeight*rise;
                if(Combo==VaultSweep || Combo==ScissorKick)targetY+=Mathf.Sin(Progress*Mathf.PI)*.22f;
                if(Combo==WallRebound && attacking)targetY+=Mathf.Sin(Progress*Mathf.PI)*.48f;
                motor.Move(Vector3.up*(targetY-transform.position.y));verticalSpeed=0;return;
            }
            airborneCombo=false;base.TickGravity(dt);
        }
        void ConfirmSwordLanding()
        {swordLanded=true;airborneCombo=false;verticalSpeed=-2;swordLandingAge=0;}
        Vector3 LandingCarryVelocity=>swordHeading*landingForwardSpeed*Mathf.Exp(-swordLandingAge*20);

        internal static bool IsAdvancingCut(int move)=>GroundLight(move) || move==DoubleFang;
        internal static float CutStride(int move,float p)
        {
            if(move==DoubleFang)
                return .46f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.015f,.25f,p))
                    +.54f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.60f,p));
            float beat=ContactBeat(false,move);
            float drive=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,beat+.05f,p));
            if(move is GuardCleave or 16)return drive;
            // Carry the last part of the step through the link instead of planting both feet early.
            return .74f*drive+.26f*Mathf.SmoothStep(0,1,p/GroundWindow(false,move,false));
        }

        // All displacement goes through CharacterController; walls still stop lunges and retreat.
        bool TickSwordMotion(float dt)
        {
            if(Action==FighterAction.Light && IsAdvancingCut(Combo))
            {
                if(Combo!=DoubleFang)swordHeading=transform.forward;
                float stride=Combo switch {0=>1.6f,CrossDraw=>1.3f,LowReap=>1.5f,EmberReturn=>1.7f,GuardCleave=>2.25f,DoubleFang=>3.65f,TwinFinish=>2,16=>1.05f,_=>1.86f};
                AdvanceSword(swordHeading,stride,CutStride(Combo,Progress));
                return true;
            }
            if(Action==FighterAction.Heavy && GroundHeavy(Combo))
            {
                if(Combo==FrostfireFinish)
                {
                    float sweep=Mathf.SmoothStep(0,1,Progress/ContactBeat(true,Combo));
                    float drop=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,FlameBeat,Progress));
                    AdvanceSword(swordHeading,2.36f,.6f*sweep+.4f*drop);
                    return true;
                }
                float distance=Combo switch {ChaseRoll=>3.6f,FlowingSweep=>1.2f,15=>.85f,19 or MountainBreak=>1.85f,_=>1.45f};
                MoveSwordDistance(swordHeading,distance,Combo==ChaseRoll?.035f:.105f,ContactBeat(true,Combo));
                return true;
            }
            if(Combo==MirrorPrismStrike)return true;
            if(TickSwordGuardReturn())return true;
            if(TickMartialMotion())return true;
            if(TickEmpoweredMotion(dt))return true;
            if(Combo==BlinkHorizontalSlash)
            {
                if(Progress<=.54f)Turn(swordHeading,1800,dt);
                MoveSwordDistance(swordHeading,2.65f,0,BlinkSlashDriveEnd);
                return true;
            }
            if(IsSwordLandingSource(Combo) && swordLanded)
            {
                // Integrate the decaying landing momentum at any frame rate.
                float before=Mathf.Max(0,swordLandingAge-dt);
                float distance=landingForwardSpeed*(Mathf.Exp(-before*20)-Mathf.Exp(-swordLandingAge*20))/20;
                if(distance>0)motor.Move(swordHeading*distance);
                return true;
            }
            if(Combo==AirStep || IsPlunge(Combo))return true;
            if(Combo==AirPierce)
            {
                // Finish the drive at the same velocity as the free glide.
                float t=Mathf.Clamp01(ActionTime/ThrustDriveEnd);
                float coast=3.6f*ThrustDriveEnd;
                AdvanceSword(swordHeading,AirThrustDistance,Mathf.Lerp(t*t*(3-2*t),t,coast/AirThrustDistance));
                return true;
            }
            if(Combo==AirCross)
            {
                MoveSwordDistance(swordHeading,2.25f,.06f,.56f);
                return true;
            }
            if(IsLowAirMove(Combo))
            {
                MoveSwordDistance(Combo==WallRebound?reboundDirection:swordHeading,Combo==WallRebound?3.2f:Combo==AirFan?.6f:1.2f,.08f,.50f);return true;
            }
            if(Combo==RollThrust)
            {
                MoveRollThrust();return true;
            }
            if(IsExtendedMove(Combo))
            {
                float distance=Combo==GatheredPierce || Combo==GuardNeedle?3.6f:Combo==ThreadPierce?3.6f:Combo==RetreatDraw?2.6f:Combo==RollFlash?1.5f:Combo==WheelFinish || Combo==StormWheel?1.6f:.9f;
                MoveSwordDistance(Combo==RetreatDraw?-swordHeading:swordHeading,distance,.08f,.48f);return true;
            }
            if(IsAerialMove(Combo))return true;
            if(Combo==MoonChase)
            {MoveSwordDistance(swordHeading,4.4f,.10f,.46f);return true;}
            if(Combo==FlowingSweep || Combo==RisingBridge)
            {MoveSwordDistance(swordHeading,Combo==FlowingSweep?1.4f:1.8f,.10f,.48f);return true;}
            if(Combo==6)
            {MoveSwordDistance(-swordHeading,4.2f,.04f,.30f);return true;}
            if(IsSakuraThrust)
            {
                Vector3 before=transform.position;
                var excluded=motor.excludeLayers;
                try
                {
                    // Fighter bodies share a layer. Keep world collision during the thrust.
                    motor.excludeLayers=excluded.value|(1<<gameObject.layer);
                    MoveSwordDistance(swordHeading,Combo==5?6.0f:6.8f,landingSakuraFlow?0:.12f,landingSakuraFlow?.42f:.48f);
                }
                finally{motor.excludeLayers=excluded;}
                TraceSakura(before);
                return true;
            }
            if(Combo==2)
            {MoveSwordDistance(swordHeading,2.65f,.06f,.36f);return true;}
            return false;
        }
        void MoveRollThrust()
        {
            const float distance=4.8f;
            const float launch=.36f;
            float progress=Mathf.Lerp(launch/distance,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,RollThrustDriveEnd,Progress)));
            float step=(progress-swordMotionProgress)*distance;
            swordMotionProgress=progress;
            if(step<=0)return;

            // Only a target whose body intersects the lunge path can shorten it.
            if(chaseTarget && chaseTarget.Alive)
            {
                Vector3 offset=chaseTarget.transform.position-transform.position;
                if(Mathf.Abs(offset.y)<1.2f)
                {
                    offset.y=0;
                    float ahead=Vector3.Dot(offset,swordHeading);
                    float sideSquared=(offset-swordHeading*ahead).sqrMagnitude;
                    float radius=motor.radius+(chaseTarget is TrialEnemy foe?foe.BodyRadius:.28f);
                    if(ahead>0 && sideSquared<radius*radius)
                        step=Mathf.Min(step,Mathf.Max(0,ahead-Mathf.Sqrt(radius*radius-sideSquared)));
                }
            }
            if(step>0)motor.Move(swordHeading*step);
        }

        void MoveSwordDistance(Vector3 heading,float distance,float start,float end)
        {
            AdvanceSword(heading,distance,Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,Progress)));
        }
        bool AssistingFish=>game.QuayDuel && chaseTarget is TrialEnemy fish && fish.Boss && !fish.HumanPhase && !fish.Boss.Diving;

        void AdvanceSword(Vector3 heading,float distance,float progress)
        {
            bool assist=AssistingFish && (chaseTarget.transform.position-transform.position).sqrMagnitude<=5.5f*5.5f;
            float step=Mathf.Max(0,progress-swordMotionProgress)*(distance+(assist?.55f:0));swordMotionProgress=progress;
            if(!IsSakuraThrust && chaseTarget && chaseTarget.Alive && Vector3.Dot(heading,swordHeading)>.8f)
            {
                float body=chaseTarget is TrialEnemy foe?foe.BodyRadius:.28f;
                float gap=Vector3.ProjectOnPlane(chaseTarget.transform.position-transform.position,Vector3.up).magnitude-body-(assist?.78f:1.1f);
                step=Mathf.Min(step,Mathf.Max(0,gap));
            }
            if(step>0)motor.Move(heading*step);
        }

        void TickSwordArts()
        {
            if(IsMartialMove(Combo)){TickMartialArts();return;}
            TickEmpoweredArts();
            TickSwordMotionCues();
            TickComboBlades();
            if(Action==FighterAction.Light && IsAdvancingCut(Combo) && Progress>=ContactBeat(false,Combo)-.11f && (swordMotionCues&64)==0)
            {
                swordMotionCues|=64;
                string sound=Combo==LowReap?"cutDraw":animationRig.HasDualBlades && Combo==CrossDraw?"cutRise":
                    TrialEffects.MoveSoundKey(Combo,false);
                game.Effects.Sound(sound,transform.position,Combo==LowReap?.82f:.90f);
            }
            if(Action==FighterAction.Heavy && GroundHeavy(Combo) && Progress>=ContactBeat(true,Combo)-.12f && (swordMotionCues&64)==0)
            {
                swordMotionCues|=64;
                game.Effects.MoveSound(Combo,true,transform.position);
            }
            if(FlameStrike && swordEmissions==0)
            {
                swordEmissions++;
                struck.Clear();
                game.Effects.Sound("cutHeavy",transform.position);
            }
            if(Combo==DoubleFang)
            {
                // Two separate contact beats; defensive cancellation preserves only completed cuts.
                while(swordEmissions<2 && Progress>=.24f+swordEmissions*.35f)
                {
                    if(swordEmissions==1)
                    {
                        lightImpactPlayed=false;
                        game.Effects.Sound("cutHeavy",transform.position,.91f);
                    }
                    swordEmissions++;
                    game.Effects.Afterimage(this);
                    struck.Clear();
                    SwordSegment(swordStart+Vector3.up,transform.position+swordHeading*2.05f+Vector3.up,.55f,39,25,struck);
                }
            }
            if((Combo==RollFlash || Combo==GuardBloom) && Progress>=.30f && swordEmissions==0)
            {
                swordEmissions++;
                EmitSwordCue(Combo==RollFlash?TrialCombatCue.RollFlash:TrialCombatCue.WeaveSigil,transform.position+Vector3.up,swordHeading,transform.position,Combo==RollFlash?1:3);
            }
            if(IsAirBlade(Combo) && Progress>=.30f && swordEmissions==0)
            {
                swordEmissions++;
                Vector3 origin=transform.position+Vector3.up*.95f+transform.forward*.6f;
                // Aim toward the target's torso from the actual airborne launch point.
                var target=Locked?LockTarget:null;
                Vector3 aim=target?target.transform.position+Vector3.up-origin:transform.forward-Vector3.up*.22f;
                if(Vector3.Angle(transform.forward,Vector3.ProjectOnPlane(aim,Vector3.up))>65)aim=transform.forward-Vector3.up*.22f;
                LaunchSword(TrialCombatCue.CrimsonBlade,origin,aim.normalized,35,20);
            }
            if(Combo==6)
            {
                while(swordEmissions<3 && Progress>=.36f+swordEmissions*.14f)
                {
                    float spread=(swordEmissions-1)*9;
                    swordEmissions++;
                    LaunchSword(TrialCombatCue.MoonBlade,transform.position+Vector3.up+transform.forward*.6f,Quaternion.AngleAxis(spread,Vector3.up)*transform.forward,28,25);
                }
            }
            if(IsSakuraThrust && Progress>=.48f && swordEmissions==0)
            {
                swordEmissions++;
                Vector3 from=swordStart+Vector3.up,to=transform.position+Vector3.up;
                SwordSegment(from,to,1.35f,24,20,new HashSet<TrialFighter>(),finisherMoveId:swordMoveId);
                EmitSwordCue(TrialCombatCue.SakuraScatter,from,swordHeading,to,1);
            }
            if(IsDive(Combo) && !swordLanded && (swordGroundContact || motor.isGrounded) && verticalSpeed<=0)
            {
                ConfirmSwordLanding();
                Vector3 centre=transform.position+Vector3.up*.12f;
                if(IsPlunge(Combo))EmitSwordCue(TrialCombatCue.SwordLanding,transform.position,swordHeading,transform.position,
                    Combo==20?2:Combo);
                else EmitCombat(TrialCombatCue.SandImpact,centre);
                SwordArea(centre,3.1f,IsPlunge(Combo)?72:60,60,true);
                if(Combo!=AirSandDive)return;
                for(int i=0;i<12;i++)
                {
                    Vector3 direction=Quaternion.AngleAxis(i*30,Vector3.up)*transform.forward;
                    LaunchSword(TrialCombatCue.BlueSand,centre+Vector3.up*.4f,direction,12,10);
                }
            }
        }

        void TickComboBlades()
        {
            if(Combo!=AerialCascade && Combo!=GuardBloom && Combo!=AirFan && Combo!=MoonChase)return;
            int count=Combo==MoonChase?1:3;
            while(comboBladeEmissions<count && Progress>=(count==3?.20f:.32f)+comboBladeEmissions*(count==3?.22f:.30f))
            {
                int index=comboBladeEmissions++;
                float yaw=Combo==GuardBloom?(index-1)*16:0;
                Vector3 direction=Quaternion.AngleAxis(yaw,Vector3.up)*swordHeading;
                Vector3 origin=transform.position+Vector3.up+direction*.65f;
                var target=Locked?LockTarget:null;
                if(target && Combo!=GuardBloom)
                {
                    Vector3 aim=target.transform.position+Vector3.up-origin;
                    if(Vector3.Angle(direction,Vector3.ProjectOnPlane(aim,Vector3.up))<60)direction=aim.normalized;
                }
                else if(IsLowAirMove(Combo))direction=(direction-Vector3.up*.23f).normalized;
                LaunchSword(TrialCombatCue.CrimsonBlade,origin,direction,Combo==AerialCascade || Combo==AirFan?14:18,12);
            }
        }

        void TickSwordMotionCues()
        {
            bool leap=Combo==AirStep || Combo==WallRebound || Combo==3 || Combo==13 || Combo==17 || Combo==DodgeDragon;
            if(leap && Progress>=.06f && (swordMotionCues&1)==0)
            {
                swordMotionCues|=1;
                EmitSwordCue(TrialCombatCue.SwordLeap,swordStart+Vector3.up*.06f,swordHeading,transform.position,1);
            }
            bool descending=IsDive(Combo) && Progress>=.10f || (Combo==13 || Combo==17) && Progress>=.48f || Combo==DodgeDragon && !dodgeDragonLanded && verticalSpeed<0;
            if(descending && (swordMotionCues&4)==0)
            {
                swordMotionCues|=4;
                Vector3 floor=transform.position;
                if(Physics.Raycast(transform.position+Vector3.up*.1f,Vector3.down,out var hit,12,1,QueryTriggerInteraction.Ignore))floor=hit.point;
                EmitSwordCue(TrialCombatCue.SwordDescent,transform.position+Vector3.up*1.1f,swordHeading,floor,Combo==AirSandDive?1.15f:1);
            }
            bool landed=(Combo==13 || Combo==17) && Progress>=.72f || Combo==DodgeDragon && dodgeDragonLanded;
            if(landed && (swordMotionCues&8)==0)
            {
                swordMotionCues|=8;
                EmitSwordCue(TrialCombatCue.SwordLanding,transform.position+Vector3.up*.06f,swordHeading,transform.position,1);
            }
        }

        void SwordSegment(Vector3 from,Vector3 to,float radius,float damage,float posture,HashSet<TrialFighter> hits,bool flowing=false,int? lightMove=null,int? finisherMoveId=null,float thunderPower=-1)
        {
            var strike=game.Strike(this).Segment(from,to,radius+.24f);
            foreach(var enemy in game.Opponents(this))
            {
                if(!enemy || !enemy.Alive || hits.Contains(enemy))continue;
                Vector3 torso=enemy.transform.position+Vector3.up;
                if(!strike.Hits(enemy) || Physics.Linecast(from,torso,1,QueryTriggerInteraction.Ignore))continue;
                hits.Add(enemy);
                if(SwordDamage(enemy,damage,posture,false,flowing,lightMove,finisherMoveId,unblockable:thunderPower>=0) && thunderPower>=0)
                    ConductThunder(enemy,hits,thunderPower);
            }
        }

        void LaunchSword(TrialCombatCue cue,Vector3 point,Vector3 direction,float damage,float posture)
        {
            if(swordFlights.Count>=48)return;
            swordFlights.Add(new SwordFlight{point=point,direction=direction,remaining=TrialSwordFlight.Lifetime(cue),cue=cue,damage=damage,posture=posture,lightMove=CurrentLightMove});
            if(Mirror.NetworkServer.active)TrialNetworkManager.Current.BroadcastSwordCombat(this,cue,point,direction,Vector3.zero,0,SwordStyle);
            else game.Effects.PlayCombat(new TrialCombatEvent{cue=cue,position=point,forward=direction,style=SwordStyle},this==game.Player);
        }
        void TickSwordProjectiles(float dt)
        {
            if(dt<=0 || swordFlights.Count==0)return;
            for(int i=swordFlights.Count-1;i>=0;i--)
            {
                var flight=swordFlights[i];
                Vector3 from=flight.point;
                float radius=TrialSwordFlight.Radius(flight.cue);
                float travel=TrialSwordFlight.Speed(flight.cue)*Mathf.Min(dt,flight.remaining);
                bool wall=Physics.SphereCast(from,radius,flight.direction,out var contact,travel,1,QueryTriggerInteraction.Ignore);
                Vector3 to=from+flight.direction*(wall?contact.distance:travel);
                var strike=game.Strike(this).Segment(from,to,radius+.24f);
                foreach(var enemy in game.Opponents(this))
                {
                    if(!enemy || !enemy.Alive || flight.hits.Contains(enemy))continue;
                    Vector3 torso=enemy.transform.position+Vector3.up;
                    if(!strike.Hits(enemy))continue;
                    if(Physics.Linecast(from,torso,1,QueryTriggerInteraction.Ignore))continue;
                    flight.hits.Add(enemy);SwordDamage(enemy,flight.damage,flight.posture,false,lightMove:flight.lightMove);
                }
                flight.point=to;flight.remaining-=dt;
                if(wall || flight.remaining<=0)swordFlights.RemoveAt(i);
            }
        }
        void SwordArea(Vector3 point,float radius,float damage,float posture,bool finish)
        {
            var strike=game.Strike(this).Ball(point,radius);
            foreach(var enemy in game.Opponents(this))
            {
                if(!enemy || !enemy.Alive)continue;
                Vector3 torso=enemy.transform.position+Vector3.up;
                if(!strike.Hits(enemy) || Physics.Linecast(point,torso,1,QueryTriggerInteraction.Ignore))continue;
                SwordDamage(enemy,damage,posture,finish);
            }
        }
        bool IsSecondaryLightContact(int lightMove)
        {
            // A late projectile keeps its damage, but cannot pause another move.
            if(lightMove==0)return false;
            if(lightMove!=CurrentLightMove || lightImpactPlayed)return true;
            lightImpactPlayed=true;
            return false;
        }
        bool TryFinishGuard(TrialFighter target,int finisherMoveId)
        {
            if(target is not TrialEnemy guard || guard.IsBoss || guard.Alive)return false;
            guard.SeverHead();
            bool currentMove=finisherMoveId==swordMoveId;
            guard.HoldCombat(.12f);
            // A lingering throw can sever another guard without stopping the next move.
            bool contactOnly=!currentMove || guardFinishPaused;
            if(!contactOnly)
            {
                guardFinishPaused=true;lightImpactPlayed=true;
                HoldCombat(.11f);
            }
            EmitCombat(TrialCombatCue.Kill,guard.transform.position+Vector3.up,contactOnly);
            return true;
        }
        bool SwordDamage(TrialFighter enemy,float damage,float posture,bool finish,bool flowing=false,int? lightMove=null,int? finisherMoveId=null,bool unblockable=false,float hitStamina=HitStamina)
        {
            if(!enemy.ReceiveHit(this,damage*(Boon==TrialBoon.Edge?1.12f:1),posture*(Boon==TrialBoon.Breaker?1.15f:1),unblockable))return false;
            RestoreCombatStamina(enemy.Alive?hitStamina:KillStamina);
            if(finisherMoveId.HasValue && TryFinishGuard(enemy,finisherMoveId.Value))return true;
            flowing|=SwordGuardReturning;
            bool contactOnly=!flowing && IsSecondaryLightContact(lightMove??CurrentLightMove);
            float stop=finish?.052f:Combo==DoubleFang && swordEmissions==2 && !lightMove.HasValue?.032f:.012f;
            if(!flowing && !contactOnly)HoldCombat(stop);
            if(!(enemy is TrialEnemy boss && (boss.ResolveActive || boss.HumanPhase && boss.MaintainsInitiativeAgainst(this))))enemy.HoldCombat(finish?.085f:.038f);
            EmitCombat(flowing?TrialCombatCue.SwordFlowHit:!enemy.Alive?TrialCombatCue.Kill:finish?TrialCombatCue.FinisherHit:TrialCombatCue.Hit,enemy.transform.position+Vector3.up,contactOnly,stop);
            return true;
        }
    }

    // Presentation and host collision share flight dimensions and lifetime.
    public static class TrialSwordFlight
    {
        public static float Speed(TrialCombatCue cue)=>cue==TrialCombatCue.BlueSand?11:cue==TrialCombatCue.MoonBlade?17:22;
        public static float Radius(TrialCombatCue cue)=>cue==TrialCombatCue.BlueSand?.18f:cue==TrialCombatCue.MoonBlade?.72f:.65f;
        public static float Lifetime(TrialCombatCue cue)=>cue==TrialCombatCue.BlueSand?.65f:1.1f;
    }
}
