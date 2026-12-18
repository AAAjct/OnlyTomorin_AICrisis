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
            freeKnuckle=Get(sword?"左中指１":"middle_proximal.L");
            freeElbow=Get(sword?"左ひじ":"lower_arm.L");
            if(sword)
            {
                freeWrist=Get("左手首");
                freeThumb=Get("左親指１");
                freeFingers=new[]{Get("左人指１"),freeKnuckle,Get("左薬指１"),Get("左小指１")};
            }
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

        void Sample(string name,float dt,float normalized,bool restart=false)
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
            age+=dt;
            float blendTime=name is "JianRecoil" or "JianCover" or "JianParry" or "JianBreak" or "AxeBrace" or "AxeGuard" or "AxeRecoil"
                ?.095f:sword?.155f:.19f;
            fade=Mathf.MoveTowards(fade,1,dt/blendTime);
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

        void LimitWrist(float dt)
        {
            // Keep the clip's forearm roll, limiting only the bend across the wrist.
            var forearm=wrist.position-wrist.parent.position;
            var palm=knuckle.position-wrist.position;
            var axis=Vector3.RotateTowards(forearm.normalized,palm.normalized,38*Mathf.Deg2Rad,0);
            wrist.rotation=Quaternion.FromToRotation(palm,axis)*wrist.rotation;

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

        internal Vector3 FreeHand=>(freeFingers[0].position+freeThumb.GetChild(0).position)*.5f;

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
            var upper=body.TransformDirection(-1,Mathf.Lerp(-.9f,.14f,draw),Mathf.Lerp(.15f,-.86f,draw));
            AimBone(freeArm,freeElbow,Vector3.Slerp(upper,aim-body.right*.35f-Vector3.up*.24f,cast),weight,160);
            var forearm=body.TransformDirection(.32f,.18f+.39f*draw,1);
            AimBone(freeElbow,freeWrist,Vector3.Slerp(forearm,aim,Mathf.SmoothStep(0,1,1+t/.17f)),weight,160);
            var along=freeKnuckle.position-freeWrist.position;
            var across=freeFingers[0].position-freeFingers[3].position;
            var palm=Quaternion.LookRotation(along,Vector3.Cross(across,along));
            var grip=Quaternion.LookRotation(aim,body.right*.6f-Vector3.up);
            freeWrist.rotation=Quaternion.Slerp(Quaternion.identity,grip*Quaternion.Inverse(palm),weight)*freeWrist.rotation;
            float curl=weight*(1-Mathf.SmoothStep(0,1,(t+.055f)/.12f));
            foreach(var finger in freeFingers)
            {
                var middle=finger.GetChild(0);
                AimBone(finger,middle,grip*new Vector3(0,1,.6f),curl,135);
                AimBone(middle,middle.GetChild(0),grip*new Vector3(0,.48f,-1),curl,155);
            }
            AimBone(freeThumb,freeThumb.GetChild(0),freeFingers[0].position-freeThumb.position,weight,90);
            LimitWrist(dt);
            previousPhase=0;
            drawing=false;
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
                DuelMove.Roundhouse=>("JianRound",15,19,49),
                DuelMove.Heel=>("JianHeel",15,20,41),
                _=>sword?("JianKick",14,18,40):("AxeKick",15,20,37)
            };
            // Keep the source moving through the chamber. Peak extension is the swept hit frame.
            float frame=p<.44f?ready*(p/.44f)*(1.8f-.8f*p/.44f):
                p<.76f?Mathf.Lerp(ready,strike,Mathf.SmoothStep(0,1,(p-.44f)/.32f)):
                Mathf.Lerp(strike,end,(p-.76f)/.24f);
            Sample(clip,dt,frame/(actions[clip].length*actions[clip].frameRate));
            var body=Root.transform.parent;
            if(p>=.69f)return;
            float load=Mathf.SmoothStep(0,1,p/.19f)*(1-Mathf.SmoothStep(0,1,(p-.435f)/.255f));
            if(move is DuelMove.Elbow or DuelMove.Hook or DuelMove.Uppercut)
            {
                bool low=move==DuelMove.Uppercut;
                chest.Rotate(body.up,-29*load,Space.World);
                chest.Rotate(body.forward,(low?16:4)*load,Space.World);
                AimBone(freeArm,freeElbow,body.TransformDirection(-1,low?-1.6f:.18f,-.72f),load,low?56:77);
                AimBone(freeElbow,freeKnuckle,body.TransformDirection(.52f,low?.16f:.54f,1),load,56);
                return;
            }

            // Keep the support foot from the take. Fold the shin before driving the heel out.
            bool reap=move==DuelMove.Reap;
            bool drive=move==DuelMove.Knee;
            chest.Rotate(body.right,(reap?16:drive?12:-11)*load,Space.World);
            if(drive)AimBone(freeArm,freeElbow,body.TransformDirection(-.35f,.05f,1),load,54);
            else freeArm.Rotate(body.forward,(reap?-36:-15)*load,Space.World);
            if(move is DuelMove.Roundhouse or DuelMove.Heel)return;
            var lift=reap?new Vector3(.94f,-.75f,-.54f):new Vector3(.24f,drive?-.53f:.18f,1);
            AimBone(knee.parent,knee,body.TransformDirection(lift),load,65);
            AimBone(knee,toe.parent,body.TransformDirection(.04f,-1,reap?-.08f:-.48f),load,62);
        }

        // Normalized source times at maximum forward reach, measured on the target rigs.
        (string clip,float contact) Attack(DuelMove move,int beat)
        {
            if(!sword)return move switch
            {
                DuelMove.Low=>("AxeLow",.40f),
                DuelMove.Drop=>("AxeDrop",.378f),
                DuelMove.Leap=>("AxeLeap",.49f),
                DuelMove.Wheel=>("AxeWheel",.336f),
                DuelMove.Rise=>("AxeReturn",.315f),
                _=>("AxeSweep",.395f)
            };
            return move switch
            {
                DuelMove.Cross=>("JianCross",.355f),
                DuelMove.Slide or DuelMove.Drive=>("JianSlide",.61f),
                DuelMove.Riposte=>("JianRiposte",.53f),
                DuelMove.Drop=>("JianHeavy",.505f),
                DuelMove.Leap=>("JianLeap",.515f),
                DuelMove.Wheel=>("JianTurn",.617f),
                DuelMove.Rise=>("JianOut",.44f),
                DuelMove.FlankRise=>("JianOut",.44f),
                DuelMove.BackCut=>("JianSweep",.42f),
                _=>(beat&1)==0?("JianIn",.56f):("JianSweep",.42f)
            };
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

        internal void Sidestep(float t,float dt)
        {
            Sample("JianSidestep",dt,Mathf.Lerp(.2f,.5f,t));
            LimitWrist(dt);
        }

        internal void Pose(float motion,int beat,float p,bool guard,bool stagger,float dt,
            DuelMove move=DuelMove.Sweep,float hit=0,bool recover=false,bool pull=false,bool parry=false)
        {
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
            else if(bodyStrike && p>0)BodyPose(move,p,dt);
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
                // Advance continuously through the windup. Match the edge speed on either side
                // of contact instead of restarting the clip or pausing at the apex.
                float windup=Mathf.Clamp01(p/.52f);
                float lead=Mathf.Min(.115f,(contact-start)*.62f);
                float time=p<.52f?Mathf.Lerp(start,contact-lead,windup*(1.35f-.35f*windup)):
                    p<.76f?Mathf.Lerp(contact-lead,contact,(p-.52f)/.24f):
                    Mathf.Lerp(contact,contact+lead,(p-.76f)/.24f);
                if(pull)time=Mathf.Lerp(contact+.14f,.96f,p);
                Sample(clip,dt,time,!pull && p<previousPhase-.4f);
                if(!pull && p<.56f)
                {
                    float load=Mathf.SmoothStep(0,1,p/.26f)*(1-Mathf.SmoothStep(0,1,(p-.38f)/.18f));
                    var body=Root.transform.parent;
                    bool high=move is DuelMove.Drop or DuelMove.Leap;
                    bool point=sword && move is DuelMove.Slide or DuelMove.Drive;
                    bool low=move is DuelMove.Rise or DuelMove.FlankRise or DuelMove.Low;
                    float coil=high?0:point?10:clip is "JianSweep" or "AxeReturn"?-12:9;
                    float lean=high?-12:low?12:point?7:3;
                    chest.Rotate(body.up,coil*load,Space.World);
                    chest.Rotate(body.right,lean*load,Space.World);
                    // Overhead cuts show the elbow above the shoulder. Draw thrusts back
                    // against the ribs and let the take carry the tip through contact.
                    if(high)
                    {
                        AimBone(arm,elbow,body.TransformDirection(.56f,1,.35f),load,38);
                        AimBone(elbow,wrist,body.TransformDirection(-.22f,1,-.4f),load,29);
                    }
                    else if(point)
                    {
                        AimBone(arm,elbow,body.TransformDirection(.4f,-.9f,-.74f),load,34);
                        AimBone(elbow,wrist,body.TransformDirection(-.2f,.22f,1),load,25);
                    }
                    else if(low)AimBone(arm,elbow,body.TransformDirection(.68f,-1,-.28f),load,36);
                    else arm.Rotate(body.up,coil*1.6f*load,Space.World);
                }
                // Move the empty arm out of the blade's path during the windup.
                if(clip=="JianIn")
                {
                    float open=Mathf.SmoothStep(0,1,p/.16f)*(1-Mathf.SmoothStep(0,1,(p-.62f)/.13f));
                    freeArm.Rotate(Root.transform.parent.right,-18*open,Space.World);
                    freeArm.Rotate(Root.transform.parent.forward,20*open,Space.World);
                }
                if(clip=="AxeLeap")
                {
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
                string clip=Mathf.Abs(motion)<.12f && !(sword && recover)?(sword?"JianIdle":"AxeIdle"):
                    motion<0?(sword?"JianBack":"AxeBack"):
                    motion>.8f?(sword?"JianRun":"AxeRun"):(sword?"JianWalk":"AxeWalk");
                Sample(clip,dt,-1);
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
            LimitWrist(dt);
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
