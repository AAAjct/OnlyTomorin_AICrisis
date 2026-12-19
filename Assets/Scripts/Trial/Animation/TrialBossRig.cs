using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    // Uses DeepSeek's own skeleton; the controller owns movement and hit timing.
    public sealed partial class TrialBossRig : MonoBehaviour
    {
        TrialEnemy fighter;
        TrialBoss brain;
        TrialGame game;
        Transform waterShape;
        bool landed;
        Transform model,spine,chest,head,leftArm,rightArm,leftForearm,rightForearm,leftLeg,rightLeg,leftKnee,rightKnee,leftFoot,rightFoot,leftToes,rightToes;
        Transform[] joints,tails,hair;
        Quaternion[] bind;
        Vector3 origin;
        Quaternion rotation;
        float clock,swimPhase,turnBend,lastYaw;
        static int TailSegment(int i)=>i<5?i:5+(i-5)%4;
        Quaternion[] lastPose;
        Vector3[] previousTail,currentTail;
        bool trackingTail,wasFrozen;
        Vector3 headDive;
        float gaitDistance,locomotion,soleHeight;
        Vector3 lastPosition;
        readonly List<(SkinnedMeshRenderer skin,int pot,int angry,int blink,int mouth)> expressions=new();
        float potWeight;
        MaterialPropertyBlock flash;
        readonly List<SkinnedMeshRenderer> surfaces=new();
        Vector3 impactDirection;
        internal Vector4 SwordContact;
        bool flashing;
        public Transform[] DrivenBones => joints;

        public void Initialize(TrialEnemy owner,TrialBoss controller,Transform visual,TrialGame trial=null)
        {
            game=trial;fighter=owner;brain=controller;model=visual;origin=model.localPosition;rotation=model.localRotation;
            if(brain && brain.WaterDuel)
            {
                // Flatten the whole skin in lake space, independent of the imported skeleton axes.
                waterShape=new GameObject("Water surface pivot").transform;
                waterShape.SetParent(transform,false);
                model.SetParent(waterShape,false);
            }
            flash=new MaterialPropertyBlock();
            expressions.Clear();surfaces.Clear();
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=skin.sharedMesh;
                if(skin.sharedMaterial && skin.sharedMaterial.HasProperty("_BaseColor"))
                    surfaces.Add(skin);
                if(mesh.blendShapeCount>0)expressions.Add((skin,mesh.GetBlendShapeIndex("TiePen"),mesh.GetBlendShapeIndex("angry"),mesh.GetBlendShapeIndex("blink"),mesh.GetBlendShapeIndex("oh")));
            }
            var all=model.GetComponentsInChildren<Transform>();
            spine=Find(all,"spine");chest=Find(all,"chest");head=Find(all,"head");
            leftArm=Find(all,"upper_arm.L");rightArm=Find(all,"upper_arm.R");
            leftForearm=Find(all,"lower_arm.L");rightForearm=Find(all,"lower_arm.R");
            leftLeg=Find(all,"upper_leg.L");rightLeg=Find(all,"upper_leg.R");
            leftKnee=Find(all,"lower_leg.L");rightKnee=Find(all,"lower_leg.R");
            leftFoot=Find(all,"foot.L");rightFoot=Find(all,"foot.R");
            leftToes=Find(all,"toes.L");rightToes=Find(all,"toes.R");
            lastPosition=transform.position;
            soleHeight=SupportHeight();
            var tailList=new List<Transform>();var hairList=new List<Transform>();
            foreach(var t in all)
            {
                if(t.name=="WeiBa")t.localScale*=brain && brain.WaterDuel?1.88f:1.32f;
                if(t.name.StartsWith("WeiBa") && t.name!="WeiBa")t.localPosition*=1.14f;
                if(t.name.StartsWith("WeiBa") && !t.name.EndsWith("_end"))tailList.Add(t);
                if((t.name.StartsWith("ErDuo") || t.name.StartsWith("DaiMao") || t.name.StartsWith("Hou_hair")) && !t.name.EndsWith("_end"))hairList.Add(t);
            }
            tails=tailList.ToArray();hair=hairList.ToArray();
            // Keep the enlarged tail's narrow section above the surface throughout the swim cycle.
            if(brain && brain.WaterDuel)Rotate(tails[0],transform.right,11);
            previousTail=new Vector3[tails.Length*2];currentTail=new Vector3[previousTail.Length];
            var driven=new List<Transform>{spine,chest,head,leftArm,rightArm,leftForearm,rightForearm,leftLeg,rightLeg,leftKnee,rightKnee,leftFoot,rightFoot};
            driven.AddRange(tails);driven.AddRange(hair);driven.RemoveAll(t=>!t);
            joints=driven.ToArray();bind=new Quaternion[joints.Length];lastPose=new Quaternion[joints.Length];
            for(int i=0;i<joints.Length;i++)bind[i]=joints[i].localRotation;
            lastYaw=transform.eulerAngles.y;
            Pose(DeepFishSkill.None,0,0,0,false);
            if(game && game.QuayDuel){BuildQuayDetails(all);BuildTailHull();}
        }

        internal float FallFrame=>fighter.Alive?0:Mathf.SmoothStep(0,1,fighter.Progress/.4f)*(1-Mathf.SmoothStep(0,1,(fighter.Progress-.74f)/.25f));

        float previousHealth,impactAge=1,impactStrength,impactSide=1;
        internal float WaterLift {get;private set;}

        static Transform Find(Transform[] all,string label)
        {foreach(var t in all)if(t.name==label)return t;return null;}

        void LateUpdate()
        {
            if(fighter && fighter.Frozen && fighter.Alive && !game.FishEntering && wasFrozen)
            {
                if(fishBody && Time.deltaTime>0)UpdateTailHull();
                return;
            }
            wasFrozen=fighter && fighter.Frozen;
            var displacement=Vector3.ProjectOnPlane(transform.position-lastPosition,Vector3.up);
            lastPosition=transform.position;
            if(!fighter || Time.deltaTime<=0)return;
            if(lining)
            {
                if(fighter.Alive)waterShape.localScale=Vector3.one*Growth;
                AnimateCoins();
            }
            if(fighter.Alive && landed)
            {
                landed=false;
                waterShape.localScale=Vector3.one;
                SetLakeFade(0);
            }
            if(fighter.Health<previousHealth && fighter.Alive)
            {
                impactStrength=Mathf.Lerp(.54f,1,Mathf.InverseLerp(25,72,previousHealth-fighter.Health));
                impactDirection=fighter.Recoil.sqrMagnitude>.01f?fighter.Recoil.normalized:-transform.forward;
                impactAge=0;impactSide=Vector3.Dot(impactDirection,transform.right);
            }
            else impactAge+=Time.deltaTime;
            previousHealth=fighter.Health;
            if(impactAge<.125f || flashing)
            {
                flashing=impactAge<.125f && fighter.Alive;
                float pulse=flashing?impactStrength*(1-Mathf.SmoothStep(0,1,impactAge/.125f)):0;
                if(InkMainMenu.ReducedMotion)pulse*=.35f;
                foreach(var skin in surfaces)
                {
                    skin.GetPropertyBlock(flash);
                    flash.SetFloat("_HitWhite",pulse*.065f);
                    flash.SetVector("_SwordContact",SwordContact);
                    skin.SetPropertyBlock(flash);
                }
            }
            if(!flashing)SwordContact=default;
            if(!fighter.CombatFrozen)clock+=Time.deltaTime;
            // Observe the actor, including interpolated network movement and skill rushes.
            // Teleports must not turn into a burst of footsteps.
            float distance=displacement.magnitude<2?displacement.magnitude:0;
            locomotion=Mathf.MoveTowards(locomotion,Mathf.Clamp01(distance/Time.deltaTime/2.6f),Time.deltaTime*12);
            gaitDistance+=distance;
            if(fishBody && !fighter.CombatFrozen)
            {
                float yaw=transform.eulerAngles.y;
                float turn=Mathf.DeltaAngle(lastYaw,yaw);
                lastYaw=yaw;
                turnBend=Mathf.Lerp(turnBend,Mathf.Clamp(turn/Time.deltaTime/160,-1,1),1-Mathf.Exp(-6*Time.deltaTime));
                swimPhase+=Time.deltaTime*(2.35f+1.55f*locomotion+(brain.Enraged?.8f:0));
            }
            var previousRotation=model.localRotation;
            for(int i=0;i<joints.Length;i++)lastPose[i]=joints[i].localRotation;
            Pose(brain.Skill,brain.SkillProgress,locomotion,clock,brain.Enraged,!fighter.Alive,fighter.Progress,fighter.Vulnerable || fighter.Flinching,gaitDistance*Mathf.PI*2/(brain.WaterDuel?3.6f:1.25f));
            if(!fighter.Alive)
            {
                if(fishBody)UpdateTailHull();
                if(brain.WaterDuel)ReturnToLake(fighter.Progress);
                if(lining)CoverHem();
                return;
            }
            if(brain.WaterDuel)
            {
                if(game.QuayDuel && brain.Skill!=DeepFishSkill.None && brain.MoveAge<.14f)
                    model.localRotation=Quaternion.Slerp(previousRotation,model.localRotation,1-Mathf.Exp(-26*Time.deltaTime));
                float blend=1-Mathf.Exp(-(brain.TailAttack || impactAge<.12f?48:18)*Time.deltaTime);
                for(int i=0;i<joints.Length;i++)joints[i].localRotation=Quaternion.Slerp(lastPose[i],joints[i].localRotation,blend);
                model.position+=Vector3.up*(brain.SurfaceOffset+WaterLift-SupportHeight());
                // Place the skull after foot alignment and bone blending, then ease into the sweep.
                if(brain.Skill==DeepFishSkill.Undertow)
                {
                    var target=brain.HeadContact;
                    target.y=game.WaterY+1.15f*Growth;
                    headDive=(target-head.position)*HeadSlamWeight(brain.SkillProgress);
                }
                else headDive=Vector3.MoveTowards(headDive,Vector3.zero,Time.deltaTime*16);
                model.position+=headDive;
                if(lining)QuayMotion();
            }
            if(brain.TailAttack)
            {
                // Each link contributes its midpoint and endpoint, including both fluke branches.
                for(int i=1;i<tails.Length;i++)
                {
                    var tip=tails[i].position;
                    currentTail[2*i-2]=(tails[i].parent.position+tip)*.5f;
                    currentTail[2*i-1]=tip;
                }
                currentTail[^2]=tails[8].GetChild(0).position;
                currentTail[^1]=tails[12].GetChild(0).position;
                if(trackingTail)brain.TraceTail(previousTail,currentTail);
                (previousTail,currentTail)=(currentTail,previousTail);
            }
            trackingTail=brain.TailAttack;
            if(fishBody)UpdateTailHull();
        }

        static float HeadSlamWeight(float p)=>Mathf.SmoothStep(0,1,(p-.55f)/.065f)*(1-Mathf.SmoothStep(0,1,(p-.66f)/.24f));

        public void Pose(DeepFishSkill skill,float p,float movement,float time,bool enraged,bool dead=false,float death=0,bool stagger=false,float gaitPhase=-1)
        {
            potWeight=game && game.QuayDuel?100:Mathf.MoveTowards(potWeight,enraged?100:0,Time.unscaledDeltaTime*160);
            float blink=Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*1.55f)),24)*100;
            foreach(var face in expressions)
            {
                if(face.pot>=0)face.skin.SetBlendShapeWeight(face.pot,potWeight);
                if(face.angry>=0)face.skin.SetBlendShapeWeight(face.angry,enraged?65:skill!=DeepFishSkill.None?25:0);
                if(face.blink>=0)face.skin.SetBlendShapeWeight(face.blink,blink);
                if(face.mouth>=0)face.skin.SetBlendShapeWeight(face.mouth,skill==DeepFishSkill.Enrage?70:0);
            }
            bool reverse=skill==DeepFishSkill.ReverseTail && p>=.43f;
            if(skill==DeepFishSkill.ReverseTail)
            {
                skill=DeepFishSkill.TailSweep;
                p=p<.30f?p/.30f*.36f:p<.43f?.36f+(p-.30f)/.13f*.28f:p<.66f?.36f:p<.80f?.36f+(p-.66f)/.14f*.28f:.64f+(p-.80f)/.20f*.36f;
            }
            else if(skill==DeepFishSkill.RiptideRush){skill=DeepFishSkill.TidalCharge;p=p<.46f?p/.46f:(p-.46f)/.54f;}
            else if(skill==DeepFishSkill.DelayedSlam){skill=DeepFishSkill.BellySlam;p=p<.42f?p/.42f*.24f:p<.72f?.24f+(p-.42f):.54f+(p-.72f)/.28f*.46f;}
            else if(skill==DeepFishSkill.AbyssRain)skill=DeepFishSkill.Maelstrom;
            if(waterShape && landed)waterShape.localScale=Vector3.one;
            for(int i=0;i<joints.Length;i++)joints[i].localRotation=bind[i];
            model.localPosition=origin;model.localRotation=rotation;
            bool swimming=brain && brain.WaterDuel && !dead;
            if(swimming)
            {
                float roll=fishBody?Mathf.Sin(swimPhase)*(.8f+2*movement)-turnBend*5:2*Mathf.Sin(time*3.8f)*movement;
                model.localRotation=Quaternion.Euler(5*movement,0,roll)*model.localRotation;
            }
            bool walking=!dead && !stagger && (skill==DeepFishSkill.None || skill==DeepFishSkill.TidalCharge);
            movement=walking?Mathf.Clamp01(movement):0;
            float gait=Mathf.Sin(gaitPhase>=0?gaitPhase:time*7.6f),sway=Mathf.Sin(time*2.2f);
            float lean=5,twist=sway*(3+movement*4),arms=68,lift=0,tail=0;
            float leftSwing=gait*(swimming?20:38)*movement,rightSwing=-leftSwing;
            float bend=(swimming?32:58)*movement;
            float leftBend=Mathf.Max(0,-gait)*bend,rightBend=Mathf.Max(0,gait)*bend;
            Rotate(leftLeg,transform.right,leftSwing);Rotate(rightLeg,transform.right,rightSwing);
            Rotate(leftKnee,transform.right,leftBend);Rotate(rightKnee,transform.right,rightBend);
            Rotate(leftFoot,transform.right,-leftSwing-leftBend);Rotate(rightFoot,transform.right,-rightSwing-rightBend);
            bool sweeping=skill==DeepFishSkill.TailSweep || brain && brain.ChainAttack;
            if(sweeping)
            {
                bool rear=skill==DeepFishSkill.Backwash;
                float wind=Mathf.Clamp01(p/.36f);
                float phase=Mathf.InverseLerp(.36f,.64f,p);
                float recovery=Mathf.InverseLerp(.64f,1,p);
                float sign=reverse?-1:1;
                bool first=!reverse,loaded=false;
                if(brain && brain.ChainAttack)
                {
                    float beat=brain.ChainPose(out int index);
                    first=index==0;
                    loaded=brain.LoadedTail(index);
                    sign=index%2==0?1:-1;
                    wind=Mathf.Clamp01(beat*2);
                    phase=Mathf.Clamp01(beat*2-1);
                    recovery=1-brain.TailWeight;
                }
                float weight=(first?Mathf.SmoothStep(0,1,wind*1.8f):1)*(1-recovery);
                float load=Mathf.Sin(wind*Mathf.PI);
                float recoil=Mathf.Sin(recovery*11)*Mathf.Exp(-4*recovery);
                // Transfer weight before the tail releases. The head turns less than the shoulders.
                float drive=Mathf.SmoothStep(0,1,phase/.72f);
                float swing=weight*sign*(2*drive-1-.48f*recoil);
                float hipYaw=48*swing;
                model.localRotation=Quaternion.AngleAxis(hipYaw,Vector3.up)*model.localRotation;
                Rotate(spine,transform.forward,21*swing);
                Rotate(head,transform.up,-26*swing);
                Rotate(head,transform.forward,-10*swing);
                Rotate(leftArm,transform.right,-39*swing);
                Rotate(rightArm,transform.right,39*swing);
                twist=33*swing;lean+=weight*(8+15*load);arms-=weight*(12+9*load);
                // Uncoil from the hip outwards, then let the flukes run past the stop.
                for(int i=0;i<4;i++)
                {
                    float u=Mathf.SmoothStep(0,1,(phase-.07f-.055f*i)/.72f);
                    float pull=load*(first?.24f:.085f);
                    if(brain && brain.Feinting && !first)pull+=.09f*Mathf.Sin(wind*2*Mathf.PI);
                    u+=pull-.18f*recoil;
                    if(sign<0)u=1-u;
                    float yaw=rear?(2*u-1)*(i==0?65:16):i switch
                    {
                        0=>34+78*u,1=>8+64*u,2=>5+35*u,_=>3+20*u
                    };
                    Rotate(tails[i],transform.up,yaw*weight-(i==0?hipYaw*.65f:0));
                }
                var reach=(tails[8].position+tails[12].position)*.5f-tails[0].position;
                float liftTail=19*(first?1:0)*(1-Mathf.SmoothStep(0,1,phase/.3f))-2+12*recoil;
                if(loaded)liftTail+=22*load;
                if(!swimming)liftTail=Mathf.Max(3,liftTail);
                Rotate(tails[0],Vector3.Cross(reach,transform.up).normalized,liftTail*weight);
                float lag=sign*weight*(Mathf.Sin(Mathf.PI*phase)*-12+recoil*22);
                if(!fishBody)
                {
                    Rotate(tails[5],transform.up,lag);
                    Rotate(tails[9],transform.up,lag);
                }
                else for(int i=4;i<tails.Length;i++)
                {
                    float delay=(TailSegment(i)-4)*.065f;
                    float follow=Mathf.Sin(Mathf.PI*Mathf.Clamp01((phase-delay)/(1-delay)));
                    Rotate(tails[i],transform.up,lag*.19f-sign*weight*follow*4);
                }
            }
            if(skill==DeepFishSkill.Undertow)
            {
                float brace=Mathf.SmoothStep(0,1,p/.16f)*(1-Mathf.SmoothStep(0,1,(p-.66f)/.24f));
                float slam=HeadSlamWeight(p);
                lean+=-18*brace+103*slam;
                arms-=42*brace;
                Rotate(head,transform.right,-12*brace+55*slam);
            }
            if(skill==DeepFishSkill.TidalCharge || skill==DeepFishSkill.RushTail)
            {
                float thrust=Mathf.Sin(Mathf.InverseLerp(.27f,.79f,p)*Mathf.PI);
                lean=15+thrust*25;arms=26;tail=22;
            }
            if(skill==DeepFishSkill.BellySlam)
            {
                float coil=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.2f,p))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.3f,p)));
                float flight=Mathf.InverseLerp(.24f,.54f,p);
                float jump=4*flight*(1-flight);
                float impact=Mathf.Sin(Mathf.InverseLerp(.54f,.82f,p)*Mathf.PI);
                float crouch=coil+impact;
                lift=jump*2.85f-crouch*.08f;
                lean=5+32*crouch-18*jump;arms=68-95*jump-30*coil;
                twist=26*coil-34*jump+18*impact;
                Rotate(leftLeg,transform.right,-jump*65-crouch*36);
                Rotate(rightLeg,transform.right,-jump*26-crouch*36);
                Rotate(leftKnee,transform.right,jump*95+crouch*66);
                Rotate(rightKnee,transform.right,jump*67+crouch*66);
                Rotate(leftForearm,transform.right,-55*coil+35*impact);
                Rotate(rightForearm,transform.right,-54*jump);
                tail=22*coil-32*jump+42*impact;
            }
            if(skill==DeepFishSkill.TideRake)
            {
                for(int i=0;i<3;i++)
                {
                    float t=p-TrialBoss.PulseTime(i);
                    float strike=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Abs(t)/.1f));
                    float reach=Mathf.Sin(Mathf.InverseLerp(-.16f,0,t)*Mathf.PI);
                    float side=i==1?-1:1;
                    lean+=strike*35-reach*13;twist+=side*(reach*31-strike*22);
                    tail+=side*strike*47;arms-=reach*54+strike*14;
                    Rotate(i==1?leftForearm:rightForearm,transform.right,28*strike-66*reach);
                }
            }
            if(skill==DeepFishSkill.BubbleBarrage)
            {arms=15;lean=-12;twist=Mathf.Sin(p*Mathf.PI*6)*7;Rotate(leftForearm,transform.right,-65);Rotate(rightForearm,transform.right,-65);}
            if(skill==DeepFishSkill.Maelstrom || skill==DeepFishSkill.Enrage)
            {arms=-35;lean=-12;twist=Mathf.Sin(p*Mathf.PI*2)*22;tail=Mathf.Sin(p*Mathf.PI*6)*25;}
            if(brain && brain.QuayLeapPose>0)
            {
                float leap=brain.QuayLeapPose;
                twist=24*leap;tail=-5*leap;lean=16*leap;arms-=53*leap;
                Rotate(tails[0],transform.right,12*leap);
                Rotate(leftKnee,transform.right,70*leap);Rotate(rightKnee,transform.right,42*leap);
            }
            if(skill==DeepFishSkill.None && !dead && !stagger && (!brain || brain.QuayLeapPose==0))
            {
                float breath=Mathf.Sin(time*2.7f);
                lean+=breath*2+movement*4;
                arms-=7+breath*3;
                Rotate(leftForearm,transform.right,-26+breath*5);
                Rotate(rightForearm,transform.right,-14-breath*4);
                Rotate(head,transform.up,-twist*.7f);
            }
            if(skill==DeepFishSkill.WakeChase)lean+=37*Mathf.SmoothStep(0,1,(brain.MoveAge-1.45f)/.23f)*(1-Mathf.SmoothStep(0,1,(brain.MoveAge-2.52f)/.6f));
            if(fishBody && brain.WindingUp && skill is DeepFishSkill.TidalCharge or DeepFishSkill.RushTail or DeepFishSkill.WakeChase)
            {
                // WarningProgress restarts for the return rush. Show the push-off before
                // the controller moves, even when the player is already touching the hull.
                float wind=brain.WarningProgress;
                float draw=Mathf.SmoothStep(0,1,wind/.38f);
                float push=Mathf.SmoothStep(0,1,(wind-.68f)/.32f);
                float brace=draw*(1-push);
                float side=skill==DeepFishSkill.RushTail?1:brain.Skill==DeepFishSkill.RiptideRush?-.75f:0;
                lean=Mathf.Lerp(5-32*draw,lean,push);
                arms=Mathf.Lerp(68-85*draw,arms,push);
                twist+=side*34*brace;
                tail=Mathf.Lerp((40+side*14)*draw,tail,push);
                Rotate(head,transform.right,42*brace);
                Rotate(head,transform.up,-side*26*brace);
                Rotate(leftForearm,transform.right,-48*brace);
                Rotate(rightForearm,transform.right,-48*brace);
                Rotate(leftLeg,transform.right,-44*brace);
                Rotate(rightLeg,transform.right,-29*brace);
                Rotate(leftKnee,transform.right,76*brace);
                Rotate(rightKnee,transform.right,65*brace);
                Rotate(tails[0],transform.right,(32+side*5)*brace);
            }
            if(skill==DeepFishSkill.Capsize)
            {
                float jump=Mathf.InverseLerp(4.4f,5.4f,brain.MoveAge);
                float arc=4*jump*(1-jump);
                lean=brain.Diving?38-62*arc:56;arms=65-72*arc;tail=42*arc;
                lift=brain.Diving?arc*3.6f:-.28f;
                Rotate(leftKnee,transform.right,65*arc);Rotate(rightKnee,transform.right,55*arc);
            }
            if(stagger){lean=-28;arms=80;lift=-.06f;twist=8;}
            WaterLift=swimming?Mathf.Max(0,lift)+brain.EntryHeight:0;
            if(!dead && impactAge<.44f)
            {
                float kick=impactStrength*Mathf.Sin(impactAge*21)*Mathf.Exp(-10*impactAge)*2.05f;
                float front=-Vector3.Dot(impactDirection,transform.forward);
                float side=impactSide;
                lean-=front*kick*16;twist+=side*18*kick;arms+=kick*12;
                tail-=side*impactStrength*Mathf.Sin(impactAge*13)*Mathf.Exp(-5*impactAge)*8;
                Rotate(chest,transform.forward,-side*kick*24);
                Rotate(head,transform.right,-front*impactStrength*Mathf.Sin(impactAge*14)*Mathf.Exp(-6*impactAge)*17);
                model.position+=impactDirection*(kick*.23f)-Vector3.up*(kick*.055f);
            }
            Rotate(leftArm,transform.forward,arms);Rotate(rightArm,transform.forward,-arms);
            Rotate(leftArm,transform.right,-12-gait*movement*10);Rotate(rightArm,transform.right,-12+gait*movement*10);
            Rotate(leftForearm,transform.right,-22);Rotate(rightForearm,transform.right,-22);
            Rotate(spine,transform.right,lean*.65f);Rotate(chest,transform.right,lean*.35f);
            Rotate(chest,transform.up,twist);Rotate(head,transform.right,-lean*.4f);
            if(fishBody && skill is DeepFishSkill.TidalCharge or DeepFishSkill.RushTail or DeepFishSkill.WakeChase)
            {
                // Complete the tuck before push-off, keep the basin forward through contact.
                float end=skill==DeepFishSkill.WakeChase?2.52f:skill==DeepFishSkill.RushTail?.56f:
                    brain.Skill==DeepFishSkill.RiptideRush?(brain.SkillProgress<.46f?.42f:.89f):.69f;
                float phase=skill==DeepFishSkill.WakeChase?brain.MoveAge:brain.SkillProgress;
                float release=skill==DeepFishSkill.WakeChase?.36f:brain.Skill==DeepFishSkill.RiptideRush?.04f:.13f;
                float tuck=Mathf.SmoothStep(0,1,(brain.WarningProgress-.56f)/.38f)*(1-Mathf.SmoothStep(0,1,(phase-end)/release));
                Rotate(head,transform.right,(70-lean*.6f-5*locomotion)*tuck);
            }
            if(!sweeping)
                for(int i=0;i<tails.Length;i++)
                {
                    int segment=TailSegment(i);
                    if(fishBody && swimming)
                    {
                        if(i==0)Rotate(tails[i],transform.right,-4*movement);
                        float phase=swimPhase-segment*.63f;
                        float bendWave=Mathf.Sin(phase)*(3.2f+segment*.88f+locomotion*2.4f);
                        Rotate(tails[i],transform.up,bendWave-turnBend*(6-segment*.55f)+tail/(1+segment*.22f));
                        Rotate(tails[i],tails[i].right,Mathf.Cos(phase*.83f)*(1.1f+segment*.22f));
                        continue;
                    }
                    float wave=Mathf.Sin(time*(enraged?5:3.5f)-segment*.55f);
                    Rotate(tails[i],transform.up,wave*(enraged?10:7)+tail/(1+segment*.22f));
                }
            for(int i=0;i<hair.Length;i++)Rotate(hair[i],transform.right,Mathf.Sin(time*3.7f-i*.6f)*3.2f);
            // Ground the supporting sole after the full pose. Only the slam deliberately jumps.
            if(!dead)model.localPosition+=Vector3.up*((swimming?brain.SurfaceOffset+brain.EntryHeight:soleHeight)-SupportHeight());
            model.localPosition+=Vector3.up*lift;
            if(dead)
            {
                bool lake=brain && brain.WaterDuel;
                float fall=Mathf.SmoothStep(0,1,lake?death/.44f:death);
                model.localRotation=Quaternion.Euler(-94*fall,0,0)*rotation;
                // The imported pivot is above the feet. Transfer support from the soles to the back of the head.
                float surface=lake?game.WaterY:transform.position.y;
                float feet=transform.position.y+SupportHeight()-(lake?0:soleHeight);
                // The head mesh extends 1.63 m behind its joint at the lake scale.
                float skull=head.position.y-(lake?1.63f:1.63f/3);
                model.position+=Vector3.up*(surface-Mathf.Lerp(feet,skull,fall*fall));
                if(lake)
                {
                    float melt=Mathf.SmoothStep(0,1,(death-.48f)/.31f);
                    waterShape.localScale=new Vector3(1+.42f*melt,1-.98f*melt,1+.08f*melt);
                    model.position+=Vector3.up*((surface-transform.position.y)*.98f*melt-.15f*melt*melt);
                }
            }
        }

        void ReturnToLake(float progress)
        {
            if(progress<.44f)return;
            if(!landed)
            {
                landed=true;
                game.Effects.SurfaceSplash(head.position,-transform.forward,.65f,12);
                game.Effects.Sound("bossSink",head.position);
            }
            SetLakeFade(Mathf.SmoothStep(0,1,(progress-.46f)/.31f));
            if(progress>=.99f && game.QuayDuel)gameObject.SetActive(false);
        }

        void SetLakeFade(float fade)
        {
            foreach(var skin in surfaces)
            {
                skin.GetPropertyBlock(flash);
                flash.SetFloat("_LakeFade",fade);
                skin.SetPropertyBlock(flash);
                skin.forceRenderingOff=fade>=1;
            }
        }

        float SupportHeight()
        {
            if(!leftFoot || !rightFoot || !leftToes || !rightToes)return 0;
            return Mathf.Min(Mathf.Min(transform.InverseTransformPoint(leftFoot.position).y,transform.InverseTransformPoint(rightFoot.position).y),
                Mathf.Min(transform.InverseTransformPoint(leftToes.position).y,transform.InverseTransformPoint(rightToes.position).y));
        }

        static void Rotate(Transform joint,Vector3 axis,float degrees)
        {if(joint)joint.rotation=Quaternion.AngleAxis(degrees,axis)*joint.rotation;}
    }
}
