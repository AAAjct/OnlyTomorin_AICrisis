using UnityEngine;

namespace TomorinTrial
{
    public sealed partial class TrialPlayer
    {
        const float DodgeCooldown=.65f;
        const float DodgeFollowupGrace=.12f;
        const float DodgeCarryDuration=.075f;
        public const float DodgeLightLinkTime=.11f;
        const float DodgeLightChordWindow=.08f;
        const float RollThrustDriveEnd=.28f;
        internal const float DodgeInvulnerabilityEnd=.32f;
        float rollThrustEvasionTime;
        internal bool RollThrustEvading=>Action==FighterAction.Light && Combo==RollThrust && ActionTime<rollThrustEvasionTime;
        float DodgeCarryWindow=>Combo==SpiralSword?.18f:DodgeCarryDuration;
        float dodgeLinkRemaining,dodgeCarryRemaining;
        float nextDodgeAt;
        Vector3 dodgeCarryVelocity;
        Vector2 bufferedDodgeMove;
        bool dodgeGuardQueued;
        bool guardWasHeld,guardPressedThisTick;
        internal float DodgeSafeStart=>TerraceRules?.04f:.025f;
        internal float DodgeSafeEnd=>TerraceRules && Combo!=ParryDodge?.23f:DodgeInvulnerabilityEnd;
        const float StepDuration=.50f;
        Vector3 DodgeVelocityAt(float progress)
        {
            // Keep the spinning attack's timing and range separate from the step.
            if(Combo==7)return dodgeDirection*Mathf.Lerp(TerraceRules?9.6f:13.2f,1.8f,Mathf.SmoothStep(0,1,progress))
                *((TerraceRules?.43f:.44f)/ActionDuration);
            float distance=TerraceRules?3.2f:4.2f;
            // Both terms integrate to one. Push off quickly, then coast into the plant.
            float t=Mathf.Clamp01(progress),remaining=1-t;
            float speed=.35f*2*remaining+.65f*20*t*remaining*remaining*remaining;
            return dodgeDirection*(distance/StepDuration)*(Combo==ParryDodge?2:1)*speed;
        }
        float perfectDodgeActionTime,perfectGhostUntil;
        float nextPerfectGhostAt;
        Vector3 perfectGhostPosition;
        float PerfectDodgeSpeed=>perfectDodgeAwarded?1+1.2f*(1-Mathf.Clamp01((ActionTime-perfectDodgeActionTime)/.115f)):1;
        float DodgeLightLinkAge=>perfectDodgeAwarded
            ?Mathf.Max(.07f,perfectDodgeActionTime+.025f):BasicAttacksOnly?.24f:DodgeLightLinkTime;

        internal void ShowPerfectDodge(Vector3 contact)
        {
            perfectGhostPosition=contact;
            game.Effects.PerfectDodgeAfterimage(this,contact-transform.position,true);
            nextPerfectGhostAt=Time.unscaledTime+.055f;
            perfectGhostUntil=Time.unscaledTime+.62f;
        }

        internal void SamplePerfectDodgeTrail()
        {
            if(Time.unscaledTime>=perfectGhostUntil)return;
            if(!Alive || game.HasResult){ClearPerfectDodgeTrail();return;}
            bool driving=Action==FighterAction.Light && (Combo==RollThrust && Progress<=RollThrustDriveEnd
                || Combo==BlinkHorizontalSlash && Progress<=BlinkSlashDriveEnd);
            if(Action!=FighterAction.Dodge && !driving)
            {
                // The combat cue can reach a peer just before its dodge snapshot.
                if(Time.unscaledTime>=nextPerfectGhostAt)ClearPerfectDodgeTrail();
                return;
            }

            if(Time.unscaledTime<nextPerfectGhostAt)return;
            var position=transform.position;
            float distanceSq=(position-perfectGhostPosition).sqrMagnitude;
            if(distanceSq>16f){ClearPerfectDodgeTrail();return;}
            const float spacing=.62f;
            if(distanceSq<spacing*spacing)return;
            game.Effects.PerfectDodgeAfterimage(this,Vector3.zero,false);
            perfectGhostPosition=position;
            nextPerfectGhostAt=Time.unscaledTime+(Application.isMobilePlatform || TrialGraphicsBudget.Performance?.085f:.055f);
        }

        void ClearPerfectDodgeTrail(){perfectGhostUntil=0;}

        bool CanLinkDodgeAttack=>Action==FighterAction.Dodge || Action==FighterAction.Free && dodgeLinkRemaining>0 && !Guarding && !weavePending && !airborneCombo;
        int DodgeBranch(bool heavy)
        {
            var facing=Locked?Vector3.ProjectOnPlane(LockTarget.transform.position-transform.position,Vector3.up).normalized:transform.forward;
            float forward=Vector3.Dot(dodgeDirection,facing);
            if(forward<-.55f)return heavy?GatheredPierce:RollThrust;
            if(forward>.55f)return heavy?RollFlash:HiltStrike;
            return heavy?FlowingSweep:OrbitCut;
        }
        void BufferDodge(TrialInput input)
        {
            bufferedDodge=Time.time;
            bufferedDodgeOrder=++combatInputOrder;
            bufferedDodgeMove=input.Move;
        }
        void TickDodgeLink(float dt){dodgeLinkRemaining=Mathf.Max(0,dodgeLinkRemaining-dt);}
        void CarryDodgeIntoAttack(Vector3 velocity)
        {
            // Grounded roll derivatives and landing pursuit inherit momentum.
            // Teleport and aerial follow-ups retain their authored displacement.
            if(Combo!=RollFlash && Combo!=SpiralSword && Combo!=SakuraFollowup)return;
            dodgeCarryVelocity=Vector3.ClampMagnitude(velocity,10);
            dodgeCarryRemaining=DodgeCarryWindow;
        }
        void TickDodgeCarry(float dt)
        {
            if(dodgeCarryRemaining<=0)return;
            float before=dodgeCarryRemaining;
            dodgeCarryRemaining=Mathf.Max(0,before-dt);
            // Integrate a linearly fading velocity, independent of the frame rate.
            float distanceTime=(before*before-dodgeCarryRemaining*dodgeCarryRemaining)/(2*DodgeCarryWindow);
            motor.Move(dodgeCarryVelocity*distanceTime);
        }
        void ClearDodgeLink(){dodgeLinkRemaining=dodgeCarryRemaining=rollThrustEvasionTime=0;dodgeCarryVelocity=Vector3.zero;dodgeGuardQueued=false;}
    }
}
