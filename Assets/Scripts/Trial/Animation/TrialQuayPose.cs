using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using DuelMove=TomorinTrial.TrialEnemy.DuelMove;

namespace TomorinTrial
{
    internal sealed class TrialQuayPose
    {
        internal const float AxeScale=4f/3,SwordScale=1.04f;
        internal readonly GameObject Root;
        readonly bool sword;
        readonly TrialEffects effects;
        readonly Transform prop,toe,leftToe,knee,freeKnuckle,freeElbow;
        readonly Transform freeWrist,freeThumb;
        readonly Transform[] freeFingers;
        readonly Transform[] skirt;
        readonly Transform wrist,knuckle;
        readonly Transform arm,elbow,chest,head,freeArm;
        readonly Transform[] fingers;
        readonly Quaternion[] gripPose;
        readonly Dictionary<string,AnimationClip> actions=new();
        readonly PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] slots=new AnimationClipPlayable[2];
        int slot;
        string current;
        float age,fade,previousPhase,outgoingEnd,recoveryAge,breakArm;
        Vector3 lastEdge;
        float sweep;
        bool drawing;

        internal Vector3 LeftAnkle=>leftToe.parent.position;
        internal Vector3 Handle=>prop.position;
        internal Vector3 Tip=>prop.TransformPoint(0,sword?1.235f:.576f,0);
        internal Vector3 Edge=>sword?Tip:prop.TransformPoint(.1734f,.576f,0);
        internal Vector3 ContactPoint(Vector3 toward)
        {
            var blade=Tip-Handle;
            return Handle+blade*Mathf.Clamp01(Vector3.Dot(toward-Handle,blade)/blade.sqrMagnitude);
        }

        internal TrialQuayPose(Transform owner,bool sword,TrialEffects effects)
        {
            this.sword=sword;
            this.effects=effects;
            Root=Object.Instantiate(Resources.Load<GameObject>(sword?"Quay/DeepSeekDuel":"Quay/DeepClaudeDuel"),owner,false);
            var nodes=Root.GetComponentsInChildren<Transform>();
            Transform Get(string name)=>System.Array.Find(nodes,t=>t.name==name);
            prop=Root.transform.Find("Regalia");
            toe=Get(sword?"右つま先":"toes.R");
            leftToe=Get(sword?"左つま先":"toes.L");
            knee=Get(sword?"右ひざ":"lower_leg.R");
            skirt=System.Array.FindAll(nodes,t=>sword?
                (t.name.StartsWith("Skirt_C") || t.name.StartsWith("apron_C")) && t.name.EndsWith("_R00"):
                t.name.StartsWith("Skirt_") && t.parent.name=="hips");
            freeKnuckle=Get(sword?"左中指１":"middle_proximal.L");
            freeElbow=Get(sword?"左ひじ":"lower_arm.L");
            freeWrist=freeKnuckle.parent;
            freeThumb=Get(sword?"左親指１":"thumb_proximal.L");
            freeFingers=sword?new[]{Get("左人指１"),freeKnuckle,Get("左薬指１"),Get("左小指１")}:
                new[]{Get("index_proximal.L"),freeKnuckle,Get("ring_proximal.L"),Get("little_proximal.L")};
            knuckle=Get(sword?"右中指１":"middle_proximal.R");
            // Bind once in the palm frame, before any attack or stance is sampled.
            arm=Get(sword?"右腕":"upper_arm.R");
            head=sword?Get("頭"):Get("neck").Find("head");
            elbow=Get(sword?"右ひじ":"lower_arm.R");
            freeArm=Get(sword?"左腕":"upper_arm.L");
            chest=Get(sword?"上半身2":"chest");
            wrist=Get(sword?"右手首":"hand.R");
            var across=Get(sword?"右人指１":"index_proximal.R").position-Get(sword?"右小指１":"little_proximal.R").position;
            var along=(knuckle.position-wrist.position).normalized;
            var palm=Vector3.Cross(along,across).normalized;
            prop.position=knuckle.position+palm*(sword?.026f:.017f)-along*(sword?.011f:.002f);
            prop.rotation=Quaternion.LookRotation(palm,Vector3.Cross(palm,along))*Quaternion.Euler(sword?6:0,0,sword?-9:-11);
            fingers=wrist.GetComponentsInChildren<Transform>();
            prop.SetParent(wrist,true);
            Root.transform.localScale*=sword?SwordScale:AxeScale;
            foreach(var clip in Resources.LoadAll<AnimationClip>("QuayMotion"))
                actions[clip.name]=clip;

            var animator=Root.AddComponent<Animator>();
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create(sword?"DeepSeek":"DeepClaude");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph,2);
            AnimationPlayableOutput.Create(graph,"Duel",animator).SetSourcePlayable(mixer);
            graph.Play();
            if(!sword)
            {
                // Anchor the lift to the actual grip at impact on the retargeted rig.
                Sample("AxeLeap",1,.49f);
                LimitWrist(1);
                impactArm=Quaternion.Inverse(owner.rotation)*arm.rotation;
                impactElbow=Quaternion.Inverse(arm.rotation)*elbow.rotation;
                impactGrip=Quaternion.Inverse(elbow.rotation)*wrist.rotation;
            }
            Pose(0,0,0,false,false,1);
            // Several clips open the hand or close the fingers through the hilt.
            // Fit the shorter fingers around the wrap before saving the idle grip.
            Get(sword?"右小指１":"little_proximal.R").Rotate(prop.up,sword?40:32,Space.World);
            Get(sword?"右小指２":"little_intermediate.R").Rotate(prop.up,sword?-15:-10,Space.World);
            Get(sword?"右薬指１":"ring_proximal.R").Rotate(prop.up,sword?10:9,Space.World);
            gripPose=System.Array.ConvertAll(fingers,t=>t.localRotation);
            Root.SetActive(false);
        }

        internal void Dispose()
        {
            if(graph.IsValid())graph.Destroy();
        }

        void Sample(string name,float dt,float normalized,bool restart=false,float windup=0,float rate=1)
        {
            var clip=actions[name];
            if(current!=name || restart)
            {
                // A brief locomotion sample between attacks must not replace a stronger outgoing pose.
                if(fade>=.5f || current==null)
                {
                    outgoingEnd=current==null?0:actions[current].length;
                    slot=1-slot;
                }
                if(slots[slot].IsValid())
                {
                    mixer.DisconnectInput(slot);
                    graph.DestroyPlayable(slots[slot]);
                }
                slots[slot]=AnimationClipPlayable.Create(graph,clip);
                slots[slot].SetApplyFootIK(false);
                slots[slot].SetSpeed(0);
                graph.Connect(slots[slot],0,mixer,slot);
                age=0;
                fade=current==null?1:0;
                current=name;
                drawing=false;
            }
            if(normalized<0)normalized=Mathf.Repeat(age/clip.length,1);
            age+=dt*rate;
            float blendTime=name is "JianRecoil" or "JianCover" or "JianParry" or "JianBreak" or "AxeBrace" or "AxeGuard" or "AxeRecoil"
                ?.095f:sword?.155f:.19f;
            // Fast follow-ups have as little as .20 s to gather before the step.
            fade=Mathf.Max(Mathf.MoveTowards(fade,1,dt/blendTime),Mathf.Clamp01(windup/.21f));
            var outgoing=slots[1-slot];
            if(fade<1 && outgoing.IsValid())
                outgoing.SetTime(System.Math.Min(outgoingEnd,outgoing.GetTime()+dt));
            var weight=Mathf.SmoothStep(0,1,fade);
            mixer.SetInputWeight(slot,weight);
            mixer.SetInputWeight(1-slot,1-weight);
            slots[slot].SetTime(normalized*clip.length);
            graph.Evaluate(0);
            if(gripPose!=null)
                for(int i=1;i<fingers.Length;i++)fingers[i].localRotation=gripPose[i];
        }

        float impactTime,impactTurn;
        internal void Absorb(int side,bool strong,bool keepStroke=false)
        {
            impactTime=.3f;
            impactTurn=side*(strong?21:12);
            if(!keepStroke)previousPhase=0;
            drawing=false;
        }

        Quaternion shoulderOffset=Quaternion.identity,elbowOffset=Quaternion.identity;

        static Quaternion WristLimit(Vector3 forearm,Vector3 palm)
        {
            var axis=Vector3.RotateTowards(forearm.normalized,palm.normalized,38*Mathf.Deg2Rad,0);
            return Quaternion.FromToRotation(palm,axis);
        }

        void ExtendStrike(float weight)
        {
            var body=Root.transform.parent;
            var edge=Edge;
            var line=edge-arm.position;
            // Drive the shoulder through the stroke only while it is on the leading side.
            float drive=weight*Mathf.Clamp01(Vector3.Dot((arm.position-chest.position).normalized,body.right));
            chest.Rotate(body.up,-19*drive,Space.World);
            chest.Rotate(body.right,12*drive,Space.World);
            AimBone(elbow,wrist,elbow.position-arm.position,.74f*weight,75);

            // Cast the weapon out to the wrist limit, then restore the cut direction at the shoulder.
            var forearm=wrist.position-elbow.position;
            var cast=Quaternion.FromToRotation(prop.up,forearm);
            var grip=WristLimit(forearm,cast*(knuckle.position-wrist.position))*cast;
            wrist.rotation=Quaternion.Slerp(Quaternion.identity,grip,weight)*wrist.rotation;
            var extended=Edge-arm.position;
            if(!sword && line.y<0)line.y=(edge.y-arm.position.y)*line.magnitude/extended.magnitude;
            arm.rotation=Quaternion.FromToRotation(extended,line)*arm.rotation;
        }

        void LimitWrist(float dt,float extension=0)
        {
            // Keep the clip's forearm roll, limiting only the bend across the wrist.
            wrist.rotation=WristLimit(wrist.position-wrist.parent.position,knuckle.position-wrist.position)*wrist.rotation;
            if(extension>0)ExtendStrike(extension);

            // Make space for the larger head on the retargeted rigs. Move the whole
            // arm so the wrist angle and the closed grip survive the correction.
            var center=head.position+head.up*(sword?.14f:.165f)-head.forward*(sword?.04f:0);
            float clearance=sword?.25f:.36f;
            ClearHead(arm,center,clearance,ref shoulderOffset,dt);
            ClearHead(elbow,center,clearance,ref elbowOffset,dt);
        }

        void ClearHead(Transform joint,Vector3 center,float radius,ref Quaternion offset,float dt)
        {
            var point=ContactPoint(center);
            var target=Quaternion.identity;
            if((point-center).sqrMagnitude<radius*radius)
            {
                // Swing the closest point out to the sphere without changing bone lengths.
                var reach=point-joint.position;
                var toward=center-joint.position;
                float cosine=(reach.sqrMagnitude+toward.sqrMagnitude-radius*radius)/
                    (2*Mathf.Max(.0001f,reach.magnitude*toward.magnitude));
                float turn=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg-Vector3.Angle(toward,reach);
                target=Quaternion.AngleAxis(Mathf.Min(turn,25),Vector3.Cross(toward,reach));
            }
            // Only limit the correction. The attack itself keeps its authored speed.
            offset=Quaternion.RotateTowards(offset,target,dt*610);
            joint.rotation=offset*joint.rotation;
        }

        internal void Broken(float progress,float sinceHit,bool finisher,float dt)
        {
            drawing=false;
            previousPhase=0;
            impactTime=0;
            if(sword)
            {
                // Stay planted through light hits. A full recoil is reserved for the finisher.
                float time=progress<.23f?progress*1.48f:progress<.55f?
                    Mathf.Lerp(.34f,.49f,(progress-.23f)/.32f):Mathf.Lerp(.49f,1,(progress-.55f)/.45f);
                Sample(finisher?"JianReel":"JianFold",dt,finisher?progress:time);
                var actor=Root.transform.parent;
                if(!finisher && sinceHit<.32f)
                    chest.rotation=Quaternion.AngleAxis(-12*Mathf.Sin(Mathf.PI*sinceHit/.32f),actor.right)*chest.rotation;

                breakArm=Mathf.MoveTowards(breakArm,1,dt*9);
                CarryBrokenSword(finisher?0:Mathf.Sin(progress*Mathf.PI));
                LimitWrist(dt);
                return;
            }
            float phase=progress<.2f?progress*1.65f:progress<.7f?.33f+(progress-.2f)*.42f:
                Mathf.Lerp(.54f,1,(progress-.7f)/.3f);
            if(finisher || sinceHit<.34f)
                Sample("AxeStun",dt,finisher?progress:sinceHit*1.75f,sinceHit<dt);
            else Sample("AxeGut",dt,phase);
            LimitWrist(dt);
        }

        // Keep the pommel outside the apron until the outgoing pose has blended away.
        void CarryBrokenSword(float bend)
        {
            var actor=Root.transform.parent;
            var reach=wrist.position-arm.position;
            var outside=actor.TransformDirection(.42f,-.12f-.18f*bend,.38f);
            arm.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(reach,outside),breakArm)*arm.rotation;
            var low=actor.TransformDirection(.6f,.98f-1.31f*bend,.85f);
            wrist.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(prop.up,low),breakArm)*wrist.rotation;
        }

        void ReturnThrust(float p,float dt)
        {
            // Match the spin's left lead, draw the hilt back and extend over the planted foot.
            if(p<.26f)Sample("JianBack",dt,Mathf.Lerp(.64f,.97f,p/.26f));
            else Sample("JianSweep",dt,Mathf.Lerp(.19f,.4f,(p-.26f)/.5f));
            var actor=Root.transform.parent;
            float ready=Mathf.SmoothStep(0,1,p/.24f)*(1-Mathf.SmoothStep(0,1,(p-.80f)/.2f));
            float reach=Mathf.SmoothStep(0,1,(p-.42f)/.33f)*(1-Mathf.SmoothStep(0,1,(p-.8f)/.2f));
            float draw=ready*(1-reach);
            chest.Rotate(actor.up,19*draw,Space.World);
            chest.Rotate(actor.right,10*draw,Space.World);
            AimBone(freeArm,freeElbow,actor.TransformDirection(-.64f,-.28f,1),draw,62);
            AimBone(freeElbow,freeKnuckle,actor.TransformDirection(.12f,.32f,1),draw,55);
            // Lead with the elbow outside the grip so the wrist stays within its bend limit.
            var upper=actor.TransformDirection(Mathf.Lerp(.85f,.58f,reach),Mathf.Lerp(-.68f,-.28f,reach),Mathf.Lerp(-.44f,1,reach));
            var lower=actor.TransformDirection(-.94f,Mathf.Lerp(.26f,-.43f,reach),1);
            arm.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(elbow.position-arm.position,upper),ready)*arm.rotation;
            elbow.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(wrist.position-elbow.position,lower),ready)*elbow.rotation;
            var grip=Quaternion.LookRotation(prop.up,knuckle.position-wrist.position);
            var point=Quaternion.LookRotation(actor.TransformDirection(.02f,.03f,1),lower);
            wrist.rotation=Quaternion.Slerp(Quaternion.identity,point*Quaternion.Inverse(grip),ready)*wrist.rotation;
        }

        Quaternion impactArm,impactElbow,impactGrip,liftArm,liftElbow,liftGrip;
        void LiftAxe(float p)
        {
            var body=Root.transform.parent;
            // Pass outside the right shoulder before raising the head of the axe.
            float load=Mathf.SmoothStep(0,1,p/.25f);
            float drive=Mathf.SmoothStep(0,1,(p-.50f)/.26f);
            float pitch=Mathf.Lerp(-57,-139,Mathf.SmoothStep(0,1,(p-.16f)/.33f));
            var raised=Quaternion.AngleAxis(-34*(1-drive),Vector3.forward)*
                Quaternion.AngleAxis(pitch*(1-drive),Vector3.right)*impactArm;
            arm.rotation=body.rotation*Quaternion.Slerp(liftArm,raised,load);
            elbow.rotation=arm.rotation*Quaternion.Slerp(liftElbow,impactElbow,load);
            wrist.rotation=elbow.rotation*Quaternion.Slerp(liftGrip,impactGrip,load);
        }

        // The handle crosses the knuckles, with the blade emerging beside the index finger.
        Vector3 AlongHand=>(freeKnuckle.position-freeWrist.position).normalized;
        internal Vector3 PalmNormal=>Vector3.Cross(freeFingers[0].position-freeFingers[3].position,AlongHand).normalized;
        internal Vector3 ThrowAxis=>Vector3.Cross(AlongHand,PalmNormal);
        internal Vector3 FreeHand=>freeKnuckle.position+PalmNormal*.021f-AlongHand*.008f;

        internal void Throw(float elapsed,float releaseAt,float dt,bool airborne,Vector3 target)
        {
            float t=elapsed-releaseAt;
            float frame=t<-.22f?Mathf.Lerp(0,13,elapsed/(releaseAt-.22f)):
                t<0?Mathf.Lerp(13,21,1+t/.22f):Mathf.Lerp(21,36,t/.46f);
            Sample("JianThrow",dt,frame/37,elapsed<=dt);
            var body=Root.transform.parent;
            float draw=Mathf.SmoothStep(0,1,elapsed/(releaseAt*.65f));
            float cast=Mathf.SmoothStep(0,1,1+t/.23f);
            float weight=Mathf.SmoothStep(0,1,elapsed/.21f)*(1-Mathf.SmoothStep(0,1,(t-.03f)/.26f));
            chest.Rotate(body.up,-22*draw*(1-cast),Space.World);
            if(airborne)
            {
                float lift=Mathf.SmoothStep(0,1,(t+.36f)/.24f)*(1-Mathf.SmoothStep(0,1,(t-.18f)/.45f));
                knee.parent.Rotate(body.right,-38*lift,Space.World);
                knee.Rotate(body.right,65*lift,Space.World);
                chest.Rotate(body.right,16*lift,Space.World);
            }
            // Pull the elbow behind the shoulder, then lead with it and uncurl at release.
            var aim=target-freeArm.position;
            if(!airborne)aim.y=0;
            if(aim.sqrMagnitude<.001f)aim=body.forward;
            aim=aim.normalized;
            var upper=body.TransformDirection(-1,Mathf.Lerp(-.9f,.26f,draw),Mathf.Lerp(.15f,-.56f,draw));
            AimBone(freeArm,freeElbow,Vector3.Slerp(upper,aim-body.right*.35f-Vector3.up*.24f,cast),weight,160);
            var forearm=body.TransformDirection(.14f,.18f+1.06f*draw,1-.55f*draw);
            float snap=Mathf.SmoothStep(0,1,1+t/.18f);
            AimBone(freeElbow,freeWrist,Vector3.Slerp(forearm,aim,snap),weight,160);
            var along=freeKnuckle.position-freeWrist.position;
            var across=freeFingers[0].position-freeFingers[3].position;
            var palm=Quaternion.LookRotation(along,Vector3.Cross(across,along));
            var lower=(freeWrist.position-freeElbow.position).normalized;
            var axis=Vector3.RotateTowards(lower,aim,18*Mathf.Deg2Rad,0);
            var grip=Quaternion.LookRotation(axis,Vector3.Cross(Vector3.up-body.right,axis));
            freeWrist.rotation=Quaternion.Slerp(Quaternion.identity,grip*Quaternion.Inverse(palm),weight)*freeWrist.rotation;
            along=freeKnuckle.position-freeWrist.position;
            freeWrist.rotation=Quaternion.FromToRotation(along,Vector3.RotateTowards(lower,along.normalized,32*Mathf.Deg2Rad,0))*freeWrist.rotation;
            float curl=weight*(1-Mathf.SmoothStep(0,1,(t+.095f)/.115f));
            CloseHand(curl);
            LimitWrist(dt);
            previousPhase=0;
            drawing=false;
        }

        void CloseHand(float curl)
        {
            var inward=PalmNormal;
            var forward=AlongHand;
            foreach(var finger in freeFingers)
            {
                var middle=finger.GetChild(0);
                AimBone(finger,middle,inward+forward*.48f,curl,135);
                AimBone(middle,middle.GetChild(0),inward*.38f-forward,curl,155);
            }
            AimBone(freeThumb,freeThumb.GetChild(0),freeFingers[0].GetChild(0).position-freeThumb.position,curl,105);
        }

        internal Vector3 Limb(DuelMove move)=>move switch
        {
            DuelMove.Elbow=>freeElbow.position,
            DuelMove.Hook or DuelMove.Uppercut=>freeKnuckle.position,
            DuelMove.Knee=>knee.position,
            DuelMove.Roundhouse or DuelMove.Heel=>leftToe.position,
            _=>toe.position
        };

        // Swing toward the loaded stance without twisting the joint along the bone.
        static void AimBone(Transform joint,Transform end,Vector3 line,float weight,float limit)
        {
            var from=(end.position-joint.position).normalized;
            var to=Vector3.RotateTowards(from,line.normalized,limit*Mathf.Deg2Rad,0);
            joint.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(from,to),weight)*joint.rotation;
        }

        // Flex both knees under a sinking hip without sliding the feet.
        static void PlantFoot(Transform foot,Vector3 drop)
        {
            var shin=foot.parent;
            var hip=shin.parent;
            var rotation=foot.rotation;
            var target=foot.position-drop;
            var axis=target-hip.position;
            var thigh=shin.position-hip.position;
            var bend=Vector3.ProjectOnPlane(thigh,axis).normalized;
            float along=(thigh.sqrMagnitude+axis.sqrMagnitude-(foot.position-shin.position).sqrMagnitude)/(2*axis.magnitude);
            var line=axis.normalized*along+bend*Mathf.Sqrt(Mathf.Max(0,thigh.sqrMagnitude-along*along));
            hip.rotation=Quaternion.FromToRotation(thigh,line)*hip.rotation;
            shin.rotation=Quaternion.FromToRotation(foot.position-shin.position,target-shin.position)*shin.rotation;
            foot.rotation=rotation;
        }

        // The clips animate the hem, but the raised knee can move beyond the baked fold.
        void LiftSkirt(Transform shin,float p)
        {
            var thigh=shin.position-shin.parent.position;
            var outwards=Vector3.ProjectOnPlane(thigh,Vector3.up);
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.88f,-.25f,thigh.normalized.y))*
                (1-Mathf.SmoothStep(0,1,(p-.81f)/.19f));
            if(lift<=0)return;
            outwards.Normalize();
            var axis=Vector3.Cross(outwards,Vector3.up);
            foreach(var panel in skirt)
            {
                var fold=panel.GetChild(0).position-panel.position;
                float facing=Vector3.Dot(Vector3.ProjectOnPlane(fold,Vector3.up).normalized,outwards);
                if(facing<=0)continue;
                var clearance=shin.position+Vector3.up*(sword?.14f:.09f)-panel.position;
                float elevation=Mathf.Atan2(clearance.y,Mathf.Max(.04f,Vector3.Dot(clearance,outwards)));
                float angle=elevation-Mathf.Atan2(fold.y,Vector3.Dot(fold,outwards));
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.85f,facing));
                panel.rotation=Quaternion.AngleAxis(Mathf.Clamp(angle*Mathf.Rad2Deg,0,85)*weight*lift,axis)*panel.rotation;
            }
        }

        void BodyPose(DuelMove move,float p,float dt)
        {
            // Source frames at the loaded stance, contact and recovery on each rig.
            var (clip,ready,strike,end)=move switch
            {
                DuelMove.Elbow=>("AxeElbow",9,20,34),
                DuelMove.Uppercut=>("AxeUppercut",12,17,30),
                DuelMove.Knee=>(sword?"JianKnee":"AxeKnee",12,16,35),
                DuelMove.Reap=>("AxeReap",13,18,39),
                DuelMove.Hook=>("JianHook",7,11,32),
                DuelMove.Roundhouse=>("JianRound",16,19,49),
                DuelMove.Heel=>("JianHeel",17,20,41),
                _=>sword?("JianKick",14,18,40):("AxeKick",15,20,37)
            };
            // Keep the source moving through the chamber. Peak extension is the swept hit frame.
            float frame=p<.44f?ready*(p/.44f)*(1.8f-.8f*p/.44f):
                p<.76f?Mathf.Lerp(ready,strike,Mathf.SmoothStep(0,1,(p-.44f)/.32f)):
                Mathf.Lerp(strike,end,(p-.76f)/.24f);
            Sample(clip,dt,frame/(actions[clip].length*actions[clip].frameRate));
            var body=Root.transform.parent;
            bool punch=move is DuelMove.Uppercut or DuelMove.Elbow or DuelMove.Hook;
            if(punch)CloseHand(Mathf.SmoothStep(0,1,p/.16f)*(1-Mathf.SmoothStep(0,1,(p-.78f)/.19f)));
            if(p>=.69f)return;
            float load=Mathf.SmoothStep(0,1,p/.24f)*(1-Mathf.SmoothStep(0,1,(p-.44f)/.25f));
            float coil=Mathf.SmoothStep(0,1,(p-.12f)/.32f);
            if(punch)
            {
                // Load the rear shoulder. Keep the fist in front of the elbow, even at full draw.
                bool low=move==DuelMove.Uppercut;
                bool elbowStrike=move==DuelMove.Elbow;
                var drop=Vector3.down*((low?.16f:.075f)*load*(.45f+.55f*coil));
                PlantFoot(toe.parent,drop);
                PlantFoot(leftToe.parent,drop);
                Root.transform.position+=drop;
                float turn=-(12+15*coil)*load;
                chest.Rotate(body.up,turn,Space.World);
                chest.Rotate(body.right,(low?14:8)*load,Space.World);
                chest.Rotate(body.forward,(low?11:6)*load,Space.World);
                head.Rotate(body.up,-turn*.7f,Space.World);
                head.Rotate(body.right,(low?-19:-6)*load,Space.World);
                var upper=low?new Vector3(-.72f,-1,-.94f):new Vector3(-1,-.58f+coil*.64f,-.86f);
                var guard=low?new Vector3(-.35f,.72f-.52f*coil,1):
                    elbowStrike?new Vector3(.76f,.14f,1):new Vector3(-.12f,.25f,1);
                AimBone(freeArm,freeElbow,body.TransformDirection(upper),load,115);
                AimBone(freeElbow,freeKnuckle,body.TransformDirection(guard),load,120);
                AimBone(freeWrist,freeKnuckle,freeWrist.position-freeElbow.position,load,50);
                return;
            }

            // Balance over the planted leg, then lift the opposite knee with the heel tucked.
            bool reap=move==DuelMove.Reap;
            bool drive=move==DuelMove.Knee;
            bool left=move is DuelMove.Roundhouse or DuelMove.Heel;
            // These spinning kicks carry the skirt with the hips in the source take.
            if(left)
            {
                chest.Rotate(body.forward,-12*load,Space.World);
                freeArm.Rotate(body.up,(move==DuelMove.Heel?32:-42)*load,Space.World);
                return;
            }
            chest.Rotate(body.right,(reap?22:drive?13:-15)*load,Space.World);
            chest.Rotate(body.forward,13*load,Space.World);
            var balance=drive?new Vector3(-.65f,.44f,1):new Vector3(-1,reap?.18f:-.16f,.52f);
            AimBone(freeArm,freeElbow,body.TransformDirection(balance),load,85);
            AimBone(freeElbow,freeKnuckle,body.TransformDirection(drive?new Vector3(.35f,.85f,1):new Vector3(-.5f,.45f,1)),load,80);
            var lift=move switch
            {
                DuelMove.Reap=>new Vector3(1,-.54f,-.5f),
                DuelMove.Knee=>new Vector3(.55f,-.12f,1),
                _=>new Vector3(.34f,.46f,1)
            };
            float raise=load*Mathf.SmoothStep(0,1,(p-.065f)/.25f);
            AimBone(knee.parent,knee,body.TransformDirection(lift),raise,100);
            AimBone(knee,toe.parent,body.TransformDirection(0,-1,reap?-.28f:drive?-.96f:-.62f),raise,105);
        }

        // Normalized source times at maximum forward reach, measured on the target rigs.
        (string clip,float contact) Attack(DuelMove move,int beat)
        {
            if(!sword)return move switch
            {
                DuelMove.Low or DuelMove.PressLow=>("AxeLow",.40f),
                DuelMove.Drop=>("AxeDrop",.378f),
                DuelMove.Leap=>("AxeLeap",.49f),
                DuelMove.Wheel=>("AxeWheel",.336f),
                DuelMove.Rise or DuelMove.YieldRise=>("AxeReturn",.315f),
                _=>("AxeSweep",.395f)
            };
            return move switch
            {
                DuelMove.Cross=>("JianCross",.355f),
                DuelMove.Slide or DuelMove.Drive=>("JianSlide",.61f),
                DuelMove.Riposte or DuelMove.YieldRiposte=>("JianRiposte",.53f),
                DuelMove.Drop or DuelMove.PressChop=>("JianHeavy",.505f),
                DuelMove.Leap=>("JianLeap",.515f),
                DuelMove.Wheel=>("JianTurn",.617f),
                DuelMove.Rise=>("JianOut",.44f),
                DuelMove.FlankRise=>("JianOut",.44f),
                DuelMove.BackCut=>("JianSweep",.42f),
                _=>(beat&1)==0?("JianIn",.56f):("JianSweep",.42f)
            };
        }

        void Windup(string clip,DuelMove move,float p)
        {
            // Actor-space cues stay readable when the same take is used for different attacks.
            var body=Root.transform.parent;
            float load=Mathf.SmoothStep(0,1,(p-.045f)/.18f)*(1-Mathf.SmoothStep(0,1,(p-.33f)/.23f));
            // Torso pitch and turn, upper-arm swing, and the direction of the shaft or blade.
            var (lean,turn,spread,blade)=clip switch
            {
                "AxeSweep" when move==DuelMove.Drive=>(25,1,-44,new Vector3(.77f,1,.08f)),
                "AxeSweep"=>(2,5,4,new Vector3(-.19f,.42f,-1)),
                "AxeReturn"=>(13,-7,13,new Vector3(-.28f,-1,-.85f)),
                "AxeLow"=>(-9,8,94,new Vector3(-.52f,-.89f,-.86f)),
                "AxeWheel"=>(-5,20,64,new Vector3(.32f,.85f,-.98f)),
                "AxeDrop"=>(-8,0,-32,new Vector3(.15f,1,-.39f)),
                "AxeLeap"=>(-11,0,7,new Vector3(-.35f,1,-.53f)),
                "JianIn"=>(5,15,42,new Vector3(-.69f,.04f,-1)),
                "JianSweep" when move==DuelMove.BackCut=>(-9,-16,-12,new Vector3(-.82f,.78f,.16f)),
                "JianSweep"=>(7,-13,-20,new Vector3(-1,.04f,.32f)),
                "JianOut" when move==DuelMove.FlankRise=>(11,7,-9,new Vector3(.74f,.26f,.71f)),
                "JianOut"=>(17,4,-16,new Vector3(.36f,-.65f,1)),
                "JianSlide" when move==DuelMove.Drive=>(-8,4,-48,new Vector3(.58f,.66f,.27f)),
                "JianSlide"=>(14,6,32,new Vector3(-.48f,.02f,-1)),
                "JianRiposte"=>(-7,-12,5,new Vector3(-.85f,.66f,-.32f)),
                "JianCross"=>(12,11,-8,new Vector3(.73f,.73f,-.15f)),
                "JianHeavy"=>(-6,0,0,new Vector3(.66f,1,-.21f)),
                "JianLeap"=>(-9,0,0,new Vector3(-.81f,.4f,-.62f)),
                _=>default
            };
            if(clip=="AxeLow")arm.Rotate(body.forward,20*load,Space.World);
            if(clip=="AxeReturn")freeArm.Rotate(body.right,-35*load,Space.World);
            if(clip=="AxeDrop")arm.Rotate(body.right,40*load,Space.World);
            if(clip=="JianHeavy")arm.Rotate(body.forward,-38*load,Space.World);
            chest.Rotate(body.up,turn*load,Space.World);
            chest.Rotate(body.right,lean*load,Space.World);
            arm.Rotate(body.up,spread*load,Space.World);
            // Move the forearm with the weapon so the hand keeps its grip.
            var line=Vector3.RotateTowards(prop.up,body.TransformDirection(blade).normalized,75*Mathf.Deg2Rad,0);
            elbow.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(prop.up,line),load)*elbow.rotation;
        }

        // Circles fitted to each clip in actor space, constrained through the blade at p=.76.
        (Vector3 normal,float radius) BladeArc(int beat)=>current switch
        {
            "AxeSweep"=>(new(-.33f,-.94f,-.02f),1.36f),
            "AxeReturn"=>(new(-.74f,-.68f,-.05f),1.49f),
            "AxeWheel"=>(new(.12f,.99f,.01f),1.27f),
            "AxeDrop"=>(new(.69f,-.71f,-.14f),1.35f),
            "AxeLeap"=>(new(1,.05f,.04f),1.21f),
            "AxeLow"=>(new(.16f,.84f,.52f),1.26f),
            "AxeCascade" when beat==0=>(new(-.22f,-.90f,-.37f),1.31f),
            "AxeCascade" when beat==1=>(new(-.02f,1,.02f),1.28f),
            "AxeCascade"=>(new(.97f,-.22f,-.07f),1.37f),
            "JianIn"=>(new(.33f,.92f,-.19f),1.23f),
            "JianSweep"=>(new(.41f,-.91f,-.05f),1.59f),
            "JianOut"=>(new(0,-.95f,-.31f),1.42f),
            "JianTurn"=>(new(.56f,-.83f,-.01f),1.65f),
            "JianHeavy"=>(new(-.47f,.88f,.06f),1.57f),
            "JianLeap"=>(new(.24f,-.96f,.12f),1.41f),
            "JianSlide"=>(new(-.21f,-.94f,-.27f),1.61f),
            "JianCross"=>(new(-.28f,-.96f,.02f),1.48f),
            "JianRiposte"=>(new(-.62f,.78f,.06f),1.73f),
            _=>default
        };

        float stepTuck;
        void ChamberSword(float weight)
        {
            var body=Root.transform.parent;
            AimBone(arm,elbow,body.TransformDirection(.49f,-.85f,-1.08f),weight,95);
            AimBone(elbow,wrist,body.TransformDirection(.23f,-.44f,.72f),weight,110);
        }

        internal void AxeEvade(float t,int side,float dt)
        {
            Sample("AxeBack",dt,Mathf.Repeat(.26f+t,1));
            var body=Root.transform.parent;
            float load=Mathf.Sin(Mathf.PI*t);
            float bend=.105f*(Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.32f))+
                Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.65f,1,t)));
            var drop=Vector3.down*bend;
            Root.transform.localPosition=drop;
            PlantFoot(toe.parent,drop);
            PlantFoot(leftToe.parent,drop);
            chest.Rotate(body.forward,-side*16*load,Space.World);
            chest.Rotate(body.right,14*load,Space.World);
            AimBone(arm,elbow,body.forward-body.up,load,36);
            AimBone(elbow,wrist,body.up+body.forward,load,55);
            previousPhase=0;
            LimitWrist(dt);
        }

        internal void Retreat(float phase,bool beforeCut,float dt)
        {
            // Both takes start with the right leg moving back over the planted left foot.
            float frame=Mathf.Repeat(.26f+phase*(beforeCut?.49f:1),1);
            Sample(sword?"JianBack":"AxeBack",dt,frame);
            if(beforeCut)
            {
                var body=Root.transform.parent;
                float brace=Mathf.SmoothStep(0,1,phase/.24f)*(1-Mathf.SmoothStep(0,1,(phase-.84f)/.16f));
                AimBone(arm,elbow,body.forward-body.up*.7f,brace,38);
                AimBone(elbow,wrist,body.forward+body.up-body.right*.7f,brace,54);
            }
            previousPhase=0;
            LimitWrist(dt);
        }

        internal void Sidestep(float t,float dt)
        {
            Sample("JianSidestep",dt,Mathf.Lerp(.2f,.5f,t));
            stepTuck=Mathf.SmoothStep(0,1,(t-.68f)/.32f);
            ChamberSword(stepTuck);
            LimitWrist(dt);
        }

        internal void Pose(float motion,int beat,float p,bool guard,bool stagger,float dt,
            DuelMove move=DuelMove.Sweep,float hit=0,bool recover=false,bool pull=false,bool parry=false)
        {
            var previousArm=arm.rotation;
            var previousElbow=elbow.rotation;
            var previousGrip=wrist.rotation;
            Root.transform.localPosition=Vector3.zero;
            bool bodyStrike=TrialEnemy.BodyStrike(move);
            recoveryAge=recover?recoveryAge+dt:0;
            bool followThrough=recover && recoveryAge<(sword?.24f:.32f) && previousPhase>0 && current!=null && slots[slot].GetTime()<actions[current].length;
            if(stagger || guard || hit>0)
            {
                string reaction=parry?"JianParry":stagger?(sword?"JianBreak":"AxeRecoil"):
                    guard?(sword?"JianCover":"AxeGuard"):(sword?"JianRecoil":"AxeBrace");
                float time=current==reaction?age:0;
                Sample(reaction,dt,parry?Mathf.Lerp(.18f,.32f,time/.16f):
                    Mathf.Min(stagger?.78f:guard?.65f:.58f,time/(stagger?1.08f:.52f)));
            }
            else if(bodyStrike && p>0)
            {
                BodyPose(move,p,dt);
                if(move is DuelMove.Kick or DuelMove.Knee or DuelMove.Reap)LiftSkirt(knee,p);
                else if(move is DuelMove.Roundhouse or DuelMove.Heel)LiftSkirt(leftToe.parent.parent,p);
            }
            else if(move==DuelMove.Cascade && !recover)
            {
                // One continuous three-hit take. The contacts are on frames 32, 50 and 80.
                float start=beat==0?0:beat==1?38:56;
                float strike=beat==0?32:beat==1?50:80;
                float frame=p<.76f?Mathf.Lerp(start,strike,p/.76f):Mathf.Lerp(strike,strike+6,(p-.76f)/.24f);
                Sample("AxeCascade",dt,frame/126);
            }
            else if(move==DuelMove.ReturnThrust && p>0)ReturnThrust(p,dt);
            else if(sword && move==DuelMove.Wheel && p>0)
            {
                float frame=p<.55f?Mathf.Lerp(.14f,.54f,p/.55f):Mathf.Lerp(.54f,.62f,(p-.55f)/.21f)+.12f*Mathf.Max(0,p-.76f)/.24f;
                Sample("JianTurn",dt,frame);
                // Carry the edge above the crown until the body has turned.
                float lift=Mathf.SmoothStep(0,1,(p-.29f)/.14f)*(1-Mathf.SmoothStep(0,1,(p-.5f)/.16f));
                elbow.Rotate(Root.transform.parent.forward,-30*lift,Space.World);
            }
            else if(p>0 || pull)
            {
                var (clip,contact)=Attack(move,beat);
                // Skip the preceding stroke baked into a source combo. The previous
                // attack is already following through on the outgoing mixer input.
                float start=clip switch
                {
                    "JianIn"=>.26f,"JianOut"=>.19f,"JianSweep"=>.10f,"JianHeavy"=>.13f,
                    "JianRiposte"=>.18f,"JianLeap"=>.28f,"JianSlide"=>move==DuelMove.Drive?.34f:.25f,
                    _=>0
                };
                // Keep the passing step in the take so the rear leg can drive the cut.
                if(move is DuelMove.YieldRiposte or DuelMove.PressChop)start=0;
                // Get to the loaded pose early, keep moving through it, then accelerate
                // back to the original clip clock before the blade becomes active.
                float lead=Mathf.Min(.115f,(contact-start)*.62f);
                float time;
                if(pull)time=Mathf.Lerp(contact+.14f,.96f,p);
                else if(p<.52f)
                {
                    float ready=clip switch
                    {
                        "AxeDrop"=>.73f,"JianSweep"=>.88f,"JianOut"=>.53f,
                        _=>.68f
                    };
                    float gather=ready*Mathf.SmoothStep(0,1,p/.25f)+.10f*p/.52f+
                        (.9f-ready)*Mathf.SmoothStep(0,1,(p-.32f)/.20f);
                    time=Mathf.Lerp(start,contact-lead,gather);
                }
                else
                {
                    // Give fast cuts more frames at full reach without moving the contact beat.
                    float stroke=Mathf.Clamp((p-.76f)/.24f,-1,1);
                    if(clip is "AxeSweep" or "AxeReturn" or "AxeWheel" or "AxeLow" or "AxeDrop" or "JianIn" or "JianOut" or "JianSweep")
                        stroke*=Mathf.Lerp(.56f,1,Mathf.Abs(stroke));
                    time=contact+lead*stroke;
                }
                if(clip=="AxeLeap")
                {
                    if(current!=clip || p<previousPhase-.4f)
                    {
                        liftArm=Quaternion.Inverse(Root.transform.parent.rotation)*arm.rotation;
                        liftElbow=Quaternion.Inverse(arm.rotation)*elbow.rotation;
                        liftGrip=Quaternion.Inverse(elbow.rotation)*wrist.rotation;
                    }
                    if(p<.76f)time=Mathf.Lerp(.365f,contact,Mathf.Pow(p/.76f,2));
                }
                Sample(clip,dt,time,!pull && p<previousPhase-.4f,pull?0:p);
                if(!pull && p<.56f)Windup(clip,move,p);
                // Move the empty arm out of the blade's path during the windup.
                if(clip=="JianIn")
                {
                    float open=Mathf.SmoothStep(0,1,p/.16f)*(1-Mathf.SmoothStep(0,1,(p-.62f)/.13f));
                    freeArm.Rotate(Root.transform.parent.right,-18*open,Space.World);
                    freeArm.Rotate(Root.transform.parent.forward,20*open,Space.World);
                }
                if(clip=="AxeLeap")
                {
                    if(p<=.76f)LiftAxe(p);
                    float open=Mathf.SmoothStep(0,1,(p-.08f)/.15f)*(1-Mathf.SmoothStep(0,1,(p-.48f)/.17f));
                    freeArm.Rotate(Vector3.up,-49*open,Space.World);
                }
                if(sword && move==DuelMove.Leap)
                {
                    float land=Mathf.SmoothStep(0,1,(p-.55f)/.18f)*(1-Mathf.SmoothStep(0,1,(p-.76f)/.19f));
                    // Lower the forearm with the hilt. The original take swings across
                    // the body here, so let the tip drop before turning into the next cut.
                    var body=Root.transform.parent;
                    elbow.Rotate(body.right,35*land,Space.World);
                    wrist.Rotate(body.right,14*land,Space.World);
                }
            }
            else if(followThrough)
            {
                // Avoid playing the baked return when the first spin ended the exchange.
                float end=current=="JianTurn"?.75f:1;
                Sample(current,dt,Mathf.Min(end,((float)slots[slot].GetTime()+dt*1.65f)/actions[current].length));
                if(current=="JianSweep" && move==DuelMove.BackCut)
                    elbow.Rotate(Vector3.up,25*Mathf.Sin(Mathf.PI*recoveryAge/.24f),Space.World);
            }
            else
            {
                bool idle=Mathf.Abs(motion)<.12f;
                string clip=idle?(sword?"JianIdle":"AxeIdle"):
                    motion<0?(sword?"JianBack":"AxeBack"):
                    motion>.8f?(sword?"JianRun":"AxeRun"):(sword?"JianWalk":"AxeWalk");
                // Match the sword walk to slow circling without slowing the pose blend.
                float rate=sword && !idle?Mathf.Min(1,Mathf.Abs(motion)*5/(motion<0?1.2f:1.57f)):1;
                Sample(clip,dt,-1,rate:rate);
            }
            if(breakArm>0)
            {
                breakArm=Mathf.MoveTowards(breakArm,0,dt*6);
                CarryBrokenSword(0);
            }
            if(impactTime>0)
            {
                impactTime=Mathf.Max(0,impactTime-dt);
                float weight=Mathf.Sin(Mathf.PI*Mathf.Sqrt(1-impactTime/.3f));
                var body=Root.transform.parent;
                chest.rotation=Quaternion.AngleAxis(weight*impactTurn,body.up)*Quaternion.AngleAxis(-weight*8,body.right)*chest.rotation;
                arm.rotation=Quaternion.AngleAxis(weight*impactTurn,body.forward)*arm.rotation;
            }
            // Carry the sidestep grip through the blend and release before the active arc.
            bool turning=sword && move is (DuelMove.Wheel or DuelMove.BackCut) && p>0 && p<.26f && !recover;
            stepTuck=Mathf.MoveTowards(stepTuck,0,dt*7);
            float tuck=turning?Mathf.SmoothStep(0,1,p/.085f)*(1-Mathf.SmoothStep(0,1,(p-.11f)/.15f)):0;
            if(tuck>0 || stepTuck>0)ChamberSword(Mathf.Lerp(stepTuck,1,tuck));
            if((turning && p<.19f) || (move==DuelMove.ReturnThrust && p>0 && p<.42f))
            {
                // Avoid a short-path flip when the incoming cut and drawn hilt oppose each other.
                arm.rotation=Quaternion.RotateTowards(previousArm,arm.rotation,dt*690);
                elbow.rotation=Quaternion.RotateTowards(previousElbow,elbow.rotation,dt*770);
                wrist.rotation=Quaternion.RotateTowards(previousGrip,wrist.rotation,dt*820);
            }
            // The next sword cut can start at .88, or .84 after a landing.
            float release=sword?(move==DuelMove.Leap?.84f:.88f):.96f;
            float extension=bodyStrike || guard || stagger || hit>0 || pull || recover?0:
                Mathf.SmoothStep(0,1,(p-.61f)/.13f)*Mathf.SmoothStep(0,1,(release-p)/(release-.78f));
            LimitWrist(dt,extension);
            if(!followThrough || guard || stagger || hit>0)previousPhase=p;
            if(dt<=0)return;
            if(sword && move is (DuelMove.ReturnThrust or DuelMove.Drive) && p>0)
            {
                drawing=false;
                previousPhase=0;
                if(p>=.68f && p<.83f)
                    effects.TraceQuayPoint(Tip,prop.up,Mathf.InverseLerp(.66f,.76f,p),true);
                return;
            }
            if(bodyStrike || pull || guard || stagger || hit>0 || p<(sword?.68f:.60f) || p>=.98f)
            {
                drawing=false;
                return;
            }

            var (normal,radius)=BladeArc(beat);
            if(radius<=0)return;
            var edge=Edge;
            if(!drawing)
            {
                lastEdge=edge;
                sweep=0;
                drawing=true;
                return;
            }

            // Travel along the live edge also captures reversals and forward steps.
            float turn=Vector3.Distance(lastEdge,edge)/radius*Mathf.Rad2Deg;
            if(turn<.1f)return;
            bool thrust=sword && move==DuelMove.Slide;
            bool heavy=move is DuelMove.Cross or DuelMove.Leap or DuelMove.Wheel or DuelMove.Drop || move==DuelMove.Cascade && beat==2;
            var axis=Root.transform.parent.TransformDirection(normal);
            effects.TraceQuayEdge(lastEdge,edge,axis,turn,sweep,sword,heavy,thrust);
            lastEdge=edge;
            sweep+=turn;
        }
    }
}
