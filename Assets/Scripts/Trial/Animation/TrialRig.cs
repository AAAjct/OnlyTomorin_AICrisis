using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    // Authored motion on Tomorin's actual generic skeleton. IK makes the sword hand independent
    // of the FBX's unusual centimetre scale and bone roll; damage never relies on animation events.
    public sealed partial class TrialRig : MonoBehaviour
    {
        public Transform RightHand { get; private set; }
        TrialFighter fighter;
        Transform flask;
        internal const float FlaskLipHeight=.135f;
        Transform faceMask;
        Vector3 mouthOffset,maskedMouthOffset;
        Transform model, spine, head, leftLeg, rightLeg, leftFoot, rightFoot;
        Transform rightArm,rightElbow,leftArm,leftElbow,leftHand,weapon,offhandWeapon;
        Transform[] bones;
        Quaternion[] bindRotations;
        Quaternion[] previousRotations;
        Quaternion[] transitionRotations;
        TrialPlayer player;
        Vector3 modelOrigin;
        Quaternion modelRotation;
        float phase;
        float deathPoseTime;
        FighterAction renderedAction;
        int renderedCombo;
        float renderedTime,transitionAge;
        bool hasRenderedPose,renderingTransition;
        Vector3 transitionHand,transitionOffhand,transitionRoot;
        Quaternion transitionSword,transitionRotation;
        const float TransitionDuration=.11f;
        float activeTransitionDuration=TransitionDuration;
        bool responsiveTransition,renderedGuard,swordArms;
        Vector3 posedHand,posedOffhand;
        Vector3 posedRightHint,posedLeftHint;
        Transform hat;
        Quaternion hatRest,hatAxes;
        Vector3 lastBladeTip;
        Vector2 hatTilt,hatVelocity;
        bool hasBladeSample;

        public void Initialize(TrialFighter owner,Transform visual)
        {
            fighter=owner;player=owner as TrialPlayer;model=visual;modelOrigin=model.localPosition;modelRotation=model.localRotation;
            var list=new List<Transform>();
            foreach(var t in visual.GetComponentsInChildren<Transform>(true)) if(t!=visual && t.name!="RovingHat") list.Add(t);
            bones=list.ToArray();bindRotations=new Quaternion[bones.Length];previousRotations=new Quaternion[bones.Length];transitionRotations=new Quaternion[bones.Length];
            for(int i=0;i<bones.Length;i++) bindRotations[i]=bones[i].localRotation;
            spine=Find("spine_01_x");head=Find("head_x");
            hat=head?head.Find("RovingHat"):null;
            if(head)
            {
                faceMask=head.Find("RovingMask");
                // Tomorin's lips in the normalized bind pose, with clearance for the mask.
                mouthOffset=head.InverseTransformPoint(transform.TransformPoint(new Vector3(0,1.09f,.26f)));
                maskedMouthOffset=head.InverseTransformPoint(transform.TransformPoint(new Vector3(0,1.09f,.30f)));
            }
            if(hat)
            {
                hatRest=hat.localRotation;
                hatAxes=Quaternion.Inverse(hat.rotation)*model.rotation;
                if(player && hat.gameObject.activeSelf && Application.isPlaying)PrepareTassel();
            }
            leftLeg=Find("leftthigh");rightLeg=Find("rightthigh");leftFoot=Find("leftfoot");rightFoot=Find("rightfoot");
            rightArm=Find("arm_stretch_r");rightElbow=Find("forearm_stretch_r");RightHand=Find("hand_r");
            leftArm=Find("arm_stretch_l");leftElbow=Find("forearm_stretch_l");leftHand=Find("hand_l");
            if(hat)CacheRelaxedFlippers();
        }
        Transform Find(string boneName)
        {
            foreach(var t in bones) if(t.name==boneName) return t;
            return null;
        }
        public void SetOffhand(Transform sword)
        {
            offhandWeapon=sword;
            if(sword)
            {
                sword.SetParent(leftHand,true);
                if(!backSheaths)MountSheaths();
            }
            if(backSheaths)backSheaths.gameObject.SetActive(sword);
        }

        public void SetWeapon(Transform sword)
        {
            weapon=sword;
            if(player && sword && !cutMesh)CreateCut();
        }
        public void SetFlask(Transform value){flask=value;}
        Vector3 lastTerracePosePosition;
        float terraceSlide;
        bool jumpLanding;
        enum Takeoff { Idle, Walk, Run, Roll }
        Takeoff takeoff;
        bool wasSprinting;
        void LateUpdate()
        {
            if(fighter is TrialEnemy held && held.Frozen && held.Alive)return;
            if(fighter==null)return;
            // Present the contact frame once before holding it, even when the hit crossed a frame boundary.
            if(fighter.CombatFrozen && (!player || renderedTime==fighter.ActionTime && renderedAction==fighter.Action && renderedCombo==fighter.Combo
                && (renderedGuard || !fighter.Guarding && player.Clash<=0)))return;
            if(Time.deltaTime<=0)return;
            if(player && player.TerraceRules)
            {
                Vector3 displacement=TrialChampion.Planar(transform.position-lastTerracePosePosition);
                lastTerracePosePosition=transform.position;
                float slide=fighter.Action==FighterAction.Stagger && displacement.sqrMagnitude<1
                    ?Mathf.Clamp01(displacement.magnitude/(Time.deltaTime*4.2f)):0;
                terraceSlide=Mathf.MoveTowards(terraceSlide,slide,Time.deltaTime*18);
            }
            float gaitSpeed=scabbard || offhandWeapon?Mathf.Lerp(6.8f,13.3f,Mathf.InverseLerp(.55f,1.6f,fighter.MoveBlend))
                :Mathf.Lerp(8.8f,12.8f,Mathf.InverseLerp(.5f,1.6f,fighter.MoveBlend));
            phase=Mathf.Repeat(phase+Time.deltaTime*gaitSpeed*Mathf.Clamp01(fighter.MoveBlend*2),2*Mathf.PI);
            if(player)idlePhase=Mathf.Repeat(idlePhase+Time.deltaTime*(2*Mathf.PI/IdleCycleDuration),2*Mathf.PI);
            deathPoseTime=fighter.Action==FighterAction.Dead?deathPoseTime+Time.deltaTime:0;
            bool guardPose=player && fighter.Action==FighterAction.Free && (fighter.Guarding || player.Clash>0);
            bool changed=guardPose!=renderedGuard || renderedAction!=fighter.Action || renderedCombo!=fighter.Combo || fighter.ActionTime<renderedTime;
            renderedGuard=guardPose;
            if(changed && player && fighter.Action==FighterAction.Light)
                takeoff=renderedAction==FighterAction.Dodge && renderedCombo!=TrialPlayer.SwordStep?Takeoff.Roll:
                    wasSprinting || fighter.MoveBlend>1.1f?Takeoff.Run:fighter.MoveBlend>.08f?Takeoff.Walk:Takeoff.Idle;
            wasSprinting=player && player.Sprinting;
            if(scabbard || offhandWeapon)TickScabbard(Time.deltaTime);
            // A blend needs a captured source pose. The first idle frame has none.
            if(!hasRenderedPose)transitionAge=activeTransitionDuration;
            else if(changed)
            {
                jumpLanding=player && renderedAction==FighterAction.Light && renderedCombo==TrialPlayer.AirStep && fighter.Action==FighterAction.Free;
                bool attacking=fighter.Action==FighterAction.Light || fighter.Action==FighterAction.Heavy;
                bool landingLink=TrialPlayer.IsDive(fighter.Combo) && TrialPlayer.IsAirVolleyFinisher(renderedCombo)
                    || fighter.Combo==TrialPlayer.SakuraFollowup && (TrialPlayer.IsDive(renderedCombo) || TrialPlayer.IsAirVolleyFinisher(renderedCombo));
                bool groundChain=player && attacking && (renderedAction==FighterAction.Light || renderedAction==FighterAction.Heavy)
                    && !TrialPlayer.IsAerialMove(renderedCombo) && !TrialPlayer.IsAerialMove(fighter.Combo);
                responsiveTransition=attacking && (player && fighter.Combo==0 || groundChain || landingLink || renderedAction==FighterAction.Dodge || fighter.Combo==TrialPlayer.RollThrust || fighter.Combo==TrialPlayer.RollFlash || fighter.Combo==TrialPlayer.SpiralSword || fighter.Combo==TrialPlayer.SwordGuardReturn);
                if(IsJump(fighter.Action,fighter.Combo))responsiveTransition=false;
                bool linkedDance=offhandWeapon && groundChain && (fighter.Action==FighterAction.Heavy
                    ?TrialPlayer.GroundHeavy(fighter.Combo):TrialPlayer.GroundLight(fighter.Combo));
                bool airLink=player && attacking && (TrialPlayer.IsPlunge(fighter.Combo) || fighter.Combo is TrialPlayer.AirCross or TrialPlayer.AirWheel or TrialPlayer.AirPierce);
                activeTransitionDuration=guardPose?.068f:fighter.Action==FighterAction.Dodge?.065f:jumpLanding?.17f:airLink?(fighter.Combo==TrialPlayer.AirPierce?.044f:.065f):IsJump(fighter.Action,fighter.Combo) && takeoff==Takeoff.Roll?.15f:
                    linkedDance?(fighter.Action==FighterAction.Heavy?.115f:renderedAction==FighterAction.Heavy?.082f:.075f):
                    groundChain && renderedCombo is (TrialPlayer.DoubleFang or TrialPlayer.GuardCleave)?.095f:
                    groundChain?.06f:responsiveTransition?.075f:TransitionDuration;
                transitionAge=guardPose && fighter.CombatFrozen?activeTransitionDuration:guardPose || responsiveTransition && !linkedDance?Mathf.Min(Time.deltaTime,.025f):0;
                transitionHand=transform.InverseTransformPoint(RightHand?RightHand.position:weapon?weapon.position:transform.position);
                transitionOffhand=transform.InverseTransformPoint(leftHand?leftHand.position:transform.position);
                transitionSword=Quaternion.Inverse(transform.rotation)*(weapon?weapon.rotation:transform.rotation);
                if(offhandWeapon)transitionEmber=Quaternion.Inverse(transform.rotation)*offhandWeapon.rotation;
                transitionRoot=model.localPosition;transitionRotation=model.localRotation;
                for(int i=0;i<bones.Length;i++)transitionRotations[i]=bones[i].localRotation;
            }
            else transitionAge+=Time.deltaTime;
            renderingTransition=hasRenderedPose && transitionAge<activeTransitionDuration;
            renderedAction=fighter.Action;renderedCombo=fighter.Combo;renderedTime=fighter.ActionTime;
            for(int i=0;i<bones.Length;i++)previousRotations[i]=bones[i].localRotation;
            if(fighter is TrialEnemy enemy && enemy.Champion && enemy.Champion.IsRemnant && enemy.Alive && !enemy.Vulnerable)
            {
                var brain=enemy.Champion;var shape=brain.Move.shape;
                int cut=shape==ChampionShape.Thrust?11:shape==ChampionShape.BladeWave?12:shape==ChampionShape.Stomp?4:shape==ChampionShape.Spiral?2:brain.RemnantCut;
                if(brain.PhasePose>0 && !enemy.Flinching)Pose(FighterAction.Charge,brain.PhasePose,0,0,false,phase);
                else Pose(enemy.Flinching?FighterAction.Stagger:brain.Attacking && !brain.CounterReady && !brain.RemnantFeint?FighterAction.Light:FighterAction.Free,brain.RemnantPose,cut,fighter.MoveBlend,fighter.Guarding || brain.CounterReady,phase);
            }
            else if(player && player.AirVolleyDescending && fighter.Action==FighterAction.Free)
                Pose(FighterAction.Light,.90f,fighter.Combo,0,false,phase);
            else Pose(fighter.Action,fighter.Action==FighterAction.Dead?Mathf.Clamp01(deathPoseTime/1.3f):fighter.Progress,fighter.Combo,fighter.MoveBlend,fighter.Guarding,phase);
            if(player && player.Kicking && rightFoot)player.KickPoint=rightFoot.position+transform.forward*.16f;
            Quaternion posedSwordRotation=weapon?weapon.rotation:Quaternion.identity;
            Quaternion posedEmber=offhandWeapon?offhandWeapon.rotation:Quaternion.identity;
            float blend=1-Mathf.Exp(-((fighter.Action==FighterAction.Light || fighter.Action==FighterAction.Heavy) && fighter.Progress<.55f?48:28)*Time.deltaTime);
            if(renderingTransition || fighter.Action!=FighterAction.Dead)
                for(int i=0;i<bones.Length;i++)bones[i].localRotation=renderingTransition
                    ?Quaternion.Slerp(transitionRotations[i],bones[i].localRotation,Mathf.SmoothStep(0,1,transitionAge/activeTransitionDuration))
                    :Quaternion.Slerp(previousRotations[i],bones[i].localRotation,blend);
            // Body blending changes shoulder positions. Solve the grips again
            // against the already blended hand targets, rather than blending IK twice.
            if(swordArms || drivingScabbardGrip || renderingTransition && responsiveTransition ||
                offhandWeapon && fighter.Action==FighterAction.Light && (TrialPlayer.IsAdvancingCut(fighter.Combo) || fighter.Combo==TrialPlayer.AirPierce))
            {
                var right=transform.TransformPoint(posedHand);
                var left=transform.TransformPoint(posedOffhand);
                if(swordArms)
                {
                    right=LimitGrip(rightArm,rightElbow,RightHand,right);
                    left=LimitGrip(leftArm,leftElbow,leftHand,left);
                }
                SolveArm(rightArm,rightElbow,RightHand,right,posedRightHint);
                SolveArm(leftArm,leftElbow,leftHand,left,posedLeftHint);
            }
            // Bone smoothing changes the final hand position; keep the sword in its grip.
            if(weapon)
            {
                weapon.rotation=posedSwordRotation;
                if(swordGuidedByScabbard)weapon.position=guidedSwordPosition;
                else if(RightHand)weapon.position=RightHand.position;
            }
            if(offhandWeapon)
            {
                GuideBlade(true,posedSwordRotation);
                GuideBlade(false,posedEmber);
            }
            if(player && player.Climbing && player.SwordClimb)
            {
                AimClimbSword(weapon,1,player.Progress);
                if(offhandWeapon && emberSheath<.55f)AimClimbSword(offhandWeapon,-1,player.Progress);
            }
            if(player)ContactScenery(changed);
            if(player && cutMesh)UpdateCut(changed);
            if(fighter.Action==FighterAction.Heal && head && leftHand)
                PoseDrink(fighter.Progress,transform.TransformPoint(posedOffhand),posedLeftHint);
            TickHat(Time.deltaTime);
            if(player)player.SamplePerfectDodgeTrail();
            hasRenderedPose=true;renderingTransition=false;
        }

        Mesh hatMesh;
        Vector3[] hatVertices;
        readonly List<(int index,Vector3 rest,int joint)> tassel=new();
        readonly Vector3[] bends=new Vector3[3],bendSpeeds=new Vector3[3];
        readonly Matrix4x4[] tasselPose=new Matrix4x4[3];
        Vector3 lastKnot;
        // Z is up in the hat mesh. The cord and brass bead share the brim's material.
        static readonly Vector3 knot=new(-.00188f,.00142f,-.00076f);

        void PrepareTassel()
        {
            hatMesh=hat.GetComponent<MeshFilter>().mesh;
            hatMesh.MarkDynamic();
            hatVertices=hatMesh.vertices;
            var uv=hatMesh.uv;
            for(int i=0;i<hatVertices.Length;i++)
            {
                var p=hatVertices[i];
                bool cord=uv[i].y>.89f && uv[i].x>.38f && uv[i].x<.5f;
                if(p.z>-.00086f || !cord && p.z>-.0016f)continue;
                tassel.Add((i,p,p.z>-.00115f?0:p.z>-.0016f?1:2));
            }
            lastKnot=hat.TransformPoint(knot);
        }

        void TickTassel(float dt)
        {
            var at=hat.TransformPoint(knot);
            var travel=at-lastKnot;lastKnot=at;
            var velocity=travel.sqrMagnitude<1?travel/dt:Vector3.zero;
            float t=Time.time;
            float gust=.68f+.34f*Mathf.Sin(t*.83f)+.18f*Mathf.Sin(t*2.3f);
            var wind=new Vector3(gust+.24f*Mathf.Sin(4.1f*t),0,.37f+.21f*Mathf.Sin(2.7f*t));
            var force=hat.InverseTransformDirection(wind*.42f-Vector3.ClampMagnitude(velocity,7)*.12f);
            var rest=new Vector3(0,.5f,-.866f);
            var pivot=knot;
            var offset=Vector3.zero;
            for(int i=0;i<3;i++)
            {
                var target=i==0?force:bends[i-1];
                bends[i]=Vector3.SmoothDamp(bends[i],target,ref bendSpeeds[i],.085f+i*.025f,Mathf.Infinity,dt);
                var bend=Vector3.ProjectOnPlane(bends[i],rest)*(.68f+.46f*i);
                var rotation=Quaternion.FromToRotation(rest,rest+bend);
                tasselPose[i]=Matrix4x4.TRS(pivot+offset,rotation,Vector3.one)*Matrix4x4.Translate(-pivot);
                var step=rest*(i==0?.00024f:.00043f);
                offset+=rotation*step-step;
                pivot+=step;
            }
            foreach(var v in tassel)hatVertices[v.index]=tasselPose[v.joint].MultiplyPoint3x4(v.rest);
            hatMesh.SetVertices(hatVertices);
        }

        void TickHat(float dt)
        {
            if(!hat || !weapon || dt<=0)return;
            Vector3 tip=transform.InverseTransformPoint(weapon.TransformPoint(Vector3.up*.92f));
            Vector3 velocity=hasBladeSample?(tip-lastBladeTip)/dt:Vector3.zero;
            lastBladeTip=tip;
            hasBladeSample=true;
            bool swinging=fighter.Action==FighterAction.Light || fighter.Action==FighterAction.Heavy;
            Vector2 target=swinging
                ?Vector2.ClampMagnitude(new Vector2(-velocity.z-.25f*velocity.y,velocity.x)*.52f,3.2f)
                :Vector2.zero;

            // Analytic damped spring. The brim lags a cut, overshoots slightly and settles.
            const float damping=15f,frequency=24f;
            float fade=Mathf.Exp(-damping*dt);
            float sin=Mathf.Sin(frequency*dt),cos=Mathf.Cos(frequency*dt);
            Vector2 offset=hatTilt-target;
            Vector2 carry=(hatVelocity+damping*offset)/frequency;
            Vector2 wave=offset*cos+carry*sin;
            hatVelocity=(frequency*(carry*cos-offset*sin)-damping*wave)*fade;
            hatTilt=Vector2.ClampMagnitude(target+wave*fade,3.5f);
            hat.localRotation=hatRest*hatAxes*Quaternion.Euler(hatTilt.x,0,hatTilt.y)*Quaternion.Inverse(hatAxes);
            if(hatMesh)TickTassel(dt);
        }

        public void Pose(FighterAction action,float p,int combo,float movement,bool guard,float walkPhase)
        {
            swordGuidedByScabbard=drivingScabbardGrip=false;
            for(int i=0;i<bones.Length;i++) bones[i].localRotation=bindRotations[i];
            model.localPosition=modelOrigin;model.localRotation=modelRotation;
            float gait=Mathf.Sin(walkPhase)*Mathf.Min(1,movement);
            float sprint=Mathf.InverseLerp(.9f,1.6f,movement);
            float breathe=Mathf.Sin(Time.time*2.5f)*.008f;
            float idleWeight=action==FighterAction.Free && !guard && (player || !fighter)
                ?1-Ease(.02f,.26f,movement):0;
            Vector3 hand=new Vector3(.30f,.76f,.26f), offhand=new Vector3(-.25f,.77f,.18f);
            Vector3 swordAngles=new Vector3(8,0,-52);
            Quaternion? swordRotation=null;
            Quaternion? emberRotation=null;
            cuttingBlade=null;
            Quaternion rootTurn=Quaternion.identity;
            Vector3? rootPivot=null;
            float twist=0,lean=movement*6,bank=player? -player.TurnLean*9:0;
            float run=0;
            if((scabbard || offhandWeapon) && (action==FighterAction.Free || action==FighterAction.Heal) && !guard)
            {
                run=Ease(.96f,1.55f,movement);
                SwordLocomotion(movement,walkPhase,run,ref hand,ref offhand,ref swordAngles,ref lean,ref twist,ref bank);
                if(offhandWeapon)
                    emberRotation=Quaternion.Euler(121-run*15+gait*6,-18-run*8,6-gait*3);
            }
            else if(action==FighterAction.Free || action==FighterAction.Heal)
            {
                float stride=Mathf.Lerp(38,61,sprint);
                model.localPosition+=Vector3.up*(Mathf.Abs(Mathf.Cos(walkPhase))*.046f*Mathf.Min(1,movement)+breathe*(1-idleWeight));
                Leg(leftLeg,leftFoot,gait*stride);Leg(rightLeg,rightFoot,-gait*stride);
                offhand=new Vector3(-.24f,.80f+Mathf.Max(0,-gait)*.08f,.20f-gait*.22f);
                hand=new Vector3(.29f,.78f+Mathf.Max(0,gait)*.06f,.23f+gait*.13f);
                twist=-gait*(5+sprint*5);lean=5*movement+sprint*8;
                swordAngles=new Vector3(8+sprint*14+gait*8,0,-43);
                if(guard) {hand=new Vector3(.16f,.96f,.34f);offhand=new Vector3(-.08f,.91f,.32f);swordAngles=new Vector3(12,0,32);lean=3;}
            }
            if(player && (guard || player.Clash>0) && action==FighterAction.Free)
            {
                float brace=Ease(0,.11f,player.GuardAge);
                float shock=Mathf.Sin(Mathf.Abs(player.Clash)*Mathf.PI);
                bool deflect=player.Clash>0;
                float open=deflect?Mathf.Max(shock,.38f*player.Clash):0;
                float recoil=deflect?player.DeflectRecoil*shock:shock;
                hand=new Vector3(.34f+.16f*open,.96f+.08f*brace+.08f*open,.46f-.03f*recoil);
                offhand=new Vector3(-.34f-.10f*open,.91f+.06f*brace-.05f*recoil,.41f-.025f*recoil);
                swordAngles=new Vector3(14+20*open,0,43-55*open);
                emberRotation=Quaternion.Euler(12+20*open,0,-37+47*open);
                lean=4*brace-7*open;twist=-6+23*open-5*recoil;bank=-7*open;
                model.localPosition-=Vector3.forward*(.11f*recoil);
                Leg(leftLeg,leftFoot,-21*brace);
                Leg(rightLeg,rightFoot,16*brace+9*recoil*open);
            }
            if(player && action==FighterAction.Free && player.WeaveLean!=0)
            {
                float side=player.WeaveLean;
                model.localPosition-=Vector3.up*.13f;
                lean=22;bank=-side*23;twist=side*38;
                hand=new Vector3(side*.36f,.74f,.35f);
                offhand=new Vector3(-side*.42f,1.02f,-.12f);
                swordAngles=new Vector3(85,side*64,12);
                Leg(leftLeg,leftFoot,-side*34);Leg(rightLeg,rightFoot,side*34);
            }
            bool powerCut=action==FighterAction.Heavy && TrialPlayer.GroundHeavy(combo);
            bool groundCut=player && (powerCut || action==FighterAction.Light && TrialPlayer.GroundLight(combo));
            bool airCut=player && action==FighterAction.Light && combo is (TrialPlayer.AirCross or TrialPlayer.AirWheel or TrialPlayer.AirPierce);
            bool plunge=player && action==FighterAction.Heavy && combo is TrialPlayer.FrostDive or TrialPlayer.EmberDive or TrialPlayer.TwinDive;
            bool dance=airCut || groundCut || plunge;
            bool jumping=IsJump(action,combo);
            if(dance)
            {
                Dance(combo,powerCut || plunge,p,ref hand,ref offhand,ref swordRotation,ref emberRotation,ref lean,ref twist,ref bank,ref rootTurn);
                rootPivot=Vector3.up*.52f;
                if(combo==TrialPlayer.ChaseRoll)
                {
                    float roll=Ease(.045f,.35f,p);
                    rootTurn*=Quaternion.Euler(360*roll,0,-16*Mathf.Sin(roll*Mathf.PI));
                    rootPivot=Vector3.up*.79f;
                    if(roll>0 && roll<1)
                    {
                        Leg(leftLeg,leftFoot,56*Mathf.Sin(roll*Mathf.PI));
                        Leg(rightLeg,rightFoot,-49*Mathf.Sin(roll*Mathf.PI));
                    }
                }
            }
            else if(player && action==FighterAction.Heavy && combo==20)
            {
                var (right,left)=Score(combo,true);
                float land=player.SwordLandingBlend;
                float drive=Ease(.08f,.37f,p);
                float compress=Mathf.Sin(land*Mathf.PI);
                hand=new Vector3(.46f,1.18f,.18f);
                offhand=new Vector3(-.46f,1.18f,.18f);
                swordRotation=Quaternion.Euler(36,32,0);
                emberRotation=Quaternion.Euler(36,-32,0);
                Trace(right,Mathf.Min(p,.4f),rootTurn,ref hand,ref swordRotation);
                Trace(left,Mathf.Min(p,.4f),rootTurn,ref offhand,ref emberRotation);
                hand=Vector3.Lerp(hand,new Vector3(.54f,.65f,.38f),land);
                offhand=Vector3.Lerp(offhand,new Vector3(-.54f,.65f,.38f),land);
                swordRotation=Quaternion.Slerp(swordRotation.Value,Quaternion.Euler(108,79,0),land);
                emberRotation=Quaternion.Slerp(emberRotation.Value,Quaternion.Euler(108,-79,0),land);
                lean=-11+39*drive+10*compress-11*land;
                twist=26*(1-drive);bank=-14*(1-drive);
                Leg(leftLeg,leftFoot,Mathf.Lerp(-74,-31,drive));
                Leg(rightLeg,rightFoot,Mathf.Lerp(35,24,drive));
                model.localPosition-=Vector3.up*(.21f*compress);
                if(p>.11f && land==0)cuttingBlade=weapon;
            }
            else if(jumping)
            {
                JumpPose(p,out hand,out offhand,out swordRotation,out emberRotation,out lean,out twist,out bank);
            }
            else if(offhandWeapon && (action==FighterAction.Light || action==FighterAction.Heavy) && DualSequence(combo))
            {
                DualPose(combo,action==FighterAction.Heavy,p,ref hand,ref offhand,ref swordRotation,
                    ref emberRotation,ref lean,ref twist,ref bank);
            }
            else if(action==FighterAction.Light || action==FighterAction.Heavy)
            {
                bool heavy=action==FighterAction.Heavy;
                float swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(heavy?.20f:.10f,heavy?.58f:.51f,p));
                float recover=Mathf.SmoothStep(0,1,Mathf.InverseLerp(heavy?.69f:.55f,1,p));
                bool groundedCut=player && (combo==TrialPlayer.EmberReturn || combo==TrialPlayer.CrossDraw || combo==0 || combo==1 || combo==2 || combo==4 || combo==18 || combo==19 || combo==TrialPlayer.WheelFinish || combo==TrialPlayer.LowReap || combo==TrialPlayer.RetreatDraw || combo==TrialPlayer.ThreadPierce);
                if(groundedCut)
                {
                    float contact=heavy?.33f:TrialPlayer.IsAdvancingCut(combo)?.30f:.22f;
                    // Compress the crossing, then let the last quarter of the arc carry the weight.
                    swing=.76f*Ease(contact-.115f,contact+.055f,p)+.24f*Ease(contact+.055f,contact+.21f,p);
                    recover=Ease(combo==19?.76f:heavy?.65f:.57f,1,p);
                }
                if(combo==TrialPlayer.ParryTriple){float beat=Mathf.Repeat(Mathf.Max(0,p-.08f),.22f)/.22f;swing=Mathf.Sin(Mathf.Clamp01(beat)*Mathf.PI);recover=0;}
                if(combo==TrialPlayer.DoubleFang){float beat=Mathf.Clamp01((p-(p<.48f?.08f:.48f))/.27f);swing=Mathf.SmoothStep(0,1,beat);recover=p>.85f?(p-.85f)/.15f:0;}
                if(combo==TrialPlayer.ParryMirror){float beat=Mathf.Clamp01((p-(p<.42f?.08f:.42f))/.27f);swing=Mathf.SmoothStep(0,1,beat);recover=p>.82f?(p-.82f)/.18f:0;}
                if(combo==TrialPlayer.RollFlash){swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.40f,p));recover=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,p));}
                if(combo==TrialPlayer.AirPierce && offhandWeapon)
                {
                    swing=.87f*Ease(.14f,.32f,p)+.13f*Ease(.32f,.48f,p);
                    recover=Ease(.49f,.92f,p);
                }
                if(combo==TrialPlayer.RollThrust)swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.30f,p));
                if(combo==TrialPlayer.BlinkHorizontalSlash || combo==TrialPlayer.MirrorPrismStrike)swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.45f,p));
                if(combo==TrialPlayer.SakuraFollowup && player && player.LandingSakuraFlow)
                    swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.42f,p));
                if(combo==TrialPlayer.SwordGuardReturn){swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.50f,p));recover=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1,p));}
                if(combo==TrialPlayer.SpiralSword){swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.18f,p));recover=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,p));}
                if(combo==TrialPlayer.AirFan || combo==TrialPlayer.AerialCascade){swing=Mathf.Sin(Mathf.Clamp01(Mathf.Repeat(Mathf.Max(0,p-.08f),.22f)/.22f)*Mathf.PI);recover=0;}
                if(combo==TrialPlayer.DodgeDragon){swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.64f,.82f,p));recover=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,1,p));}
                Vector3 windup,finish;
                Vector3 startAngles,endAngles;
                switch(combo)
                {
                    case TrialPlayer.SwordGuardReturn:
                        windup=new Vector3(-.45f,.80f,.10f);finish=new Vector3(.52f,1.10f,.68f);
                        startAngles=new Vector3(95,-100,0);endAngles=new Vector3(85,105,-10);break;
                    case TrialPlayer.SwordRecallCut:
                        windup=new Vector3(.28f,1.18f,.92f);finish=new Vector3(-.48f,.65f,.65f);
                        startAngles=new Vector3(75,80,-25);endAngles=new Vector3(135,-95,25);break;
                    case TrialPlayer.ParryMirror:
                        windup=p<.42f?new Vector3(-.54f,.52f,.16f):new Vector3(.54f,1.48f,.38f);
                        finish=p<.42f?new Vector3(.54f,1.48f,.65f):new Vector3(-.50f,.48f,.68f);
                        startAngles=p<.42f?new Vector3(145,-80,35):new Vector3(20,85,-35);
                        endAngles=p<.42f?new Vector3(20,85,-35):new Vector3(145,-80,35);break;
                    case TrialPlayer.SwordRecallRise:
                    case TrialPlayer.ParryAscend:
                        windup=new Vector3(-.48f,.38f,.16f);finish=new Vector3(.38f,1.70f,.58f);
                        startAngles=new Vector3(155,-100,25);endAngles=new Vector3(-30,80,-30);break;
                    case TrialPlayer.HiltStrike:
                        windup=new Vector3(.18f,1.13f,.42f);finish=new Vector3(.04f,1.20f,.88f);
                        startAngles=new Vector3(-15,0,15);endAngles=new Vector3(-25,0,5);break;
                    case TrialPlayer.ElbowBreak:
                        windup=new Vector3(.45f,.92f,.12f);finish=new Vector3(.26f,1.08f,.48f);
                        startAngles=new Vector3(15,80,-30);endAngles=new Vector3(25,30,-60);break;
                    case TrialPlayer.HeelTurn:
                        windup=new Vector3(.18f,.72f,.20f);finish=new Vector3(-.32f,1.02f,.18f);
                        startAngles=new Vector3(-10,30,-30);endAngles=new Vector3(20,-60,-20);break;
                    case TrialPlayer.LowVault:
                        windup=new Vector3(-.30f,.90f,.12f);finish=new Vector3(.40f,1.38f,.04f);
                        startAngles=new Vector3(20,-45,30);endAngles=new Vector3(-50,60,-35);break;
                    case TrialPlayer.VaultSweep:
                        windup=new Vector3(.50f,1.30f,-.12f);finish=new Vector3(-.54f,.86f,.62f);
                        startAngles=new Vector3(60,120,-35);endAngles=new Vector3(115,-95,25);break;
                    case TrialPlayer.OrbitCut:
                        windup=new Vector3(-.52f,.80f,-.08f);finish=new Vector3(.52f,.98f,.62f);
                        startAngles=new Vector3(85,-140,25);endAngles=new Vector3(100,110,-30);break;
                    case TrialPlayer.FallingDraw:
                        windup=new Vector3(.48f,1.48f,-.08f);finish=new Vector3(-.42f,.44f,.68f);
                        startAngles=new Vector3(-35,75,-15);endAngles=new Vector3(145,-75,20);break;
                    case TrialPlayer.ScissorKick:
                        windup=new Vector3(.26f,1.30f,.04f);finish=new Vector3(-.30f,1.15f,.06f);
                        startAngles=new Vector3(-30,60,20);endAngles=new Vector3(-40,-55,-20);break;
                    case TrialPlayer.SheathTurn:
                        windup=new Vector3(-.32f,.72f,-.15f);finish=new Vector3(.56f,.90f,.70f);
                        startAngles=new Vector3(90,-110,-30);endAngles=new Vector3(90,100,-15);break;
                    case TrialPlayer.LoftingDraw:
                    case TrialPlayer.CloudRake:
                        windup=new Vector3(.22f,1.60f,.15f);finish=new Vector3(-.42f,1.18f,.54f);
                        startAngles=new Vector3(-40,80,-40);endAngles=new Vector3(90,-110,20);break;
                    case TrialPlayer.WallRebound:
                        windup=new Vector3(.28f,.72f,.22f);finish=new Vector3(-.30f,1.28f,.22f);
                        startAngles=new Vector3(35,45,-20);endAngles=new Vector3(-25,-50,25);break;
                    case TrialPlayer.AirCross:
                        windup=new Vector3(-.46f,.60f,.28f);finish=new Vector3(.50f,1.28f,.60f);
                        startAngles=new Vector3(140,-70,30);endAngles=new Vector3(15,80,-40);break;
                    case TrialPlayer.AirWheel:
                        windup=new Vector3(.50f,1.28f,.60f);finish=new Vector3(-.52f,.82f,.56f);
                        startAngles=new Vector3(70,110,-20);endAngles=new Vector3(100,-110,20);break;
                    case TrialPlayer.AerialCascade:
                    case TrialPlayer.AirFan:
                        windup=new Vector3(-.38f,1.28f,.15f);finish=new Vector3(.42f,.90f,.68f);
                        startAngles=new Vector3(45,-70,20);endAngles=new Vector3(115,75,-30);break;
                    case TrialPlayer.GatheredPierce:
                    case TrialPlayer.GuardNeedle:
                    case TrialPlayer.AirPierce:
                    case TrialPlayer.RollThrust:
                    case TrialPlayer.ThreadPierce:
                        windup=new Vector3(.26f,.88f,-.20f);finish=new Vector3(.05f,1.02f,1.02f);
                        startAngles=endAngles=new Vector3(90,0,0);break;
                    case TrialPlayer.RollFlash:
                        windup=new Vector3(.50f,.38f,-.46f);finish=new Vector3(-.24f,1.02f,.90f);
                        startAngles=Quaternion.FromToRotation(Vector3.up,new Vector3(.8f,-.4f,-.7f)).eulerAngles;
                        endAngles=Quaternion.FromToRotation(Vector3.up,new Vector3(-1,0,.4f)).eulerAngles;break;
                    case TrialPlayer.CrossDraw:
                        windup=new Vector3(-.44f,.94f,.28f);finish=new Vector3(.48f,1.32f,.62f);
                        startAngles=new Vector3(115,-85,25);endAngles=new Vector3(30,80,-35);break;
                    case TrialPlayer.LowReap:
                        windup=new Vector3(.48f,.50f,.28f);finish=new Vector3(-.52f,.44f,.62f);
                        startAngles=new Vector3(100,95,15);endAngles=new Vector3(100,-100,-15);break;
                    case TrialPlayer.DoubleFang:
                        windup=p<.48f?new Vector3(-.50f,.52f,.28f):new Vector3(.48f,1.32f,.62f);
                        finish=p<.48f?new Vector3(.48f,1.32f,.62f):new Vector3(-.42f,.72f,.65f);
                        startAngles=p<.48f?new Vector3(130,-70,20):new Vector3(25,75,-25);
                        endAngles=p<.48f?new Vector3(25,75,-25):new Vector3(125,-80,25);break;
                    case TrialPlayer.StormWheel:
                    case TrialPlayer.GuardBloom:
                    case TrialPlayer.WheelFinish:
                        windup=new Vector3(-.48f,1.22f,.28f);finish=new Vector3(.52f,.85f,.64f);
                        startAngles=new Vector3(70,-120,10);endAngles=new Vector3(100,115,-10);break;
                    case TrialPlayer.RetreatDraw:
                        windup=new Vector3(.52f,.85f,.64f);finish=new Vector3(-.36f,1.20f,.20f);
                        startAngles=new Vector3(100,80,-10);endAngles=new Vector3(45,-85,30);break;
                    case TrialPlayer.FlowingSweep: // Fold the extended thrust into a reverse sweep.
                        windup=new Vector3(.08f,1.04f,.78f);finish=new Vector3(-.48f,1.04f,.42f);
                        startAngles=new Vector3(90,0,0);endAngles=new Vector3(90,-100,0);break;
                    case TrialPlayer.RisingBridge: // Carry a low recovery upward into the aerial route.
                        windup=new Vector3(-.42f,.58f,.38f);finish=new Vector3(.32f,1.40f,.48f);
                        startAngles=new Vector3(130,-65,25);endAngles=new Vector3(-35,45,-20);break;
                    case TrialPlayer.MoonChase: // Uncoil a ranged cast into a forward pursuit thrust.
                        windup=new Vector3(.42f,.96f,.22f);finish=new Vector3(.06f,1.04f,.94f);
                        startAngles=new Vector3(90,65,0);endAngles=new Vector3(90,0,0);break;
                    case 0 when player && heavy:
                        windup=new Vector3(-.26f,1.49f,.02f);finish=new Vector3(.29f,.54f,.68f);
                        startAngles=new Vector3(-38,-36,15);endAngles=new Vector3(141,46,-12);break;
                    case 0 when player:
                        windup=new Vector3(.47f,1.17f,.13f);finish=new Vector3(-.44f,.86f,.45f);
                        startAngles=new Vector3(58,72,-18);endAngles=new Vector3(107,-76,17);break;
                    case 0 when !heavy: // Front-facing rising cut: low left to high right.
                        windup=new Vector3(-.43f,.64f,.40f);finish=new Vector3(.46f,1.24f,.56f);
                        startAngles=Quaternion.FromToRotation(Vector3.up,new Vector3(-.65f,-.3f,1)).eulerAngles;
                        endAngles=Quaternion.FromToRotation(Vector3.up,new Vector3(.7f,.6f,1)).eulerAngles;break;
                    case TrialPlayer.ParryTriple:
                    case TrialPlayer.BehindThrust:
                        windup=new Vector3(.20f,1.0f,.15f);finish=new Vector3(.05f,1.08f,.92f);
                        startAngles=endAngles=new Vector3(90,0,0);break;
                    case TrialPlayer.ThunderDragon:
                        windup=new Vector3(-.38f,.85f,.26f);finish=new Vector3(.42f,1.12f,.60f);
                        startAngles=new Vector3(80,-95,12);endAngles=new Vector3(90,80,-15);break;
                    case TrialPlayer.DodgeDragon:
                        windup=new Vector3(.10f,1.48f,-.04f);finish=new Vector3(.12f,.48f,.70f);
                        startAngles=new Vector3(-65,0,0);endAngles=new Vector3(150,0,0);break;
                    case TrialPlayer.SpiralSword:
                        windup=new Vector3(.38f,1.32f,.12f);finish=new Vector3(.10f,1.05f,.95f);
                        startAngles=new Vector3(-30,25,10);endAngles=new Vector3(90,0,0);break;
                    case 20: // Sword points straight down throughout the planted aerial plunge.
                    case TrialPlayer.AirSandDive:
                        windup=new Vector3(.08f,1.24f,.28f);finish=new Vector3(.08f,.42f,.30f);
                        startAngles=endAngles=new Vector3(180,0,0);break;
                    case TrialPlayer.AirBladeFirst:
                    case TrialPlayer.AirBladeThird:
                        windup=new Vector3(.48f,1.35f,.08f);finish=new Vector3(-.45f,.78f,.58f);
                        startAngles=new Vector3(10,70,-55);endAngles=new Vector3(120,-75,45);break;
                    case TrialPlayer.AirBladeSecond:
                        windup=new Vector3(-.45f,.78f,.58f);finish=new Vector3(.48f,1.35f,.30f);
                        startAngles=new Vector3(120,-75,45);endAngles=new Vector3(10,70,-55);break;
                    case TrialPlayer.SakuraFollowup:
                        windup=new Vector3(.20f,.94f,.04f);finish=new Vector3(.06f,1.04f,.96f);
                        startAngles=new Vector3(85,0,0);endAngles=new Vector3(90,0,0);break;
                    case 21: // Rising heavy into a reverse waist-height sweep.
                        windup=new Vector3(-.42f,1.32f,.15f);finish=new Vector3(.58f,.82f,.58f);
                        startAngles=new Vector3(75,-110,25);endAngles=new Vector3(95,100,-30);break;
                    case 22: // Retract a thrust and draw the edge across at close range.
                        windup=new Vector3(.08f,1.08f,.78f);finish=new Vector3(-.44f,.94f,.28f);
                        startAngles=new Vector3(90,0,0);endAngles=new Vector3(85,-95,30);break;
                    case 23: // Recover a deep cleave with a stepping-back rising draw.
                        windup=new Vector3(.32f,.48f,.66f);finish=new Vector3(-.36f,1.22f,.36f);
                        startAngles=new Vector3(150,55,-20);endAngles=new Vector3(-35,-60,35);break;
                    case 24: // Spinning dodge cut into a broad planted reverse cleave.
                        windup=new Vector3(-.50f,1.18f,-.06f);finish=new Vector3(.57f,.65f,.56f);
                        startAngles=new Vector3(65,-120,20);endAngles=new Vector3(125,100,-35);break;
                    case 25: // Rolling pursuit thrust into a two-handed driving thrust.
                        windup=new Vector3(.18f,.98f,.10f);finish=new Vector3(.04f,1.08f,.96f);
                        startAngles=new Vector3(85,0,0);endAngles=new Vector3(90,0,0);break;
                    case 18: // Heavy chain two: reverse rising cut.
                        windup=new Vector3(.12f,.48f,.58f);finish=new Vector3(-.28f,1.40f,.48f);
                        startAngles=new Vector3(145,35,-15);endAngles=new Vector3(-55,-55,20);break;
                    case TrialPlayer.EmberReturn:
                    case 19: // Heavy chain three: gathered two-handed diagonal finish.
                        windup=new Vector3(-.28f,1.40f,.48f);finish=new Vector3(.35f,.50f,.66f);
                        startAngles=new Vector3(-55,-55,20);endAngles=new Vector3(145,65,-25);break;
                    case 15: // Cut through: tight rising interception into forward cleave.
                        windup=new Vector3(-.28f,.78f,.16f);finish=new Vector3(.30f,1.25f,.64f);
                        startAngles=new Vector3(120,-45,30);endAngles=new Vector3(-35,40,-20);break;
                    case 16: // Heavy-to-light: reverse draw across the torso.
                        windup=new Vector3(.12f,.48f,.58f);finish=new Vector3(-.40f,1.12f,.45f);
                        startAngles=new Vector3(145,30,-20);endAngles=new Vector3(25,-65,45);break;
                    case 17: // Charged airborne cleave.
                        windup=new Vector3(.08f,1.63f,-.08f);finish=new Vector3(.10f,.46f,.68f);
                        startAngles=new Vector3(-65,0,0);endAngles=new Vector3(155,0,0);break;
                    case 11: // Guarded straight counterthrust.
                        windup=new Vector3(.12f,1.20f,.16f);finish=new Vector3(.08f,1.08f,.82f);
                        startAngles=new Vector3(45,0,30);endAngles=new Vector3(90,0,0);break;
                    case 12: // Running draw with a broad hip turn.
                        windup=new Vector3(-.42f,.66f,-.1f);finish=new Vector3(.58f,1.06f,.65f);
                        startAngles=new Vector3(80,-105,0);endAngles=new Vector3(90,110,-10);break;
                    case 13: // Roll into a jumping overhead cleave.
                        windup=new Vector3(.10f,1.65f,-.16f);finish=new Vector3(.15f,.44f,.68f);
                        startAngles=new Vector3(-65,0,0);endAngles=new Vector3(160,0,0);break;
                    case 14: // Deliberate posture-break execution.
                        windup=new Vector3(-.36f,1.38f,-.10f);finish=new Vector3(.32f,.55f,.72f);
                        startAngles=new Vector3(-50,-70,10);endAngles=new Vector3(145,70,-30);break;
                    case 1: // Waist-high, forward half-moon sweep.
                        windup=new Vector3(.48f,1.0f,.28f);finish=new Vector3(-.45f,1.0f,.48f);
                        startAngles=new Vector3(90,85,0);endAngles=new Vector3(90,-85,0);break;
                    case 2: // Upright torso and a horizontal blade, then thrust and turn out.
                        windup=new Vector3(.24f,1.03f,.20f);finish=new Vector3(.06f,1.04f,.92f);
                        startAngles=endAngles=new Vector3(90,0,0);break;
                    case 4: // Reverse the rising first cut into a broad descending diagonal.
                        windup=new Vector3(.46f,1.24f,.56f);finish=new Vector3(-.54f,.52f,.62f);
                        startAngles=new Vector3(55,40,-25);endAngles=new Vector3(125,-50,30);break;
                    case 5: // Lunging thrust after two light attacks.
                    case 8:
                        windup=new Vector3(.26f,.94f,-.08f);finish=new Vector3(.05f,1.02f,.78f);
                        startAngles=new Vector3(76,0,0);endAngles=new Vector3(90,0,0);break;
                    case 3: // Empty leap: draw the sword close and tuck the knees.
                        windup=new Vector3(-.28f,1.22f,.25f);finish=new Vector3(.30f,1.30f,.18f);
                        startAngles=new Vector3(-25,-50,20);endAngles=new Vector3(-30,55,-30);break;
                    case 6: // Retreat, gather, then cast three round crescent cuts.
                        windup=new Vector3(-.42f,1.18f,.12f);finish=new Vector3(.50f,.92f,.58f);
                        startAngles=new Vector3(75,-95,15);endAngles=new Vector3(100,95,-20);break;
                    case TrialPlayer.BlinkHorizontalSlash:
                    case TrialPlayer.MirrorPrismStrike:
                        windup=new Vector3(-.38f,.75f,-.12f);finish=new Vector3(.56f,.95f,.56f);
                        startAngles=new Vector3(90,-85,8);endAngles=new Vector3(90,85,-8);break;
                    case 10: // Countercut travels from the deflect into a rising reverse cut.
                        windup=new Vector3(-.45f,.45f,.08f);finish=new Vector3(.28f,1.44f,.48f);
                        startAngles=new Vector3(140,-85,35);endAngles=new Vector3(-65,65,-35);break;
                    default:
                        windup=heavy?new Vector3(.15f,1.38f,.02f):new Vector3(.50f,1.20f,.06f);
                        finish=heavy?new Vector3(.12f,.48f,.55f):new Vector3(-.42f,.68f,.48f);
                        startAngles=heavy?new Vector3(-55,0,-8):new Vector3(0,75,-65);
                        endAngles=heavy?new Vector3(155,0,8):new Vector3(125,-85,55);break;
                }
                bool giant=fighter is TrialEnemy wielder && wielder.Champion && wielder.Champion.IsRemnant;
                if(giant)
                {
                    var attack=((TrialEnemy)fighter).Champion;
                    if(attack.MoveIndex==2 || attack.MoveIndex==13)
                    {
                        windup=new Vector3(-.14f,1.60f,-.12f);
                        startAngles=new Vector3(-25,-12,76);
                        finish=new Vector3(-.28f,.53f,.65f);endAngles=new Vector3(145,-25,12);
                    }
                    else if(attack.MoveIndex==3 || attack.MoveIndex==14)
                    {
                        windup=new Vector3(.65f,.48f,-.12f);startAngles=new Vector3(98,100,15);
                        finish=new Vector3(-.54f,.45f,.50f);endAngles=new Vector3(115,-100,0);
                    }
                    else if(combo==11)
                    {
                        windup=new Vector3(.63f,1.15f,-.25f);startAngles=new Vector3(90,-42,18);
                        finish=new Vector3(.06f,.72f,.85f);endAngles=new Vector3(110,0,0);
                    }
                    else if(combo==1){windup=new Vector3(.70f,1.03f,-.15f);startAngles.x+=18;endAngles.x+=18;}
                }
                // Windup, fast contact arc, then controlled recovery. Adjacent cuts use
                // the previous finish as their starting guard, so a chain keeps its flow.
                Vector3 ready=hand;
                float wind=combo==TrialPlayer.SakuraFollowup && player && player.LandingSakuraFlow?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,heavy?.20f:.10f,p));
                bool thrust=combo==TrialPlayer.GatheredPierce || combo==TrialPlayer.GuardNeedle || combo==TrialPlayer.AirPierce || combo==TrialPlayer.RollThrust || combo==TrialPlayer.ThreadPierce || combo==2 || combo==5 || combo==8 || combo==11 || combo==25 || combo==TrialPlayer.MoonChase || combo==TrialPlayer.SakuraFollowup || combo==TrialPlayer.ParryTriple || combo==TrialPlayer.BehindThrust;
                Vector3 arc=(windup+finish)*.5f+Vector3.forward*(thrust?0:heavy?.20f:.16f);
                Vector3 cut=Vector3.Lerp(Vector3.Lerp(windup,arc,swing),Vector3.Lerp(arc,finish,swing),swing);
                hand=Vector3.Lerp(Vector3.Lerp(ready,cut,wind),ready,recover);
                bool groundWheel=combo==TrialPlayer.WheelFinish || combo==TrialPlayer.StormWheel || combo==TrialPlayer.GuardBloom;
                Vector3 supportHand=groundWheel?new Vector3(-.38f,.90f,.12f):heavy?hand+new Vector3(-.12f,-.10f,-.08f):new Vector3(-.35f,1.02f,-.10f);
                offhand=Vector3.Lerp(supportHand,offhand,recover);
                if(combo==TrialPlayer.SpiralSword && guard)
                {
                    float block=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.30f,p));
                    hand=Vector3.Lerp(hand,new Vector3(.14f,1.04f,.32f),block);
                    offhand=Vector3.Lerp(offhand,new Vector3(-.10f,.99f,.35f),block);
                }
                float side=combo==1 || combo==2 || combo==4 || combo==10 || combo==16 || combo==TrialPlayer.AirBladeSecond?-1:1;
                twist=Mathf.Lerp(-42*side,58*side,swing)*(1-recover);
                lean=Mathf.Lerp(-12,heavy?25:14,swing)*(1-recover);
                if(thrust){twist=Mathf.Lerp(-22,8,swing)*(1-recover);lean=Mathf.Lerp(-6,22,swing)*(1-recover);}
                if(combo==2){lean=3+5*swing;twist=Mathf.Lerp(-18,42,swing)*(1-recover);}
                if(groundedCut)
                {
                    float drive=wind*(1-recover);
                    float coil=drive*(1-swing);
                    float follow=drive*swing;
                    float sign=combo==1 || combo==4 || combo==18 || !heavy && combo==0?-1:1;
                    bank=sign*(coil*14-follow*(heavy?17:10));
                    lean=coil*(combo==19?-21:9)+follow*(thrust?31:combo==18?-9:heavy?28:13);
                    twist=sign*(follow*(thrust?24:56)-coil*44);
                    model.localPosition-=Vector3.up*(coil*(heavy?.07f:.12f)+follow*(combo==19?.17f:.045f));
                    if(thrust)offhand=Vector3.Lerp(offhand,new Vector3(-.54f,1.07f,-.39f),follow);
                }
                if(giant){twist*=1.35f*wind;bank=Mathf.Lerp(-12,8,swing)*wind*(1-recover);}
                if(groundWheel || combo==TrialPlayer.AirWheel)
                {
                    // Rotate the whole visual through the cut. The spine only follows through.
                    float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(heavy?.17f:.08f,heavy?.76f:.65f,p));
                    if(player && combo==TrialPlayer.WheelFinish)turn=.72f*Ease(.025f,.33f,p)+.28f*Ease(.33f,.63f,p);
                    float direction=combo==TrialPlayer.AirWheel?-1:1;
                    rootTurn=Quaternion.AngleAxis(direction*360*turn,Vector3.up);
                    rootPivot=Vector3.up*.65f;
                    twist=direction*Mathf.Lerp(-24,28,swing)*wind*(1-recover);
                }
                if(combo==TrialPlayer.LowReap){twist=-twist;lean=26;model.localPosition-=Vector3.up*(Mathf.Sin(p*Mathf.PI)*.22f);}
                if(combo==TrialPlayer.RollFlash){twist=Mathf.Lerp(65,-50,swing)*(1-recover);lean=Mathf.Lerp(22,4,swing);}
                if(combo==TrialPlayer.DodgeDragon && p<.64f){lean=-10;twist=0;Leg(leftLeg,leftFoot,-40);Leg(rightLeg,rightFoot,32);}
                var cutRotation=Quaternion.Slerp(Quaternion.Euler(startAngles),Quaternion.Euler(endAngles),swing);
                if(player && !thrust && (groundedCut || combo==TrialPlayer.DoubleFang || combo==TrialPlayer.AirCross || combo==TrialPlayer.ParryMirror || combo==TrialPlayer.RollFlash || combo==15))
                {
                    var through=Quaternion.Euler(combo==TrialPlayer.LowReap?102:combo==TrialPlayer.CrossDraw?78:90,0,0);
                    cutRotation=swing<.5f?Quaternion.Slerp(Quaternion.Euler(startAngles),through,swing*2):Quaternion.Slerp(through,Quaternion.Euler(endAngles),swing*2-1);
                }
                swordRotation=Quaternion.Slerp(Quaternion.Slerp(Quaternion.Euler(swordAngles),cutRotation,wind),Quaternion.Euler(swordAngles),recover);
                model.localPosition+=transform.InverseTransformDirection(transform.forward)*Mathf.Sin(p*Mathf.PI)*.10f;
                if(player && !heavy && TrialPlayer.IsAdvancingCut(combo))
                {
                    float stride=TrialPlayer.CutStride(combo,p);
                    float phase=stride*Mathf.PI*(combo==TrialPlayer.DoubleFang?2:1);
                    float lift=Mathf.Abs(Mathf.Sin(phase));
                    float lead=(combo==TrialPlayer.CrossDraw || combo==TrialPlayer.DoubleFang?-1:1)*Mathf.Cos(phase);
                    float weight=1-recover;
                    Leg(leftLeg,leftFoot,(lead*36-lift*10)*weight);
                    Leg(rightLeg,rightFoot,(-lead*36-lift*10)*weight);
                    float plant=combo==TrialPlayer.DoubleFang?(p<.42f?.24f:.59f):.30f;
                    float compression=1-Mathf.Clamp01(Mathf.Abs(p-plant)/.14f);
                    model.localPosition+=new Vector3(.048f*lead,.025f*lift-.064f*compression,0)*weight;
                    lean+=compression*8;
                }
                else {Leg(leftLeg,leftFoot,Mathf.Lerp(-24,15,swing));Leg(rightLeg,rightFoot,Mathf.Lerp(22,-16,swing));}
                if(combo==13 || combo==17)model.localPosition+=Vector3.up*(Mathf.Sin(Mathf.Clamp01(p/.72f)*Mathf.PI)*.75f);
                if(combo==3 || TrialPlayer.IsAirBlade(combo))
                {
                    float tuck=combo==3?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.4f,p)):1;
                    Leg(leftLeg,leftFoot,-48*tuck);Leg(rightLeg,rightFoot,30*tuck);lean=-8;bank=0;
                }
                if(TrialPlayer.IsLowAirMove(combo))
                {
                    Leg(leftLeg,leftFoot,combo==TrialPlayer.WallRebound?Mathf.Lerp(-65,35,swing):-48);
                    Leg(rightLeg,rightFoot,combo==TrialPlayer.WallRebound?Mathf.Lerp(50,-42,swing):28);
                    lean=combo==TrialPlayer.WallRebound?-22:8;
                    bank=combo==TrialPlayer.AirWheel?Mathf.Sin(p*Mathf.PI)*18:0;
                }
                if(TrialPlayer.IsMartialMove(combo))
                {
                    float beat=Mathf.Sin(Mathf.Clamp01((p-.08f)/.68f)*Mathf.PI);
                    if(combo==TrialPlayer.SwordRecallCut){twist=Mathf.Lerp(45,-48,swing)*(1-recover);lean=16*beat;bank=-12*beat;}
                    if(combo==TrialPlayer.ParryMirror){twist=Mathf.Lerp(p<.42f?-34:34,p<.42f?38:-40,swing)*(1-recover);lean=18*beat;bank=Mathf.Sin(p*Mathf.PI*2)*-20;}
                    if(combo==TrialPlayer.SwordRecallRise || combo==TrialPlayer.ParryAscend){twist=Mathf.Lerp(-26,30,swing)*(1-recover);lean=-14;bank=-28*beat;Leg(leftLeg,leftFoot,-72);Leg(rightLeg,rightFoot,42);}
                    if(combo==TrialPlayer.HiltStrike){lean=14*beat;twist=-18*beat;offhand=hand+new Vector3(-.10f,-.08f,-.1f);}
                    if(combo==TrialPlayer.ElbowBreak){lean=18*beat;twist=-55*beat;offhand=new Vector3(-.12f,1.18f,.82f);}
                    if(combo==TrialPlayer.HeelTurn)
                    {
                        lean=18;twist=Mathf.Lerp(18,-32,swing)*(1-recover);
                        Leg(leftLeg,leftFoot,-10);Leg(rightLeg,rightFoot,Mathf.Lerp(-85,70,swing));
                        if(rightLeg)rightLeg.rotation=Quaternion.AngleAxis(65*beat,transform.forward)*rightLeg.rotation;
                        model.localPosition-=Vector3.up*.24f*beat;
                    }
                    if(combo==TrialPlayer.LowVault){lean=-22;bank=-24*beat;Leg(leftLeg,leftFoot,-65);Leg(rightLeg,rightFoot,38);}
                    if(combo==TrialPlayer.VaultSweep){twist=Mathf.Lerp(28,-32,swing)*(1-recover);lean=12;bank=32*beat;}
                    if(combo==TrialPlayer.OrbitCut){twist=Mathf.Lerp(-25,30,swing)*(1-recover);bank=-18*beat;}
                    if(combo==TrialPlayer.FallingDraw){lean=34*beat;twist=Mathf.Lerp(65,-60,swing);Leg(leftLeg,leftFoot,-48*beat);Leg(rightLeg,rightFoot,40*beat);}
                    if(combo==TrialPlayer.ScissorKick)
                    {
                        float kick=Mathf.Sin(Mathf.Clamp01((p-.10f)/.70f)*Mathf.PI*2);
                        lean=-24;bank=18*beat;twist=55*beat;
                        Leg(leftLeg,leftFoot,-kick*85);Leg(rightLeg,rightFoot,kick*85);offhand=new Vector3(-.45f,1.18f,-.1f);
                    }
                    if(combo==TrialPlayer.SheathTurn){lean=10;twist=Mathf.Lerp(-42,48,swing)*(1-recover);offhand=new Vector3(-.24f,.70f,-.10f);}
                    if(combo==TrialPlayer.CloudRake || combo==TrialPlayer.LoftingDraw){twist=28*swing*(1-recover);bank=-24*beat;Leg(leftLeg,leftFoot,-62);Leg(rightLeg,rightFoot,45);}
                    // The compact character needs whole-body silhouette changes as well as limb IK.
                    Vector3 rootAngles=Vector3.zero;
                    if(combo==TrialPlayer.ParryMirror)rootAngles=new Vector3(14*beat,Mathf.Sin(p*Mathf.PI*2)*65,-22*Mathf.Sin(p*Mathf.PI*2));
                    if(combo==TrialPlayer.SwordRecallRise || combo==TrialPlayer.ParryAscend)rootAngles=new Vector3(-22*beat,360*swing,-28*beat);
                    if(combo==TrialPlayer.LowVault)rootAngles=new Vector3(-360*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.88f,p)),0,-16*beat);
                    if(combo==TrialPlayer.VaultSweep)rootAngles=new Vector3(16*beat,-360*swing,38*beat);
                    if(combo==TrialPlayer.OrbitCut)rootAngles.y=360*swing;
                    if(combo==TrialPlayer.HeelTurn)rootAngles=new Vector3(22*beat,-155*swing*(1-recover),15*beat);
                    if(combo==TrialPlayer.ScissorKick)rootAngles=new Vector3(-32*beat,70*beat,-48*beat);
                    if(combo==TrialPlayer.CloudRake || combo==TrialPlayer.LoftingDraw)rootAngles=new Vector3(-26*beat,360*swing,-25*beat);
                    if(combo==TrialPlayer.HiltStrike)rootAngles=new Vector3(15*beat,0,0);
                    if(combo==TrialPlayer.ElbowBreak)rootAngles=new Vector3(18*beat,-40*beat,0);
                    if(combo==TrialPlayer.FallingDraw)rootAngles=new Vector3(32*beat,-55*swing*(1-recover),0);
                    rootTurn=Quaternion.Euler(rootAngles);
                    rootPivot=Vector3.up*.65f;
                }
                if(TrialPlayer.IsDive(combo))
                {
                    float landed=player?player.SwordLandingBlend:0;
                    lean=Mathf.Lerp(combo==TrialPlayer.AirSandDive?48:14,12,landed);twist=0;
                    hand=Vector3.Lerp(hand,new Vector3(.20f,.94f,.12f),landed);
                    swordRotation=Quaternion.Slerp(swordRotation??Quaternion.Euler(180,0,0),Quaternion.Euler(90,0,0),landed);
                    offhand=hand+new Vector3(-.12f,-.1f,0);
                    Leg(leftLeg,leftFoot,Mathf.Lerp(-22,-32,landed));Leg(rightLeg,rightFoot,Mathf.Lerp(22,14,landed));
                    model.localPosition-=Vector3.up*(Mathf.Sin(landed*Mathf.PI)*.12f);
                }
                if(player && (combo==5 || combo==TrialPlayer.SakuraFollowup))
                {
                    float drive=Ease(player.LandingSakuraFlow?0:.08f,.28f,p)*(1-Ease(.49f,.84f,p));
                    rootPivot=Vector3.up*.52f;
                    rootTurn=Quaternion.Euler(29*drive,-12*drive,7*drive);
                    model.localPosition-=Vector3.up*(.105f*drive);
                    lean=8*drive;twist=-17*drive;
                    hand=Vector3.Lerp(hand,new Vector3(.25f,.93f,.75f),drive);
                    offhand=Vector3.Lerp(offhand,new Vector3(-.37f,1.18f,-.48f),drive);
                    Leg(leftLeg,leftFoot,-61*drive);Leg(rightLeg,rightFoot,28*drive);
                }
                if(player && (combo==TrialPlayer.AirFan || combo==TrialPlayer.AerialCascade || combo==6))
                {
                    bool ground=combo==6;
                    float interval=ground?.14f:.22f;
                    float releaseBeat=(p-(ground?.36f:.20f))/interval;
                    float weight=Ease(ground?.22f:.06f,ground?.36f:.20f,p)*(1-Ease(.65f,.92f,p));
                    float turn=Mathf.Sin(releaseBeat*Mathf.PI)*weight;
                    rootPivot=Vector3.up*.62f;
                    rootTurn=Quaternion.Euler((ground?8:19)*weight,turn*31,-turn*(ground?8:24));
                    twist=turn*21;lean=weight*9;
                    offhand=Vector3.Lerp(offhand,new Vector3(-.46f,1.04f,-.22f),weight);
                    if(!ground){Leg(leftLeg,leftFoot,-62+18*turn);Leg(rightLeg,rightFoot,35+22*turn);}
                }
                if(TrialPlayer.IsAirVolleyFinisher(combo))
                {
                    float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.64f,.90f,p));
                    lean=Mathf.Lerp(lean,24,release);twist*=1-release;
                    hand=Vector3.Lerp(hand,new Vector3(.18f,.88f,.34f),release);
                    swordRotation=Quaternion.Slerp(swordRotation??Quaternion.identity,Quaternion.Euler(135,0,0),release);
                }
                if(offhandWeapon)
                {
                    bool left=combo is TrialPlayer.OrbitCut or TrialPlayer.AirPierce;
                    if(left)
                    {
                        float weight=wind*(1-recover);
                        if(combo==TrialPlayer.AirPierce)
                        {
                            hand.x=-hand.x-.19f;
                            cutRotation=Quaternion.Euler(85,-8,0);
                            twist=-twist;
                            lean+=12*swing*weight;
                        }
                        offhand=Vector3.Lerp(new Vector3(-.35f,.77f,.12f),hand,weight);
                        emberRotation=Quaternion.Slerp(Quaternion.Euler(105,-27,0),cutRotation,weight);
                        hand=Vector3.Lerp(hand,new Vector3(.39f,.78f,-.08f),weight);
                        swordRotation=Quaternion.Slerp(swordRotation.Value,Quaternion.Euler(92,64,0),weight);
                    }
                    bool slash=TrialPlayer.HasSwordContact(combo) || combo==TrialPlayer.SwordGuardReturn;
                    if(slash && !thrust && wind>.78f && swing<.995f && recover==0)
                        cuttingBlade=left?offhandWeapon:weapon;
                }
                if(combo==TrialPlayer.ThunderDragon && p<.44f)
                {
                    float roll=Mathf.SmoothStep(0,1,p/.44f);
                    rootTurn=Quaternion.Euler(-360*roll,0,-25*Mathf.Sin(roll*Mathf.PI));
                    rootPivot=Vector3.up*.75f;
                    model.localPosition=modelOrigin+Vector3.up*(Mathf.Sin(roll*Mathf.PI)*.4f);
                    Leg(leftLeg,leftFoot,-45);Leg(rightLeg,rightFoot,40);
                }
            }
            if(action==FighterAction.Charge)
            {
                float charge=Mathf.SmoothStep(0,1,Mathf.Clamp01(p/.55f));
                hand=Vector3.Lerp(hand,new Vector3(.12f,1.48f,-.05f),charge);
                offhand=hand+new Vector3(-.12f,-.10f,-.06f);swordAngles=new Vector3(-55,0,-5);
                lean=-10*charge;twist=-12*charge;Leg(leftLeg,leftFoot,-18);Leg(rightLeg,rightFoot,20);
            }
            if(action==FighterAction.Heal)
            {
                offhand=new Vector3(-.28f,.65f,.12f);
                hand=new Vector3(.32f,.67f,.14f);swordAngles=new Vector3(15,15,-55);lean=-6*FlaskLift(p);
            }
            if(action==FighterAction.Stagger)
            {
                float lift=player?player.RushLift:0;
                lean=-24*Mathf.Sin(p*Mathf.PI)-16*terraceSlide-34*lift;
                twist=12;hand.z=.13f;
                offhand.z+=.22f*terraceSlide;
                Leg(leftLeg,leftFoot,-19*terraceSlide-32*lift);
                Leg(rightLeg,rightFoot,24*terraceSlide-14*lift);
            }
            if(action==FighterAction.Dodge && combo!=7 && (player || !fighter))
            {
                Vector3 travel=player?player.DodgeDirection:transform.forward;
                Vector3 step=transform.InverseTransformDirection(travel);
                Vector3 axis=Vector3.Cross(Vector3.up,travel).normalized;
                float push=Ease(0,.16f,p)*(1-Ease(.26f,.76f,p));
                float plant=Ease(.38f,.68f,p)*(1-Ease(.70f,1,p));
                float stride=Ease(0,.28f,p)*(1-Ease(.32f,.82f,p));
                float trail=Ease(.04f,.32f,p)*(1-Ease(.46f,.96f,p));
                lean=5+(9+16*step.z)*push-6*step.z*plant;
                bank=step.x*(-21*push+7*plant);
                twist=-18*stride+9*plant;
                model.localPosition-=Vector3.up*(.105f*push+.065f*plant);
                Leg(leftLeg,leftFoot,-40*stride+12*plant,axis);
                Leg(rightLeg,rightFoot,32*stride-24*plant,axis);
                hand=new Vector3(.36f+.08f*trail,.75f-.09f*push,.19f-.34f*trail);
                offhand=new Vector3(-.36f-.09f*trail,.78f+.07f*plant,.17f-.24f*trail);
                swordAngles=offhandWeapon?new Vector3(108-16*trail,21+24*trail,-6):
                    new Vector3(-92-25*trail,-12,-16-14*trail);
                emberRotation=Quaternion.Euler(113-14*trail,-24-25*trail,7);
            }
            else if(action==FighterAction.Dodge)
            {
                var rollAxis=player && player.DodgeDirection.sqrMagnitude>.01f?transform.InverseTransformDirection(Vector3.Cross(Vector3.up,player.DodgeDirection)).normalized:Vector3.right;
                rootTurn=combo==7?Quaternion.Euler(0,p*360,0):Quaternion.AngleAxis(p*360,rollAxis);
                rootPivot=Vector3.up*.65f;
                model.localPosition=modelOrigin+Vector3.up*(Mathf.Sin(p*Mathf.PI)*.12f);
                hand=new Vector3(.18f,.65f,.22f);offhand=new Vector3(-.18f,.65f,.22f);
                swordAngles=combo==7?new Vector3(95,0,-10):new Vector3(10,0,-25);
                if(combo==7)hand=new Vector3(.38f,.90f,.42f);
            }
            if(action==FighterAction.Dead)
            {
                float recoil=Ease(0,.16f,p)*(1-Ease(.16f,.44f,p));
                float buckle=Ease(.12f,.42f,p)*(1-Ease(.44f,.79f,p));
                float fall=Ease(.32f,.78f,p);
                float settle=Mathf.Sin(Mathf.PI*Ease(.78f,.96f,p));
                rootPivot=Vector3.up*.64f;
                rootTurn=Quaternion.Euler(-17*recoil-88*fall+4*settle,-9*fall,7*buckle+5*fall);
                model.localPosition=modelOrigin+new Vector3(.07f*fall,-.23f*buckle-.49f*fall+.035f*settle,-.18f*fall);
                lean=22*buckle+5*settle;twist=-12*recoil;bank=0;
                Leg(leftLeg,leftFoot,-32*buckle-6*fall);
                Leg(rightLeg,rightFoot,18*buckle+3*fall);
                hand=new Vector3(.36f+.23f*fall,.78f+.22f*recoil-.20f*fall,.15f-.21f*fall);
                offhand=new Vector3(-.32f-.17f*fall,.78f+.13f*recoil-.33f*fall,.19f-.25f*fall);
                swordAngles=new Vector3(-82,0,-28-47*fall);
            }
            if(offhandWeapon && action==FighterAction.Charge)
            {
                hand=new Vector3(.28f,.99f,.43f);offhand=new Vector3(-.34f,.86f,.42f);
                swordAngles=new Vector3(31,-18,24);
                emberRotation=Quaternion.Euler(53,32,-20);
            }
            if(scabbard)BlendScabbardPose(action,ref lean,ref twist,ref bank);
            Vector3 idleHead=idleWeight>0
                ?PlayerIdle(idleWeight*(1-sheathFocus),ref hand,ref offhand,ref swordAngles,ref lean,ref twist,ref bank)
                :Vector3.zero;
            if(player && player.Down && player.Alive)
            {
                float land=Mathf.SmoothStep(0,1,player.DownAge/.27f),rise=Mathf.SmoothStep(0,1,player.GetUp/TrialPlayer.GetUpTime);
                float flip=Mathf.Sin(Mathf.PI*rise);
                rootTurn=Quaternion.Euler(-87*land*(1-rise),0,360*rise*Mathf.Round(player.RollSide));
                rootPivot=Vector3.up*.62f;
                model.localPosition=modelOrigin-Vector3.up*(.44f*land*(1-rise)-.15f*flip);
                twist=bank=0;lean=32*flip;hand=new(.5f,.5f,-.2f);offhand=new(-.5f,.5f,-.2f);
                Leg(rightLeg,rightFoot,-68*flip);Leg(leftLeg,leftFoot,30*flip);
            }
            GesturePose(ref hand,ref offhand,ref lean,ref twist,ref bank,ref idleHead,ref rootTurn,ref rootPivot);
            model.localRotation=rootTurn*modelRotation;
            if(rootPivot is Vector3 pivot)model.localPosition+=pivot-rootTurn*pivot;
            float transition=renderingTransition?Mathf.SmoothStep(0,1,transitionAge/activeTransitionDuration):1;
            if(renderingTransition)
            {
                model.localPosition=Vector3.Lerp(transitionRoot,model.localPosition,transition);
                model.localRotation=Quaternion.Slerp(transitionRotation,model.localRotation,transition);
                if(jumpLanding)
                {
                    float compress=Ease(0,.045f,transitionAge)*(1-Ease(.045f,.17f,transitionAge));
                    model.localPosition-=Vector3.up*(.046f*compress);
                    lean+=9*compress;
                }
            }
            // Pose and solve the arms in the same frame as the turned visual.
            Quaternion orientation=transform.rotation*model.localRotation*Quaternion.Inverse(modelRotation);
            if(spine) spine.rotation=orientation*Quaternion.Euler(lean,twist,bank)*Quaternion.Inverse(orientation)*spine.rotation;
            if(head && (dance || jumping))
            {
                float look=Mathf.Clamp(Mathf.DeltaAngle(rootTurn.eulerAngles.y+twist,0),-42,42);
                head.rotation=orientation*Quaternion.Euler(-lean*.6f,look,-bank*.46f)*Quaternion.Inverse(orientation)*head.rotation;
            }
            if(head && action==FighterAction.Free)
            {
                idleHead.x+=-lean*.5f+sheathFocus*12;
                head.rotation=orientation*Quaternion.Euler(idleHead)*Quaternion.Inverse(orientation)*head.rotation;
            }
            Vector3 basis=transform.position;
            if(action==FighterAction.Heavy && (combo==13 || combo==17))basis+=Vector3.up*(Mathf.Sin(Mathf.Clamp01(p/.72f)*Mathf.PI)*.75f);
            if(rootPivot.HasValue || action==FighterAction.Dead)
                basis=transform.position+transform.rotation*(model.localPosition-modelOrigin);
            float gripScale=fighter is TrialEnemy giantEnemy && giantEnemy.Champion && giantEnemy.Champion.IsRemnant?transform.lossyScale.y:1;
            hand*=gripScale;offhand*=gripScale;
            Vector3 handTarget=Vector3.Lerp(transform.TransformPoint(transitionHand),basis+orientation*hand,drivingScabbardGrip?1:transition);
            Vector3 offhandTarget=Vector3.Lerp(transform.TransformPoint(transitionOffhand),basis+orientation*offhand,drivingScabbardGrip?1:transition);
            if(jumping)
            {
                handTarget=rightArm.position+orientation*hand;
                offhandTarget=leftArm.position+orientation*offhand;
                if(player.Climbing && player.SwordClimb)
                {
                    BraceSword(rightArm,1,p,ref handTarget);
                    if(offhandWeapon && emberSheath<.55f)
                        BraceSword(leftArm,-1,p,ref offhandTarget);
                }
            }
            else if(offhandWeapon && action==FighterAction.Free && !guard)
            {
                // Carry the wrists forward with the shoulders as the runner leans in.
                float carry=transition*(1-Ease(.1f,.65f,sheathProgress));
                handTarget+=(rightArm.position-basis-orientation*new Vector3(.3f,.88f,0))*carry;
                offhandTarget+=(leftArm.position-basis-orientation*new Vector3(-.3f,.88f,0))*carry;
            }
            if(scabbard)
            {
                PlaceScabbard(orientation,out guidedSwordPosition,out Vector3 sheathGrip);
                if(!concealed && drivingScabbardGrip)
                {
                    Vector3 liftGrip=basis+orientation*new Vector3(.40f,1.08f,.35f);
                    handTarget=sheathProgress<Aligned
                        ?Vector3.Lerp(Vector3.Lerp(handTarget,liftGrip,Ease(0,.17f,sheathProgress)),guidedSwordPosition,Ease(.12f,Aligned,sheathProgress))
                        :Vector3.Lerp(guidedSwordPosition,handTarget,Ease(Seated,1,sheathProgress));
                    if(action!=FighterAction.Heal)
                        offhandTarget=Vector3.Lerp(offhandTarget,sheathGrip,sheathFocus);
                }
            }
            swordArms=player && (offhandWeapon && action==FighterAction.Free && (guard || player.Clash>0));
            posedRightHint=basis+orientation*new Vector3(.75f,.86f,-.1f)*gripScale;
            posedLeftHint=basis+orientation*new Vector3(-.75f,.80f,-.1f)*gripScale;
            float locomotionArmWeight=(scabbard || offhandWeapon) && action==FighterAction.Free && !guard
                ?Ease(.03f,.30f,movement)*(1-sheathFocus):0;
            if(swordArms)
            {
                posedRightHint=rightArm.position+orientation*new Vector3(.24f,-.41f,-.19f);
                posedLeftHint=leftArm.position+orientation*new Vector3(-.24f,-.41f,-.19f);
            }
            if(locomotionArmWeight>0 && rightArm && leftArm)
            {
                var lateral=orientation*Vector3.right;
                posedRightHint=Vector3.Lerp(posedRightHint,LocomotionElbowHint(rightArm,handTarget,lateral),locomotionArmWeight);
                posedLeftHint=Vector3.Lerp(posedLeftHint,LocomotionElbowHint(leftArm,offhandTarget,lateral),locomotionArmWeight);
            }
            if(jumping || offhandWeapon && action==FighterAction.Free && !guard && !swordArms)
            {
                float carry=jumping?1:1-Ease(.1f,.65f,sheathProgress);
                posedRightHint=Vector3.Lerp(posedRightHint,rightArm.position+orientation*new Vector3(.12f,-.4f,-.42f),carry);
                posedLeftHint=Vector3.Lerp(posedLeftHint,leftArm.position+orientation*new Vector3(-.12f,-.4f,-.42f),carry);
            }
            posedHand=transform.InverseTransformPoint(handTarget);
            posedOffhand=transform.InverseTransformPoint(offhandTarget);
            SolveArm(rightArm,rightElbow,RightHand,handTarget,posedRightHint);
            bool drinking=action==FighterAction.Heal && head && leftHand;
            if(drinking)PoseDrink(p,offhandTarget,posedLeftHint);
            else SolveArm(leftArm,leftElbow,leftHand,offhandTarget,posedLeftHint);
            if(!concealed && (scabbard || offhandWeapon) && action==FighterAction.Free && !guard)
                RelaxFlippers(Ease(Seated,1,sheathProgress)*(1-Ease(.03f,.30f,movement)));
            if(offhandWeapon)
            {
                bool hide=concealed || drinking && sheathProgress<1;
                if(offhandWeapon.gameObject.activeSelf==hide)offhandWeapon.gameObject.SetActive(!hide);
                var ember=orientation*(emberRotation??Quaternion.Euler(105+run*3,-27-run*8,0));
                offhandWeapon.SetPositionAndRotation(leftHand.position,Quaternion.Slerp(transform.rotation*transitionEmber,ember,transition));
            }
            if(flask)flask.gameObject.SetActive(drinking && p>.06f && p<.94f);
            if(weapon)
            {
                weapon.position=swordGuidedByScabbard?guidedSwordPosition:RightHand?RightHand.position:handTarget;
                weapon.rotation=swordGuidedByScabbard?scabbard.rotation
                    :Quaternion.Slerp(transform.rotation*transitionSword,orientation*(swordRotation??Quaternion.Euler(swordAngles)),drivingScabbardGrip?1:transition);
                if(drivingScabbardGrip && !swordGuidedByScabbard)
                {
                    Quaternion liftBlade=orientation*Quaternion.Euler(-15,-32,-33);
                    weapon.rotation=Quaternion.Slerp(weapon.rotation,liftBlade,Ease(0,.16f,sheathProgress));
                    weapon.rotation=Quaternion.Slerp(weapon.rotation,scabbard.rotation,Ease(.12f,Aligned,sheathProgress));
                }
            }
            if(offhandWeapon && !hasRenderedPose && sheathProgress==1)
            {
                GuideBlade(true,weapon.rotation);
                GuideBlade(false,offhandWeapon.rotation);
            }
        }

        static float FlaskLift(float progress)=>Ease(.06f,.39f,progress)*(1-Ease(.70f,.94f,progress));

        void PoseDrink(float progress,Vector3 loweredHand,Vector3 elbowHint)
        {
            float lift=FlaskLift(progress);
            float tilt=Ease(.22f,.55f,progress)*(1-Ease(.68f,.91f,progress));
            Quaternion rotation=transform.rotation*Quaternion.Euler(-105*tilt,0,-34*lift);
            Vector3 mouth=head.TransformPoint(faceMask && faceMask.gameObject.activeInHierarchy?maskedMouthOffset:mouthOffset);
            Vector3 grip=mouth-rotation*Vector3.up*FlaskLipHeight;
            SolveArm(leftArm,leftElbow,leftHand,Vector3.Lerp(loweredHand,grip,lift),elbowHint);
            if(flask)flask.SetPositionAndRotation(leftHand.position,rotation);
        }

        void Leg(Transform thigh,Transform foot,float angle)=>Leg(thigh,foot,angle,GaitAxis());

        static void Leg(Transform thigh,Transform foot,float angle,Vector3 axis)
        {
            if(!thigh) return;
            thigh.rotation=Quaternion.AngleAxis(angle,axis)*thigh.rotation;
            if(foot) foot.rotation=Quaternion.AngleAxis(-angle*.45f,axis)*foot.rotation;
        }

        static Vector3 LimitGrip(Transform shoulder,Transform elbow,Transform hand,Vector3 target)
        {
            float reach=Vector3.Distance(shoulder.position,elbow.position)+Vector3.Distance(elbow.position,hand.position);
            Vector3 delta=target-shoulder.position;
            return shoulder.position+Vector3.ClampMagnitude(delta,reach*.95f);
        }

        internal static void SolveArm(Transform upper,Transform lower,Transform hand,Vector3 target,Vector3 hint)
        {
            if(!upper || !lower || !hand) return;
            float a=Vector3.Distance(upper.position,lower.position),b=Vector3.Distance(lower.position,hand.position);
            Vector3 delta=target-upper.position;
            float length=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            Vector3 forward=delta.normalized;
            Vector3 bend=Vector3.ProjectOnPlane(hint-upper.position,forward).normalized;
            float x=(a*a-b*b+length*length)/(2*length);
            float h=Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            Vector3 elbow=upper.position+forward*x+bend*h;
            upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;
            lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,target-lower.position)*lower.rotation;
        }
    }
}
