using System.Collections.Generic;
using UnityEngine;

namespace TomorinTrial
{
    // Uses DeepSeek's own skeleton; the controller owns movement and hit timing.
    public sealed class TrialBossRig : MonoBehaviour
    {
        TrialEnemy fighter;
        TrialBoss brain;
        Transform model,spine,chest,head,leftArm,rightArm,leftForearm,rightForearm,leftLeg,rightLeg,leftKnee,rightKnee,leftFoot,rightFoot,leftToes,rightToes;
        Transform[] joints,tails,hair;
        Quaternion[] bind;
        Vector3 origin;
        Quaternion rotation;
        float clock;
        Quaternion[] lastPose;
        Vector3[] previousTail,currentTail;
        bool trackingTail;
        float gaitDistance,locomotion,soleHeight;
        Vector3 lastPosition;
        readonly List<(SkinnedMeshRenderer skin,int pot,int angry,int blink,int mouth)> expressions=new();
        float potWeight;
        MaterialPropertyBlock flash;
        readonly List<SkinnedMeshRenderer> surfaces=new();
        Vector3 impactDirection;
        bool flashing;
        public Transform[] DrivenBones => joints;

        public void Initialize(TrialEnemy owner,TrialBoss controller,Transform visual)
        {
            fighter=owner;brain=controller;model=visual;origin=model.localPosition;rotation=model.localRotation;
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
            Pose(DeepFishSkill.None,0,0,0,false);
        }

        internal Vector3 KeepCameraOutside(Vector3 aim,Vector3 eye)
        {
            // Pull the boom toward the player before it can cross the head or torso.
            void Clip(Vector3 center,float radius)
            {
                var ray=eye-aim;
                var dir=ray.normalized;
                var offset=center-aim;
                float along=Vector3.Dot(dir,offset);
                float chord=radius*radius-offset.sqrMagnitude+along*along;
                if(chord<=0 || along<=0 && (eye-center).sqrMagnitude>=radius*radius)return;
                float entry=along-Mathf.Sqrt(chord);
                if(entry>=ray.magnitude)return;
                if(entry>1.5f)eye=aim+dir*entry;
                else
                {
                    var away=Vector3.ProjectOnPlane(aim-transform.position,Vector3.up);
                    if(away.sqrMagnitude<.01f)away=transform.forward;
                    eye=aim+away.normalized*4.3f+Vector3.up*2;
                }
            }
            var crown=head.position+Vector3.up*1.3f;
            Clip(crown,3.95f);
            Clip(chest.position,3.45f);
            // Leave room for the back hair when the flukes lift a low camera.
            var radial=Vector3.ProjectOnPlane(eye-model.position,Vector3.up);
            if(eye.y>model.position.y-.4f && eye.y<crown.y+3.6f && radial.sqrMagnitude<4.35f*4.35f)
            {
                if(radial.sqrMagnitude<.01f)radial=transform.forward;
                eye+=radial.normalized*(4.35f-radial.magnitude);
            }
            foreach(var bone in tails)
            {
                var d=eye-bone.position;
                float h=1.8f*1.8f-d.x*d.x-d.z*d.z;
                if(h>0 && d.y> -1.8f)eye.y=Mathf.Max(eye.y,bone.position.y+Mathf.Sqrt(h));
            }
            return eye;
        }

        float previousHealth,impactAge=1,impactStrength,impactSide=1;
        internal float WaterLift {get;private set;}

        static Transform Find(Transform[] all,string label)
        {foreach(var t in all)if(t.name==label)return t;return null;}

        void LateUpdate()
        {
            var displacement=Vector3.ProjectOnPlane(transform.position-lastPosition,Vector3.up);
            lastPosition=transform.position;
            if(!fighter || Time.deltaTime<=0)return;
            if(fighter.Health<previousHealth && fighter.Alive)
            {
                impactStrength=Mathf.Lerp(.42f,1,Mathf.InverseLerp(25,72,previousHealth-fighter.Health));
                impactDirection=fighter.Recoil.sqrMagnitude>.01f?fighter.Recoil.normalized:-transform.forward;
                impactAge=0;impactSide=Vector3.Dot(impactDirection,transform.right);
            }
            else impactAge+=Time.deltaTime;
            previousHealth=fighter.Health;
            float cue=brain.TailAttack && brain.WindingUp && fighter.Alive?Mathf.SmoothStep(0,1,(brain.WarningProgress-.24f)/.55f):0;
            if(impactAge<.125f || cue>0 || flashing)
            {
                flashing=(impactAge<.125f || cue>0) && fighter.Alive;
                float pulse=flashing?impactStrength*(1-Mathf.SmoothStep(0,1,impactAge/.125f)):0;
                if(InkMainMenu.ReducedMotion){pulse*=.35f;cue*=.35f;}
                var glow=brain.Unblockable?new Color(.23f,.018f,.01f,0):new Color(.014f,.08f,.23f,0);
                foreach(var skin in surfaces)
                {
                    skin.GetPropertyBlock(flash);
                    flash.SetFloat("_HitWhite",pulse*.32f);
                    if(skin.name=="body")flash.SetColor("_TailLight",glow*cue);
                    skin.SetPropertyBlock(flash);
                }
            }
            if(!fighter.CombatFrozen)clock+=Time.deltaTime;
            // Observe the actor, including interpolated network movement and skill rushes.
            // Teleports must not turn into a burst of footsteps.
            float distance=displacement.magnitude<2?displacement.magnitude:0;
            locomotion=Mathf.MoveTowards(locomotion,Mathf.Clamp01(distance/Time.deltaTime/2.6f),Time.deltaTime*12);
            gaitDistance+=distance;
            for(int i=0;i<joints.Length;i++)lastPose[i]=joints[i].localRotation;
            Pose(brain.Skill,brain.SkillProgress,locomotion,clock,brain.Enraged,!fighter.Alive,fighter.Progress,fighter.Vulnerable || fighter.Flinching,gaitDistance*Mathf.PI*2/(brain.WaterDuel?3.6f:1.25f));
            if(!fighter.Alive)return;
            if(brain.WaterDuel)
            {
                float blend=1-Mathf.Exp(-(brain.TailAttack || impactAge<.12f?48:18)*Time.deltaTime);
                for(int i=0;i<joints.Length;i++)joints[i].localRotation=Quaternion.Slerp(lastPose[i],joints[i].localRotation,blend);
                model.localPosition+=Vector3.up*(brain.SurfaceOffset+WaterLift-SupportHeight());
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
        }

        public void Pose(DeepFishSkill skill,float p,float movement,float time,bool enraged,bool dead=false,float death=0,bool stagger=false,float gaitPhase=-1)
        {
            potWeight=Mathf.MoveTowards(potWeight,enraged?100:0,Time.unscaledDeltaTime*160);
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
                p=p<.30f?p/.30f*.36f:p<.43f?.36f+(p-.30f)/.13f*.28f:p<.50f?.64f+(p-.43f)/.07f*.36f:p<.66f?(p-.50f)/.16f*.36f:p<.80f?.36f+(p-.66f)/.14f*.28f:.64f+(p-.80f)/.20f*.36f;
            }
            else if(skill==DeepFishSkill.RiptideRush){skill=DeepFishSkill.TidalCharge;p=p<.46f?p/.46f:(p-.46f)/.54f;}
            else if(skill==DeepFishSkill.DelayedSlam){skill=DeepFishSkill.BellySlam;p=p<.42f?p/.42f*.24f:p<.72f?.24f+(p-.42f):.54f+(p-.72f)/.28f*.46f;}
            else if(skill==DeepFishSkill.AbyssRain)skill=DeepFishSkill.Maelstrom;
            for(int i=0;i<joints.Length;i++)joints[i].localRotation=bind[i];
            model.localPosition=origin;model.localRotation=rotation;
            bool swimming=brain && brain.WaterDuel && !dead;
            if(swimming)
            {
                model.localRotation=Quaternion.Euler(5*movement,0,2*Mathf.Sin(time*3.8f)*movement)*model.localRotation;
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
                bool rear=reverse || skill==DeepFishSkill.Backwash;
                float wind=Mathf.Clamp01(p/.36f);
                float phase=Mathf.InverseLerp(.36f,.64f,p);
                float recovery=Mathf.InverseLerp(.64f,1,p);
                float sign=1;
                bool first=true;
                if(brain && brain.ChainAttack)
                {
                    float beat=brain.ChainPose(out int index);
                    first=index==0;
                    sign=index%2==0?1:-1;
                    wind=Mathf.Clamp01(beat*2);
                    phase=Mathf.Clamp01(beat*2-1);
                    recovery=1-brain.TailWeight;
                }
                float weight=(first?Mathf.SmoothStep(0,1,wind*1.8f):1)*(1-recovery);
                float load=Mathf.Sin(wind*Mathf.PI);
                float recoil=Mathf.Sin(recovery*11)*Mathf.Exp(-4*recovery);
                // Transfer weight before the tail releases. The head turns less than the shoulders.
                float drive=Mathf.SmoothStep(0,1,(phase+.12f*wind)/.72f);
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
                float liftTail=19*(1-Mathf.SmoothStep(0,1,phase/.3f))-2+12*recoil;
                if(!swimming)liftTail=Mathf.Max(3,liftTail);
                Rotate(tails[0],Vector3.Cross(reach,transform.up).normalized,liftTail*weight);
                float lag=sign*weight*(Mathf.Sin(Mathf.PI*phase)*-12+recoil*22);
                Rotate(tails[5],transform.up,lag);
                Rotate(tails[9],transform.up,lag);
            }
            if(skill==DeepFishSkill.TidalCharge)
            {float thrust=Mathf.Sin(Mathf.InverseLerp(.27f,.79f,p)*Mathf.PI);lean=15+thrust*25;arms=26;tail=22;}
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
                float kick=impactStrength*Mathf.Sin(impactAge*16)*Mathf.Exp(-8*impactAge)*1.9f;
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
            if(!sweeping)
                for(int i=0;i<tails.Length;i++)
                {
                    int segment=i<5?i:5+(i-5)%4;
                    float wave=Mathf.Sin(time*(enraged?5:3.5f)-segment*.55f);
                    Rotate(tails[i],transform.up,wave*(enraged?10:7)+tail/(1+segment*.22f));
                }
            for(int i=0;i<hair.Length;i++)Rotate(hair[i],transform.right,Mathf.Sin(time*3.7f-i*.6f)*3.2f);
            // Ground the supporting sole after the full pose. Only the slam deliberately jumps.
            if(!dead)model.localPosition+=Vector3.up*((swimming?brain.SurfaceOffset+brain.EntryHeight:soleHeight)-SupportHeight());
            model.localPosition+=Vector3.up*lift;
            if(dead)
            {
                float fall=Mathf.SmoothStep(0,1,death);
                model.localRotation=rotation*Quaternion.Euler(-78*fall,0,12*fall);
                model.localPosition+=Vector3.down*(.15f*fall);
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
