using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialPlayer
    {
        public byte SwordStyle=>Combo switch
        {
            ParryMirror or SwordRecallCut or SwordRecallRise=>3,ParryAscend=>0,
            HiltStrike or ElbowBreak or SheathTurn=>3,
            LoftingDraw or HeelTurn or LowVault or VaultSweep=>2,
            AerialCascade or ScissorKick or CloudRake=>1,OrbitCut=>4,FallingDraw=>5,
            6 or RollFlash or ThunderDragon=>0,
            AirStep or AirCross or AirFan or AirPierce or WallRebound or MoonChase or 2=>1,
            CrossDraw or LowReap or RisingBridge or 0=>2,
            GatheredPierce or GuardNeedle or WheelFinish or 17 or 19=>3,
            AirWheel or GuardBloom or SpiralSword or FlowingSweep=>4,
            StormWheel or RetreatDraw or ThreadPierce or DoubleFang=>5,
            _=>1
        };
        const float GuardComboWindup=.14f;
        float weaveUntil,weaveAge;
        bool attackGuardLatch,weavePending,weaveHeavy,startingGuardCombo;
        int weaveFrom,directionalArt;
        Vector3 weaveStep;
        Vector2 guardStick;
        bool guardBuffered;
        internal float WeaveLean=>!weavePending?0:directionalArt==LowReap?1:directionalArt==CrossDraw?-1:0;
        // Guard catches the recovery. A fresh attack chooses the riposte.
        public static int GuardComboMove(bool heavy,int from,bool air)
        {
            if(air)return AirPierce;
            if(from==RollFlash)return OrbitCut;
            return heavy?HiltStrike:GuardNeedle;
        }
        public int GuardFollowupMove=>directionalArt!=0?directionalArt:GuardComboMove(weaveHeavy,weaveFrom,airborneCombo);
        int GuardHeavyMove=>airborneCombo?FallingDraw:weaveHeavy?SpiralSword:StormWheel;
        void BeginWeaveGuard(Vector2 stick)
        {
            if(BasicAttacksOnly || game.Level==TrialLevel.Anon || TerraceIncomingBlade)
            {
                ClearDodgeLink();ClearAttackInputs(false);chainUntil=weaveUntil=0;weavePending=false;
                attackGuardLatch=true;PlanarVelocity=Vector3.zero;
                Begin(FighterAction.Free,0);Guarding=true;GuardAge=0;
                terraceGuardQueued=false;
                var boss=TerraceOpponent;
                if(boss)Turn(boss.transform.position-transform.position,360,1);
                return;
            }
            bool fromDodge=Action==FighterAction.Dodge || Action==FighterAction.Free && dodgeLinkRemaining>0;
            weaveFrom=fromDodge?RollFlash:Combo;
            weaveHeavy=!fromDodge && (Action==FighterAction.Heavy || Action==FighterAction.Free && chainHeavy);
            directionalArt=0;weaveStep=Vector3.zero;
            if(!fromDodge && !IsAerialMove(weaveFrom) && !ParryEmpowered && stick.sqrMagnitude>.36f)
            {
                if(Mathf.Abs(stick.x)>Mathf.Abs(stick.y))
                {
                    directionalArt=stick.x<0?CrossDraw:LowReap;
                    weaveStep=transform.right*(Mathf.Sign(stick.x)*1.18f)+transform.forward*.22f;
                }
                else
                {
                    directionalArt=stick.y<0?RetreatDraw:HiltStrike;
                    if(stick.y>0)weaveStep=transform.forward*.65f;
                }
            }
            ClearDodgeLink();ClearAttackInputs();chainUntil=0;weaveUntil=Time.time+.48f;weaveAge=0;weavePending=true;
            attackGuardLatch=true;PlanarVelocity=Vector3.zero;
            Begin(FighterAction.Free,0);Guarding=true;GuardAge=0;
        }
        bool TickGuardCombo(float dt,TrialInput input)
        {
            if(!weavePending)return false;
            if(ParryEmpowered || ParryDodgeFollowup || input.Heal || Guarding && TerraceIncomingBlade || Time.time>=weaveUntil)
            {weavePending=false;weaveUntil=0;return false;}
            float before=Mathf.SmoothStep(0,1,weaveAge/GuardComboWindup);
            weaveAge+=dt;
            if(weaveStep.sqrMagnitude>0)
                motor.Move(weaveStep*(Mathf.SmoothStep(0,1,weaveAge/GuardComboWindup)-before));
            if(weaveAge<GuardComboWindup)return true;
            if(attackInputs.Count==0)return false;
            bool heavy=AttackQueued(true);
            int move=heavy?GuardHeavyMove:GuardFollowupMove;
            startingGuardCombo=true;
            try
            {
                if(StartAttack(heavy,move)){ConsumeAttackInput();weavePending=false;}
            }
            finally{startingGuardCombo=false;}
            return true;
        }
        void TrackSwordTarget(float dt)
        {
            bool attacking=Action==FighterAction.Light || Action==FighterAction.Heavy;
            if(!attacking || Combo==DoubleFang || SwordGuardReturning || Combo==ThunderDragon || Combo==SpiralSword || Combo==RollThrust || Combo==BlinkHorizontalSlash || Combo==MirrorPrismStrike || IsDive(Combo) || IsSakuraThrust && guardFinishPaused)return;
            if(Locked)chaseTarget=LockTarget;
            if(!chaseTarget)return;
            Vector3 offset=Vector3.ProjectOnPlane(chaseTarget.transform.position-transform.position,Vector3.up);
            if(!Locked && Vector3.Dot(transform.forward,offset.normalized)<(AssistingFish?.05f:.5f)){chaseTarget=null;return;}
            if(offset.sqrMagnitude<.16f || Physics.Linecast(transform.position+Vector3.up,chaseTarget.transform.position+Vector3.up,1,QueryTriggerInteraction.Ignore))return;
            // Follow through the contact phase, then commit to recovery; don't snap across targets.
            if(Progress<.62f)
            {
                Turn(offset,1260,dt);
                swordHeading=Vector3.RotateTowards(swordHeading,offset.normalized,Mathf.Deg2Rad*1080*dt,0).normalized;
            }
        }
    }
}
